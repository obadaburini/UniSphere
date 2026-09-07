using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Controllers;

public class CampusController(ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> Index(string? search, int? buildingId, int page = 1)
    {
        page = Math.Clamp(page, 1, 100000);
        var rooms = context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
            .Where(r => r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive);
        if (buildingId.HasValue) rooms = rooms.Where(r => r.Floor.BuildingId == buildingId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            var types = Enum.GetValues<RoomType>().Where(t => CampusLabels.RoomTypeName(t).ToUpperInvariant().Contains(term)
                || (term == "FACILITY" && t is RoomType.Library or RoomType.Cafeteria or RoomType.Clinic or RoomType.Restroom or RoomType.PrayerRoom or RoomType.Other)).ToArray();
            rooms = rooms.Where(r => r.RoomNumber.ToUpper().Contains(term) || r.Name.ToUpper().Contains(term)
                || r.Floor.Building.Name.ToUpper().Contains(term) || r.Floor.Building.Code.ToUpper().Contains(term) || types.Contains(r.RoomType));
        }
        var results = await rooms.OrderBy(r => r.Floor.Building.Name).ThenBy(r => r.Floor.FloorNumber).ThenBy(r => r.RoomNumber).ThenBy(r => r.Id).Skip((page - 1) * 24).Take(25).ToListAsync();
        return View(new CampusSearchViewModel { Search = search, BuildingId = buildingId, Page = page, HasMore = results.Count > 24, Rooms = results.Take(24).ToList(), Buildings = await context.Buildings.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync() });
    }

    public async Task<IActionResult> Location(int id)
    {
        var room = await context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
            .SingleOrDefaultAsync(r => r.Id == id && r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive);
        return room == null ? NotFound() : View(new RoomDetailsViewModel { Room = room });
    }

    public async Task<IActionResult> Floor(int id)
    {
        var floor = await context.Floors.AsNoTracking().Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == id && f.IsActive && f.Building.IsActive);
        if (floor == null) return NotFound();
        return View(new FloorDetailsViewModel { Floor = floor, Rooms = await context.Rooms.AsNoTracking().Where(r => r.FloorId == id && r.IsActive).OrderBy(r => r.RoomNumber).ToListAsync() });
    }
}
