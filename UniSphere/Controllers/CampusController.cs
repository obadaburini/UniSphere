using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;
using UniSphere.Services;

namespace UniSphere.Controllers;

public class CampusController(ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> FindRoom(string? code, string? roomNumber, CancellationToken cancellationToken)
    {
        ViewData["Code"] = code; ViewData["RoomNumber"] = roomNumber;
        ViewData["CodeBuildings"] = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking().Where(b=>b.IsActive)).OrderBy(b=>b.Name).ToListAsync(cancellationToken);
        var submitted = roomNumber != null || (HttpContext?.Request.Query.ContainsKey("roomNumber") ?? false);
        var result = !submitted ? new RoomFinderResult() : await new RoomFinderService(context).FindAsync(code,roomNumber,cancellationToken);
        return View(result);
    }
    public IActionResult Map(string? destination, bool walkingRoute = false) { ViewData["Destination"] = destination; ViewData["WalkingRoute"] = walkingRoute; return View(); }
    public IActionResult Reference() => View();
    public async Task<IActionResult> Directory([FromServices] CampusDirectory directory, string? search, string? category, int page = 1, CancellationToken cancellationToken = default)
    {
        ViewData["Search"] = search; ViewData["Category"] = category; ViewData["Page"] = Math.Clamp(page,1,1000);
        return View(await directory.SearchAsync(search, category, page, 24, cancellationToken, includeRooms: false));
    }
    [HttpGet]
    public async Task<IActionResult> Suggestions([FromServices] CampusDirectory directory, string? search, CancellationToken cancellationToken, bool buildingsOnly = false)
        => Json(await directory.SearchAsync(search, null, 1, 10, cancellationToken, includeRooms: !buildingsOnly));
    [HttpGet]
    public async Task<IActionResult> Markers(CancellationToken cancellationToken)
    {
        var buildings = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking()).Where(b => b.IsActive && b.Latitude != null && b.Longitude != null).OrderBy(b => b.Id).Take(500).ToListAsync(cancellationToken);
        return Json(buildings.Select(CampusDirectory.FromBuilding));
    }
    [HttpGet]
    public async Task<IActionResult> Destination(string key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(key)) return NotFound();
        if (key.StartsWith("room-") && int.TryParse(key[5..], out var roomId)) {
            var room = await context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
                .SingleOrDefaultAsync(r => r.Id == roomId && r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive, cancellationToken);
            return room == null ? NotFound() : Json(new CampusDestination(key,room.Floor.BuildingId,room.RoomNumber + " · " + room.Name,room.Floor.Building.Code,"Room",room.Floor.Building.Name + " · " + room.Floor.Name,room.Floor.Building.Latitude,room.Floor.Building.Longitude,"/Campus/Location/" + room.Id));
        }
        if (key.StartsWith("reference-")) {
            var r = CampusDirectory.References.FirstOrDefault(r => "reference-" + r.Key == key);
            return r == null ? NotFound() : Json(new CampusDestination(key,null,r.Name,r.Code,r.Category,r.Services,null,null,"/Campus/Reference"));
        }
        if (key.StartsWith("building-") && int.TryParse(key[9..], out var id)) {
            var b = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking()).SingleOrDefaultAsync(b => b.Id == id && b.IsActive,cancellationToken);
            return b == null ? NotFound() : Json(CampusDirectory.FromBuilding(b));
        }
        return NotFound();
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OutdoorRoute(int buildingId, double latitude, double longitude, [FromServices] IOutdoorRoutingService routing, CancellationToken cancellationToken)
    {
        var start = new GeographicPoint(latitude,longitude);
        if (!ModelState.IsValid || !Request.HasFormContentType || !Request.Form.ContainsKey("latitude") || !Request.Form.ContainsKey("longitude") || !start.IsValid) return BadRequest(new { message = "Choose a valid starting point." });
        var b = await context.Buildings.AsNoTracking().SingleOrDefaultAsync(b => b.Id == buildingId && b.IsActive,cancellationToken);
        if (b?.Latitude == null || b.Longitude == null) return BadRequest(new { message = "This location has not been positioned on the campus map yet." });
        return Json(await routing.RouteAsync(start,new(b.Latitude.Value,b.Longitude.Value),cancellationToken));
    }

    public async Task<IActionResult> Index(string? search, int? buildingId, int page = 1)
    {
        page = Math.Clamp(page, 1, 100000);
        search = search?.Trim();
        var invalidSearch = search?.Length > 150;
        var rooms = context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
            .Where(r => r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive);
        if (buildingId.HasValue) rooms = rooms.Where(r => r.Floor.BuildingId == buildingId);
        if (invalidSearch) rooms = rooms.Where(r => false);
        else if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            var types = Enum.GetValues<RoomType>().Where(t => CampusLabels.RoomTypeName(t).ToUpperInvariant().Contains(term)
                || (term.Length >= 3 && ("FACILITY".Contains(term) || "FACILITIES".Contains(term)) && t is RoomType.Library or RoomType.Cafeteria or RoomType.Clinic or RoomType.Restroom or RoomType.PrayerRoom or RoomType.Other)).ToArray();
            var matchingIds = CampusDirectory.ApplySearch(context.Buildings.Where(b => b.IsActive),term).Select(b => b.Id);
            rooms = rooms.Where(r => matchingIds.Contains(r.Floor.BuildingId) || r.RoomNumber.ToUpper().Contains(term) || r.Name.ToUpper().Contains(term)
                || r.Floor.Name.ToUpper().Contains(term) || r.Floor.Building.Name.ToUpper().Contains(term) || r.Floor.Building.Code.ToUpper().Contains(term) || types.Contains(r.RoomType));
        }
        var results = await rooms.OrderBy(r => r.Floor.Building.Name).ThenBy(r => r.Floor.FloorNumber).ThenBy(r => r.RoomNumber).ThenBy(r => r.Id).Skip((page - 1) * 24).Take(25).ToListAsync();
        var matchingBuildings = new List<Building>();
        if (!invalidSearch && !string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToUpperInvariant();
            matchingBuildings = await context.Buildings.AsNoTracking()
                .Where(b => b.IsActive && (!buildingId.HasValue || b.Id == buildingId) && (b.Name.ToUpper().Contains(term) || b.Code.ToUpper().Contains(term)))
                .OrderBy(b => b.Name).Take(24).ToListAsync();
        }
        return View(new CampusSearchViewModel { Search = invalidSearch ? search![..150] : search, SearchMessage = invalidSearch ? "Keep your search to 150 characters or fewer." : null,
            MatchingBuildings = matchingBuildings, BuildingId = buildingId, Page = page, HasMore = results.Count > 24, Rooms = results.Take(24).ToList(), Buildings = await context.Buildings.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync() });
    }

    public async Task<IActionResult> Building(int id)
    {
        var building = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking()).Include(b => b.Floors.Where(f => f.IsActive).OrderBy(f => f.FloorNumber))
            .SingleOrDefaultAsync(b => b.Id == id && b.IsActive);
        if (building == null) return NotFound();
        return View(new BuildingDetailsViewModel { Building = building,
            AvailableFacilities = await context.Rooms.AsNoTracking().Where(r => r.Floor.BuildingId == id && r.IsActive && r.Floor.IsActive
                && (r.RoomType == RoomType.Library || r.RoomType == RoomType.Cafeteria || r.RoomType == RoomType.Clinic || r.RoomType == RoomType.PrayerRoom || r.RoomType == RoomType.Restroom))
                .Select(r => r.RoomType).Distinct().ToListAsync(),
            ActiveRoomCount = await context.Rooms.CountAsync(r => r.Floor.BuildingId == id && r.IsActive && r.Floor.IsActive) });
    }

    public async Task<IActionResult> Location(int id)
    {
        var room = await context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
            .SingleOrDefaultAsync(r => r.Id == id && r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive);
        return room == null ? NotFound() : View(new RoomDetailsViewModel { Room = room,
            NavigationNodeId = await context.NavigationNodes.Where(n => n.RoomId == id && n.FloorId == room.FloorId).OrderBy(n => n.Id).Select(n => (int?)n.Id).FirstOrDefaultAsync() });
    }

    public async Task<IActionResult> Floor(int id, [FromServices] CampusPlanService plans, int? nodeId = null)
    {
        var floor = await context.Floors.AsNoTracking().Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == id && f.IsActive && f.Building.IsActive);
        if (floor == null) return NotFound();
        return View(new FloorDetailsViewModel { Floor = floor, Plan = await plans.LoadAsync(floor, nodeId), Rooms = await context.Rooms.AsNoTracking().Where(r => r.FloorId == id && r.IsActive).OrderBy(r => r.RoomNumber).ToListAsync() });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RoutePreview(FloorRouteRequest request, [FromServices] ICampusNavigationService navigation, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Choose a valid floor, starting point, and destination." });
        if (!await context.Floors.AnyAsync(f => f.Id == request.FloorId && f.IsActive && f.Building.IsActive, cancellationToken)) return NotFound();
        var endpoints = await context.NavigationNodes.AsNoTracking()
            .Where(n => n.FloorId == request.FloorId && (n.Id == request.StartNodeId || n.Id == request.DestinationNodeId) && (n.Room == null || n.Room.IsActive))
            .Select(n => new { n.Id, n.NodeType }).ToListAsync(cancellationToken);
        var start = endpoints.FirstOrDefault(n => n.Id == request.StartNodeId);
        var destination = endpoints.FirstOrDefault(n => n.Id == request.DestinationNodeId);
        if (start == null || destination == null || destination.NodeType != NodeType.Room || start.NodeType is NodeType.Hallway or NodeType.Exit)
            return BadRequest(new { message = "Choose a starting point and a room destination on this floor." });
        var path = await navigation.FindFloorPathAsync(request.FloorId, request.StartNodeId, request.DestinationNodeId, request.Accessible, cancellationToken);
        return Json(new
        {
            success = path.Count > 0,
            message = path.Count > 0 ? "Route found. Follow the highlighted points." : request.Accessible
                ? "No accessible route is currently available between these locations." : "No route is currently available between these locations.",
            nodes = path.Select(n => new { id = n.Id, name = n.Name, x = n.X, y = n.Y })
        });
    }
}
