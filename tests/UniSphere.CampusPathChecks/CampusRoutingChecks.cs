using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

internal static class CampusRoutingChecks
{
    // Called inside the suite's rollback transaction; fixtures never remain in the database.
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        var building = new Building { Name = "Routing test destination", Code = "RT-" + Guid.NewGuid().ToString("N")[..20], Latitude = -45, Longitude = -75 };
        var a = new CampusNode { Latitude = -45.001, Longitude = -75 };
        var b = new CampusNode { Latitude = -45.0005, Longitude = -75.0005 };
        var c = new CampusNode { Latitude = -45.0005, Longitude = -75 };
        var d = new CampusNode { Latitude = -45, Longitude = -75 };
        var isolated = new CampusNode { Latitude = -44.99, Longitude = -75 };
        db.Buildings.Add(building); db.CampusNodes.AddRange(a, b, c, d, isolated); await db.SaveChangesAsync();
        CampusEdge Edge(CampusNode from, CampusNode to, double weight, bool active = true) => new() {
            StartNodeId = Math.Min(from.Id, to.Id), EndNodeId = Math.Max(from.Id, to.Id), DistanceMeters = weight, IsActive = active };
        var ab = Edge(a, b, 15); var bd = Edge(b, d, 15); var ac = Edge(a, c, 10); var cd = Edge(c, d, 40);
        db.CampusEdges.AddRange(ab, bd, ac, cd, Edge(a, d, 1, false)); await db.SaveChangesAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["CampusRouting:DefaultStartNodeId"] = a.Id.ToString() }).Build();
        var service = new CampusRoutingService(db, configuration); var key = "building-" + building.Id;
        var route = await service.RouteAsync(key, a.Id);
        check(route.Points.Select(n => n.Id).SequenceEqual(new[] { a.Id, b.Id, d.Id }) && route.TotalDistanceMeters == 30,
            "Dijkstra chooses minimum stored edge weight, not first neighbor or direct distance");
        check(route.EdgeIds.SequenceEqual(new[] { ab.Id, bd.Id }) && route.DestinationNodeId == d.Id && route.DestinationName == building.Name,
            "Route points and edge IDs follow only active saved graph segments to existing building");
        check((await service.GetStartsAsync()).DefaultStartNodeId == a.Id, "Configured active starting node is returned");
        var located = await service.RouteFromLocationAsync(key, b.Latitude + .00001, b.Longitude);
        check(located.StartNodeId == b.Id && located.EdgeIds.SequenceEqual(new[] { bd.Id }) && located.StartOffsetMeters is > 1 and < 2,
            "Real coordinates snap to nearest active node instead of configured default");
        var moved = await service.RouteFromLocationAsync(key, c.Latitude, c.Longitude);
        check(moved.StartNodeId == c.Id && moved.EdgeIds.SequenceEqual(new[] { cd.Id }), "Changing coordinates changes route start and saved edges");
        async Task RejectLocation(double? latitude, double? longitude, string message) {
            var error = ""; try { await service.RouteFromLocationAsync(key, latitude, longitude); } catch (ArgumentException e) { error = e.Message; }
            check(error.Contains(message), "Location error: " + message);
        }
        await RejectLocation(0, 0, "100 m");
        await RejectLocation(null, null, "valid current coordinates");
        await RejectLocation(double.NaN, -75, "valid current coordinates");
        await RejectLocation(91, -75, "valid current coordinates");
        await RejectLocation(isolated.Latitude, isolated.Longitude, "No walking route is available");
        var boundaryLatitude = b.Latitude + .00001;
        var boundaryDistance = CampusPathService.DistanceMeters(boundaryLatitude, b.Longitude, b.Latitude, b.Longitude);
        configuration["CampusRouting:MaxStartDistanceMeters"] = boundaryDistance.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        check((await service.RouteFromLocationAsync(key, boundaryLatitude, b.Longitude)).StartNodeId == b.Id,
            "Location exactly at configured nearest-node threshold is accepted");
        configuration["CampusRouting:MaxStartDistanceMeters"] = "1";
        await RejectLocation(boundaryLatitude, b.Longitude, "within 1 m");
        foreach (var invalidLimit in new[] { "0", "-1", "501", "NaN", "Infinity" })
        {
            configuration["CampusRouting:MaxStartDistanceMeters"] = invalidLimit;
            await RejectLocation(0, 0, "within 100 m");
        }
        configuration["CampusRouting:MaxStartDistanceMeters"] = null;
        await db.Database.CurrentTransaction!.CreateSavepointAsync("NoActiveRoutingNodes");
        await db.CampusNodes.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsActive, false));
        await RejectLocation(a.Latitude, a.Longitude, "No active campus walking nodes");
        await db.Database.CurrentTransaction.RollbackToSavepointAsync("NoActiveRoutingNodes");
        building.Latitude = a.Latitude; building.Longitude = a.Longitude; await db.SaveChangesAsync();
        check((await service.RouteAsync(key, d.Id)).Points.Select(n => n.Id).SequenceEqual(new[] { d.Id, b.Id, a.Id }), "Physical paths route in both directions");
        building.Latitude = d.Latitude; building.Longitude = d.Longitude; b.IsActive = false; await db.SaveChangesAsync();
        check((await service.RouteAsync(key, a.Id)).TotalDistanceMeters == 50, "Inactive node and all incident edges are excluded");
        check(!(await service.GetStartsAsync()).Nodes.Any(n => n.Id == b.Id), "Inactive nodes excluded from start options");
        var same = await service.RouteAsync(key, d.Id);
        check(same.TotalDistanceMeters == 0 && same.Points.Count == 1 && same.EdgeIds.Count == 0, "Same-node route has zero distance and no fabricated edge");
        async Task Reject(string destination, int start, string label) {
            var rejected = false; try { await service.RouteAsync(destination, start); } catch (ArgumentException) { rejected = true; }
            check(rejected, label);
        }
        await Reject(key, isolated.Id, "Disconnected starting node returns no route");
        await Reject(key, b.Id, "Inactive start is rejected");
        await Reject("reference-unknown", a.Id, "Unresolved destination rejected");
        cd.IsActive = false; await db.SaveChangesAsync();
        await Reject(key, a.Id, "Soft-deleted paths cannot supply route or straight-line fallback");
        building.Latitude = null; building.Longitude = null; await db.SaveChangesAsync();
        await Reject(key, a.Id, "Building without coordinates returns actionable error");
        building.IsActive = false; await db.SaveChangesAsync();
        await Reject(key, a.Id, "Inactive building is not routable");
    }
}
