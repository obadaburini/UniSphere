using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

internal static class VerifiedCoordinateChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        (string Code, double Lat, double Lng)[] expected =
        [
            ("أ", 32.060526, 36.156108), ("ب", 32.059900, 36.155890),
            ("د", 32.058942, 36.155241), ("ل", 32.059412, 36.156550),
            ("ز", 32.058226, 36.153927), ("ص", 32.059852, 36.157694),
            ("ط", 32.057875, 36.152122), ("ت", 32.058038, 36.154610),
            ("ق", 32.05785927684588, 36.1557267290934)
        ];
        var controller = new CampusController(db);
        var markers = (IEnumerable<CampusDestination>)((JsonResult)await controller.Markers(default)).Value!;
        var finder = new RoomFinderService(db);
        var roomCount = await db.Rooms.CountAsync();
        foreach (var (code, lat, lng) in expected)
        {
            var result = await finder.FindAsync(code, "205");
            var b = result.Building!;
            check(b != null && b.Latitude == lat && b.Longitude == lng, "Saved verified coordinates: " + code);
            var marker = markers.Single(m => m.BuildingId == b!.Id);
            var destination = (CampusDestination)((JsonResult)await controller.Destination(marker.Key, default)).Value!;
            check(marker.Latitude == lat && marker.Longitude == lng && destination.Latitude == lat
                && destination.Longitude == lng && destination.BuildingId == marker.BuildingId
                && destination.Key == marker.Key, "Marker and selection use saved building: " + code);
            var coordinateText = lat.ToString("R", CultureInfo.InvariantCulture) + "," + lng.ToString("R", CultureInfo.InvariantCulture);
            check(Uri.UnescapeDataString(marker.GoogleMaps!.DirectionsUrl).EndsWith("destination=" + coordinateText)
                && Uri.UnescapeDataString(marker.GoogleMaps.LocationUrl).EndsWith("query=" + coordinateText), "Google Maps coordinates: " + code);
            check((await new CampusDirectory(db).SearchAsync(code, null, 1, 24, default, false)).Any(d => d.BuildingId == b!.Id), "Directory and Finder preserve code: " + code);
            check(await controller.Building(b!.Id) is ViewResult, "Building details: " + code);
        }
        check((await finder.FindAsync("أ", "105")).Building!.Id != (await finder.FindAsync("ب", "205")).Building!.Id, "Farouq codes have separate physical locations");
        check((await finder.FindAsync("د", "305")).Building!.Id == (await finder.FindAsync("هـ", "305")).Building!.Id, "Khwarizmi retains intentional shared code ownership");
        check(await db.Rooms.CountAsync() == roomCount, "Coordinate update and lookups create no rooms");

        // Simulate an older shared Farouq with a real floor. Never guess its wing.
        var a = await db.Buildings.SingleAsync(b => b.ReferenceKey == "zarqa-farouq");
        var bWing = await db.Buildings.SingleAsync(b => b.ReferenceKey == "zarqa-farouq-b");
        await db.Database.CurrentTransaction!.CreateSavepointAsync("shared_farouq");
        bWing.Code = "CHECK-FAROUQ-B";
        await db.SaveChangesAsync();
        a.AdditionalCodes.Add(new BuildingCode { Value = "ب", SeedKey = "code-ب" });
        db.Floors.Add(new Floor { Building = a, FloorNumber = 7654, Name = "Ownership fixture" });
        a.Latitude = 32.06; a.Longitude = 36.15;
        await db.SaveChangesAsync();
        await ZarqaCampusSeeder.SeedAsync(db);
        check(a.Latitude == 32.06 && a.AdditionalCodes.Any(c => c.Value == "ب"), "Shared floors block unsafe splitting and coordinate reassignment");
        await db.Database.CurrentTransaction!.RollbackToSavepointAsync("shared_farouq");
        db.ChangeTracker.Clear();
    }
}
