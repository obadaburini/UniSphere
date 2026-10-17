using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UniSphere.Models;
using UniSphere.Models.Transportation;
using UniSphere.Models.Campus;

namespace UniSphere.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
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

    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<BusRoute> BusRoutes => Set<BusRoute>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<RouteStation> RouteStations => Set<RouteStation>();
    public DbSet<DriverProfile> DriverProfiles => Set<DriverProfile>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<BuildingCode> BuildingCodes => Set<BuildingCode>();
    public DbSet<BuildingContent> BuildingContents => Set<BuildingContent>();
    public DbSet<BuildingAlias> BuildingAliases => Set<BuildingAlias>();
    public DbSet<CampusSeedExclusion> CampusSeedExclusions => Set<CampusSeedExclusion>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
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

        builder.Entity<RouteStation>(entity =>
        {
            entity.HasKey(item => new { item.BusRouteId, item.StationId });
            entity.HasIndex(item => new { item.BusRouteId, item.StopOrder }).IsUnique();

            entity.HasOne(item => item.BusRoute)
                .WithMany(route => route.RouteStations)
                .HasForeignKey(item => item.BusRouteId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(item => item.Station)
                .WithMany(station => station.RouteStations)
                .HasForeignKey(item => item.StationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DriverProfile>(entity =>
        {
            entity.HasIndex(x => x.ApplicationUserId).IsUnique();
            entity.HasIndex(x => x.LicenseNumber).IsUnique();
            entity.HasOne(x => x.ApplicationUser).WithOne(x => x.DriverProfile)
                .HasForeignKey<DriverProfile>(x => x.ApplicationUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Trip>(entity =>
        {
            entity.HasIndex(x => new { x.BusId, x.DepartureDateTime, x.ExpectedArrivalDateTime });
            entity.HasIndex(x => new { x.DriverProfileId, x.DepartureDateTime, x.ExpectedArrivalDateTime });
            entity.HasOne(x => x.Bus).WithMany(x => x.Trips).HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.BusRoute).WithMany(x => x.Trips).HasForeignKey(x => x.BusRouteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.DriverProfile).WithMany(x => x.Trips).HasForeignKey(x => x.DriverProfileId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
