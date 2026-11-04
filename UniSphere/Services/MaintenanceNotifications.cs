using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Maintenance;

namespace UniSphere.Services;

// These rows are saved by the SAME SaveChanges/transaction as their business event.
public static class MaintenanceNotifications
{
    public static async Task AddForAdminsAsync(ApplicationDbContext db, MaintenanceReport report, CancellationToken ct)
    {
        var recipients = await (from membership in db.UserRoles
                                join role in db.Roles on membership.RoleId equals role.Id
                                where role.Name == RoleNames.SuperAdmin || role.Name == RoleNames.CampusAdmin || role.Name == RoleNames.MaintenanceAdmin
                                select membership.UserId).Distinct().ToListAsync(ct);
        var eventId = Guid.NewGuid();
        foreach (var recipient in recipients) Add(db, report, recipient, MaintenanceNotificationKind.NewReport, eventId);
    }
    public static void Add(ApplicationDbContext db, MaintenanceReport report, string recipient, MaintenanceNotificationKind kind, Guid eventId, MaintenanceStatus? status = null) =>
        db.MaintenanceNotifications.Add(new MaintenanceNotification
        {
            Report = report, RecipientUserId = recipient, Kind = kind, EventId = eventId,
            Status = status, CreatedAtUtc = DateTime.UtcNow
        });
}
