using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Maintenance;
using UniSphere.Services;
using UniSphere.ViewModels.Maintenance;
using System.Security.Claims;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.MaintenanceAccess), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MaintenanceController(ApplicationDbContext db, IStringLocalizer<SharedResource> text) : Controller
{
    public async Task<IActionResult> Index(MaintenanceStatus? status, MaintenanceCategory? category, string? search,
        int page = 1, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid || status.HasValue && !Enum.IsDefined(status.Value) || category.HasValue && !Enum.IsDefined(category.Value) || search?.Length > 150)
            return BadRequest(text["Choose valid maintenance filters."].Value);
        page = Math.Clamp(page, 1, 100000);
        search = search?.Trim();
        var query = db.MaintenanceReports.AsNoTracking();
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (category.HasValue) query = query.Where(x => x.Category == category);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Description.Contains(search) || x.Building.Name.Contains(search)
            || x.RoomNumber != null && x.RoomNumber.Contains(search) || x.Section != null && x.Section.Contains(search)
            || x.Floor != null && x.Floor.Contains(search) || x.ReporterUser.FullName.Contains(search));
        var rows = await MaintenanceReportQueries.Project(query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 24).Take(25), true).ToListAsync(cancellationToken);
        return View(new MaintenanceListViewModel
        {
            Reports = rows.Take(24).ToList(), HasNextPage = rows.Count > 24, Page = page, ShowReporter = true,
            StatusFilter = status, CategoryFilter = category, Search = search
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var report = await FindReport(id, cancellationToken);
        return report == null ? NotFound() : View(new MaintenanceAdminDetailsViewModel { Report = report, Status = report.Status, RowVersion = report.RowVersion });
    }

    [HttpPost]
    public async Task<IActionResult> UpdateStatus(int id, MaintenanceStatusViewModel model, CancellationToken cancellationToken)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actor)) return Forbid();
        var report = await db.MaintenanceReports.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (report == null) return NotFound();
        if (ModelState.IsValid)
        {
            if (report.Status != model.Status)
            {
                db.MaintenanceStatusHistory.Add(new MaintenanceStatusHistory { Report = report, PreviousStatus = report.Status,
                    NewStatus = model.Status!.Value, ChangedByUserId = actor, ChangedAtUtc = DateTime.UtcNow });
                report.Status = model.Status!.Value;
                report.UpdatedAtUtc = DateTime.UtcNow;
                report.ResolvedAtUtc = report.Status == MaintenanceStatus.Resolved ? report.UpdatedAtUtc : null;
                MaintenanceNotifications.Add(db, report, report.ReporterUserId, MaintenanceNotificationKind.StatusChanged, Guid.NewGuid(), report.Status);
            }
            // Force a version check even for a repeated status, so a stale form cannot silently succeed.
            db.Entry(report).Property(x => x.RowVersion).OriginalValue = model.RowVersion!;
            db.Entry(report).Property(x => x.Status).IsModified = true;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                TempData["SuccessMessage"] = "Maintenance report status updated.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                var current = await FindReport(id, cancellationToken);
                if (current == null) return NotFound();
                ModelState.Clear();
                ModelState.AddModelError("", text["This maintenance report changed. Review the latest status and try again."]);
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View("Details", new MaintenanceAdminDetailsViewModel { Report = current, Status = current.Status, RowVersion = current.RowVersion });
            }
        }
        var details = await FindReport(id, cancellationToken);
        return details == null ? NotFound() : View("Details", new MaintenanceAdminDetailsViewModel { Report = details, Status = model.Status, RowVersion = details.RowVersion });
    }

    [HttpPost]
    public async Task<IActionResult> AddNote(int id, [Bind(Prefix = "Note")] MaintenanceNoteViewModel model, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actor)) return Forbid();
        var report = await db.MaintenanceReports.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (report == null) return NotFound();
        if (model.RequestId.HasValue && await db.MaintenanceReportNotes.AnyAsync(x => x.ReportId == id && x.AuthorUserId == actor && x.RequestId == model.RequestId, ct))
            return RedirectToAction(nameof(Details), new { id });
        if (ModelState.IsValid)
        {
            var note = new MaintenanceReportNote { Report = report, AuthorUserId = actor, Content = model.Content.Trim(),
                IsPublic = model.IsPublic, RequestId = model.RequestId!.Value, CreatedAtUtc = DateTime.UtcNow };
            db.MaintenanceReportNotes.Add(note);
            report.UpdatedAtUtc = note.CreatedAtUtc;
            db.Entry(report).Property(x => x.RowVersion).OriginalValue = model.RowVersion!;
            db.Entry(report).Property(x => x.Status).IsModified = true;
            if (note.IsPublic) MaintenanceNotifications.Add(db, report, report.ReporterUserId, MaintenanceNotificationKind.PublicNote, Guid.NewGuid());
            try
            {
                await db.SaveChangesAsync(ct);
                TempData["SuccessMessage"] = "Maintenance note added.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                // A retry of the same successful note is idempotent, even if its version is stale.
                if (await db.MaintenanceReportNotes.AnyAsync(x => x.ReportId == id && x.AuthorUserId == actor && x.RequestId == model.RequestId, ct))
                    return RedirectToAction(nameof(Details), new { id });
                ModelState.Clear();
                ModelState.AddModelError("", text["This maintenance report changed. Review the latest status and try again."]);
                Response.StatusCode = StatusCodes.Status409Conflict;
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                if (await db.MaintenanceReportNotes.AnyAsync(x => x.ReportId == id && x.AuthorUserId == actor && x.RequestId == model.RequestId, ct))
                    return RedirectToAction(nameof(Details), new { id });
                ModelState.AddModelError("", text["The maintenance update could not be saved. Please try again."]);
            }
        }
        var details = await FindReport(id, ct);
        if (details == null) return NotFound();
        model.RowVersion = details.RowVersion;
        ModelState.Remove("Note.RowVersion");
        return View("Details", new MaintenanceAdminDetailsViewModel { Report = details, Status = details.Status, RowVersion = details.RowVersion, Note = model });
    }

    private async Task<MaintenanceDetailsViewModel?> FindReport(int id, CancellationToken cancellationToken)
    {
        var report = await MaintenanceReportQueries.Project(db.MaintenanceReports.AsNoTracking().Where(x => x.Id == id), true).SingleOrDefaultAsync(cancellationToken);
        if (report != null) await MaintenanceReportQueries.LoadActivityAsync(db, report, true, cancellationToken);
        return report;
    }
}
