using System.Globalization;
using UniSphere.Services;

internal static class GoogleMapsChecks
{
    public static Task RunAsync()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var links = GoogleMapsLinks.FromCoordinates(32.0592, 36.1565)!;
            if (!links.DirectionsUrl.Contains("destination=32.0592%2C36.1565") ||
                !links.LocationUrl.Contains("query=32.0592%2C36.1565"))
                throw new InvalidOperationException("Google Maps must preserve invariant destination coordinates.");
            foreach (var latitude in new double?[] { null, double.NaN, double.PositiveInfinity, 91 })
                if (GoogleMapsLinks.FromCoordinates(latitude, 36) != null)
                    throw new InvalidOperationException("Invalid coordinates must not produce Google Maps links.");
            Console.WriteLine("PASS: Google Maps links preserve coordinates and reject invalid locations.");
        }
        finally { CultureInfo.CurrentCulture = previous; }
        return Task.CompletedTask;
    }
}
