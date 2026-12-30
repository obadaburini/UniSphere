using Microsoft.EntityFrameworkCore;
using UniSphere.Models;

namespace UniSphere.Data;

internal static class TransportationSeed
{
    internal static void Configure(ModelBuilder builder)
    {
        builder.Entity<Bus>().HasIndex(x => x.Number).IsUnique();
        builder.Entity<BusRoute>().Property(r => r.IsActive).HasDefaultValue(true).HasSentinel(true);
        builder.Entity<FavoriteBusRoute>().HasKey(f => new { f.UserId, f.BusRouteId });
        builder.Entity<FavoriteBusRoute>().HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.UserId);
        builder.Entity<FavoriteBusRoute>().HasOne<BusRoute>().WithMany().HasForeignKey(f => f.BusRouteId);
        builder.Entity<BusRouteAssignment>().HasOne(x => x.BusRoute).WithMany(x => x.BusAssignments).HasForeignKey(x => x.BusRouteId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<BusRouteAssignment>().HasOne(x => x.Bus).WithMany(x => x.RouteAssignments).HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BusRouteAssignment>().HasIndex(x => new { x.BusRouteId, x.BusId }).IsUnique();
        builder.Entity<BusTrip>().HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BusTrip>().HasOne(x => x.BusRoute).WithMany().HasForeignKey(x => x.BusRouteId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<RouteDeparture>().HasOne(x => x.BusRoute).WithMany(x => x.Departures).HasForeignKey(x => x.BusRouteId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<RouteDeparture>().HasIndex(x => new { x.BusRouteId, x.DepartureTime });
        builder.Entity<BusRoute>().HasMany(r => r.Stops).WithOne().HasForeignKey(s => s.BusRouteId);
        builder.Entity<BusStop>().HasIndex(s => new { s.BusRouteId, s.Sequence }).IsUnique();
        void Stop(int id, double lat, double lng) => builder.Entity<BusStop>().HasData(new BusStop
        {
            Id = id, BusRouteId = id, Sequence = 1, Latitude = lat, Longitude = lng,
            Arabic = $"محطة تجريبية {id}", English = $"Demo stop {id}"
        });
        Stop(1, 31.996337, 36.029449);
        Stop(2, 31.996515, 36.029995);
        Stop(3, 31.999513, 35.999929);
        Stop(4, 31.993747, 35.991222);
        Stop(5, 32.028677, 36.087218);
        Stop(6, 32.172109, 36.224778);
        Stop(7, 32.240668, 36.251561);
        Stop(8, 31.953023, 36.085449);

        void Add(int id, string ar, string en, double lat, double lng, TimeOnly start, TimeOnly end)
        {
            builder.Entity<Bus>().HasData(new Bus { Id = id, Number = $"U-{id:00}", Capacity = 45 });
            builder.Entity<BusRoute>().HasData(new BusRoute
            {
                Id = id, Arabic = ar, English = en, Latitude = lat, Longitude = lng,
                Area = id is 6 or 7 ? TransportArea.Mafraq : id == 5 ? TransportArea.Zarqa : TransportArea.Amman,
                PickupAr = $"موقف {ar}", PickupEn = $"{en} stop"
            });
            builder.Entity<BusTrip>().HasData(new BusTrip
            {
                Id = id, BusId = id, BusRouteId = id, Departure = start, Arrival = end
            });
        }

        Add(1, "طبربور + الاستقلال", "Tabarbour + Al-Istiqlal", 31.994, 35.934, new(7,0), new(7,45));
        Add(2, "رغدان", "Raghadan", 31.951, 35.946, new(7,15), new(8,0));
        Add(3, "وزارة الداخلية", "Ministry of Interior", 31.972, 35.905, new(7,30), new(8,20));
        Add(4, "الجامعة الأردنية", "University of Jordan", 32.014, 35.873, new(8,0), new(8,40));
        Add(5, "الزرقاء", "Zarqa", 32.072, 36.087, new(7,0), new(7,35));
        Add(6, "المفرق", "Mafraq", 32.342, 36.204, new(6,45), new(7,30));
        Add(7, "مخيم الزعتري", "Zaatari Camp", 32.294, 36.323, new(6,30), new(7,40));
        Add(8, "سحاب", "Sahab", 31.871, 36.005, new(7,10), new(8,10));
    }
}
