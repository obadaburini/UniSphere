using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

public sealed class CampusRoutingService(ApplicationDbContext context, IConfiguration configuration, ILogger<CampusRoutingService>? logger = null)
{
    private const double EndpointToleranceMeters = 0.25;
    private sealed record RoutingEdge(int Id, int StartNodeId, int EndNodeId, double DistanceMeters, bool IsStairs);

    public async Task<CampusRouteStartsDto> GetStartsAsync(CancellationToken ct = default)
    {
        var nodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id)
            .Select(n => new CampusPathNodeDto(n.Id, n.Latitude, n.Longitude)).ToListAsync(ct);
        var configured = configuration.GetValue<int?>("CampusRouting:DefaultStartNodeId");
        return new(nodes, nodes.Any(n => n.Id == configured) ? configured : null);
    }

    // Explicit-node entry point is retained for Admin/testing callers only.
    public Task<CampusRouteDto> RouteAsync(string? destination, int startNodeId, CancellationToken ct = default, string? roomNumber = null) =>
        RouteCoreAsync(destination, startNodeId, null, null, ct, roomNumber);

    public Task<CampusRouteDto> RouteFromLocationAsync(string? destination, double? latitude, double? longitude, CancellationToken ct = default, string? roomNumber = null)
    {
        if (latitude is not double lat || longitude is not double lng || !double.IsFinite(lat) || !double.IsFinite(lng) || Math.Abs(lat) > 90 || Math.Abs(lng) > 180)
            throw new ArgumentException("Set My Location to provide valid current coordinates before calculating a route.");
        return RouteCoreAsync(destination, null, lat, lng, ct, roomNumber);
    }

    public Task<CampusRouteDto> RouteToOfficeAsync(CampusWalkingTarget target, double? latitude, double? longitude, CancellationToken ct = default) {
        if (latitude is not double lat || longitude is not double lng || !double.IsFinite(lat) || !double.IsFinite(lng) || Math.Abs(lat) > 90 || Math.Abs(lng) > 180)
            throw new ArgumentException("Set My Location to provide valid current coordinates before calculating a route.");
        return RouteCoreAsync(target.Key, null, lat, lng, ct, null, target);
    }

    private async Task<CampusRouteDto> RouteCoreAsync(string? destination, int? requestedStartNodeId, double? latitude, double? longitude, CancellationToken ct, string? roomNumber, CampusWalkingTarget? officeTarget = null)
    {
        int buildingId = 0;
        UniSphere.Models.Campus.Building? building = null;
        NavigatorRoomInput requestedRoom = new(null, null);
        bool sectionsAvailable = false;
        if (officeTarget == null)
        {
            if (destination == null || !destination.StartsWith("building-", StringComparison.Ordinal) ||
                !int.TryParse(destination[9..], out buildingId))
                throw new ArgumentException("Choose Campus Walking Route from an existing building or faculty.");
            if (!NavigatorRoomInput.TryParse(roomNumber, out requestedRoom)) throw new ArgumentException(NavigatorRoomInput.InvalidMessage);
            var legacy = await context.Buildings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == buildingId, ct);
            if (legacy != null) buildingId = CampusBuildingNormalizer.CanonicalId(legacy) ?? buildingId;
            destination = "building-" + buildingId;
            building = await context.Buildings.AsNoTracking().Include(b => b.AdditionalCodes)
                .SingleOrDefaultAsync(b => b.Id == buildingId && b.IsActive, ct);
            if (building == null) throw new ArgumentException("This destination building is no longer available.");
            requestedRoom.ValidateFor(building);
            sectionsAvailable = await CampusEntranceSchema.SectionsAvailableAsync(context, ct);
            if (!sectionsAvailable && requestedRoom.SectionCode != null) throw new ArgumentException(CampusEntranceSchema.RoutingMessage);
            logger?.LogDebug("Campus destination {BuildingId}, input {RoomInput}, section {Section}, room {RoomNumber}", buildingId, roomNumber, requestedRoom.SectionCode, requestedRoom.RoomNumber);
        }
        // Read a consistent saved graph; do not fabricate connectors or routes.
        await using var transaction = context.Database.CurrentTransaction == null
            ? await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        var nodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id)
            .Select(n => new CampusPathNodeDto(n.Id, n.Latitude, n.Longitude)).ToListAsync(ct);
        if (nodes.Count == 0) throw new ArgumentException("No active campus walking nodes are available yet.");
        var edges = await context.CampusEdges.AsNoTracking()
            .Where(e => e.IsActive && e.StartNode.IsActive && e.EndNode.IsActive)
            .OrderBy(e => e.Id)
            .Select(e => new RoutingEdge(e.Id, e.StartNodeId, e.EndNodeId, e.DistanceMeters, e.IsStairs)).ToListAsync(ct);
        int? officeTargetNode = null;
        if (officeTarget?.VerifiedOutdoorLatitude is double officeLat && officeTarget.VerifiedOutdoorLongitude is double officeLng)
        {
            var access = nodes.SingleOrDefault(n => officeTarget.NodeIds.Contains(n.Id));
            if (access == null) throw new ArgumentException(SecurityOfficeNavigation.NoAccessMessage);
            var length = CampusPathService.DistanceMeters(access.Latitude, access.Longitude, officeLat, officeLng);
            if (!double.IsFinite(length) || length > 30) throw new ArgumentException(SecurityOfficeNavigation.NoAccessMessage);
            if (length <= EndpointToleranceMeters) officeTargetNode = access.Id;
            else
            {
                var temporaryId = -1;
                while (nodes.Any(n => n.Id == temporaryId)) temporaryId--;
                officeTargetNode = temporaryId;
                nodes.Add(new(temporaryId, officeLat, officeLng));
                var temporaryEdge = -1;
                while (edges.Any(e => e.Id == temporaryEdge)) temporaryEdge--;
                edges.Add(new(temporaryEdge, access.Id, temporaryId, length, false));
            }
        }
        var byId = nodes.ToDictionary(n => n.Id);
        var startNodeId = requestedStartNodeId ?? 0;
        double startOffset = 0, startFraction = 0;
        RoutingEdge? splitEdge = null;
        CampusPathNodeDto? virtualStart = null;
        if (latitude.HasValue && longitude.HasValue)
        {
            var geometry = new CampusPathGeometry(latitude.Value, longitude.Value);
            var nearest = edges.Where(e => double.IsFinite(e.DistanceMeters) && e.DistanceMeters > 0)
                .Select(edge => {
                    var a = geometry.Project(byId[edge.StartNodeId].Latitude, byId[edge.StartNodeId].Longitude);
                    var b = geometry.Project(byId[edge.EndNodeId].Latitude, byId[edge.EndNodeId].Longitude);
                    var fraction = Math.Clamp(CampusPathGeometry.Parameter(new(0, 0), a, b), 0, 1);
                    var point = a + (b - a) * fraction;
                    return new { Edge = edge, Fraction = fraction, Point = point, Length = Math.Sqrt((b - a).LengthSquared), Distance = Math.Sqrt(point.LengthSquared) };
                }).Where(candidate => double.IsFinite(candidate.Distance) && double.IsFinite(candidate.Length) && candidate.Length > 0)
                .OrderBy(candidate => candidate.Distance).ThenBy(candidate => candidate.Edge.Id).FirstOrDefault();
            if (nearest == null) throw new ArgumentException("No active campus walking paths are available yet.");
            var configuredLimit = configuration.GetValue<double?>("CampusRouting:MaxStartDistanceMeters") ?? 100;
            var limit = double.IsFinite(configuredLimit) && configuredLimit > 0 && configuredLimit <= 500 ? configuredLimit : 100;
            if (nearest.Distance > limit)
                throw new RouteInputException("No active walking path is near your location. The nearest is {0:N0} m away; you must be within {1:N0} m of the campus walking graph.", Math.Round(nearest.Distance), limit);
            startOffset = nearest.Distance;
            if (nearest.Fraction * nearest.Length <= EndpointToleranceMeters) startNodeId = nearest.Edge.StartNodeId;
            else if ((1 - nearest.Fraction) * nearest.Length <= EndpointToleranceMeters) startNodeId = nearest.Edge.EndNodeId;
            else
            {
                var id = -1;
                while (byId.ContainsKey(id))
                {
                    if (id == int.MinValue) throw new InvalidOperationException("No temporary routing node ID is available.");
                    id--;
                }
                var coordinates = geometry.Coordinates(nearest.Point);
                virtualStart = new CampusPathNodeDto(id, coordinates.Latitude, coordinates.Longitude);
                startNodeId = id; splitEdge = nearest.Edge; startFraction = nearest.Fraction;
            }
            if (virtualStart == null)
            {
                var node = byId[startNodeId];
                startOffset = Math.Sqrt(geometry.Project(node.Latitude, node.Longitude).LengthSquared);
            }
        }
        if (virtualStart == null && !byId.ContainsKey(startNodeId)) throw new ArgumentException("Choose an active starting node.");
        var entrances = new List<UniSphere.Models.Campus.CampusEntrance>();
        var eligible = new List<UniSphere.Models.Campus.CampusEntrance>();
        var targets = new List<CampusPathNodeDto>();
        double destinationOffset = 0;
        if (officeTarget == null)
        {
            var entranceQuery = context.CampusEntrances.AsNoTracking().Where(e => e.BuildingId == buildingId);
            if (sectionsAvailable) entranceQuery = entranceQuery.Include(e => e.Sections);
            entrances = await entranceQuery.OrderBy(e => e.Id).ToListAsync(ct);
            eligible = entrances.Where(e => requestedRoom.Allows(e, building!) && byId.ContainsKey(e.CampusNodeId)).ToList();
            foreach (var entrance in entrances)
                logger?.LogDebug("Campus entrance {EntranceId} node {NodeId}: {Eligibility}", entrance.Id, entrance.CampusNodeId,
                    eligible.Contains(entrance) ? "eligible" : !entrance.IsActive ? "inactive" : !byId.ContainsKey(entrance.CampusNodeId) ? "inactive node" : "section mismatch or unverified section");
            if (requestedRoom.SectionCode != null && eligible.Count == 0) throw new ArgumentException(NavigatorRoomInput.NoEntranceMessage);
            targets = nodes.Where(n => eligible.Any(e => e.CampusNodeId == n.Id)).ToList();

            if (entrances.Count == 0 && requestedRoom.SectionCode == null)
            {
                if (building!.Latitude is not double lat || building.Longitude is not double lng ||
                    !double.IsFinite(lat) || !double.IsFinite(lng) || Math.Abs(lat) > 90 || Math.Abs(lng) > 180)
                    throw new ArgumentException("This building does not have valid campus coordinates yet.");

                var nearest = nodes.OrderBy(n => CampusPathService.DistanceMeters(lat, lng, n.Latitude, n.Longitude)).ThenBy(n => n.Id).First();
                targets.Add(nearest);
                destinationOffset = CampusPathService.DistanceMeters(lat, lng, nearest.Latitude, nearest.Longitude);
            }
        }
        else targets = nodes.Where(n => officeTargetNode.HasValue ? n.Id == officeTargetNode : officeTarget.NodeIds.Contains(n.Id)).ToList();
        if (transaction != null) await transaction.CommitAsync(ct);
        CampusRouteDto? FindRoute(bool stepFree)
        {
            var routeNodes = virtualStart == null ? nodes : [..nodes, virtualStart];
            var adjacency = routeNodes.ToDictionary(n => n.Id, _ => new List<(int Node, int Edge, double Weight, bool IsStairs)>());
            void Connect(int from, int to, RoutingEdge edge, double weight)
            {
                adjacency[from].Add((to, edge.Id, weight, edge.IsStairs));
                adjacency[to].Add((from, edge.Id, weight, edge.IsStairs));
            }
            foreach (var edge in edges)
            {
                if (stepFree && edge.IsStairs) continue;
                if (!double.IsFinite(edge.DistanceMeters) || edge.DistanceMeters <= 0) continue;
                // Canonically stored segments represent undirected physical walking paths.
                if (splitEdge?.Id == edge.Id)
                {
                    var firstWeight = edge.DistanceMeters * startFraction;
                    Connect(edge.StartNodeId, startNodeId, edge, firstWeight);
                    Connect(startNodeId, edge.EndNodeId, edge, edge.DistanceMeters - firstWeight);
                }
                else Connect(edge.StartNodeId, edge.EndNodeId, edge, edge.DistanceMeters);
            }
            var distances = new Dictionary<int, double> { [startNodeId] = 0 };
            var previous = new Dictionary<int, (int Node, int Edge, double Weight, bool IsStairs)>();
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
                    distances[next.Node] = candidate; previous[next.Node] = (current, next.Edge, next.Weight, next.IsStairs);
                    queue.Enqueue(next.Node, candidate);
                }
            }
            foreach (var entrance in eligible)
                logger?.LogDebug("Campus candidate {EntranceId}, step-free {StepFree}, graph distance {Distance}", entrance.Id, stepFree, distances.GetValueOrDefault(entrance.CampusNodeId, double.PositiveInfinity));
            var end = targets.Where(n => distances.ContainsKey(n.Id)).OrderBy(n => distances[n.Id]).ThenBy(n => n.Id).FirstOrDefault();
            if (end == null) return null;
            var total = distances[end.Id];
            var selectedEntrance = eligible.FirstOrDefault(e => e.CampusNodeId == end.Id);
            logger?.LogDebug("Campus selected entrance {EntranceId}, section {Section}, graph distance {Distance}", selectedEntrance?.Id, requestedRoom.SectionCode, total);
            var routeById = routeNodes.ToDictionary(n => n.Id);
            var points = new List<CampusPathNodeDto> { end };
            var edgeIds = new List<int>();
            var segmentDistances = new List<double>();
            var includesStairs = false;
            for (var current = end.Id; current != startNodeId;)
            {
                var step = previous[current]; edgeIds.Add(step.Edge); segmentDistances.Add(step.Weight);
                includesStairs |= step.IsStairs; current = step.Node; points.Add(routeById[current]);
            }
            points.Reverse(); edgeIds.Reverse(); segmentDistances.Reverse();
            return new CampusRouteDto(destination!, officeTarget?.Name ?? building!.Name, startNodeId, end.Id, points, edgeIds, total,
                destinationOffset, startOffset) { IncludesStairs = includesStairs, IsProjectedStart = virtualStart != null,
                    SegmentDistancesMeters = segmentDistances, Steps = CampusRouteGuidance.Create(points, segmentDistances),
                    CanonicalBuildingId = officeTarget == null ? buildingId : null, RequestedSectionCode = requestedRoom.SectionCode, RoomNumber = requestedRoom.RoomNumber,
                    DestinationEntranceId = officeTarget?.EntranceId ?? selectedEntrance?.Id, OfficeAccessMessage = officeTarget?.AccessMessage,
                    HasVerifiedOfficeConnector = officeTarget?.VerifiedOutdoorLatitude != null };
        }
        var fastest = FindRoute(false) ?? throw new ArgumentException("No walking route is available. The saved paths do not connect your starting node to this destination.");
        var stepFree = fastest.IncludesStairs ? FindRoute(true) : fastest;
        return fastest with { StepFreeAvailable = stepFree != null, StepFreeRoute = fastest.IncludesStairs ? stepFree : null };
    }
}
