using System.Globalization;

namespace UniSphere.Services;

public record GoogleMapsLinks(string DirectionsUrl, string LocationUrl)
{
    public static GoogleMapsLinks? FromCoordinates(double? latitude, double? longitude)
    {
        if (latitude is not (>= -90 and <= 90) || longitude is not (>= -180 and <= 180)) return null;
        var coordinates = Uri.EscapeDataString(latitude.Value.ToString("R", CultureInfo.InvariantCulture)
            + "," + longitude.Value.ToString("R", CultureInfo.InvariantCulture));
        // Omit origin so Google Maps can use the device location or ask for a starting point.
        return new($"https://www.google.com/maps/dir/?api=1&destination={coordinates}",
            $"https://www.google.com/maps/search/?api=1&query={coordinates}");
    }
}
