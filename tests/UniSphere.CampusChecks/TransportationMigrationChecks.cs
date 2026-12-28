using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniSphere.Data;
using UniSphere.Data.Migrations;
using UniSphere.Models;
using UniSphere.Models.Campus;
using UniSphere.Models.LostAndFound;

internal static class TransportationMigrationChecks
{
    public static async Task RunAsync()
    {
        var checks = 0;
        void Check(bool ok, string label) { if (!ok) throw new InvalidOperationException(label); Console.WriteLine("PASS: " + label); checks++; }
        string[] removed = ["Buses", "BusRoutes", "DriverProfiles", "RouteStations", "Stations", "Trips"];
        var migration = new RemoveTransportationModule();
        Check(migration.UpOperations.All(o => o is DropTableOperation) && migration.UpOperations.Cast<DropTableOperation>().Select(o => o.Name).Order().SequenceEqual(removed.Order()), "Migration removes exactly the six reviewed obsolete tables");
        var database = "UniSphereTransportRemovalChecks_" + Guid.NewGuid().ToString("N");
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options);
        var migrator = db.GetService<IMigrator>();
        try
        {
            await migrator.MigrateAsync("20261017125238_AddStudentIdAndEmailOtpChallenges");
            var user = new ApplicationUser { Id = "preserved-user", UserName = "fixture", FullName = "Preserved fixture", EmailConfirmed = true };
            var building = new Building { Name = "Preserved campus", Code = "PRESERVE", Latitude = 32.06, Longitude = 36.15 };
            var office = new SecurityOffice { Name = "Preserved office" };
            db.AddRange(user, building, office); await db.SaveChangesAsync();
            var item = new LostAndFoundItem { UserId = user.Id, SecurityOfficeId = office.Id, FoundLocation = "Library", ImagePath = "private/preserved.jpg" };
            db.Add(item); await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Buses (BusNumber,PlateNumber,Capacity,Status) VALUES ('OLD','OLD-1',40,0);
                INSERT INTO BusRoutes (Name,IsActive) VALUES ('OLD',1);
                INSERT INTO Stations (Name,IsActive) VALUES ('OLD',1);
                INSERT INTO RouteStations (BusRouteId,StationId,StopOrder) VALUES (1,1,1);
                INSERT INTO DriverProfiles (ApplicationUserId,LicenseNumber,IsActive) VALUES ('preserved-user','OLD',1);
                INSERT INTO Trips (BusId,BusRouteId,DriverProfileId,DepartureDateTime,ExpectedArrivalDateTime,Status,CreatedAt) VALUES (1,1,1,SYSUTCDATETIME(),DATEADD(hour,1,SYSUTCDATETIME()),0,SYSUTCDATETIME());
                INSERT INTO CampusNodes (Latitude,Longitude,IsActive,CreatedAt) VALUES (32.06,36.15,1,SYSUTCDATETIME()),(32.061,36.15,1,SYSUTCDATETIME());
                INSERT INTO CampusEdges (StartNodeId,EndNodeId,DistanceMeters,IsActive,IsStairs,CreatedAt) VALUES (1,2,111,1,0,SYSUTCDATETIME());
                """);
            var beforeTables = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables ORDER BY name").ToListAsync();
            var beforeFks = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.foreign_keys").SingleAsync();
            await migrator.MigrateAsync(); db.ChangeTracker.Clear();
            var afterTables = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables ORDER BY name").ToListAsync();
            Check(beforeTables.Except(removed).SequenceEqual(afterTables), "Only obsolete tables disappeared from the database");
            Check(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.foreign_keys").SingleAsync() == beforeFks - 6, "Exactly six obsolete foreign keys removed");
            Check(await db.Users.AnyAsync(u => u.Id == user.Id && u.EmailConfirmed), "Identity account and confirmation preserved");
            Check(await db.LostAndFoundItems.AnyAsync(x => x.Id == item.Id && x.UserId == user.Id && x.ImagePath == item.ImagePath), "Lost & Found ownership and image data preserved");
            Check(await db.Buildings.AnyAsync(x => x.Id == building.Id && x.Latitude == 32.06) && await db.SecurityOffices.AnyAsync(x => x.Id == office.Id), "Campus Directory and security office data preserved");
            Check(await db.CampusNodes.CountAsync() == 2 && await db.CampusEdges.AnyAsync(e => e.StartNodeId == 1 && e.EndNodeId == 2 && e.DistanceMeters == 111), "Campus walking graph and route length preserved");
            Check(!db.Model.GetEntityTypes().Any(e => removed.Contains(e.GetTableName()!)), "EF model contains no obsolete transportation tables");
            Check(!db.Database.HasPendingModelChanges() && !(await db.Database.GetPendingMigrationsAsync()).Any(), "Migration snapshot matches current model and no migrations pending");
            Console.WriteLine($"All {checks} transportation migration checks passed on an isolated database.");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
