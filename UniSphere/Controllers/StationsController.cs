using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Transportation;

namespace UniSphere.Controllers;

[Authorize]
public class StationsController : Controller
{
    private readonly ApplicationDbContext _context;
    public StationsController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index() => View(await _context.Stations.AsNoTracking().OrderBy(x => x.Name).ToListAsync());

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();
        var station = await _context.Stations.AsNoTracking().Include(x => x.RouteStations).ThenInclude(x => x.BusRoute).FirstOrDefaultAsync(x => x.Id == id);
        return station is null ? NotFound() : View(station);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public IActionResult Create() => View(new Station());

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description,Latitude,Longitude,IsActive")] Station station)
    {
        if (!ModelState.IsValid) return View(station);
        _context.Add(station);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Station created successfully.";
        return RedirectToAction(nameof(Details), new { id = station.Id });
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();
        var station = await _context.Stations.FindAsync(id);
        return station is null ? NotFound() : View(station);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,Latitude,Longitude,IsActive")] Station station)
    {
        if (id != station.Id) return NotFound();
        if (!ModelState.IsValid) return View(station);
        if (!await _context.Stations.AnyAsync(x => x.Id == id)) return NotFound();
        _context.Update(station);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Station updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();
        var station = await _context.Stations.AsNoTracking().Include(x => x.RouteStations).ThenInclude(x => x.BusRoute).FirstOrDefaultAsync(x => x.Id == id);
        return station is null ? NotFound() : View(station);
    }

    [Authorize(Roles = RoleNames.SuperAdmin), HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var station = await _context.Stations.Include(x => x.RouteStations).FirstOrDefaultAsync(x => x.Id == id);
        if (station is null) return NotFound();
        if (station.RouteStations.Count > 0)
        {
            TempData["ErrorMessage"] = "This station is assigned to one or more routes. Remove it from every route before deleting it.";
            return RedirectToAction(nameof(Delete), new { id });
        }
        _context.Remove(station);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Station deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
