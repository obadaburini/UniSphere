using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.TransportationAccess), AutoValidateAntiforgeryToken]
public class TransportationController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(new TransportSchedule(
        await db.Buses.OrderBy(x => x.Number).ToListAsync(),
        await db.BusRoutes.Include(r => r.Stops.OrderBy(s => s.Sequence)).OrderBy(x => x.English).ToListAsync(),
        await db.BusTrips.OrderBy(x => x.Departure).ToListAsync()));

    [HttpPost]
    public async Task<IActionResult> SaveBus(Bus input)
    {
        if (await db.Buses.AnyAsync(b => b.Number == input.Number && b.Id != input.Id))
            return Invalid();
        return await Save(input, input.Id);
    }

    [HttpPost]
    public Task<IActionResult> SaveRoute([Bind("Id,Arabic,English,PickupAr,PickupEn,Latitude,Longitude")] BusRoute input) => Save(input, input.Id);

    [HttpPost]
    public async Task<IActionResult> SaveStop(BusStop input)
    {
        if (!ModelState.IsValid || !await db.BusRoutes.AnyAsync(r => r.Id == input.BusRouteId) ||
            await db.BusStops.AnyAsync(s => s.Id != input.Id && s.BusRouteId == input.BusRouteId && s.Sequence == input.Sequence))
            return Invalid();
        return await Save(input, input.Id);
    }

    [HttpPost]
    public async Task<IActionResult> SaveTrip([Bind("Id,BusId,BusRouteId,Departure,Arrival,Status")] BusTrip input)
    {
        if (input.Departure >= input.Arrival ||
            !await db.Buses.AnyAsync(x => x.Id == input.BusId) ||
            !await db.BusRoutes.AnyAsync(x => x.Id == input.BusRouteId))
            return Invalid();
        return await Save(input, input.Id);
    }

    private async Task<IActionResult> Save<T>(T input, int id) where T : class
    {
        if (!ModelState.IsValid) return Invalid();
        if (id == 0) db.Add(input);
        else
        {
            var existing = await db.Set<T>().FindAsync(id);
            if (existing == null) return NotFound();
            db.Entry(existing).CurrentValues.SetValues(input);
        }
        await db.SaveChangesAsync();
        TempData["TransportSaved"] = true;
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Invalid()
    {
        TempData["TransportSaved"] = false;
        return RedirectToAction(nameof(Index));
    }
}