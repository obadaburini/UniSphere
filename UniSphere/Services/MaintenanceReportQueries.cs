using UniSphere.Models.Maintenance;
using UniSphere.ViewModels.Maintenance;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;

namespace UniSphere.Services;

// The regular-user projection never selects reporter identity information.
public static class MaintenanceReportQueries
{
    public static IQueryable<MaintenanceDetailsViewModel> Project(IQueryable<MaintenanceReport> reports, bool includeReporter = false) =>
        reports.Select(report => new MaintenanceDetailsViewModel
        {
            Id = report.Id, BuildingId = report.BuildingId, BuildingName = report.Building.Name,
            Section = report.Section, Floor = report.Floor, LocationType = report.LocationType,
            RoomNumber = report.RoomNumber, Category = report.Category, Description = report.Description,
            Status = report.Status, CreatedAtUtc = report.CreatedAtUtc, UpdatedAtUtc = report.UpdatedAtUtc,
            ResolvedAtUtc = report.ResolvedAtUtc, RowVersion = report.RowVersion,
            ReporterName = includeReporter ? report.ReporterUser.FullName : null,
            ReporterEmail = includeReporter ? report.ReporterUser.Email : null
        });

    public static async Task LoadActivityAsync(ApplicationDbContext db, MaintenanceDetailsViewModel model, bool admin, CancellationToken ct)
    {
        model.PhotoIds = await db.MaintenanceReportPhotos.AsNoTracking().Where(x => x.ReportId == model.Id && x.UploadCompleted && !x.CleanupClaimed)
            .OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct);
        var notes = await db.MaintenanceReportNotes.AsNoTracking().Where(x => x.ReportId == model.Id && (admin || x.IsPublic))
            .Select(x => new { x.Id, x.CreatedAtUtc, x.Content, x.IsPublic, Author = admin ? x.Author.FullName : null }).OrderBy(x => x.Id).ToListAsync(ct);
        var history = await db.MaintenanceStatusHistory.AsNoTracking().Where(x => x.ReportId == model.Id)
            .OrderBy(x => x.Id).Select(x => new { x.ChangedAtUtc, x.PreviousStatus, x.NewStatus, Author = admin ? x.ChangedBy.FullName : null }).ToListAsync(ct);
        model.Timeline = new List<MaintenanceTimelineEntry> { new(model.CreatedAtUtc, "Submitted", null, true, null, null, null) };
        model.Timeline.AddRange(notes.Select(x => new MaintenanceTimelineEntry(x.CreatedAtUtc, "Note", x.Content, x.IsPublic, null, null, x.Author)));
        model.Timeline.AddRange(history.Select(x => new MaintenanceTimelineEntry(x.ChangedAtUtc, "Status", null, true, x.PreviousStatus, x.NewStatus, x.Author)));
        model.Timeline = model.Timeline.OrderBy(x => x.AtUtc).ToList();
    }
}
