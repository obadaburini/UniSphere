using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Transportation;
using UniSphere.ViewModels.Transportation;

namespace UniSphere.Controllers;

[Authorize]
public class BusRoutesController : Controller
{
    private readonly ApplicationDbContext _context;
    public BusRoutesController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index() => View(await _context.BusRoutes.AsNoTracking().OrderBy(x => x.Name).ToListAsync());

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();
        var model = await BuildDetailsModelAsync(id.Value);
        return model is null ? NotFound() : View(model);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public IActionResult Create() => View(new BusRoute());

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description,IsActive")] BusRoute route)
    {
        if (!ModelState.IsValid) return View(route);
        _context.Add(route);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Route created successfully.";
        return RedirectToAction(nameof(Details), new { id = route.Id });
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();
        var route = await _context.BusRoutes.FindAsync(id);
        return route is null ? NotFound() : View(route);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,IsActive")] BusRoute route)
    {
        if (id != route.Id) return NotFound();
        if (!ModelState.IsValid) return View(route);
        if (!await _context.BusRoutes.AnyAsync(x => x.Id == id)) return NotFound();
        _context.Update(route);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Route updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();
        var route = await _context.BusRoutes.AsNoTracking().Include(x => x.RouteStations).FirstOrDefaultAsync(x => x.Id == id);
        return route is null ? NotFound() : View(route);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var route = await _context.BusRoutes.FindAsync(id);
        if (route is null) return NotFound();
        _context.Remove(route);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Route deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStation(AddStationViewModel input)
    {
        if (!await _context.BusRoutes.AnyAsync(x => x.Id == input.RouteId)) return NotFound();
        if (!await _context.Stations.AnyAsync(x => x.Id == input.StationId))
            ModelState.AddModelError(nameof(input.StationId), "The selected station does not exist.");
        if (await _context.RouteStations.AnyAsync(x => x.BusRouteId == input.RouteId && x.StationId == input.StationId))
            ModelState.AddModelError(nameof(input.StationId), "This station is already assigned to the route.");
        if (await _context.RouteStations.AnyAsync(x => x.BusRouteId == input.RouteId && x.StopOrder == input.StopOrder))
            ModelState.AddModelError(nameof(input.StopOrder), "This stop order is already used on the route.");

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id = input.RouteId });
        }

        _context.RouteStations.Add(new RouteStation { BusRouteId = input.RouteId, StationId = input.StationId, StopOrder = input.StopOrder });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Station added to route successfully.";
        return RedirectToAction(nameof(Details), new { id = input.RouteId });
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveStation(int routeId, int stationId)
    {
        var assignment = await _context.RouteStations.FindAsync(routeId, stationId);
        if (assignment is null)
        {
            TempData["ErrorMessage"] = "The station assignment could not be found.";
            return RedirectToAction(nameof(Details), new { id = routeId });
        }
        _context.Remove(assignment);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Station removed from route successfully.";
        return RedirectToAction(nameof(Details), new { id = routeId });
    }

    private async Task<BusRouteDetailsViewModel?> BuildDetailsModelAsync(int id)
    {
        var route = await _context.BusRoutes.AsNoTracking()
            .Include(x => x.RouteStations.OrderBy(rs => rs.StopOrder)).ThenInclude(rs => rs.Station)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (route is null) return null;
        var assignedIds = route.RouteStations.Select(x => x.StationId).ToList();
        var stations = await _context.Stations.AsNoTracking().Where(x => x.IsActive && !assignedIds.Contains(x.Id)).OrderBy(x => x.Name)
            .Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync();
        return new BusRouteDetailsViewModel { Route = route, NewStation = new AddStationViewModel { RouteId = id }, AvailableStations = stations };
    }
}
