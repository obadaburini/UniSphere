using Microsoft.EntityFrameworkCore;
using UniSphere.Models;

namespace UniSphere.Data;

internal static class TransportationSeed
{
    internal static void Configure(ModelBuilder builder)
    {
        builder.Entity<Bus>().HasIndex(x => x.Number).IsUnique();
        void Add(int id, string ar, string en, double lat, double lng, TimeOnly start, TimeOnly end)
        {
            builder.Entity<Bus>().HasData(new Bus { Id = id, Number = $"U-{id:00}", Capacity = 45 });
            builder.Entity<BusRoute>().HasData(new BusRoute
            {
                Id = id, Arabic = ar, English = en, Latitude = lat, Longitude = lng,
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