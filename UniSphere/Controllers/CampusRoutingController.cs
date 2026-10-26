using Microsoft.AspNetCore.Mvc;
using UniSphere.Services;

namespace UniSphere.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CampusRoutingController(CampusRoutingService routing) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Starts(CancellationToken ct) => Json(await routing.GetStartsAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Route(string? destination, double? latitude, double? longitude, int? startNodeId, CancellationToken ct, string? roomNumber = null)
    {
        if (!NavigatorRoomInput.TryParse(roomNumber, out _))
            return BadRequest(new { message = HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[NavigatorRoomInput.InvalidMessage].Value });
        if (!ModelState.IsValid) return BadRequest(new { message = "Set My Location to provide valid current coordinates." });
        try
        {
            // Coordinates always take precedence, even if a testing node was also supplied.
            if (latitude.HasValue || longitude.HasValue)
                return Json(await routing.RouteFromLocationAsync(destination, latitude, longitude, ct, roomNumber));
            if (UniSphere.Constants.RoleNames.CanCampus(User))
            {
                var fallback = startNodeId ?? (await routing.GetStartsAsync(ct)).DefaultStartNodeId;
                if (fallback.HasValue) return Json(await routing.RouteAsync(destination, fallback.Value, ct, roomNumber));
            }
            return BadRequest(new { message = "Click Set My Location before calculating a campus walking route." });
        }
        catch (ArgumentException error) { return BadRequest(new { message = HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[error.Message].Value }); }
    }
}
