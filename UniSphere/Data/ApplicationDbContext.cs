using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UniSphere.Models;
using UniSphere.Models.Campus;

namespace UniSphere.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IDataProtectionKeyContext
{
    public DbSet<BusIssue> BusIssues => Set<BusIssue>();
    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<BusRoute> BusRoutes => Set<BusRoute>();
    public DbSet<BusStop> BusStops => Set<BusStop>();
    public DbSet<BusTrip> BusTrips => Set<BusTrip>();
    public DbSet<BusRouteAssignment> BusRouteAssignments => Set<BusRouteAssignment>();
    public DbSet<RouteDeparture> RouteDepartures => Set<RouteDeparture>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<UniSphere.Models.Maintenance.MaintenanceReportPhoto> MaintenanceReportPhotos => Set<UniSphere.Models.Maintenance.MaintenanceReportPhoto>();
    public DbSet<UniSphere.Models.Maintenance.MaintenanceReportNote> MaintenanceReportNotes => Set<UniSphere.Models.Maintenance.MaintenanceReportNote>();
    public DbSet<UniSphere.Models.Maintenance.MaintenanceStatusHistory> MaintenanceStatusHistory => Set<UniSphere.Models.Maintenance.MaintenanceStatusHistory>();
    public DbSet<UniSphere.Models.Maintenance.MaintenanceNotification> MaintenanceNotifications => Set<UniSphere.Models.Maintenance.MaintenanceNotification>();
    public DbSet<UniSphere.Models.Maintenance.MaintenanceReport> MaintenanceReports => Set<UniSphere.Models.Maintenance.MaintenanceReport>();
    public DbSet<ImageCleanupJob> ImageCleanupJobs => Set<ImageCleanupJob>();
    public DbSet<EmailOtpChallenge> EmailOtpChallenges => Set<EmailOtpChallenge>();
    public DbSet<CampusNode> CampusNodes => Set<CampusNode>();
    public DbSet<CampusEntrance> CampusEntrances => Set<CampusEntrance>();
    public DbSet<CampusEdge> CampusEdges => Set<CampusEdge>();
    public DbSet<UniSphere.Models.LostAndFound.LostAndFoundItem> LostAndFoundItems => Set<UniSphere.Models.LostAndFound.LostAndFoundItem>();
    public DbSet<UniSphere.Models.LostAndFound.SecurityOffice> SecurityOffices => Set<UniSphere.Models.LostAndFound.SecurityOffice>();
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<BuildingCode> BuildingCodes => Set<BuildingCode>();
    public DbSet<BuildingContent> BuildingContents => Set<BuildingContent>();
    public DbSet<BuildingAlias> BuildingAliases => Set<BuildingAlias>();
    public DbSet<CampusSeedExclusion> CampusSeedExclusions => Set<CampusSeedExclusion>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        TransportationSeed.Configure(builder);
        builder.Entity<BusIssue>().HasIndex(i => i.SubmissionId).IsUnique();
        builder.Entity<BusIssue>().HasOne(i => i.Route).WithMany().HasForeignKey(i => i.BusRouteId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ImageCleanupJob>().Property(x => x.ImagePath).HasMaxLength(250);
        builder.Entity<ImageCleanupJob>().Property(x => x.UploadCompleted).HasDefaultValue(false);
        builder.Entity<ApplicationUser>().Property(x => x.StudentId).HasMaxLength(64);
        builder.Entity<ApplicationUser>().HasIndex(x => x.StudentId).IsUnique().HasFilter("[StudentId] IS NOT NULL");
        builder.Entity<EmailOtpChallenge>(entity =>
        {
            entity.HasIndex(x => new { x.UserId, x.Purpose }).IsUnique();
            entity.Property(x => x.CodeHash).HasMaxLength(512);
            entity.Property(x => x.ResetGrantHash).HasMaxLength(64);
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.ConfigureCampus();
        builder.ConfigureCampusPaths();
        builder.ConfigureLostAndFound();
        builder.ConfigureMaintenance();
    }
}
