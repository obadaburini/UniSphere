namespace UniSphere.Services;

// Local metric projection for campus-scale segments. Stored lengths remain geodesic.
internal sealed class CampusPathGeometry(double latitude, double longitude)
{
    private const double MetersPerDegree = 6371000 * Math.PI / 180;
    private readonly double longitudeScale = MetersPerDegree * Math.Max(1e-8, Math.Cos(latitude * Math.PI / 180));
    internal readonly record struct Point(double X, double Y)
    {
        public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
        public static Point operator +(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);
        public static Point operator *(Point a, double t) => new(a.X * t, a.Y * t);
        public double LengthSquared => X * X + Y * Y;
    }
    internal Point Project(double lat, double lng) => new((lng - longitude) * longitudeScale, (lat - latitude) * MetersPerDegree);
    internal (double Latitude, double Longitude) Coordinates(Point p) => (latitude + p.Y / MetersPerDegree, longitude + p.X / longitudeScale);
    internal static double Parameter(Point p, Point a, Point b) => (b - a).LengthSquared == 0 ? 0 : ((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / (b - a).LengthSquared;
    internal static Point Closest(Point p, Point a, Point b) => a + (b - a) * Math.Clamp(Parameter(p, a, b), 0, 1);
    internal static bool OnSegment(Point p, Point a, Point b) => (Closest(p, a, b) - p).LengthSquared <= .0001; // 1 cm numerical tolerance
    private static double Cross(Point a, Point b) => a.X * b.Y - a.Y * b.X;
    internal static IEnumerable<Point> Intersections(Point a, Point b, Point c, Point d)
    {
        var r = b - a; var s = d - c; var denominator = Cross(r, s);
        if (Math.Abs(denominator) > 1e-12 * Math.Sqrt(r.LengthSquared * s.LengthSquared))
        {
            var t = Cross(c - a, s) / denominator; var u = Cross(c - a, r) / denominator;
            if (t >= -1e-10 && t <= 1 + 1e-10 && u >= -1e-10 && u <= 1 + 1e-10)
                yield return a + r * Math.Clamp(t, 0, 1);
        }
        else
        {
            // Collinear overlap is divided at endpoints; canonical pairs prevent duplicates.
            foreach (var p in new[] { a, b, c, d })
                if (OnSegment(p, a, b) && OnSegment(p, c, d)) yield return p;
        }
    }
}
