using Microsoft.Extensions.Options;

namespace UniSphere.Services;

public class ApplicationFeatureOptions { public bool TransportationEnabled { get; set; } }
public class TransportationFeatureMiddleware(RequestDelegate next)
{
    public static bool IsTransportationController(string? controller) => new[] { "Buses", "BusRoutes", "Stations", "Trips", "Drivers" }.Contains(controller, StringComparer.OrdinalIgnoreCase);
    public async Task InvokeAsync(HttpContext context, IOptionsSnapshot<ApplicationFeatureOptions> features)
    {
        if (!features.Value.TransportationEnabled && IsTransportationController(context.Request.RouteValues["controller"]?.ToString()))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next(context);
    }
}
