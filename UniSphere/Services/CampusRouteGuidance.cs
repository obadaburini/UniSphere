using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

// The campus router has no external Directions provider. Build steps on its selected
// saved edges, retaining their routed weights rather than measuring destination proximity.
public static class CampusRouteGuidance
{
    public static IReadOnlyList<CampusRouteStepDto> Create(IReadOnlyList<CampusPathNodeDto> points, IReadOnlyList<double> distances)
    {
        if (distances.Count != points.Count - 1 || distances.Any(d => !double.IsFinite(d) || d <= 0)) return [];
        var steps = new List<CampusRouteStepDto>();
        var headings = new[] { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
        double Bearing(CampusPathNodeDto a, CampusPathNodeDto b) =>
            (Math.Atan2((b.Longitude - a.Longitude) * Math.Cos((a.Latitude + b.Latitude) * Math.PI / 360), b.Latitude - a.Latitude) * 180 / Math.PI + 360) % 360;
        double start = 0, length = 0, previous = 0;
        var maneuver = "continue";
        var heading = "north";
        for (var i = 0; i < distances.Count; i++)
        {
            var bearing = Bearing(points[i], points[i + 1]);
            var change = (bearing - previous + 540) % 360 - 180;
            if (i == 0 || Math.Abs(change) >= 30)
            {
                if (i > 0) { steps.Add(new(start, length, maneuver, heading)); start += length; length = 0; }
                maneuver = i == 0 ? "continue" : Math.Abs(change) >= 160 ? "uturn" : change > 0 ? "right" : "left";
                heading = headings[(int)Math.Round(bearing / 45) % 8];
            }
            length += distances[i]; previous = bearing;
        }
        if (length > 0) steps.Add(new(start, length, maneuver, heading));
        return steps;
    }
}
