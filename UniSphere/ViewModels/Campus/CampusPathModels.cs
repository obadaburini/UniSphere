using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Campus;

public sealed class CreateCampusSegment
{
    [Required, Range(-90, 90)] public double? StartLatitude { get; set; }
    [Required, Range(-180, 180)] public double? StartLongitude { get; set; }
    [Required, Range(-90, 90)] public double? EndLatitude { get; set; }
    [Required, Range(-180, 180)] public double? EndLongitude { get; set; }
}

public sealed record CampusPathNodeDto(int Id, double Latitude, double Longitude);
public sealed record CampusPathEdgeDto(int Id, CampusPathNodeDto Start, CampusPathNodeDto End, double DistanceMeters)
{
    // Save returns the complete post-split graph so clients discard replaced edges.
    public IReadOnlyList<CampusPathEdgeDto>? NetworkEdges { get; init; }
}
public sealed record CampusNetworkComponentDto(int Id, IReadOnlyList<CampusPathNodeDto> Nodes, IReadOnlyList<int> EdgeIds);
public sealed record CampusNetworkValidationDto(int ActiveNodeCount, int ActiveEdgeCount,
    IReadOnlyList<CampusNetworkComponentDto> Components, IReadOnlyList<int> InactiveEndpointEdgeIds)
{
    public bool IsFullyConnected => Components.Count == 1 && InactiveEndpointEdgeIds.Count == 0;
}
