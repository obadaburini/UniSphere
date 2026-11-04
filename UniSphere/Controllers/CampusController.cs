using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;
using UniSphere.Services;
using Microsoft.Extensions.Localization;

namespace UniSphere.Controllers;

[EnableRateLimiting(RequestProtection.Read)]
public class CampusController(ApplicationDbContext context) : Controller
{
    public IActionResult FindRoom(string? code, string? roomNumber) => RedirectToAction(nameof(Map), new { code, roomNumber });
    public IActionResult Map(int? buildingId, string? destination, string? code, string? roomNumber, bool walkingRoute = false)
    {
        if (buildingId.HasValue)
        {
            var building = context.Buildings.AsNoTracking().SingleOrDefault(b => b.Id == buildingId.Value);
            if (building != null && CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
                return RedirectToAction(nameof(Map), new { buildingId = canonicalId, destination, code, roomNumber, walkingRoute });
        }
        // Existing links supply the section separately as ?code=B&roomNumber=205.
        if (!string.IsNullOrWhiteSpace(code) && (string.IsNullOrWhiteSpace(roomNumber) || NavigatorRoomNumber.TryParse(roomNumber, out _)))
            roomNumber = code.Trim() + roomNumber?.Trim();
        if (!NavigatorRoomInput.TryParse(roomNumber, out var input))
        {
            ModelState.AddModelError("roomNumber", HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>()[NavigatorRoomInput.InvalidMessage]);
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        ViewData["Destination"] = buildingId.HasValue ? "building-" + buildingId : destination;
        ViewData["Code"] = code;
        ViewData["RoomNumber"] = roomNumber;
        return View();
    }
    [HttpGet]
    public IActionResult RoomGuidance(string? roomNumber, [FromServices] IStringLocalizer<SharedResource> text)
        => NavigatorRoomInput.TryParse(roomNumber, out var input) && input.RoomNumber is int number
            ? Json(new { roomNumber = number, sectionCode = input.SectionCode, floor = new NavigatorRoomNumber(number).FloorIndex, label = text[new NavigatorRoomNumber(number).FloorLabel].Value })
            : BadRequest(new { message = text[NavigatorRoomInput.InvalidMessage].Value });
    public IActionResult Reference() => View();
    public async Task<IActionResult> Directory([FromServices] CampusDirectory directory, string? search, string? category, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewData["Search"] = search; ViewData["Category"] = category; ViewData["Page"] = Math.Clamp(page,1,1000);
        return View(await directory.SearchAsync(search, category, page, 24, cancellationToken));
    }
    [HttpGet]
    public async Task<IActionResult> Suggestions([FromServices] CampusDirectory directory, string? search, CancellationToken cancellationToken)
        => Json(await directory.SearchAsync(search, null, 1, 10, cancellationToken));
    [HttpGet]
    public async Task<IActionResult> Markers(CancellationToken cancellationToken)
    {
        var text = HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
        return Json((await new CampusDirectory(context).PhysicalAsync(cancellationToken)).Select(b => b.Localize(text)));
    }
    [HttpGet]
    public async Task<IActionResult> Destination(string key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(key)) return NotFound();
        if (SecurityOfficeNavigation.TryReportId(key, out var reportId))
        {
            var office = await HttpContext.RequestServices.GetRequiredService<SecurityOfficeNavigation>().ResolveAsync(reportId, User, cancellationToken);
            return office == null ? NotFound() : Json(new { office.Key, office.Name, office.Code, office.Latitude, office.Longitude,
                office.RoomCode, office.Faculty, office.IsSecurityOffice, office.IconClass, office.AccessMessage,
                HasWalkingAccess = office.WalkingTarget != null });
        }
        if (key.StartsWith("reference-")) {
            var r = CampusDirectory.References.FirstOrDefault(r => "reference-" + r.Key == key);
            return r == null ? NotFound() : Json(new CampusDestination(key,null,r.Name,r.Code,r.Category,r.Services,null,null,"/Campus/Reference"));
        }
        if (key.StartsWith("building-") && int.TryParse(key[9..], out var id)) {
            var b = await new CampusDirectory(context).PhysicalDestinationAsync(id, cancellationToken);
            return b == null ? NotFound() : Json(b.Localize(HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>()));
        }
        return NotFound();
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting(RequestProtection.Route)]
    public async Task<IActionResult> OutdoorRoute(int buildingId, double latitude, double longitude, [FromServices] IOutdoorRoutingService routing, CancellationToken cancellationToken)
    {
        var start = new GeographicPoint(latitude,longitude);
        if (!ModelState.IsValid || !Request.HasFormContentType || !Request.Form.ContainsKey("latitude") || !Request.Form.ContainsKey("longitude") || !start.IsValid) return BadRequest(new { message = Text("Choose a valid starting point.") });
        var b = await new CampusDirectory(context).PhysicalDestinationAsync(buildingId, cancellationToken);
        if (b?.Latitude == null || b.Longitude == null) return BadRequest(new { message = Text("This location has not been positioned on the campus map yet.") });
        return Json(await routing.RouteAsync(start,new(b.Latitude.Value,b.Longitude.Value),cancellationToken));
    }

    private string Text(string key) => HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>()[key];

    public Task<IActionResult> Index(string? search, int? buildingId, int page = 1) => Task.FromResult<IActionResult>(buildingId.HasValue ? RedirectToAction(nameof(Map), new { buildingId }) : RedirectToAction(nameof(Directory), new { search, page }));

    public async Task<IActionResult> Building(int id)
    {
        var building = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking()).SingleOrDefaultAsync(b => b.Id == id);
        if (building != null && CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            return RedirectToAction(nameof(Building), new { id = canonicalId });
        if (building?.IsActive == false) return NotFound();
        return building == null ? NotFound() : View(new BuildingDetailsViewModel { Building = building });
    }
}
