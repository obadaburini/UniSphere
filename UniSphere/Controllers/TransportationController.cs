using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Controllers;

[Authorize]
public class TransportationController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        ViewBag.Favorites = await db.Set<FavoriteBusRoute>().Where(f => f.UserId == userId)
            .Select(f => f.BusRouteId).ToListAsync();
        ViewBag.Routes = await db.BusRoutes.AsNoTracking().Where(r => r.IsActive)
            .Include(r => r.Stops.OrderBy(s => s.Sequence)).OrderBy(r => r.English).ToListAsync();
        return View(await db.BusTrips.AsNoTracking().Where(t => t.BusRoute!.IsActive).Include(t => t.Bus)
            .OrderBy(t => t.Departure).ThenBy(t => t.Id).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Favorite([BindRequired] int routeId, [BindRequired] bool enabled)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Forbid();
        if (!ModelState.IsValid || routeId <= 0) return BadRequest();
        if (enabled && !await db.BusRoutes.AnyAsync(r => r.Id == routeId && r.IsActive)) return NotFound();
        var favorites = db.Set<FavoriteBusRoute>();
        if (!enabled)
            await favorites.Where(f => f.UserId == userId && f.BusRouteId == routeId).ExecuteDeleteAsync();
        else if (await favorites.FindAsync(userId, routeId) is null)
        {
            favorites.Add(new FavoriteBusRoute { UserId = userId, BusRouteId = routeId });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                // A concurrent request already saved this favorite.
            }
        }
        return Json(new { enabled });
    }
}
