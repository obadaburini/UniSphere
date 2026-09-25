using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;

internal static class CampusNetworkChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        await db.Database.CurrentTransaction!.CreateSavepointAsync("TopologyChecks");
        var service = new CampusPathService(db);
        Task<CampusPathEdgeDto> Draw(double a, double b, double c, double d) => service.CreateAsync(new CreateCampusSegment {
            StartLatitude = a, StartLongitude = b, EndLatitude = c, EndLongitude = d });
        async Task AssertRoute(CampusPathNodeDto start, CampusPathNodeDto destination, int junction)
        {
            var building = new Building { Name = "Junction fixture", Code = Guid.NewGuid().ToString("N")[..20], Latitude = destination.Latitude, Longitude = destination.Longitude };
            db.Buildings.Add(building); await db.SaveChangesAsync();
            var routing = new CampusRoutingService(db, new ConfigurationBuilder().Build());
            var route = await routing.RouteFromLocationAsync("building-" + building.Id, start.Latitude, start.Longitude);
            var active = await service.GetActiveAsync();
            check(route.Points.Any(n => n.Id == junction) && route.EdgeIds.Count >= 2 && route.EdgeIds.All(id => active.Any(e => e.Id == id)), "Dijkstra passes through shared junction using active segments");
            check(Math.Abs(route.TotalDistanceMeters - route.EdgeIds.Sum(id => active.Single(e => e.Id == id).DistanceMeters)) < 1e-8, "Junction route distance equals sum of active edge distances");
        }
        var horizontal = await Draw(-35, -65, -35, -64.998);
        var t = await Draw(-35.001, -64.999, -35, -64.999);
        var tEdges = t.NetworkEdges!.Where(e => new[] { e.Start.Latitude, e.End.Latitude }.All(lat => lat < -34.99 && lat > -35.01)).ToList();
        var junction = tEdges.SelectMany(e => new[] { e.Start, e.End }).GroupBy(n => n.Id).Single(g => g.Count() == 3).First();
        check(tEdges.Count == 3 && tEdges.SelectMany(e => new[] { e.Start.Id, e.End.Id }).Distinct().Count() == 4, "T-junction splits existing edge into two and shares one degree-three node");
        check(!await db.CampusEdges.Where(e => e.Id == horizontal.Id).Select(e => e.IsActive).SingleAsync(), "Split edge retained inactive, not deleted");
        check(Math.Abs(tEdges.Where(e => e.Start.Latitude == -35 && e.End.Latitude == -35).Sum(e => e.DistanceMeters) - horizontal.DistanceMeters) < .01, "Split distances preserve geographic length");
        await db.Database.CurrentTransaction.CreateSavepointAsync("ConnectedOnly");
        var tNodeIds = tEdges.SelectMany(e => new[] { e.Start.Id, e.End.Id }).Distinct().ToList();
        var tEdgeIds = tEdges.Select(e => e.Id).ToList();
        await db.CampusEdges.Where(e => !tEdgeIds.Contains(e.Id)).ExecuteUpdateAsync(s => s.SetProperty(e => e.IsActive, false));
        await db.CampusNodes.Where(n => !tNodeIds.Contains(n.Id)).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsActive, false));
        var connected = await service.ValidateNetworkAsync();
        check(connected.IsFullyConnected && connected.Components.Count == 1 && connected.ActiveNodeCount == 4 && connected.ActiveEdgeCount == 3, "Validation recognizes a fully connected T-junction graph");
        await db.Database.CurrentTransaction.RollbackToSavepointAsync("ConnectedOnly");
        await AssertRoute(tEdges.SelectMany(e => new[] { e.Start, e.End }).First(n => n.Latitude < -35.0005), horizontal.End, junction.Id);
        var duplicateRejected = false;
        try { await Draw(-35, -64.998, -35, -65); } catch (ArgumentException) { duplicateRejected = true; }
        check(duplicateRejected, "Reverse redraw of already split path rejects duplicate coverage");

        var crossBase = await Draw(-34, -65, -34, -64.998);
        var cross = await Draw(-34.001, -64.999, -33.999, -64.999);
        var crossEdges = cross.NetworkEdges!.Where(e => e.Start.Latitude > -34.01 && e.End.Latitude < -33.99 && e.Start.Latitude < -33.99 && e.End.Latitude > -34.01).ToList();
        var center = crossEdges.SelectMany(e => new[] { e.Start, e.End }).GroupBy(n => n.Id).Single(g => g.Count() == 4).First();
        check(crossEdges.Count == 4 && crossEdges.SelectMany(e => new[] { e.Start.Id, e.End.Id }).Distinct().Count() == 5, "Crossing middles split both paths at exactly one degree-four shared node");
        await AssertRoute(crossEdges.SelectMany(e => new[] { e.Start, e.End }).First(n => n.Latitude < -34.0005), crossBase.End, center.Id);

        await Draw(-33, -65, -33, -64.998);
        await Draw(-32.999, -65, -32.999, -64.998);
        var multiple = await Draw(-33.001, -64.999, -32.998, -64.999);
        check(multiple.NetworkEdges!.Count(e => e.Start.Latitude > -33.01 && e.Start.Latitude < -32.99) == 7, "One new path splits at multiple intersections");
        var overlap = await Draw(-32, -65, -32, -64.998);
        var extension = await Draw(-32, -64.999, -32, -64.997);
        check(extension.NetworkEdges!.Count(e => e.Start.Latitude == -32 && e.End.Latitude == -32) == 3, "Partial collinear overlap creates canonical segments without duplicates");

        var far = await Draw(-31, -65, -31, -64.998);
        var gap = await Draw(-31.001, -64.999, -31.00004, -64.999);
        var componentsBefore = await service.ValidateNetworkAsync();
        check(componentsBefore.Components.Single(c => c.Nodes.Any(n => n.Id == far.Start.Id)).Id != componentsBefore.Components.Single(c => c.Nodes.Any(n => n.Id == gap.Start.Id)).Id, "Endpoint beyond 3-meter tolerance stays disconnected; no invented connector");
        var near = await Draw(-30, -65, -30, -64.998);
        var snapped = await Draw(-30.001, -64.999, -30.000018, -64.999);
        var nearEdges = snapped.NetworkEdges!.Where(e => e.Start.Latitude > -30.01 && e.Start.Latitude < -29.99).ToList();
        check(nearEdges.Count == 3 && nearEdges.SelectMany(e => new[] { e.Start, e.End }).GroupBy(n => n.Id).Any(g => g.Count() == 3 && Math.Abs(g.First().Latitude + 30) < 1e-10), "Endpoint within 3 meters of edge snaps onto it and creates shared T-junction");
        var reused = await Draw(-30.00001, -65, -30.001, -65.001);
        check(reused.Start.Id == near.Start.Id || reused.End.Id == near.Start.Id, "Existing endpoint node reused within 3-meter tolerance");
        var isolated = new CampusNode { Latitude = -29, Longitude = -65 }; db.CampusNodes.Add(isolated); await db.SaveChangesAsync();
        var nodeCount = await db.CampusNodes.CountAsync(); var edgeCount = await db.CampusEdges.CountAsync();
        var validation = await service.ValidateNetworkAsync();
        check(!validation.IsFullyConnected && validation.Components.Count > 1 && validation.Components.Any(c => c.Nodes.Count == 1 && c.Nodes[0].Id == isolated.Id && c.EdgeIds.Count == 0), "Validation finds disconnected components and isolated nodes");
        check(nodeCount == await db.CampusNodes.CountAsync() && edgeCount == await db.CampusEdges.CountAsync() && !db.ChangeTracker.HasChanges(), "Validation does not modify saved graph");
        var active = await service.GetActiveAsync();
        check(active.GroupBy(e => (e.Start.Id, e.End.Id)).All(g => g.Count() == 1) && active.All(e => e.Start.Id < e.End.Id && e.DistanceMeters > 0 && Math.Abs(e.DistanceMeters - CampusPathService.DistanceMeters(e.Start.Latitude, e.Start.Longitude, e.End.Latitude, e.End.Longitude)) < 1e-8), "All active segments have unique canonical endpoints and correct geodesic distances");
        await db.Database.CurrentTransaction.RollbackToSavepointAsync("TopologyChecks"); db.ChangeTracker.Clear();
    }
}
