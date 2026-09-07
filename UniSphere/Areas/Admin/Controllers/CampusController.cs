using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
[AutoValidateAntiforgeryToken]
public class CampusController(ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> Index() => View(new CampusManagementViewModel
    {
        Buildings = await context.Buildings.AsNoTracking().OrderBy(b => b.Name).ToListAsync()
    });

    public async Task<IActionResult> BuildingDetails(int id)
    {
        var building = await context.Buildings.AsNoTracking().Include(b => b.Floors.OrderBy(f => f.FloorNumber)).SingleOrDefaultAsync(b => b.Id == id);
        return building == null ? NotFound() : View(new BuildingDetailsViewModel { Building = building });
    }

    public IActionResult CreateBuilding() => View("BuildingForm", new BuildingFormViewModel());

    [HttpPost]
    public async Task<IActionResult> CreateBuilding(BuildingFormViewModel model)
    {
        model.Code = (model.Code?.Trim() ?? ""); model.Name = (model.Name?.Trim() ?? "");
        await ValidateBuilding(model);
        if (!ModelState.IsValid) return View("BuildingForm", model);
        var building = new Building();
        Apply(model, building);
        context.Buildings.Add(building);
        if (!await SaveAsync()) return View("BuildingForm", model);
        return RedirectToAction(nameof(BuildingDetails), new { id = building.Id });
    }

    public async Task<IActionResult> EditBuilding(int id)
    {
        var b = await context.Buildings.FindAsync(id);
        return b == null ? NotFound() : View("BuildingForm", new BuildingFormViewModel { Id = b.Id, Name = b.Name, Code = b.Code, Description = b.Description, Latitude = b.Latitude, Longitude = b.Longitude, ImagePath = b.ImagePath, IsActive = b.IsActive });
    }

    [HttpPost]
    public async Task<IActionResult> EditBuilding(int id, BuildingFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var building = await context.Buildings.FindAsync(id);
        if (building == null) return NotFound();
        model.Code = (model.Code?.Trim() ?? ""); model.Name = (model.Name?.Trim() ?? "");
        await ValidateBuilding(model);
        if (!ModelState.IsValid) return View("BuildingForm", model);
        Apply(model, building);
        if (!await SaveAsync()) return View("BuildingForm", model);
        return RedirectToAction(nameof(BuildingDetails), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetBuildingActive(int id, bool isActive)
    {
        var building = await context.Buildings.FindAsync(id);
        if (building == null) return NotFound();
        building.IsActive = isActive;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(BuildingDetails), new { id });
    }

    public async Task<IActionResult> FloorDetails(int id, string? search)
    {
        var floor = await context.Floors.AsNoTracking().Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == id);
        if (floor == null) return NotFound();
        var rooms = context.Rooms.AsNoTracking().Where(r => r.FloorId == id);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToUpperInvariant();
            rooms = rooms.Where(r => r.RoomNumber.ToUpper().Contains(term) || r.Name.ToUpper().Contains(term));
        }
        return View(new FloorDetailsViewModel { Floor = floor, Search = search, Rooms = await rooms.OrderBy(r => r.RoomNumber).ToListAsync() });
    }

    public async Task<IActionResult> CreateFloor(int buildingId)
    {
        var building = await context.Buildings.FindAsync(buildingId);
        return building == null ? NotFound() : View("FloorForm", new FloorFormViewModel { BuildingId = buildingId, BuildingName = building.Name });
    }

    [HttpPost]
    public async Task<IActionResult> CreateFloor(FloorFormViewModel model)
    {
        if (!await ValidateFloor(model)) return NotFound();
        if (!ModelState.IsValid) return View("FloorForm", model);
        var floor = new Floor { BuildingId = model.BuildingId };
        Apply(model, floor);
        context.Floors.Add(floor);
        if (!await SaveAsync()) return View("FloorForm", model);
        return RedirectToAction(nameof(FloorDetails), new { id = floor.Id });
    }

    public async Task<IActionResult> EditFloor(int id)
    {
        var f = await context.Floors.Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == id);
        return f == null ? NotFound() : View("FloorForm", new FloorFormViewModel { Id = f.Id, BuildingId = f.BuildingId, BuildingName = f.Building.Name, FloorNumber = f.FloorNumber, Name = f.Name, FloorPlanImagePath = f.FloorPlanImagePath, IsActive = f.IsActive });
    }

    [HttpPost]
    public async Task<IActionResult> EditFloor(int id, FloorFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var floor = await context.Floors.FindAsync(id);
        if (floor == null) return NotFound();
        if (floor.BuildingId != model.BuildingId) return BadRequest();
        if (!await ValidateFloor(model)) return NotFound();
        if (!ModelState.IsValid) return View("FloorForm", model);
        Apply(model, floor);
        if (!await SaveAsync()) return View("FloorForm", model);
        return RedirectToAction(nameof(FloorDetails), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetFloorActive(int id, bool isActive)
    {
        var floor = await context.Floors.FindAsync(id);
        if (floor == null) return NotFound();
        floor.IsActive = isActive;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(FloorDetails), new { id });
    }

    public async Task<IActionResult> RoomDetails(int id)
    {
        var room = await context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building).SingleOrDefaultAsync(r => r.Id == id);
        return room == null ? NotFound() : View(new RoomDetailsViewModel { Room = room });
    }

    public async Task<IActionResult> CreateRoom(int floorId)
    {
        var model = new RoomFormViewModel { FloorId = floorId };
        return await LoadRoomParent(model) ? View("RoomForm", model) : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> CreateRoom(RoomFormViewModel model)
    {
        if (!await ValidateRoom(model)) return NotFound();
        if (!ModelState.IsValid) return View("RoomForm", model);
        var room = new Room { FloorId = model.FloorId };
        Apply(model, room);
        context.Rooms.Add(room);
        if (!await SaveAsync()) return View("RoomForm", model);
        return RedirectToAction(nameof(RoomDetails), new { id = room.Id });
    }

    public async Task<IActionResult> EditRoom(int id)
    {
        var r = await context.Rooms.FindAsync(id);
        if (r == null) return NotFound();
        var model = new RoomFormViewModel { Id = r.Id, FloorId = r.FloorId, RoomNumber = r.RoomNumber, Name = r.Name, RoomType = r.RoomType, Description = r.Description, IsActive = r.IsActive };
        await LoadRoomParent(model);
        return View("RoomForm", model);
    }

    [HttpPost]
    public async Task<IActionResult> EditRoom(int id, RoomFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var room = await context.Rooms.FindAsync(id);
        if (room == null) return NotFound();
        if (room.FloorId != model.FloorId) return BadRequest();
        if (!await ValidateRoom(model)) return NotFound();
        if (!ModelState.IsValid) return View("RoomForm", model);
        Apply(model, room);
        if (!await SaveAsync()) return View("RoomForm", model);
        return RedirectToAction(nameof(RoomDetails), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetRoomActive(int id, bool isActive)
    {
        var room = await context.Rooms.FindAsync(id);
        if (room == null) return NotFound();
        room.IsActive = isActive;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(RoomDetails), new { id });
    }

    private async Task ValidateBuilding(BuildingFormViewModel model)
    {
        if (await context.Buildings.AnyAsync(b => b.Id != model.Id && b.Code == model.Code))
            ModelState.AddModelError(nameof(model.Code), "A building with this code already exists.");
    }

    private async Task<bool> ValidateFloor(FloorFormViewModel model)
    {
        var building = await context.Buildings.FindAsync(model.BuildingId);
        if (building == null) return false;
        model.BuildingName = building.Name;
        if (await context.Floors.AnyAsync(f => f.Id != model.Id && f.BuildingId == model.BuildingId && f.FloorNumber == model.FloorNumber))
            ModelState.AddModelError(nameof(model.FloorNumber), "This floor number already exists in this building.");
        return true;
    }

    private async Task<bool> LoadRoomParent(RoomFormViewModel model)
    {
        var floor = await context.Floors.Include(f => f.Building).SingleOrDefaultAsync(f => f.Id == model.FloorId);
        if (floor == null) return false;
        model.BuildingId = floor.BuildingId; model.BuildingName = floor.Building.Name; model.FloorName = floor.Name;
        return true;
    }

    private async Task<bool> ValidateRoom(RoomFormViewModel model)
    {
        if (!await LoadRoomParent(model)) return false;
        model.RoomNumber = (model.RoomNumber?.Trim() ?? "");
        if (await context.Rooms.AnyAsync(r => r.Id != model.Id && r.FloorId == model.FloorId && r.RoomNumber == model.RoomNumber))
            ModelState.AddModelError(nameof(model.RoomNumber), "This room number already exists on this floor.");
        return true;
    }

    private async Task<bool> SaveAsync()
    {
        try { await context.SaveChangesAsync(); return true; }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", "Another record already uses this code or number. Choose a unique value.");
            return false;
        }
    }

    private static void Apply(BuildingFormViewModel m, Building b)
    {
        b.Name = m.Name.Trim(); b.Code = m.Code.Trim(); b.Description = m.Description?.Trim() ?? "";
        b.Latitude = m.Latitude; b.Longitude = m.Longitude; b.ImagePath = m.ImagePath; b.IsActive = m.IsActive;
    }
    private static void Apply(FloorFormViewModel m, Floor f)
    {
        f.Name = m.Name.Trim(); f.FloorNumber = m.FloorNumber; f.FloorPlanImagePath = m.FloorPlanImagePath; f.IsActive = m.IsActive;
    }
    private static void Apply(RoomFormViewModel m, Room r)
    {
        r.Name = m.Name.Trim(); r.RoomNumber = m.RoomNumber.Trim(); r.RoomType = m.RoomType; r.Description = m.Description?.Trim(); r.IsActive = m.IsActive;
    }
}
