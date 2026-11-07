using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.ViewModels.Admin;
using UniSphere.Services;
using System.Security.Claims;
using UniSphere.Models.Maintenance;
using UniSphere.Models.LostAndFound;


namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.SuperAdmin)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    public DashboardController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var buildings = await new CampusDirectory(_context).PhysicalAsync(HttpContext.RequestAborted);
        var model = AdminDashboardViewModel.FromDestinations(buildings);
        var ct = HttpContext.RequestAborted;
        var today = DateTime.UtcNow.Date;
        var start = today.AddDays(-6);
        var end = today.AddDays(1);
        model.Users = await _context.Users.CountAsync(ct);
        model.ActiveRouteSegments = await _context.CampusEdges.CountAsync(e => e.IsActive && e.StartNode.IsActive && e.EndNode.IsActive, ct);
        var maintenance = await _context.MaintenanceReports.AsNoTracking().GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        model.MaintenanceReports = maintenance.Sum(g => g.Count);
        model.PendingMaintenance = maintenance.Where(g => g.Status == MaintenanceStatus.Pending).Sum(g => g.Count);
        model.InProgressMaintenance = maintenance.Where(g => g.Status == MaintenanceStatus.InProgress).Sum(g => g.Count);
        model.ResolvedMaintenance = maintenance.Where(g => g.Status == MaintenanceStatus.Resolved).Sum(g => g.Count);
        var items = await _context.LostAndFoundItems.AsNoTracking().GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        model.LostFoundReports = items.Sum(g => g.Count);
        model.AvailableItems = items.Where(g => g.Status == LostAndFoundStatus.Available).Sum(g => g.Count);
        model.DeliveredItems = items.Where(g => g.Status == LostAndFoundStatus.Delivered).Sum(g => g.Count);
        var maintenanceDays = await _context.MaintenanceReports.AsNoTracking().Where(r => r.CreatedAtUtc >= start && r.CreatedAtUtc < end)
            .GroupBy(r => r.CreatedAtUtc.Date).Select(g => new { Date = g.Key, Count = g.Count() }).ToListAsync(ct);
        var itemDays = await _context.LostAndFoundItems.AsNoTracking().Where(r => r.CreatedAt >= start && r.CreatedAt < end)
            .GroupBy(r => r.CreatedAt.Date).Select(g => new { Date = g.Key, Count = g.Count() }).ToListAsync(ct);
        model.ReportDays = Enumerable.Range(0, 7).Select(i => new DashboardReportDay(start.AddDays(i),
            maintenanceDays.Where(d => d.Date == start.AddDays(i)).Sum(d => d.Count),
            itemDays.Where(d => d.Date == start.AddDays(i)).Sum(d => d.Count))).ToArray();
        var latestMaintenance = await _context.MaintenanceReports.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id).Take(6)
            .Select(r => new { r.Id, Title = r.Building.Name, r.Category, r.Status, r.CreatedAtUtc }).ToListAsync(ct);
        var latestItems = await _context.LostAndFoundItems.AsNoTracking().OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(6)
            .Select(r => new { r.Id, r.FoundLocation, r.Status, r.CreatedAt }).ToListAsync(ct);
        model.LatestReports = latestMaintenance.Select(r => new DashboardReport(r.Id, r.Title, "Maintenance", r.Status.ToString(), r.CreatedAtUtc))
            .Concat(latestItems.Select(r => new DashboardReport(r.Id, r.FoundLocation, "Lost & Found", r.Status.ToString(), r.CreatedAt)))
            .OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id).Take(6).ToArray();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        // Same recipient and ownership restrictions as MaintenanceNotificationsController.Own().
        var notifications = await _context.MaintenanceNotifications.AsNoTracking()
            .Where(n => n.RecipientUserId == userId && (n.Kind == MaintenanceNotificationKind.NewReport || n.Report.ReporterUserId == userId))
            .OrderByDescending(n => n.CreatedAtUtc).ThenByDescending(n => n.Id).Take(4)
            .Select(n => new { n.Id, Building = n.Report.Building.Name, n.Kind, n.Status, n.CreatedAtUtc, Read = n.ReadAtUtc != null }).ToListAsync(ct);
        model.Notifications = notifications.Select(n => new DashboardNotification(n.Id, n.Building, n.Kind.ToString(), n.Status?.ToString(), n.CreatedAtUtc, n.Read)).ToArray();
        model.MaintenanceResolutionHours = await _context.MaintenanceReports.AsNoTracking()
            .Where(r => r.Status == MaintenanceStatus.Resolved && r.ResolvedAtUtc != null && r.ResolvedAtUtc >= r.CreatedAtUtc)
            .Select(r => (double?)EF.Functions.DateDiffMinute(r.CreatedAtUtc, r.ResolvedAtUtc!.Value) / 60d).AverageAsync(ct);

        return View(model);
    }
}
