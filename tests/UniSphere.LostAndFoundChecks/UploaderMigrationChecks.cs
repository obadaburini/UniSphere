using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.LostAndFound;
using UniSphere.Models.Transportation;

internal static class UploaderMigrationChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20260926175034_RemoveIndoorRoomsAndFloors");
        var user = new ApplicationUser { Id = "migration-driver", UserName = "migration-driver" };
        var archive = new ApplicationUser { Id = "unisphere-deleted-student-history", UserName = "archive", LockoutEnabled = true, LockoutEnd = DateTimeOffset.MaxValue };
        var office = new SecurityOffice { Name = "Migration history" };
        db.AddRange(user, archive, office);
        await db.SaveChangesAsync();
        var report = new LostAndFoundItem { UserId = archive.Id, StudentUniversityNumber = "", SecurityOfficeId = office.Id, FoundLocation = "Library", ImagePath = "private/history.jpg" };
        var driver = new DriverProfile { ApplicationUserId = user.Id, LicenseNumber = "MIGRATION" };
        db.AddRange(report, driver);
        await db.SaveChangesAsync();
        var foreignKeys = await db.Database.SqlQueryRaw<string>("SELECT name COLLATE DATABASE_DEFAULT + ':' + delete_referential_action_desc COLLATE DATABASE_DEFAULT AS Value FROM sys.foreign_keys ORDER BY name").ToListAsync();
        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();
        check(!(await db.Database.GetPendingMigrationsAsync()).Any(), "All migrations applied to disposable LocalDB");
        check(await db.Database.SqlQueryRaw<int>("SELECT CAST(max_length AS int) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('dbo.LostAndFoundItems') AND name = 'StudentUniversityNumber'").SingleAsync() == 508, "Uploader schema is nvarchar(254)");
        check(await db.Database.SqlQueryRaw<int>("SELECT CAST(max_length AS int) AS Value FROM sys.columns WHERE object_id = OBJECT_ID('dbo.LostAndFoundItems') AND name = 'CardOwnerUniversityNumber'").SingleAsync() == 18, "Card owner schema retains nvarchar(9)");
        check(foreignKeys.SequenceEqual(await db.Database.SqlQueryRaw<string>("SELECT name COLLATE DATABASE_DEFAULT + ':' + delete_referential_action_desc COLLATE DATABASE_DEFAULT AS Value FROM sys.foreign_keys ORDER BY name").ToListAsync()), "Migration preserves every foreign key and delete restriction");
        check(await db.LostAndFoundItems.AnyAsync(x => x.Id == report.Id && x.UserId == archive.Id && x.ImagePath == report.ImagePath) && await db.DriverProfiles.AnyAsync(x => x.Id == driver.Id && x.LicenseNumber == driver.LicenseNumber), "Migration preserves existing anonymous submissions and driver profiles");
        db.LostAndFoundItems.Remove(await db.LostAndFoundItems.SingleAsync(x => x.Id == report.Id));
        db.SecurityOffices.Remove(await db.SecurityOffices.SingleAsync(x => x.Id == office.Id));
        await db.SaveChangesAsync();
        // Accounts and driver history remain for read-only cleanup checks.
        await db.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('SecurityOffices', RESEED, 0)");
    }
}

