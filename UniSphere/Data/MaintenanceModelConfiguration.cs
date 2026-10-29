using Microsoft.EntityFrameworkCore;
using UniSphere.Models.Maintenance;

namespace UniSphere.Data;

public static class MaintenanceModelConfiguration
{
    public static void ConfigureMaintenance(this ModelBuilder builder)
    {
        builder.Entity<MaintenanceReport>(entity =>
        {
            entity.HasOne(x => x.ReporterUser).WithMany().HasForeignKey(x => x.ReporterUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Building).WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReporterUserId, x.CreatedAtUtc, x.Id });
            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc, x.Id });
            entity.HasIndex(x => new { x.Category, x.CreatedAtUtc, x.Id });
            entity.HasIndex(x => x.BuildingId); // Preserve the original MVP index.
            entity.HasIndex(x => new { x.ReporterUserId, x.SubmissionId }).IsUnique().HasFilter("[SubmissionId] IS NOT NULL");
            entity.HasIndex(x => new { x.BuildingId, x.Category, x.LocationKey, x.Status });
            entity.Property(x => x.Status).HasDefaultValue(MaintenanceStatus.Pending);
            entity.ToTable("MaintenanceReports", table =>
            {
                table.HasCheckConstraint("CK_MaintenanceReports_Category", "[Category] IN (1,2,3,4,5,6)");
                table.HasCheckConstraint("CK_MaintenanceReports_Status", "[Status] IN (0,1,2)");
                table.HasCheckConstraint("CK_MaintenanceReports_LocationType", "[LocationType] IS NULL OR [LocationType] IN (1,2,3,4,5,6)");
                table.HasCheckConstraint("CK_MaintenanceReports_Resolution", "([Status] = 2 AND [ResolvedAtUtc] IS NOT NULL) OR ([Status] <> 2 AND [ResolvedAtUtc] IS NULL)");
            });
        });
        builder.Entity<MaintenanceReportPhoto>(entity =>
        {
            entity.HasOne(x => x.Report).WithMany(x => x.Photos).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.StorageKey).IsUnique();
            entity.HasIndex(x => new { x.ReportId, x.CreatedAtUtc });
        });
        builder.Entity<MaintenanceReportNote>(entity =>
        {
            entity.HasOne(x => x.Report).WithMany(x => x.Notes).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReportId, x.AuthorUserId, x.RequestId }).IsUnique();
        });
        builder.Entity<MaintenanceStatusHistory>(entity =>
        {
            entity.HasOne(x => x.Report).WithMany(x => x.History).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReportId, x.ChangedAtUtc });
            entity.ToTable("MaintenanceStatusHistory", table => table.HasCheckConstraint("CK_MaintenanceHistory_Status", "[PreviousStatus] IN (0,1,2) AND [NewStatus] IN (0,1,2) AND [PreviousStatus] <> [NewStatus]"));
        });
        builder.Entity<MaintenanceNotification>(entity =>
        {
            entity.HasOne(x => x.Report).WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Recipient).WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.RecipientUserId, x.EventId }).IsUnique();
            entity.HasIndex(x => new { x.RecipientUserId, x.ReadAtUtc, x.CreatedAtUtc });
        });
    }
}
