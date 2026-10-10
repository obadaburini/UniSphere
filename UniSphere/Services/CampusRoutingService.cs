using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

public sealed class CampusRoutingService(ApplicationDbContext context, IConfiguration configuration)
{
    public async Task<CampusRouteStartsDto> GetStartsAsync(CancellationToken ct = default)
    {
        var nodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id)
            .Select(n => new CampusPathNodeDto(n.Id, n.Latitude, n.Longitude)).ToListAsync(ct);
        var configured = configuration.GetValue<int?>("CampusRouting:DefaultStartNodeId");
        return new(nodes, nodes.Any(n => n.Id == configured) ? configured : null);
    }

    // Explicit-node entry point is retained for Admin/testing callers only.
    public Task<CampusRouteDto> RouteAsync(string? destination, int startNodeId, CancellationToken ct = default) =>
        RouteCoreAsync(destination, startNodeId, null, null, ct);

    public Task<CampusRouteDto> RouteFromLocationAsync(string? destination, double? latitude, double? longitude, CancellationToken ct = default)
    {
        if (latitude is not double lat || longitude is not double lng || !double.IsFinite(lat) || !double.IsFinite(lng) || Math.Abs(lat) > 90 || Math.Abs(lng) > 180)
            throw new ArgumentException("Set My Location to provide valid current coordinates before calculating a route.");
        return RouteCoreAsync(destination, null, lat, lng, ct);
    }

    private async Task<CampusRouteDto> RouteCoreAsync(string? destination, int? requestedStartNodeId, double? latitude, double? longitude, CancellationToken ct)
    {
        if (destination == null || !destination.StartsWith("building-", StringComparison.Ordinal) ||
            !int.TryParse(destination[9..], out var buildingId))
            throw new ArgumentException("Choose Campus Walking Route from an existing building or faculty.");
        var legacy = await context.Buildings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == buildingId, ct);
        if (legacy != null) buildingId = CampusBuildingNormalizer.CanonicalId(legacy) ?? buildingId;
        destination = "building-" + buildingId;
        var building = await context.Buildings.AsNoTracking().Where(b => b.Id == buildingId && b.IsActive)
            .Select(b => new { b.Name, b.Latitude, b.Longitude }).SingleOrDefaultAsync(ct);
        if (building == null) throw new ArgumentException("This destination building is no longer available.");
        // Read a consistent saved graph; do not fabricate connectors or routes.
        await using var transaction = context.Database.CurrentTransaction == null
            ? await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        var nodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id)
            .Select(n => new CampusPathNodeDto(n.Id, n.Latitude, n.Longitude)).ToListAsync(ct);
        if (nodes.Count == 0) throw new ArgumentException("No active campus walking nodes are available yet.");
        var startNodeId = requestedStartNodeId ?? 0;
        double startOffset = 0;
        if (latitude.HasValue && longitude.HasValue)
        {
            var nearest = nodes.Select(n => new { Node = n, Distance = CampusPathService.DistanceMeters(latitude.Value, longitude.Value, n.Latitude, n.Longitude) })
                .OrderBy(n => n.Distance).ThenBy(n => n.Node.Id).First();
            var configuredLimit = configuration.GetValue<double?>("CampusRouting:MaxStartDistanceMeters") ?? 100;
            var limit = double.IsFinite(configuredLimit) && configuredLimit > 0 && configuredLimit <= 500 ? configuredLimit : 100;
            if (nearest.Distance > limit)
                throw new ArgumentException($"No active walking node is near your location. The nearest is {Math.Round(nearest.Distance):N0} m away; you must be within {limit:N0} m of the campus walking graph.");
            startNodeId = nearest.Node.Id;
            startOffset = nearest.Distance;
        }
        if (!nodes.Any(n => n.Id == startNodeId)) throw new ArgumentException("Choose an active starting node.");
        var entrances = await context.CampusEntrances.AsNoTracking()
            .Where(e => e.BuildingId == buildingId).OrderBy(e => e.Id)
            .Select(e => new { e.CampusNodeId, e.IsActive }).ToListAsync(ct);
        var targets = nodes.Where(n => entrances.Any(e => e.IsActive && e.CampusNodeId == n.Id)).ToList();
        double destinationOffset = 0;
        if (entrances.Count == 0)
        {
            if (building.Latitude is not double lat || building.Longitude is not double lng ||
                !double.IsFinite(lat) || !double.IsFinite(lng) || Math.Abs(lat) > 90 || Math.Abs(lng) > 180)
                throw new ArgumentException("This building does not have valid campus coordinates yet.");

            var nearest = nodes.OrderBy(n => CampusPathService.DistanceMeters(lat, lng, n.Latitude, n.Longitude)).ThenBy(n => n.Id).First();
            targets.Add(nearest);
            destinationOffset = CampusPathService.DistanceMeters(lat, lng, nearest.Latitude, nearest.Longitude);
        }
        var edges = await context.CampusEdges.AsNoTracking()
            .Where(e => e.IsActive && e.StartNode.IsActive && e.EndNode.IsActive)
            .Select(e => new { e.Id, e.StartNodeId, e.EndNodeId, e.DistanceMeters, e.IsStairs }).ToListAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        CampusRouteDto? FindRoute(bool stepFree)
        {
            var adjacency = nodes.ToDictionary(n => n.Id, _ => new List<(int Node, int Edge, double Weight)>());
            foreach (var edge in edges)
            {
                if (stepFree && edge.IsStairs) continue;
                if (!double.IsFinite(edge.DistanceMeters) || edge.DistanceMeters <= 0) continue;
                // Canonically stored segments represent undirected physical walking paths.
                adjacency[edge.StartNodeId].Add((edge.EndNodeId, edge.Id, edge.DistanceMeters));
                adjacency[edge.EndNodeId].Add((edge.StartNodeId, edge.Id, edge.DistanceMeters));
            }
            var distances = new Dictionary<int, double> { [startNodeId] = 0 };
            var previous = new Dictionary<int, (int Node, int Edge)>();
            var queue = new PriorityQueue<int, double>();
            queue.Enqueue(startNodeId, 0);
            while (queue.TryDequeue(out var current, out var distance))
            {
                ct.ThrowIfCancellationRequested();
                if (distance > distances[current]) continue;

                foreach (var next in adjacency[current])
                {
                    var candidate = distance + next.Weight;
                    if (candidate >= distances.GetValueOrDefault(next.Node, double.PositiveInfinity)) continue;
                    distances[next.Node] = candidate; previous[next.Node] = (current, next.Edge);
                    queue.Enqueue(next.Node, candidate);
                }
            }
            var end = targets.Where(n => distances.ContainsKey(n.Id)).OrderBy(n => distances[n.Id]).ThenBy(n => n.Id).FirstOrDefault();
            if (end == null) return null;
            var total = distances[end.Id];
            var byId = nodes.ToDictionary(n => n.Id);
            var points = new List<CampusPathNodeDto> { end };
            var edgeIds = new List<int>();
            for (var current = end.Id; current != startNodeId;)
            {
                var step = previous[current]; edgeIds.Add(step.Edge); current = step.Node; points.Add(byId[current]);
            }
            points.Reverse(); edgeIds.Reverse();
            var segmentDistances = edgeIds.Select(id => edges.Single(e => e.Id == id).DistanceMeters).ToArray();
            return new CampusRouteDto(destination, building.Name, startNodeId, end.Id, points, edgeIds, total,
                destinationOffset, startOffset) { IncludesStairs = edges.Any(e => e.IsStairs && edgeIds.Contains(e.Id)),
                    SegmentDistancesMeters = segmentDistances, Steps = CampusRouteGuidance.Create(points, segmentDistances) };
        }
        var fastest = FindRoute(false) ?? throw new ArgumentException("No walking route is available. The saved paths do not connect your starting node to this destination.");
        var stepFree = fastest.IncludesStairs ? FindRoute(true) : fastest;
        return fastest with { StepFreeAvailable = stepFree != null, StepFreeRoute = fastest.IncludesStairs ? stepFree : null };
    }
}
