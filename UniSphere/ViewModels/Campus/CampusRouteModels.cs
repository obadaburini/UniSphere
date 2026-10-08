namespace UniSphere.ViewModels.Campus;

public sealed record CampusRouteDto(string DestinationKey, string DestinationName, int StartNodeId,
    int DestinationNodeId, IReadOnlyList<CampusPathNodeDto> Points, IReadOnlyList<int> EdgeIds,
    double TotalDistanceMeters, double DestinationOffsetMeters, double StartOffsetMeters = 0)
{
    public bool IncludesStairs { get; init; }
    public CampusRouteDto? StepFreeRoute { get; init; }
    public bool StepFreeAvailable { get; init; }
}
public sealed record CampusRouteStartsDto(IReadOnlyList<CampusPathNodeDto> Nodes, int? DefaultStartNodeId);
