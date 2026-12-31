using UniSphere.Models;

namespace UniSphere.ViewModels;

public sealed record StudentTransportation(
    IReadOnlyList<BusRoute> Routes,
    IReadOnlyList<BusTrip> Trips,
    IReadOnlyList<int> FavoriteRouteIds);
