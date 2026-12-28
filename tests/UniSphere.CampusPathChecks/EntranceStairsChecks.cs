using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;
using AdminController = UniSphere.Areas.Admin.Controllers.CampusController;

internal static class EntranceStairsChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        var migrations = db.GetService<IMigrationsAssembly>();
        var migration = migrations.CreateMigration(migrations.Migrations.Single(m => m.Key.EndsWith("_AddCampusEntrancesAndStairs")).Value, db.Database.ProviderName!);
        var column = migration.UpOperations.OfType<AddColumnOperation>().Single(c => c.Table == "CampusEdges" && c.Name == "IsStairs");
        check(!column.IsNullable && Equals(column.DefaultValue, false), "Migration backfills every existing edge as non-stairs");
        check(!new CampusEdge().IsStairs, "New edge defaults to non-stairs");
        check(typeof(AdminController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Roles == "SuperAdmin,CampusAdmin",
            "Entrance management is restricted to SuperAdmin and CampusAdmin");
        var building = new Building { Name = "Entrance fixture", Code = "ENT-" + Guid.NewGuid().ToString("N")[..20] };
        var start = new CampusNode { Latitude = -48, Longitude = -78 };
        var near = new CampusNode { Latitude = -48.0001, Longitude = -78 };
        var far = new CampusNode { Latitude = -48.0003, Longitude = -78 };
        db.Buildings.Add(building); db.CampusNodes.AddRange(start, near, far); await db.SaveChangesAsync();
        var stairs = new CampusEdge { StartNodeId = start.Id, EndNodeId = far.Id, DistanceMeters = 10 };
        var flat = new CampusEdge { StartNodeId = start.Id, EndNodeId = near.Id, DistanceMeters = 40 };
        db.CampusEdges.AddRange(stairs, flat); await db.SaveChangesAsync();
        var admin = new AdminController(db, null!);
        await admin.SaveEntrance(building.Id, new CampusEntranceForm { CampusNodeId = far.Id });
        await admin.SaveEntrance(building.Id, new CampusEntranceForm { Name = "Near entrance", CampusNodeId = near.Id });
        check(await db.CampusEntrances.CountAsync(e => e.BuildingId == building.Id) == 2, "Admin adds multiple building entrances");
        var entrance = await db.CampusEntrances.SingleAsync(e => e.BuildingId == building.Id && e.CampusNodeId == near.Id);
        await admin.SaveEntrance(building.Id, new CampusEntranceForm { Id = entrance.Id, Name = "Accessible entrance", CampusNodeId = near.Id });
        check(entrance.Name == "Accessible entrance", "Admin edits entrance");
        check(await db.CampusEntrances.AnyAsync(e => e.BuildingId == building.Id && e.CampusNodeId == far.Id && e.Name == null),
            "Admin creates entrance with omitted name");
        foreach (var optionalName in new string?[] { null, "", "   " })
        {
            var form = new CampusEntranceForm { Id = entrance.Id, Name = optionalName, CampusNodeId = near.Id };
            check(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(form,
                new System.ComponentModel.DataAnnotations.ValidationContext(form), [], true), "Optional entrance name passes server validation");
            await admin.SaveEntrance(building.Id, form);
            check(await db.CampusEntrances.AsNoTracking().AnyAsync(e => e.Id == entrance.Id && e.Name == null),
                "Admin saves unnamed entrance as null");
        }
        var tooLong = new CampusEntranceForm { Name = new string('x', 151), CampusNodeId = near.Id };
        check(!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(tooLong,
            new System.ComponentModel.DataAnnotations.ValidationContext(tooLong), [], true), "Entrance name retains maximum length");
        check(await admin.SaveEntrance(building.Id + 1000000, new CampusEntranceForm { Id = entrance.Id, Name = "Wrong building", CampusNodeId = near.Id }) is NotFoundResult,
            "Entrance edit cannot cross building ownership");
        var paths = new CampusPathService(db);
        check(await paths.SetStairsAsync(stairs.Id, true) && stairs.IsStairs, "Admin marks path as stairs");
        var routing = new CampusRoutingService(db, new ConfigurationBuilder().Build());
        var key = "building-" + building.Id;
        var route = await routing.RouteAsync(key, start.Id);
        check(route.IncludesStairs && route.EdgeIds.SequenceEqual(new[] { stairs.Id }), "Fastest route can use stairs");
        check(route.DestinationNodeId == far.Id && route.TotalDistanceMeters == 10, "Entrance selected by graph cost rather than geographic proximity");
        check(route.StepFreeAvailable && route.StepFreeRoute!.EdgeIds.SequenceEqual(new[] { flat.Id }) && !route.StepFreeRoute.IncludesStairs,
            "Step-free route excludes stairs");
        check(route.StepFreeRoute!.DestinationNodeId == near.Id && route.DestinationNodeId != route.StepFreeRoute.DestinationNodeId,
            "Different route modes select different entrances");
        var stairLocation = await routing.RouteFromLocationAsync(key, -48.0002, -78);
        check(stairLocation.StartNodeId < 0 && stairLocation.Points[0].Id == stairLocation.StartNodeId &&
              stairLocation.EdgeIds.SequenceEqual(new[] { stairs.Id }) && stairLocation.TotalDistanceMeters is > 3 and < 4,
            "Starting inside a stair edge uses only its remaining weighted portion");
        check(stairLocation.IncludesStairs && !stairLocation.StepFreeAvailable && stairLocation.StepFreeRoute == null,
            "Virtual start inside stairs cannot escape stair restriction through a false step-free route");
        await paths.SetStairsAsync(flat.Id, true);
        route = await routing.RouteAsync(key, start.Id);
        check(route.IncludesStairs && !route.StepFreeAvailable && route.StepFreeRoute == null, "Unreachable step-free route is safe and explicit");
        check(await paths.SetStairsAsync(stairs.Id, false) && !stairs.IsStairs, "Admin unmarks path as stairs");
        route = await routing.RouteAsync(key, start.Id);
        check(!route.IncludesStairs && route.StepFreeAvailable && route.StepFreeRoute == null, "Normal routing works with no duplicate step-free route");
        await admin.SaveEntrance(building.Id, new CampusEntranceForm { Id = entrance.Id, Name = entrance.Name, CampusNodeId = near.Id, IsActive = false });
        check(!entrance.IsActive, "Admin deactivates entrance");
        await admin.DeleteEntrance(building.Id, entrance.Id);
        check(!await db.CampusEntrances.AnyAsync(e => e.Id == entrance.Id), "Admin deletes entrance without deleting graph nodes");
        var remaining = await db.CampusEntrances.SingleAsync(e => e.BuildingId == building.Id);
        remaining.IsActive = false; await db.SaveChangesAsync();
        var rejected = false;
        try { await routing.RouteAsync(key, start.Id); } catch (ArgumentException) { rejected = true; }
        check(rejected, "Inactive entrances are never used as a legacy fallback");

        var split = await paths.CreateAsync(new CreateCampusSegment { StartLatitude = -49, StartLongitude = -79.001, EndLatitude = -49, EndLongitude = -78.999 });
        check(!split.IsStairs, "Path drawing creates a non-stair edge");
        await paths.SetStairsAsync(split.Id, true);
        var crossing = await paths.CreateAsync(new CreateCampusSegment { StartLatitude = -49.001, StartLongitude = -79, EndLatitude = -48.999, EndLongitude = -79 });
        check(crossing.NetworkEdges!.Count(e => e.IsStairs && Math.Abs(e.Start.Latitude + 49) < .000001 && Math.Abs(e.End.Latitude + 49) < .000001) == 2,
            "Splitting an explicitly marked stair path preserves stairs on both pieces");
        check(!crossing.IsStairs, "New crossing path stays non-stairs");
    }
}
