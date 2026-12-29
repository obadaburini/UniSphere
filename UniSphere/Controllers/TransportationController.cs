using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Controllers;

[Authorize]
public class TransportationController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.BusTrips.AsNoTracking()
        .Include(t => t.Bus).Include(t => t.BusRoute)!.ThenInclude(r => r!.Stops.OrderBy(s => s.Sequence))
        .OrderBy(t => t.Departure).ThenBy(t => t.Id).ToListAsync());
}