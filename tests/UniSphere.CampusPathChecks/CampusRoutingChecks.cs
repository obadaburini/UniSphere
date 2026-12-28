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
        var located = await service.RouteFromLocationAsync(key, b.Latitude, b.Longitude);
        check(located.StartNodeId == b.Id && located.EdgeIds.SequenceEqual(new[] { bd.Id }) && located.StartOffsetMeters == 0,
            "Coordinates on a connected node use the saved node");
        var persistedNodes = await db.CampusNodes.CountAsync();
        var persistedEdges = await db.CampusEdges.CountAsync();
        var midpoint = (c.Latitude + d.Latitude) / 2;
        var halfway = await service.RouteFromLocationAsync(key, midpoint, c.Longitude);
        check(halfway.IsProjectedStart && halfway.StartNodeId < 0 && halfway.Points[0].Id == halfway.StartNodeId &&
              Math.Abs(halfway.Points[0].Latitude - midpoint) < 1e-9 && halfway.Points[0].Longitude == c.Longitude &&
              halfway.EdgeIds.SequenceEqual(new[] { cd.Id }) && Math.Abs(halfway.TotalDistanceMeters - 20) < .01 &&
              Math.Abs(halfway.SegmentDistancesMeters.Single() - 20) < .01 && halfway.StartOffsetMeters < .01,
            "Mid-edge location starts at projected point and pays only remaining stored edge weight");
        var otherEnd = new Building { Name = "Other end of split edge", Code = "RT-" + Guid.NewGuid().ToString("N")[..20], Latitude = c.Latitude, Longitude = c.Longitude };
        db.Buildings.Add(otherEnd); await db.SaveChangesAsync();
        var towardC = await service.RouteFromLocationAsync("building-" + otherEnd.Id, midpoint, c.Longitude);
        check(towardC.EdgeIds.SequenceEqual(new[] { cd.Id }) &&
              Math.Abs(towardC.TotalDistanceMeters + halfway.TotalDistanceMeters - cd.DistanceMeters) < 1e-9,
            "Both virtual edge portions retain the original saved edge weight exactly");
        check(Math.Abs(halfway.SegmentDistancesMeters.Sum() - halfway.TotalDistanceMeters) < 1e-9 &&
              halfway.Steps.Count > 0 && Math.Abs(halfway.Steps.Sum(s => s.DistanceMeters) - halfway.TotalDistanceMeters) < 1e-9,
            "Projected route segments, total, and guidance lengths agree");
        bd.IsStairs = true; await db.SaveChangesAsync();
        var midAb = await service.RouteFromLocationAsync(key, (a.Latitude + b.Latitude) / 2, (a.Longitude + b.Longitude) / 2);
        check(midAb.IsProjectedStart && midAb.IncludesStairs && midAb.StepFreeAvailable && midAb.StepFreeRoute is { IncludesStairs: false } &&
              midAb.StepFreeRoute.Points[0].Id == midAb.StartNodeId && midAb.StepFreeRoute.EdgeIds.All(id => id != bd.Id),
            "Step-free Dijkstra starts at virtual point on a flat edge and avoids later stairs");
        bd.IsStairs = false; await db.SaveChangesAsync();
        check(await db.CampusNodes.CountAsync() == persistedNodes && await db.CampusEdges.CountAsync() == persistedEdges,
            "Virtual start and split segments are never saved to the database");
        var nearEnd = await service.RouteFromLocationAsync(key, c.Latitude + .0000001, c.Longitude);
        check(!nearEnd.IsProjectedStart && nearEnd.StartNodeId == c.Id && nearEnd.Points[0].Id == c.Id && nearEnd.SegmentDistancesMeters.All(m => m > 0),
            "Projection within endpoint tolerance uses connected saved node without zero segments");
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
        await RejectLocation(isolated.Latitude, isolated.Longitude, "100 m");
        var isolatedNear = new CampusNode { Latitude = midpoint, Longitude = c.Longitude + .000001 };
        db.CampusNodes.Add(isolatedNear); await db.SaveChangesAsync();
        var nearIsolatedRoute = await service.RouteFromLocationAsync(key, isolatedNear.Latitude, isolatedNear.Longitude);
        check(nearIsolatedRoute.StartNodeId != isolatedNear.Id && nearIsolatedRoute.EdgeIds.SequenceEqual(new[] { cd.Id }),
            "Disconnected node nearer than a walkway cannot become the location start");
        var boundaryLatitude = a.Latitude - .00001;
        var boundaryDistance = CampusPathService.DistanceMeters(boundaryLatitude, a.Longitude, a.Latitude, a.Longitude);
        configuration["CampusRouting:MaxStartDistanceMeters"] = boundaryDistance.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        check((await service.RouteFromLocationAsync(key, boundaryLatitude, a.Longitude)).StartNodeId == a.Id,
            "Location at configured nearest-path threshold is accepted");
        configuration["CampusRouting:MaxStartDistanceMeters"] = "1";
        await RejectLocation(boundaryLatitude, a.Longitude, "within 1 m");
        foreach (var invalidLimit in new[] { "0", "-1", "501", "NaN", "Infinity" })
        {
            configuration["CampusRouting:MaxStartDistanceMeters"] = invalidLimit;
            await RejectLocation(0, 0, "within 100 m");
        }
        configuration["CampusRouting:MaxStartDistanceMeters"] = null;
        await db.Database.CurrentTransaction!.CreateSavepointAsync("NoActiveRoutingEdges");
        await db.CampusEdges.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false));
        await RejectLocation(midpoint, c.Longitude, "No active campus walking paths");
        await db.Database.CurrentTransaction.RollbackToSavepointAsync("NoActiveRoutingEdges");
        await db.Database.CurrentTransaction!.CreateSavepointAsync("NoActiveRoutingNodes");
        await db.CampusNodes.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsActive, false));
        await RejectLocation(a.Latitude, a.Longitude, "No active campus walking nodes");
        await db.Database.CurrentTransaction.RollbackToSavepointAsync("NoActiveRoutingNodes");
        var crossA = new CampusNode { Latitude = -47, Longitude = -75.0001 };
        var crossB = new CampusNode { Latitude = -47, Longitude = -74.9999 };
        var crossC = new CampusNode { Latitude = -47.0001, Longitude = -75 };
        var crossD = new CampusNode { Latitude = -46.9999, Longitude = -75 };
        var firstDestination = new Building { Name = "First crossing component", Code = "CR-" + Guid.NewGuid().ToString("N")[..20], Latitude = crossA.Latitude, Longitude = crossA.Longitude };
        var secondDestination = new Building { Name = "Second crossing component", Code = "CR-" + Guid.NewGuid().ToString("N")[..20], Latitude = crossC.Latitude, Longitude = crossC.Longitude };
        db.CampusNodes.AddRange(crossA, crossB, crossC, crossD);
        db.Buildings.AddRange(firstDestination, secondDestination); await db.SaveChangesAsync();
        var firstCrossing = Edge(crossA, crossB, 20); var secondCrossing = Edge(crossC, crossD, 20);
        db.CampusEdges.AddRange(firstCrossing, secondCrossing); await db.SaveChangesAsync();
        var crossingRoute = await service.RouteFromLocationAsync("building-" + firstDestination.Id, -47, -75);
        check(crossingRoute.StartNodeId < 0 && crossingRoute.EdgeIds.SequenceEqual(new[] { firstCrossing.Id }),
            "Equal-distance crossing chooses the lower saved edge ID deterministically");
        await RejectLocationFor("building-" + secondDestination.Id, -47, -75, "do not connect");
        async Task RejectLocationFor(string target, double lat, double lon, string label)
        {
            var rejected = false;
            try { await service.RouteFromLocationAsync(target, lat, lon); }
            catch (ArgumentException error) { rejected = error.Message.Contains("do not connect"); }
            check(rejected, "Visual crossing does not connect unsaved components: " + label);
        }
        var inactiveA = new CampusNode { Latitude = -49, Longitude = -75 };
        var inactiveB = new CampusNode { Latitude = -49, Longitude = -75.0001 };
        var inactiveEndpoint = new CampusNode { Latitude = -50, Longitude = -75, IsActive = false };
        var activeEndpoint = new CampusNode { Latitude = -50, Longitude = -75.0001 };
        db.CampusNodes.AddRange(inactiveA, inactiveB, inactiveEndpoint, activeEndpoint); await db.SaveChangesAsync();
        db.CampusEdges.AddRange(Edge(inactiveA, inactiveB, 10, false), Edge(inactiveEndpoint, activeEndpoint, 10)); await db.SaveChangesAsync();
        await RejectLocation(-49, -75.00005, "within 100 m");
        await RejectLocation(-50, -75.00005, "within 100 m");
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
