using Azure;
using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Maintenance;

namespace UniSphere.Services;

public sealed record MaintenanceReportSubmissionResult(int? ReportId, bool Created, bool SaveFailed);

public sealed class MaintenanceReportSubmissionService(
    ApplicationDbContext db,
    MaintenancePhotoStorage photos,
    ILogger<MaintenanceReportSubmissionService> logger)
{
    public async Task<int?> FindExistingAsync(string reporterUserId, Guid? submissionId, CancellationToken cancellationToken)
    {
        if (!submissionId.HasValue) return null;

        return await db.MaintenanceReports.AsNoTracking()
            .Where(x => x.ReporterUserId == reporterUserId && x.SubmissionId == submissionId)
            .Select(x => (int?)x.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<MaintenanceReportSubmissionResult> SubmitAsync(
        MaintenanceReport report,
        IReadOnlyCollection<byte[]> validatedPhotos,
        CancellationToken cancellationToken)
    {
        db.MaintenanceReports.Add(report);
        var uploaded = new List<MaintenanceReportPhoto>();
        try
        {
            foreach (var bytes in validatedPhotos)
            {
                var photo = await photos.UploadAsync(bytes, cancellationToken);
                uploaded.Add(photo);
                db.Attach(photo);
                photo.Report = report;
            }

            await MaintenanceNotifications.AddForAdminsAsync(db, report, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return new(report.Id, true, false);
        }
        catch (Exception exception) when (exception is DbUpdateException or IOException or RequestFailedException or AuthenticationFailedException)
        {
            logger.LogWarning("Maintenance report save failed ({FailureType}).", exception.GetType().Name);
            db.ChangeTracker.Clear();
            await CompensateAsync(uploaded);

            var previous = await FindExistingAsync(report.ReporterUserId, report.SubmissionId, cancellationToken);
            return previous.HasValue
                ? new(previous.Value, false, false)
                : new(null, false, true);
        }
        catch
        {
            db.ChangeTracker.Clear();
            await CompensateAsync(uploaded);
            throw;
        }
    }

    private async Task CompensateAsync(IEnumerable<MaintenanceReportPhoto> uploaded)
    {
        foreach (var photo in uploaded)
        {
            await photos.CompensateAsync(photo.Id);
        }
    }
}
