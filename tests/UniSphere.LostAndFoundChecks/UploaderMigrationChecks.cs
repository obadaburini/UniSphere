using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.LostAndFound;


internal static class UploaderMigrationChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20260926175034_RemoveIndoorRoomsAndFloors");
        var user = new ApplicationUser { Id = "migration-driver", UserName = "migration-driver" };
        var archive = new ApplicationUser { Id = "unisphere-deleted-student-history", UserName = "archive", LockoutEnabled = true, LockoutEnd = DateTimeOffset.MaxValue };
        const string officeName = "Migration history";
        // Current Identity model has StudentId; the historical schema does not yet.
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO AspNetUsers (Id,UserName,FullName,EmailConfirmed,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount) VALUES ({user.Id},{user.UserName},'Migration fixture',0,0,0,0,0),({archive.Id},{archive.UserName},'Archive fixture',0,0,0,1,0)");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO SecurityOffices (Name) VALUES ({officeName})");
        var officeId = await db.Database.SqlQuery<int>($"SELECT Id AS Value FROM SecurityOffices WHERE Name = {officeName}").SingleAsync();
        var report = new LostAndFoundItem { UserId = archive.Id, StudentUniversityNumber = "", SecurityOfficeId = officeId, FoundLocation = "Library", ImagePath = "private/history.jpg" };
        db.Add(report);
        await db.SaveChangesAsync();
        var foreignKeys = await db.Database.SqlQueryRaw<string>("SELECT name COLLATE DATABASE_DEFAULT + ':' + delete_referential_action_desc COLLATE DATABASE_DEFAULT AS Value FROM sys.foreign_keys ORDER BY name").ToListAsync();
        await migrator.MigrateAsync("20261002181807_ExpandUploaderStudentNumber");
        db.ChangeTracker.Clear();
        check((await db.Database.GetAppliedMigrationsAsync()).Contains("20261002181807_ExpandUploaderStudentNumber"), "Uploader migration applied to disposable LocalDB");
        check(await db.Database.SqlQueryRaw<int>("SELECT CAST(max_length AS int) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('dbo.LostAndFoundItems') AND name = 'StudentUniversityNumber'").SingleAsync() == 508, "Uploader schema is nvarchar(254)");
        check(await db.Database.SqlQueryRaw<int>("SELECT CAST(max_length AS int) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('dbo.LostAndFoundItems') AND name = 'CardOwnerUniversityNumber'").SingleAsync() == 18, "Card owner schema retains nvarchar(9)");
        check(foreignKeys.SequenceEqual(await db.Database.SqlQueryRaw<string>("SELECT name COLLATE DATABASE_DEFAULT + ':' + delete_referential_action_desc COLLATE DATABASE_DEFAULT AS Value FROM sys.foreign_keys ORDER BY name").ToListAsync()), "Migration preserves every foreign key and delete restriction");
        check(await db.LostAndFoundItems.AnyAsync(x => x.Id == report.Id && x.UserId == archive.Id && x.ImagePath == report.ImagePath) , "Migration preserves existing anonymous submissions");
        db.LostAndFoundItems.Remove(await db.LostAndFoundItems.SingleAsync(x => x.Id == report.Id));
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM SecurityOffices WHERE Id = {officeId}");
        // Historical accounts remain for read-only cleanup checks.
        await db.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('SecurityOffices', RESEED, 0)");
        await migrator.MigrateAsync();
        check(!(await db.Database.GetPendingMigrationsAsync()).Any(), "All migrations including module removal applied to disposable LocalDB");
    }
}
