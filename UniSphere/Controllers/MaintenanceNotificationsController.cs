using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Maintenance;
using UniSphere.ViewModels.Maintenance;
using Microsoft.AspNetCore.RateLimiting;
using UniSphere.Services;

namespace UniSphere.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting(RequestProtection.Read)]
public class MaintenanceNotificationsController(ApplicationDbContext db) : Controller
{
    private IQueryable<MaintenanceNotification> Own()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = RoleNames.CanMaintenance(User);
        return db.MaintenanceNotifications.Where(x => x.RecipientUserId == userId &&
            (x.Kind == MaintenanceNotificationKind.NewReport ? admin : x.Report.ReporterUserId == userId));
    }
    [HttpGet]
    public async Task<IActionResult> Count(CancellationToken ct) => Json(new { count = await Own().CountAsync(x => x.ReadAtUtc == null, ct) });
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        page = Math.Clamp(page, 1, 100000);
        var rows = await Own().AsNoTracking().OrderByDescending(x => x.Id).Skip((page - 1) * 24).Take(25)
            .Select(x => new MaintenanceNotificationViewModel(x.Id, x.ReportId, x.Report.Building.Name, x.Kind, x.Status, x.CreatedAtUtc, x.ReadAtUtc != null)).ToListAsync(ct);
        ViewData["Page"] = page; ViewData["HasNextPage"] = rows.Count > 24;
        return View(rows.Take(24).ToList());
    }
    [HttpPost]
    public async Task<IActionResult> Read(long id, CancellationToken ct)
    {
        var notification = await Own().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (notification == null) return NotFound();
        await Own().Where(x => x.Id == id && x.ReadAtUtc == null).ExecuteUpdateAsync(u => u.SetProperty(x => x.ReadAtUtc, DateTime.UtcNow), ct);
        // Route components are selected on the server. No stored/client URL is accepted.
        return RedirectToAction("Details", "Maintenance", new { area = notification.Kind == MaintenanceNotificationKind.NewReport ? "Admin" : "", id = notification.ReportId });
    }
}
