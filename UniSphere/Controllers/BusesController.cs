using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Transportation;

namespace UniSphere.Controllers;

[Authorize]
public class BusesController : Controller
{
    private readonly ApplicationDbContext _context;

    public BusesController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var buses = await _context.Buses
            .AsNoTracking()
            .OrderBy(bus => bus.BusNumber)
            .ToListAsync();

        return View(buses);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var bus = await _context.Buses
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);

        return bus is null ? NotFound() : View(bus);
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpGet]
    public IActionResult Create()
    {
        return View();
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("BusNumber,PlateNumber,Capacity,Status")] Bus bus)
    {
        if (!ModelState.IsValid)
        {
            return View(bus);
        }

        _context.Add(bus);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Bus created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var bus = await _context.Buses.FindAsync(id);
        return bus is null ? NotFound() : View(bus);
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,BusNumber,PlateNumber,Capacity,Status")] Bus bus)
    {
        if (id != bus.Id)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(bus);
        }

        try
        {
            _context.Update(bus);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Buses.AnyAsync(item => item.Id == id))
            {
                return NotFound();
            }

            throw;
        }

        TempData["SuccessMessage"] = "Bus updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpGet]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var bus = await _context.Buses
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);

        return bus is null ? NotFound() : View(bus);
    }

    [Authorize(Roles = RoleNames.SuperAdmin)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var bus = await _context.Buses.FindAsync(id);
        if (bus is null)
        {
            return NotFound();
        }

        _context.Buses.Remove(bus);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Bus deleted successfully.";
        return RedirectToAction(nameof(Index));
    }
}
