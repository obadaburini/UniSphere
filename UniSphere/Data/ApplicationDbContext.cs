using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UniSphere.Models;
using UniSphere.Models.Transportation;

namespace UniSphere.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Bus> Buses => Set<Bus>();
    public DbSet<BusRoute> BusRoutes => Set<BusRoute>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<RouteStation> RouteStations => Set<RouteStation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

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
    }
}
