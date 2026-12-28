namespace UniSphere.Services;

public record GeographicPoint(double Latitude, double Longitude)
{
    public bool IsValid => double.IsFinite(Latitude) && double.IsFinite(Longitude) && Math.Abs(Latitude) <= 90 && Math.Abs(Longitude) <= 180;
}
public record OutdoorRouteResult(double DistanceMeters, double? DurationMinutes, IReadOnlyList<GeographicPoint> Points, string Label);
public interface IOutdoorRoutingService { Task<OutdoorRouteResult> RouteAsync(GeographicPoint start, GeographicPoint end, CancellationToken cancellationToken); }
// Preserved for future routing integrations. The Campus Finder does not display routes.
public class EstimatedOutdoorRoutingService : IOutdoorRoutingService
{
    public Task<OutdoorRouteResult> RouteAsync(GeographicPoint start, GeographicPoint end, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!start.IsValid || !end.IsValid) throw new ArgumentException("Invalid coordinates.");
        const double radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((end.Latitude - start.Latitude) * radians / 2), 2) + Math.Cos(start.Latitude * radians) * Math.Cos(end.Latitude * radians) * Math.Pow(Math.Sin((end.Longitude - start.Longitude) * radians / 2), 2);
        return Task.FromResult(new OutdoorRouteResult(6371000 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1))), null, new[] { start, end }, "Estimated straight-line distance; not a walking route"));
    }
}
