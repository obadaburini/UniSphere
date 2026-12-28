using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

public sealed class CampusPathService(ApplicationDbContext context)
{
    public const double SnapToleranceMeters = 3;

    public Task<List<CampusPathEdgeDto>> GetActiveAsync(CancellationToken ct = default) =>
        context.CampusEdges.AsNoTracking().Where(e => e.IsActive && e.StartNode.IsActive && e.EndNode.IsActive)
            .OrderBy(e => e.Id).Select(e => new CampusPathEdgeDto(e.Id,
                new(e.StartNodeId, e.StartNode.Latitude, e.StartNode.Longitude),
                new(e.EndNodeId, e.EndNode.Latitude, e.EndNode.Longitude), e.DistanceMeters, e.IsStairs)).ToListAsync(ct);

    public async Task<CampusPathEdgeDto> CreateAsync(CreateCampusSegment request, CancellationToken ct = default)
    {
        Validate(request.StartLatitude, request.StartLongitude);
        Validate(request.EndLatitude, request.EndLongitude);
        await using var transaction = context.Database.CurrentTransaction == null ? await context.Database.BeginTransactionAsync(ct) : null;
        await LockAsync(ct);
        var nodes = await context.CampusNodes.Where(n => n.IsActive).OrderBy(n => n.Id).ToListAsync(ct);
        var allEdges = await context.CampusEdges.Include(e => e.StartNode).Include(e => e.EndNode).OrderBy(e => e.Id).ToListAsync(ct);
        var edges = allEdges.Where(e => e.IsActive && e.StartNode.IsActive && e.EndNode.IsActive).ToList();
        var geometry = new CampusPathGeometry(request.StartLatitude!.Value, request.StartLongitude!.Value);
        CampusPathGeometry.Point Point(CampusNode n) => geometry.Project(n.Latitude, n.Longitude);
        CampusNode ResolveExact(CampusPathGeometry.Point point)
        {
            var existing = nodes.FirstOrDefault(n => (Point(n) - point).LengthSquared <= .0001);
            if (existing != null) return existing;
            var (lat, lng) = geometry.Coordinates(point);
            var node = new CampusNode { Latitude = lat, Longitude = lng };
            nodes.Add(node);
            return node;
        }
        CampusNode ResolveEndpoint(double lat, double lng)
        {
            var nearest = nodes.Select(n => new { Node = n, Distance = DistanceMeters(lat, lng, n.Latitude, n.Longitude) })
                .Where(n => n.Distance <= SnapToleranceMeters).OrderBy(n => n.Distance).ThenBy(n => n.Node.Id).FirstOrDefault();
            if (nearest != null) return nearest.Node;
            var point = geometry.Project(lat, lng);
            var nearEdge = edges.Select(e => CampusPathGeometry.Closest(point, Point(e.StartNode), Point(e.EndNode)))
                .Select(p => new { Point = p, Distance = (p - point).LengthSquared }).OrderBy(p => p.Distance).FirstOrDefault();
            return ResolveExact(nearEdge?.Distance <= SnapToleranceMeters * SnapToleranceMeters ? nearEdge.Point : point);
        }
        var start = ResolveEndpoint(request.StartLatitude.Value, request.StartLongitude.Value);
        var end = ResolveEndpoint(request.EndLatitude!.Value, request.EndLongitude!.Value);
        if (ReferenceEquals(start, end) || DistanceMeters(start.Latitude, start.Longitude, end.Latitude, end.Longitude) <= SnapToleranceMeters)
            throw new ArgumentException("Choose two different nodes more than 3 meters apart.");
        var cuts = new HashSet<CampusNode> { start, end };
        var splitEdges = new Dictionary<CampusEdge, HashSet<CampusNode>>();
        foreach (var edge in edges)
        {
            var edgeCuts = new HashSet<CampusNode> { edge.StartNode, edge.EndNode };
            foreach (var intersection in CampusPathGeometry.Intersections(Point(start), Point(end), Point(edge.StartNode), Point(edge.EndNode)))
            {
                var node = ResolveExact(intersection);
                cuts.Add(node); edgeCuts.Add(node);
            }
            // Endpoints snapped onto an edge must also become shared T-junctions.
            foreach (var node in new[] { start, end })
                if (CampusPathGeometry.OnSegment(Point(node), Point(edge.StartNode), Point(edge.EndNode))) edgeCuts.Add(node);
            if (edgeCuts.Count > 2) splitEdges.Add(edge, edgeCuts);
        }
        // Reuse isolated nodes exactly on the drawn segment, without bridging nearby gaps.
        foreach (var node in nodes)
            if (CampusPathGeometry.OnSegment(Point(node), Point(start), Point(end))) cuts.Add(node);
        List<(CampusNode Start, CampusNode End)> Segments(IEnumerable<CampusNode> points, CampusNode from, CampusNode to)
        {
            var ordered = points.Select(n => ResolveExact(Point(n))).Distinct()
                .OrderBy(n => CampusPathGeometry.Parameter(Point(n), Point(from), Point(to))).ToList();
            return ordered.Zip(ordered.Skip(1)).Where(pair => (Point(pair.First) - Point(pair.Second)).LengthSquared > .0001)
                .Select(pair => (pair.First, pair.Second)).ToList();
        }
        var newSegments = Segments(cuts, start, end);
        bool Matches(CampusEdge e, CampusNode a, CampusNode b) =>
            (e.StartNode == a && e.EndNode == b) || (e.StartNode == b && e.EndNode == a);
        if (splitEdges.Count == 0 && newSegments.All(s => edges.Any(e => Matches(e, s.Start, s.End))))
            throw new ArgumentException("This walking segment already exists in either direction.");
        // Nothing has been written before validation. All splits and insertions commit together.
        context.CampusNodes.AddRange(nodes.Where(n => n.Id == 0));
        await context.SaveChangesAsync(ct);
        foreach (var edge in splitEdges.Keys) edge.IsActive = false; // retain original history
        CampusEdge SaveSegment(CampusNode a, CampusNode b, bool? inheritedStairs = null)
        {
            if (a.Id > b.Id) (a, b) = (b, a);
            var edge = allEdges.FirstOrDefault(e => e.StartNodeId == a.Id && e.EndNodeId == b.Id);
            if (edge == null)
            {
                edge = new CampusEdge { StartNodeId = a.Id, EndNodeId = b.Id, StartNode = a, EndNode = b };
                allEdges.Add(edge); context.CampusEdges.Add(edge);
            }
            if (inheritedStairs.HasValue) edge.IsStairs = inheritedStairs.Value;
            else if (!edge.IsActive) edge.IsStairs = false;
            edge.IsActive = true;
            edge.DistanceMeters = DistanceMeters(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
            return edge;
        }
        foreach (var (edge, points) in splitEdges)
            foreach (var segment in Segments(points, edge.StartNode, edge.EndNode)) SaveSegment(segment.Start, segment.End, edge.IsStairs);
        var saved = newSegments.Select(s => SaveSegment(s.Start, s.End)).ToList();
        await context.SaveChangesAsync(ct);
        var network = await GetActiveAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        return network.Single(e => e.Id == saved[0].Id) with { NetworkEdges = network };
    }

    public async Task<CampusNetworkValidationDto> ValidateNetworkAsync(CancellationToken ct = default)
    {
        await using var transaction = context.Database.CurrentTransaction == null
            ? await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        var nodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id)
            .Select(n => new CampusPathNodeDto(n.Id, n.Latitude, n.Longitude)).ToListAsync(ct);
        var edges = await context.CampusEdges.AsNoTracking().Where(e => e.IsActive)
            .Select(e => new { e.Id, e.StartNodeId, e.EndNodeId }).ToListAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        var adjacency = nodes.ToDictionary(n => n.Id, _ => new List<(int Node, int Edge)>());
        var invalid = new List<int>();
        foreach (var edge in edges)
        {
            if (!adjacency.ContainsKey(edge.StartNodeId) || !adjacency.ContainsKey(edge.EndNodeId)) { invalid.Add(edge.Id); continue; }
            adjacency[edge.StartNodeId].Add((edge.EndNodeId, edge.Id));
            adjacency[edge.EndNodeId].Add((edge.StartNodeId, edge.Id));
        }
        var remaining = nodes.Select(n => n.Id).ToHashSet();
        var components = new List<CampusNetworkComponentDto>();
        while (remaining.Count > 0)
        {
            var visited = new HashSet<int>(); var edgeIds = new HashSet<int>(); var queue = new Queue<int>();
            var first = remaining.Min(); remaining.Remove(first); queue.Enqueue(first);
            while (queue.TryDequeue(out var id))
            {
                visited.Add(id);
                foreach (var next in adjacency[id]) { edgeIds.Add(next.Edge); if (remaining.Remove(next.Node)) queue.Enqueue(next.Node); }
            }
            components.Add(new(components.Count + 1, nodes.Where(n => visited.Contains(n.Id)).ToList(), edgeIds.Order().ToList()));
        }
        return new(nodes.Count, edges.Count, components, invalid.Order().ToList());
    }

    public async Task<bool> SetStairsAsync(int id, bool isStairs, CancellationToken ct = default)
    {
        await using var transaction = context.Database.CurrentTransaction == null ? await context.Database.BeginTransactionAsync(ct) : null;
        await LockAsync(ct);
        var edge = await context.CampusEdges.SingleOrDefaultAsync(e => e.Id == id && e.IsActive, ct);
        if (edge == null) return false;
        edge.IsStairs = isStairs;
        await context.SaveChangesAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        await using var transaction = context.Database.CurrentTransaction == null ? await context.Database.BeginTransactionAsync(ct) : null;
        await LockAsync(ct);
        var edge = await context.CampusEdges.SingleOrDefaultAsync(e => e.Id == id && e.IsActive, ct);
        if (edge == null) return false;
        edge.IsActive = false;
        await context.SaveChangesAsync(ct);
        if (transaction != null) await transaction.CommitAsync(ct);
        // Keep shared (and isolated) nodes for stable graph identities and reuse.
        return true;
    }

    // Serialize graph edits before proximity lookup, including concurrent admins.
    private Task LockAsync(CancellationToken ct) => context.Database.ExecuteSqlRawAsync(
        "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = 'UniSphere.CampusPaths', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 51000, 'Walking paths are busy. Please retry.', 1;", ct);

    private static void Validate(double? lat, double? lng)
    {
        if (lat == null || lng == null || !double.IsFinite(lat.Value) || !double.IsFinite(lng.Value) || Math.Abs(lat.Value) > 90 || Math.Abs(lng.Value) > 180)
            throw new ArgumentException("Select valid map coordinates for both endpoints.");
    }

    public static double DistanceMeters(double lat1, double lng1, double lat2, double lng2)
    {
        const double radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2 - lat1) * radians / 2), 2) + Math.Cos(lat1 * radians) * Math.Cos(lat2 * radians) * Math.Pow(Math.Sin((lng2 - lng1) * radians / 2), 2);
        return 6371000 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }
}
