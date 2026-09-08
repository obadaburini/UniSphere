using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;
using UniSphere.Services;

namespace UniSphere.Controllers;

public class CampusController(ApplicationDbContext context) : Controller
{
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
            rooms = rooms.Where(r => r.RoomNumber.ToUpper().Contains(term) || r.Name.ToUpper().Contains(term)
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
        var building = await context.Buildings.AsNoTracking().Include(b => b.Floors.Where(f => f.IsActive).OrderBy(f => f.FloorNumber))
            .SingleOrDefaultAsync(b => b.Id == id && b.IsActive);
        if (building == null) return NotFound();
        return View(new BuildingDetailsViewModel { Building = building,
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
