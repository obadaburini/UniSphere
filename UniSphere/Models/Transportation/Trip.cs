using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;
public class Trip
{
    public int Id { get; set; }
    [Display(Name = "Bus")] public int BusId { get; set; }
    public Bus Bus { get; set; } = null!;
    [Display(Name = "Route")] public int BusRouteId { get; set; }
    public BusRoute BusRoute { get; set; } = null!;
    [Display(Name = "Driver")] public int DriverProfileId { get; set; }
    public DriverProfile DriverProfile { get; set; } = null!;
    [Required, Display(Name = "Departure date and time")] public DateTime DepartureDateTime { get; set; }
    [Required, Display(Name = "Expected arrival date and time")] public DateTime ExpectedArrivalDateTime { get; set; }
    [EnumDataType(typeof(TripStatus))] public TripStatus Status { get; set; } = TripStatus.Scheduled;
    [StringLength(1000)] public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
