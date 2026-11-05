using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;
using UniSphere.Services;

namespace UniSphere.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting(RequestProtection.Route)]
public sealed class CampusRoutingController(
    CampusRoutingService routing,
    SecurityOfficeNavigation securityOffice,
    IStringLocalizer<SharedResource> text) : Controller
{
    private string Text(string key) => text[key];

    [HttpGet]
    public async Task<IActionResult> Starts(CancellationToken ct) => Json(await routing.GetStartsAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Route(string? destination, double? latitude, double? longitude, int? startNodeId, CancellationToken ct, string? roomNumber = null)
    {
        if (!NavigatorRoomInput.TryParse(roomNumber, out _))
            return BadRequest(new { message = text[NavigatorRoomInput.InvalidMessage].Value });
        if (!ModelState.IsValid) return BadRequest(new { message = Text("Set My Location to provide valid current coordinates.") });
        try
        {
            if (SecurityOfficeNavigation.TryReportId(destination, out var reportId))
            {
                var office = await securityOffice.ResolveAsync(reportId, User, ct);
                if (office == null) return NotFound();
                if (office.WalkingTarget == null) return BadRequest(new { message = Text(SecurityOfficeNavigation.NoAccessMessage) });
                return Json(await routing.RouteToOfficeAsync(office.WalkingTarget, latitude, longitude, ct));
            }
            // Coordinates always take precedence, even if a testing node was also supplied.
            if (latitude.HasValue || longitude.HasValue)
                return Json(await routing.RouteFromLocationAsync(destination, latitude, longitude, ct, roomNumber));
            if (UniSphere.Constants.RoleNames.CanCampus(User))
            {
                var fallback = startNodeId ?? (await routing.GetStartsAsync(ct)).DefaultStartNodeId;
                if (fallback.HasValue) return Json(await routing.RouteAsync(destination, fallback.Value, ct, roomNumber));
            }
            return BadRequest(new { message = Text("Click Set My Location before calculating a campus walking route.") });
        }
        catch (ArgumentException error)
        {
            return BadRequest(new { message = error is RouteInputException input
                ? text[input.ResourceKey, input.Arguments].Value : text[error.Message].Value });
        }
    }
}
