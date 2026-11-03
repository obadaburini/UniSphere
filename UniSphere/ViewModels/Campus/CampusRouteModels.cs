namespace UniSphere.ViewModels.Campus;

public sealed record CampusRouteDto(string DestinationKey, string DestinationName, int StartNodeId,
    int DestinationNodeId, IReadOnlyList<CampusPathNodeDto> Points, IReadOnlyList<int> EdgeIds,
    double TotalDistanceMeters, double DestinationOffsetMeters, double StartOffsetMeters = 0)
{
    public int? CanonicalBuildingId { get; init; }
    public string? RequestedSectionCode { get; init; }
    public int? RoomNumber { get; init; }
    public int? DestinationEntranceId { get; init; }
    public string? OfficeAccessMessage { get; init; }
    public bool HasVerifiedOfficeConnector { get; init; }
    public IReadOnlyList<double> SegmentDistancesMeters { get; init; } = [];
    public IReadOnlyList<CampusRouteStepDto> Steps { get; init; } = [];
    public double DurationSeconds => TotalDistanceMeters / 1.4;
    public string GuidanceSource => "saved-campus-walking-graph";
    public bool IncludesStairs { get; init; }
    public bool IsProjectedStart { get; init; }
    public CampusRouteDto? StepFreeRoute { get; init; }
    public bool StepFreeAvailable { get; init; }
}
public sealed record CampusRouteStepDto(double StartDistanceMeters, double DistanceMeters, string Maneuver, string Heading);
public sealed record CampusRouteStartsDto(IReadOnlyList<CampusPathNodeDto> Nodes, int? DefaultStartNodeId);
