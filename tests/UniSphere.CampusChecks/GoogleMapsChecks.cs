using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Services;

internal static class GoogleMapsChecks
{
    public static async Task RunAsync()
    {
        var checks = 0;
        void Check(bool value, string label)
        {
            if (!value) throw new InvalidOperationException(label);
            Console.WriteLine("PASS: " + label); checks++;
        }
        foreach (var culture in new[] { "en-US", "fr-FR", "ar-JO" })
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var links = GoogleMapsLinks.FromCoordinates(32.0592, 36.1565)!;
                Check(links.DirectionsUrl == "https://www.google.com/maps/dir/?api=1&destination=32.0592%2C36.1565"
                    && links.LocationUrl == "https://www.google.com/maps/search/?api=1&query=32.0592%2C36.1565", "Encoded coordinate URLs in " + culture);
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }
        foreach (var value in new double?[] { null, double.NaN, double.PositiveInfinity, double.NegativeInfinity, 181, -181 })
            Check(GoogleMapsLinks.FromCoordinates(value, 36) == null && GoogleMapsLinks.FromCoordinates(32, value) == null, "Reject missing/non-finite/out-of-range coordinate: " + value);
        Check(GoogleMapsLinks.FromCoordinates(91, 36) == null && GoogleMapsLinks.FromCoordinates(-91, 36) == null, "Latitude bounds");
        Check(GoogleMapsLinks.FromCoordinates(0, 0) != null && GoogleMapsLinks.FromCoordinates(-90, 180) != null, "Zero and boundary coordinates are valid");

        var connection = Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereDb;Trusted_Connection=True;TrustServerCertificate=True";
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        // Read existing data only: no seeding, migrations, fixtures, or saves.
        var controller = new CampusController(db);
        var directory = new CampusDirectory(db);
        Check(await controller.Index(null, null) is ViewResult, "Campus landing controller");
        Check(controller.Map(null) is ViewResult, "Campus map controller");
        foreach (var (code, room) in new[] { ("أ", "105"), ("ب", "205"), ("د", "305"), ("هـ", "101"), ("ل", "207"), ("ق", "315"), ("ط", "105") })
        {
            var result = await new RoomFinderService(db).FindAsync(code, room);
            Check(result.Building != null, "Stored building resolved for " + code + " + " + room);
            var building = result.Building!;
            var destination = (CampusDestination)((JsonResult)await controller.Destination("building-" + building.Id, default)).Value!;
            Check(destination.GoogleMaps == GoogleMapsLinks.FromCoordinates(building.Latitude, building.Longitude), "Room Finder and map use the same saved building coordinates: " + code);
            Check((await directory.SearchAsync(code, null, 1, 24, default)).Any(d => d.BuildingId == building.Id), "Code search: " + code);
            Check(await controller.Building(building.Id) is ViewResult, "Building details: " + code);
            if (result.Room != null)
            {
                var roomDestination = (CampusDestination)((JsonResult)await controller.Destination("room-" + result.Room.Id, default)).Value!;
                Check(roomDestination.GoogleMaps == destination.GoogleMaps, "Registered room destination uses building GPS");
            }
        }
        foreach (var term in new[] { "IT", "Engineering", "كلية الصيدلة" })
            Check((await directory.SearchAsync(term, null, 1, 24, default)).Count > 0, "Faculty/alias search: " + term);
        Console.WriteLine($"All {checks} Google Maps checks passed; database was read only.");
    }
}
