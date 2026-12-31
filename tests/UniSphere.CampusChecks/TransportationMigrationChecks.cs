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
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options;
        await using var db = new ApplicationDbContext(options);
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
            Check(await db.Buses.CountAsync() == 8 && await db.BusRoutes.CountAsync() == 8 && trips.Count == 11,
                "Repeated migration keeps eight demo buses and routes, plus eleven example trips");
            Check(trips.Count(t => t.Status is TripStatus.Delayed or TripStatus.Departed or TripStatus.Cancelled) == 3 &&
                trips.All(t => t.Bus?.DemoLatitude > 0 && t.Bus.DemoLongitude > 0), "Demo fleet has sample positions and varied trip statuses");
            Check(await db.BusRouteAssignments.CountAsync() == 8 && await db.RouteDepartures.CountAsync() == 0,
                "Route/bus assignments are backfilled from trips and route schedules remain independent");
            string[] expected = ["07:00-07:45","07:15-08:00","07:30-08:20","08:00-08:40",
                                 "07:00-07:35","06:45-07:30","06:30-07:40","07:10-08:10"];
            Check(trips.Where(t => t.Id <= 8).Select(t => $"{t.Departure:HH:mm}-{t.Arrival:HH:mm}").SequenceEqual(expected),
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
            Check(Attribute.IsDefined(admin, typeof(AutoValidateAntiforgeryTokenAttribute)), "Admin writes require antiforgery validation");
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
            await controller.CreateRoute(new BusRoute { Arabic = "بدون موقع", English = "No location", PickupAr = "موقف", PickupEn = "Stop" });
            Check(!Saved() && await db.BusRoutes.CountAsync() == 8, "Reject a route without primary pickup coordinates");
            await controller.CreateRoute(new BusRoute { Arabic = "موقع افتراضي", English = "Default location", PickupAr = "موقف", PickupEn = "Stop",
                Latitude = 0, Longitude = 0 });
            Check(!Saved() && await db.BusRoutes.CountAsync() == 8, "Reject default primary pickup coordinates");
            var route = new BusRoute { Arabic = "اختبار", English = "Test", PickupAr = "موقف", PickupEn = "Stop",
                Latitude = 32, Longitude = 36 };
            await controller.CreateRoute(route);
            Check(Saved() && route.Id > 0, "Admin creates a route with its primary pickup");
            await controller.SaveRouteInfo(new BusRoute { Id = route.Id, Arabic = "اختبار معدل", English = "Updated test",
                PickupAr = "موقف معدل", PickupEn = "Updated stop", Latitude = 32.2, Longitude = 36.2 });
            db.ChangeTracker.Clear();
            route = await db.BusRoutes.SingleAsync(r => r.Id == route.Id);
            Check(Saved() && route.Arabic == "اختبار معدل" && route.PickupAr == "موقف معدل" &&
                route.Latitude == 32.2 && route.Longitude == 36.2, "Update primary pickup names and coordinates");
            await controller.SaveRouteInfo(new BusRoute { Id = route.Id, Arabic = "اختبار", English = "Test",
                PickupAr = "موقف", PickupEn = "Stop", Latitude = 0, Longitude = 0 });
            Check(!Saved() && await db.BusRoutes.AnyAsync(r => r.Id == route.Id && r.Latitude == 32.2),
                "Reject default primary pickup coordinates when updating");
            var stop = new BusStop { BusRouteId = route.Id, Arabic = "محطة", English = "Station",
                Sequence = 1, Latitude = 32.01, Longitude = 36.02 };
            await controller.SavePickupPoint(stop);
            Check(Saved() && stop.Id > 0 && stop.Sequence == 1, "Admin adds an additional pickup point");
            await controller.SavePickupPoint(new BusStop { Id = stop.Id, BusRouteId = route.Id, Arabic = "محطة معدلة",
                English = "Updated station", Sequence = 2, Latitude = 32.03, Longitude = 36.04 });
            Check(Saved() && await db.BusStops.AnyAsync(s => s.Id == stop.Id && s.Arabic == "محطة معدلة" &&
                s.Sequence == 2 && s.Latitude == 32.03 && s.Longitude == 36.04), "Admin edits and reorders an additional pickup point");
            await controller.SavePickupPoint(new BusStop { BusRouteId = route.Id, Arabic = "إحداثي خاطئ", English = "Invalid",
                Sequence = 3, Latitude = 91, Longitude = 36 });
            Check(!Saved() && await db.BusStops.CountAsync(s => s.BusRouteId == route.Id) == 1,
                "Reject invalid additional-pickup coordinates on the server");
            await controller.DeletePickupPoint(stop.Id);
            Check(Saved() && !await db.BusStops.AnyAsync(s => s.Id == stop.Id), "Admin deletes an additional pickup point");
            stop = new BusStop { BusRouteId = route.Id, Sequence = 1, Arabic = "محطة", English = "Station",
                Latitude = 32.01, Longitude = 36.02 };
            await controller.SaveStop(stop);
            Check(Saved() && stop.Id > 0, "Admin adds a stop through the legacy stop form");
            var extra = new BusStop { BusRouteId = route.Id, Arabic = "ثانية", English = "Second", Sequence = 2, Latitude = 32.3, Longitude = 36.1 };
            await controller.SaveStop(extra);
            Check(await controller.ReorderStops(route.Id, [stop.Id, stop.Id]) is BadRequestResult &&
                await controller.ReorderStops(route.Id, [stop.Id]) is BadRequestResult, "Reject duplicate or incomplete orders");
            await controller.ReorderStops(route.Id, [extra.Id, stop.Id]);
            Check(await db.BusStops.AsNoTracking().AnyAsync(s => s.Id == extra.Id && s.Sequence == 1) &&
                await db.BusStops.AsNoTracking().AnyAsync(s => s.Id == stop.Id && s.Sequence == 2), "Persist stop order atomically");
            await controller.ReorderStops(route.Id, [stop.Id, extra.Id]);
            await controller.DeletePickupPoint(extra.Id);
            await controller.AddBusToRoute(route.Id, "CHECK");
            var assignment = await db.BusRouteAssignments.SingleAsync(a => a.BusRouteId == route.Id && a.BusId == bus.Id);
            Check(Saved() && assignment.IsManual, "Assign an existing bus to a route manually");
            await controller.SaveBus(new Bus { Id = bus.Id, Number = bus.Number, Capacity = 34,
                Status = BusStatus.Maintenance, DemoLatitude = 32.04, DemoLongitude = 36.15 }, route.Id);
            db.ChangeTracker.Clear();
            Check(Saved() && await db.Buses.AnyAsync(b => b.Id == bus.Id && b.Status == BusStatus.Maintenance &&
                b.DemoLatitude == 32.04 && b.DemoLongitude == 36.15 && b.LocationUpdatedAt != null), "Save and reload the bus status and demo location");
            await controller.SaveBus(new Bus { Id = bus.Id, Number = bus.Number, Capacity = 34, DemoLatitude = 91 }, route.Id);
            Check(!Saved(), "Reject incomplete or invalid demo bus coordinates");
            await controller.AddBusToRoute(route.Id, "CHECK");
            Check(!Saved() && await db.BusRouteAssignments.CountAsync(a => a.BusRouteId == route.Id) == 1, "Reject duplicate bus assignment");
            await controller.SaveStop(new BusStop { BusRouteId = route.Id, Sequence = 1, Arabic = "ثانية", English = "Second" });
            Check(!Saved(), "Reject duplicate stop sequence");
            await controller.SaveStop(new BusStop { BusRouteId = route.Id, Sequence = 2, Arabic = "خاطئة", English = "Invalid",
                Latitude = -91, Longitude = 36 });
            Check(!Saved(), "Reject invalid stop coordinates on the server");
            var invalid = new BusStop { BusRouteId = route.Id, Sequence = 2, Arabic = "محطة", English = "Test",
                Latitude = 91, Longitude = -181 };
            var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            System.ComponentModel.DataAnnotations.Validator.TryValidateObject(invalid, new(invalid), errors, true);
            Check(errors.Count == 2, "Reject invalid latitude and longitude");
            await controller.SaveOperatingDays(route.Id, RouteOperatingDays.MondayWednesday);
            db.ChangeTracker.Clear();
            Check(Saved() && (await db.BusRoutes.SingleAsync(r => r.Id == route.Id)).OperatingDays == RouteOperatingDays.MondayWednesday,
                "Save and reload Monday-Wednesday operating days");
            await controller.SaveOperatingDays(route.Id, RouteOperatingDays.SundayTuesdayThursday);
            db.ChangeTracker.Clear();
            Check(Saved() && (await db.BusRoutes.SingleAsync(r => r.Id == route.Id)).OperatingDays == RouteOperatingDays.SundayTuesdayThursday,
                "Save and reload Sunday-Tuesday-Thursday operating days independently");
            var routeDeparture = new RouteDeparture { BusRouteId = route.Id, DepartureTime = new(8, 0), TargetLectureTime = new(9, 0) };
            await controller.SaveDeparture(routeDeparture);
            Check(Saved() && routeDeparture.Id > 0 && await db.RouteDepartures.AnyAsync(d => d.Id == routeDeparture.Id && d.BusRouteId == route.Id), "Save route-level departure and lecture time");
            routeDeparture.DepartureTime = new(8, 15);
            await controller.SaveDeparture(routeDeparture);
            Check(Saved() && await db.RouteDepartures.AnyAsync(d => d.Id == routeDeparture.Id && d.DepartureTime == new TimeOnly(8, 15)), "Edit route-level departure time");
            var secondDeparture = new RouteDeparture { BusRouteId = route.Id, DepartureTime = new(8, 30), TargetLectureTime = new(9, 30) };
            await controller.SaveDeparture(secondDeparture);
            db.ChangeTracker.Clear();
            var savedDepartures = await db.RouteDepartures.Where(d => d.BusRouteId == route.Id).OrderBy(d => d.DepartureTime).ToListAsync();
            Check(Saved() && savedDepartures.Count == 2 && savedDepartures[0].DepartureTime == new TimeOnly(8, 15) &&
                savedDepartures[0].TargetLectureTime == new TimeOnly(9, 0) && savedDepartures[1].DepartureTime == new TimeOnly(8, 30) &&
                savedDepartures[1].TargetLectureTime == new TimeOnly(9, 30), "Multiple route departures and target lecture times save and reload");
            Check(typeof(RouteDeparture).GetProperty("BusId") == null && typeof(RouteDeparture).GetProperty("BusStopId") == null,
                "Route-level departure entries have no bus or pickup-point association");
            var scheduled = new BusTrip { BusId = bus.Id, BusRouteId = route.Id, Departure = new(7, 10), Arrival = new(7, 5) };
            await controller.SaveTrip(scheduled);
            Check(!Saved(), "Reject arrival before departure");
            scheduled.Arrival = new(8, 15);
            await controller.SaveTrip(scheduled);
            Check(Saved() && scheduled.Id > 0, "Save valid schedule");
            var student = new UniSphere.Controllers.TransportationController(db)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            student.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [new(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id)], "test"));
            var back = new BusTrip { BusRouteId = route.Id, BusId = bus.Id, Departure = new(16,0), Arrival = new(17,0), Direction = TripDirection.FromUniversity };
            await controller.SaveTrip(back);
            Check(Saved() && ((ViewResult)await student.Index()).Model is UniSphere.ViewModels.StudentTransportation dashboard &&
                dashboard.Trips.Any(t => t.Id == back.Id && t.Direction == TripDirection.FromUniversity && t.Bus!.DemoLatitude == 32.04), "Student reads saved return trip and bus position");
            await controller.SaveTrip(new BusTrip { BusRouteId = route.Id, BusId = bus.Id, Departure = new(16,30), Arrival = new(17,30) });
            Check(!Saved(), "Prevent conflicting schedules");
            var submission = Guid.NewGuid();
            Check(await student.ReportIssue(route.Id, back.Id, TripDirection.ToUniversity, "Mismatch", BusIssueKind.Stop, submission) is BadRequestResult &&
                await student.ReportIssue(route.Id, back.Id, back.Direction, "  ", BusIssueKind.Stop, submission) is BadRequestResult, "Reject wrong trip direction and empty reports");
            Check(await student.ReportIssue(route.Id, back.Id, back.Direction, " Missed stop ", BusIssueKind.Stop, submission) is JsonResult, "Student submits bus issue");
            Check(await student.ReportIssue(route.Id, back.Id, back.Direction, " Missed stop ", BusIssueKind.Stop, submission) is JsonResult,
                "Retry returns the saved receipt");
            var inbox = (List<BusIssue>)((ViewResult)await controller.Issues()).Model!;
            var issue = inbox.Single();
            Check(issue.ReporterId == user.Id && issue.BusNumber == bus.Number && issue.Route.Id == route.Id &&
                issue.Description == "Missed stop" && issue.Departure == back.Departure, "Admin sees correct trip and session-bound issue");
            await controller.ReviewIssue(issue.Id);
            Check(await db.BusIssues.AsNoTracking().AnyAsync(i => i.Id == issue.Id && i.Kind == BusIssueKind.Stop && i.ReviewStartedAt != null),
                "Report type and review state persisted");
            await controller.ResolveIssue(issue.Id);
            Check(!((List<BusIssue>)((ViewResult)await controller.Issues()).Model!).Any() &&
                ((List<BusIssue>)((ViewResult)await controller.Issues(true)).Model!).Single().ResolvedAt.HasValue, "Resolve bus issue and retain history");
            await db.BusIssues.ExecuteDeleteAsync();
            db.BusTrips.Remove(back);
            await db.SaveChangesAsync();
            await student.Favorite(route.Id, true);
            await student.Favorite(route.Id, true);
            Check(await db.Set<FavoriteBusRoute>().CountAsync(f => f.UserId == user.Id && f.BusRouteId == route.Id) == 1,
                "Saving a favorite twice keeps a single per-account entry");
            Check(((ViewResult)await student.Index()).Model is UniSphere.ViewModels.StudentTransportation page &&
                page.FavoriteRouteIds.Contains(route.Id), "Student favorites reload from SQL");
            await student.Favorite(route.Id, false);
            Check(!await db.Set<FavoriteBusRoute>().AnyAsync(f => f.UserId == user.Id && f.BusRouteId == route.Id),
                "Removing a favorite persists");
            await controller.SaveRouteInfo(new BusRoute { Id = route.Id, Arabic = route.Arabic, English = route.English,
                PickupAr = route.PickupAr, PickupEn = route.PickupEn, Latitude = route.Latitude, Longitude = route.Longitude, IsActive = false });
            Check(Saved() && ((ViewResult)await student.Index()).Model is UniSphere.ViewModels.StudentTransportation visible &&
                visible.Routes.All(r => r.Id != route.Id) && visible.Trips.All(t => t.BusRouteId != route.Id), "Disabled routes and their schedules are hidden from students");
            db.ChangeTracker.Clear();
            scheduled.Status = TripStatus.Departed;
            await controller.SaveTrip(scheduled);
            Check(Saved() && await db.BusTrips.AnyAsync(t => t.Id == scheduled.Id && t.Status == TripStatus.Departed),
                "Update trip status without overwriting the saved location");
            await using (var reopened = new ApplicationDbContext(options))
            {
                Check(await reopened.BusStops.AnyAsync(s => s.Id == stop.Id && s.Latitude == 32.01 && s.Longitude == 36.02) &&
                    await reopened.Buses.AnyAsync(b => b.Id == bus.Id && b.DemoLatitude == 32.04 && b.DemoLongitude == 36.15) &&
                    await reopened.BusTrips.AnyAsync(t => t.Id == scheduled.Id && t.Departure == new TimeOnly(7, 10)
                        && t.Arrival == new TimeOnly(8, 15) && t.Status == TripStatus.Departed),
                    "A fresh application context reads saved stop coordinates, bus location and trip times and status from SQL Server");
            }
            await controller.RemoveBusFromRoute(assignment.Id);
            Check(Saved() && !await db.BusRouteAssignments.AnyAsync(a => a.Id == assignment.Id) && await db.BusTrips.AnyAsync(t => t.Id == scheduled.Id),
                "Remove route assignment without deleting historical trips");
            var linkedTrip = new BusTrip { BusId = bus.Id, BusRouteId = route.Id, Departure = new(10, 0), Arrival = new(11, 0) };
            await controller.SaveTrip(linkedTrip);
            Check(Saved() && await db.BusRouteAssignments.AnyAsync(a => a.BusId == bus.Id && a.BusRouteId == route.Id && !a.IsManual),
                "Trip creation adds a trip-derived route/bus assignment");
            await controller.SaveTrip(new BusTrip { Id = scheduled.Id, BusId = bus.Id, BusRouteId = route.Id,
                Departure = new(7, 10), Arrival = new(8, 15), Status = TripStatus.Departed });
            Check(Saved() && await db.BusTrips.CountAsync(t => t.BusId == bus.Id && t.BusRouteId == route.Id) == 2,
                "Two trips share one current route/bus assignment");
            await controller.SaveBus(new Bus { Number = "SECOND", Capacity = 30 });
            var secondBus = await db.Buses.SingleAsync(b => b.Number == "SECOND");
            var secondRoute = new BusRoute { Arabic = "وجهة", English = "Destination", PickupAr = "موقف وجهة",
                PickupEn = "Destination stop", Latitude = 32.3, Longitude = 36.3 };
            await controller.CreateRoute(secondRoute);
            Check(Saved() && secondRoute.Id > 0, "Create a second route for reassignment checks");
            await controller.SaveTrip(new BusTrip { Id = scheduled.Id, BusId = secondBus.Id, BusRouteId = secondRoute.Id,
                Departure = new(7, 10), Arrival = new(8, 15), Status = TripStatus.Departed });
            Check(Saved() && await db.BusRouteAssignments.AnyAsync(a => a.BusId == bus.Id && a.BusRouteId == route.Id && !a.IsManual),
                "Moving one of two trips retains their shared derived assignment");
            await controller.SaveTrip(new BusTrip { Id = linkedTrip.Id, BusId = secondBus.Id, BusRouteId = secondRoute.Id,
                Departure = new(10, 0), Arrival = new(11, 0), Status = TripStatus.Scheduled });
            Check(Saved() && !await db.BusRouteAssignments.AnyAsync(a => a.BusId == bus.Id && a.BusRouteId == route.Id) &&
                await db.BusTrips.AnyAsync(t => t.Id == scheduled.Id) && await db.BusTrips.AnyAsync(t => t.Id == linkedTrip.Id),
                "Moving the last trip removes only its derived old assignment and preserves trip history");
            await controller.AddBusToRoute(route.Id, "CHECK");
            var manuallyAssigned = await db.BusRouteAssignments.SingleAsync(a => a.BusId == bus.Id && a.BusRouteId == route.Id);
            var manualTrip = new BusTrip { BusId = bus.Id, BusRouteId = route.Id, Departure = new(12, 0), Arrival = new(13, 0) };
            await controller.SaveTrip(manualTrip);
            await controller.SaveTrip(new BusTrip { Id = manualTrip.Id, BusId = secondBus.Id, BusRouteId = secondRoute.Id,
                Departure = new(12, 0), Arrival = new(13, 0), Status = TripStatus.Scheduled });
            Check(Saved() && manuallyAssigned.IsManual &&
                await db.BusRouteAssignments.AnyAsync(a => a.Id == manuallyAssigned.Id && a.IsManual),
                "Manual route/bus assignment survives trip reassignment");
            await controller.DeleteDeparture(routeDeparture.Id);
            Check(Saved() && !await db.RouteDepartures.AnyAsync(d => d.Id == routeDeparture.Id), "Delete a route-level departure");
            var tripForeignKeys = db.Model.FindEntityType(typeof(BusTrip))!.GetForeignKeys();
            Check(tripForeignKeys.Where(f => f.Properties.Any(p => p.Name == nameof(BusTrip.BusId) ||
                    p.Name == nameof(BusTrip.BusRouteId))).All(f => f.DeleteBehavior == DeleteBehavior.Restrict),
                "BusTrip parent relationships use Restrict");
            var historicalTripIds = await db.BusTrips.Select(t => t.Id).ToArrayAsync();
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [BusRouteAssignments] WHERE [BusId] = {0}", secondBus.Id);
            var busDeleteBlocked = false;
            try { await db.Database.ExecuteSqlRawAsync("DELETE FROM [Buses] WHERE [Id] = {0}", secondBus.Id); }
            catch (Microsoft.Data.SqlClient.SqlException) { busDeleteBlocked = true; }
            Check(busDeleteBlocked && await db.Buses.AnyAsync(b => b.Id == secondBus.Id) &&
                historicalTripIds.All(id => db.BusTrips.Any(t => t.Id == id)),
                "Deleting a bus is restricted without deleting historical trips");
            var routeDeleteBlocked = false;
            try { await db.Database.ExecuteSqlRawAsync("DELETE FROM [BusRoutes] WHERE [Id] = {0}", secondRoute.Id); }
            catch (Microsoft.Data.SqlClient.SqlException) { routeDeleteBlocked = true; }
            Check(routeDeleteBlocked && await db.BusRoutes.AnyAsync(r => r.Id == secondRoute.Id) &&
                historicalTripIds.All(id => db.BusTrips.Any(t => t.Id == id)),
                "Deleting a route is restricted without deleting historical trips");
            var countsBeforeRollback = new
            {
                Routes = await db.BusRoutes.CountAsync(), Buses = await db.Buses.CountAsync(),
                Trips = await db.BusTrips.CountAsync(), Stops = await db.BusStops.CountAsync(),
                Assignments = await db.BusRouteAssignments.CountAsync()
            };
            await migrator.MigrateAsync("20261229182437_RouteManagementEnhancements");
            db.ChangeTracker.Clear();
            Check(await db.BusRoutes.CountAsync() == countsBeforeRollback.Routes &&
                await db.Buses.CountAsync() == countsBeforeRollback.Buses &&
                await db.BusTrips.CountAsync() == countsBeforeRollback.Trips &&
                await db.BusStops.CountAsync() == countsBeforeRollback.Stops &&
                await db.BusRouteAssignments.CountAsync() == countsBeforeRollback.Assignments,
                "Rolling back FixRoutePickupPointManagement preserves routes, buses, trips, stops and assignments");
            await migrator.MigrateAsync();
            db.ChangeTracker.Clear();
            Check(await db.BusRoutes.CountAsync() == countsBeforeRollback.Routes &&
                await db.Buses.CountAsync() == countsBeforeRollback.Buses &&
                await db.BusTrips.CountAsync() == countsBeforeRollback.Trips &&
                await db.BusStops.CountAsync() == countsBeforeRollback.Stops &&
                await db.BusRouteAssignments.CountAsync() == countsBeforeRollback.Assignments,
                "Reapplying FixRoutePickupPointManagement preserves transportation data");
            Check(!db.Database.HasPendingModelChanges() && !(await db.Database.GetPendingMigrationsAsync()).Any(), "Migration snapshot matches current model and no migrations pending");
            Console.WriteLine($"All {checks} transportation migration checks passed on an isolated database.");
        }
        finally { Console.WriteLine($"Isolated LocalDB retained: {database}"); }
    }
}
