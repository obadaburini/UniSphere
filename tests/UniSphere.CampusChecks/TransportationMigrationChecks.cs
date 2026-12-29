using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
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
    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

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
            db.Add(building);
            await db.SaveChangesAsync();
            // Insert against the historical schema, before profile and office extensions.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO AspNetUsers (Id,FullName,EmailConfirmed,AccessFailedCount,LockoutEnabled,PhoneNumberConfirmed,TwoFactorEnabled)
                    VALUES ('preserved-user','Preserved fixture',1,0,0,0,0);
                INSERT INTO SecurityOffices (Name) VALUES ('Preserved office');
                INSERT INTO LostAndFoundItems (UserId,SecurityOfficeId,FoundLocation,ImagePath,StudentUniversityNumber,CreatedAt,IsUniversityCard,Status)
                    VALUES ('preserved-user',SCOPE_IDENTITY(),'Library','private/preserved.jpg','12345678',SYSUTCDATETIME(),0,0);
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
            await migrator.MigrateAsync("20261020041050_RemoveTransportationModule"); db.ChangeTracker.Clear();
            var afterTables = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables ORDER BY name").ToListAsync();
            Check(beforeTables.Except(removed).SequenceEqual(afterTables), "Only obsolete tables disappeared from the database");
            Check(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.foreign_keys").SingleAsync() == beforeFks - 6, "Exactly six obsolete foreign keys removed");
            Check(await db.Users.AnyAsync(u => u.Id == user.Id && u.EmailConfirmed), "Identity account and confirmation preserved");
            Check(await db.LostAndFoundItems.AnyAsync(x => x.UserId == user.Id && x.ImagePath == "private/preserved.jpg"), "Lost & Found ownership and image data preserved");
            Check(await db.Buildings.AnyAsync(x => x.Id == building.Id && x.Latitude == 32.06) && await db.SecurityOffices.AnyAsync(x => x.Name == "Preserved office"), "Campus Directory and security office data preserved");
            Check(await db.CampusNodes.CountAsync() == 2 && await db.CampusEdges.AnyAsync(e => e.StartNodeId == 1 && e.EndNodeId == 2 && e.DistanceMeters == 111), "Campus walking graph and route length preserved");
            await migrator.MigrateAsync();
            await migrator.MigrateAsync();
            Check(await db.BusStops.CountAsync() == 8, "Exactly eight demo stops after repeat migration");
            var trips = await db.BusTrips.Include(t => t.BusRoute)!.ThenInclude(r => r!.Stops).Include(t => t.Bus).OrderBy(t => t.Id).ToListAsync();
            Check(await db.Buses.CountAsync() == 8 && await db.BusRoutes.CountAsync() == 8 && trips.Count == 8,
                "Repeated migration preserves exactly eight buses, routes and trips");
            string[] expected = ["07:00-07:45","07:15-08:00","07:30-08:20","08:00-08:40",
                                 "07:00-07:35","06:45-07:30","06:30-07:40","07:10-08:10"];
            Check(trips.Select(t => $"{t.Departure:HH:mm}-{t.Arrival:HH:mm}").SequenceEqual(expected),
                "All demo times match");
            Check(trips.All(t => t.Bus != null && t.BusRoute?.Latitude > 0 && t.BusRoute.Longitude > 0),
                "Every trip has a bus and pickup coordinates");
            Check(trips.All(t => t.BusRoute!.Stops.Single().Sequence == 1), "One intermediate stop per demo route");
            await UiRenderChecks.RunAsync(transportOnly: true, transportTrips: trips);

            // Exercise upgrade with an edited pickup and no matching geometry.
            await migrator.MigrateAsync("20261229160625_CampusTransportation");
            await db.Database.ExecuteSqlRawAsync("UPDATE BusRoutes SET Latitude=31.888 WHERE Id=1");
            await migrator.MigrateAsync();
            db.ChangeTracker.Clear();
            Check(await db.BusStops.CountAsync() == 7 && !await db.BusStops.AnyAsync(s => s.BusRouteId == 1)
                && await db.BusRoutes.AnyAsync(r => r.Id == 1 && r.Latitude == 31.888), "Preserve relocated pickup on upgrade");
            var admin = typeof(UniSphere.Areas.Admin.Controllers.TransportationController);
            var policy = admin.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();
            var requirement = new Microsoft.AspNetCore.Authorization.Infrastructure.RolesAuthorizationRequirement(policy.Roles!.Split(','));
            foreach (var role in new[] { "Student", "CampusAdmin", "MaintenanceAdmin", "TransportationAdmin", "SuperAdmin" })
            {
                var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                    [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, role)], "test"));
                var context = new Microsoft.AspNetCore.Authorization.AuthorizationHandlerContext([requirement], principal, null);
                await requirement.HandleAsync(context);
                Check(context.HasSucceeded == (role is "TransportationAdmin" or "SuperAdmin"), "Transport authorization for " + role);
            }
            var http = new DefaultHttpContext();
            var controller = new UniSphere.Areas.Admin.Controllers.TransportationController(db)
            {
                ControllerContext = new ControllerContext { HttpContext = http, RouteData = new Microsoft.AspNetCore.Routing.RouteData() },
                TempData = new TempDataDictionary(http, new MemoryTempData())
            };
            bool Saved() => controller.TempData.Peek("TransportSaved") is true;
            await controller.SaveBus(new Bus { Number = "CHECK", Capacity = 34 });
            var bus = await db.Buses.SingleAsync(b => b.Number == "CHECK");
            Check(Saved() && bus.Capacity == 34, "Admin adds a bus");
            await controller.SaveBus(new Bus { Number = "CHECK", Capacity = 42 });
            Check(!Saved(), "Reject duplicate bus number");
            var route = new BusRoute { Arabic = "اختبار", English = "Test", PickupAr = "موقف", PickupEn = "Stop",
                Latitude = 32, Longitude = 36 };
            await controller.SaveRoute(route);
            Check(Saved() && route.Id > 0, "Admin adds a pickup");
            var stop = new BusStop { BusRouteId = route.Id, Sequence = 1, Arabic = "محطة", English = "Station",
                Latitude = 32.01, Longitude = 36.02 };
            await controller.SaveStop(stop);
            Check(Saved() && stop.Id > 0, "Admin adds a stop");
            await controller.SaveStop(new BusStop { BusRouteId = route.Id, Sequence = 1, Arabic = "ثانية", English = "Second" });
            Check(!Saved(), "Reject duplicate stop sequence");
            var invalid = new BusStop { BusRouteId = route.Id, Sequence = 2, Arabic = "محطة", English = "Test",
                Latitude = 91, Longitude = -181 };
            var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            System.ComponentModel.DataAnnotations.Validator.TryValidateObject(invalid, new(invalid), errors, true);
            Check(errors.Count == 2, "Reject invalid latitude and longitude");
            var scheduled = new BusTrip { BusId = bus.Id, BusRouteId = route.Id, Departure = new(7, 10), Arrival = new(7, 5) };
            await controller.SaveTrip(scheduled);
            Check(!Saved(), "Reject arrival before departure");
            scheduled.Arrival = new(8, 15);
            await controller.SaveTrip(scheduled);
            Check(Saved() && scheduled.Id > 0, "Save valid schedule");
            db.ChangeTracker.Clear();
            scheduled.Status = TripStatus.Departed;
            await controller.SaveTrip(scheduled);
            Check(Saved() && await db.BusTrips.AnyAsync(t => t.Id == scheduled.Id && t.Status == TripStatus.Departed),
                "Update in-transit status without writing simulation coordinates");
            Check(!db.Database.HasPendingModelChanges() && !(await db.Database.GetPendingMigrationsAsync()).Any(), "Migration snapshot matches current model and no migrations pending");
            Console.WriteLine($"All {checks} transportation migration checks passed on an isolated database.");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
