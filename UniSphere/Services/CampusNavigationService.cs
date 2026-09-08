using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

public interface ICampusNavigationService
{
    Task<IReadOnlyList<NavigationNode>> FindShortestPathAsync(int startNodeId, int destinationNodeId, bool accessible = false, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NavigationNode>> FindFloorPathAsync(int floorId, int startNodeId, int destinationNodeId, bool accessible = false, CancellationToken cancellationToken = default);
}

public class CampusNavigationService(ApplicationDbContext context) : ICampusNavigationService
{
    // Limit preview queries to one floor, so a shortcut through another floor cannot be drawn on this image.
    public async Task<IReadOnlyList<NavigationNode>> FindFloorPathAsync(int floorId, int startNodeId, int destinationNodeId, bool accessible = false, CancellationToken cancellationToken = default)
    {
        var nodes = await context.NavigationNodes.AsNoTracking()
            .Where(n => n.FloorId == floorId && n.Floor.IsActive && n.Floor.Building.IsActive && (n.Room == null || n.Room.IsActive))
            .ToListAsync(cancellationToken);
        var edges = await context.NavigationEdges.AsNoTracking()
            .Where(e => e.FromNode.FloorId == floorId && e.ToNode.FloorId == floorId && (!accessible || e.IsAccessible))
            .ToListAsync(cancellationToken);
        return FindShortestPath(nodes, edges, startNodeId, destinationNodeId, accessible);
    }
    public async Task<IReadOnlyList<NavigationNode>> FindShortestPathAsync(int startNodeId, int destinationNodeId, bool accessible = false, CancellationToken cancellationToken = default)
    {
        var nodes = await context.NavigationNodes.AsNoTracking()
            .Where(n => n.Floor.IsActive && n.Floor.Building.IsActive && (n.Room == null || n.Room.IsActive))
            .ToListAsync(cancellationToken);
        var edges = await context.NavigationEdges.AsNoTracking().Where(e => !accessible || e.IsAccessible).ToListAsync(cancellationToken);
        return FindShortestPath(nodes, edges, startNodeId, destinationNodeId, accessible);
    }

    // Directed graph. Store a reverse edge for a two-way corridor.
    // Missing endpoints or unreachable destinations return an empty path.
    public static IReadOnlyList<NavigationNode> FindShortestPath(IEnumerable<NavigationNode> nodes, IEnumerable<NavigationEdge> edges, int startNodeId, int destinationNodeId, bool accessible = false)
    {
        var byId = nodes.ToDictionary(n => n.Id);
        if (!byId.ContainsKey(startNodeId) || !byId.ContainsKey(destinationNodeId)) return Array.Empty<NavigationNode>();
        var adjacency = edges.Where(e => (!accessible || e.IsAccessible) && byId.ContainsKey(e.FromNodeId) && byId.ContainsKey(e.ToNodeId)).ToLookup(e => e.FromNodeId);
        if (adjacency.SelectMany(g => g).Any(e => !double.IsFinite(e.Distance) || e.Distance < 0))
            throw new ArgumentException("Route distances must be finite and non-negative.", nameof(edges));
        var distances = new Dictionary<int, double> { [startNodeId] = 0 };
        var previous = new Dictionary<int, int>();
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(startNodeId, 0);
        while (queue.TryDequeue(out var current, out var distance))
        {
            if (distance > distances[current]) continue;
            if (current == destinationNodeId)
            {
                var path = new List<NavigationNode> { byId[current] };
                while (previous.TryGetValue(current, out var parent)) { current = parent; path.Add(byId[current]); }
                path.Reverse();
                return path;
            }
            foreach (var edge in adjacency[current])
            {
                var candidate = distance + edge.Distance;
                if (candidate < distances.GetValueOrDefault(edge.ToNodeId, double.PositiveInfinity))
                {
                    distances[edge.ToNodeId] = candidate;
                    previous[edge.ToNodeId] = current;
                    queue.Enqueue(edge.ToNodeId, candidate);
                }
            }
        }
        return Array.Empty<NavigationNode>();
    }
}
