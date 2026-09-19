using System.Globalization;

namespace UniSphere.Services;

public sealed record GoogleMapsLinks(
    string DirectionsUrl,
    string SearchUrl,
    string LocationUrl)
{
    public static GoogleMapsLinks? FromCoordinates(double? latitude, double? longitude)
    {
        if (!latitude.HasValue || !longitude.HasValue)
            return null;

        if (double.IsNaN(latitude.Value) ||
            double.IsNaN(longitude.Value) ||
            double.IsInfinity(latitude.Value) ||
            double.IsInfinity(longitude.Value))
            return null;

        if (latitude.Value is < -90 or > 90 ||
            longitude.Value is < -180 or > 180)
            return null;

        var coordinates =
            $"{latitude.Value.ToString(CultureInfo.InvariantCulture)}," +
            $"{longitude.Value.ToString(CultureInfo.InvariantCulture)}";

        var encodedCoordinates = Uri.EscapeDataString(coordinates);

        var directionsUrl =
            $"https://www.google.com/maps/dir/?api=1&destination={encodedCoordinates}";

        var searchUrl =
            $"https://www.google.com/maps/search/?api=1&query={encodedCoordinates}";

        var locationUrl =
            $"https://www.google.com/maps/search/?api=1&query={encodedCoordinates}";

        return new GoogleMapsLinks(
            directionsUrl,
            searchUrl,
            locationUrl
        );
    }
}