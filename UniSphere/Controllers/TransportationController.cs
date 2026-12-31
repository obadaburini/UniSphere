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
        if (userId is null) return Forbid();
        var favorites = await db.Set<FavoriteBusRoute>().Where(f => f.UserId == userId)
            .Select(f => f.BusRouteId).ToListAsync();
        var routes = await db.BusRoutes.AsNoTracking().Where(r => r.IsActive)
            .Include(r => r.Stops.OrderBy(s => s.Sequence)).OrderBy(r => r.English).ToListAsync();
        var trips = await db.BusTrips.AsNoTracking().Where(t => t.BusRoute!.IsActive).Include(t => t.Bus)
            .OrderBy(t => t.Departure).ThenBy(t => t.Id).ToListAsync();
        return View(new UniSphere.ViewModels.StudentTransportation(routes, trips, favorites));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportIssue([BindRequired] int routeId, int? tripId,
        [BindRequired] TripDirection direction, string description)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Forbid();
        description = description?.Trim() ?? "";
        if (!ModelState.IsValid || !Enum.IsDefined(direction) || description.Length is < 1 or > 1000 ||
            !await db.BusRoutes.AnyAsync(r => r.Id == routeId && r.IsActive)) return BadRequest();

        var trip = tripId == null ? null : await db.BusTrips.AsNoTracking()
            .Where(t => t.Id == tripId && t.BusRouteId == routeId && t.Direction == direction)
            .Select(t => new { t.Bus!.Number, t.Departure }).SingleOrDefaultAsync();
        if (tripId.HasValue && trip == null) return BadRequest();

        var issue = new BusIssue
        {
            ReporterId = userId, BusRouteId = routeId, Direction = direction,
            BusNumber = trip?.Number, Departure = trip?.Departure,
            Description = description, SubmittedAt = DateTimeOffset.UtcNow
        };
        db.BusIssues.Add(issue);
        await db.SaveChangesAsync();
        return Json(new { id = issue.Id });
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
