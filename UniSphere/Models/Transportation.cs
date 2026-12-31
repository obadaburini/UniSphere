using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models;

public class Bus
{
    public int Id { get; set; }
    [Required, MaxLength(32)] public string Number { get; set; } = "";
    [Range(1, 150)] public int Capacity { get; set; }
    [EnumDataType(typeof(BusStatus))] public BusStatus Status { get; set; }
    [Range(-90, 90)] public double? DemoLatitude { get; set; }
    [Range(-180, 180)] public double? DemoLongitude { get; set; }
    public DateTimeOffset? LocationUpdatedAt { get; set; }
    public List<BusRouteAssignment> RouteAssignments { get; set; } = [];
}

public enum BusStatus { Available, OutOfService, Maintenance }

public class BusStop
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int BusRouteId { get; set; }
    [Range(1, 999)] public int Sequence { get; set; }
    [Required, MaxLength(100)] public string Arabic { get; set; } = "";
    [Required, MaxLength(100)] public string English { get; set; } = "";
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired, Range(-90, 90)] public double Latitude { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired, Range(-180, 180)] public double Longitude { get; set; }
}

public enum RouteServiceStatus { Running, Delayed, Maintenance }
public enum TripDirection { ToUniversity, FromUniversity }

public class BusRoute
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Arabic { get; set; } = "";
    [Required, MaxLength(100)] public string English { get; set; } = "";
    public List<BusStop> Stops { get; set; } = [];
    [Required, MaxLength(150)] public string PickupAr { get; set; } = "";
    [Required, MaxLength(150)] public string PickupEn { get; set; } = "";
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired, Range(-90, 90)] public double Latitude { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired, Range(-180, 180)] public double Longitude { get; set; }
    public List<BusRouteAssignment> BusAssignments { get; set; } = [];
    public RouteOperatingDays OperatingDays { get; set; } = RouteOperatingDays.SundayTuesdayThursday;
    public List<RouteDeparture> Departures { get; set; } = [];
    [EnumDataType(typeof(RouteServiceStatus))] public RouteServiceStatus ServiceStatus { get; set; }
    public bool IsActive { get; set; } = true;
    [EnumDataType(typeof(TransportArea))] public TransportArea Area { get; set; }
}

public enum TransportArea { Unspecified, Amman, Zarqa, Mafraq }

public class FavoriteBusRoute
{
    public string UserId { get; set; } = "";
    public int BusRouteId { get; set; }
}

public enum RouteOperatingDays { SundayTuesdayThursday, MondayWednesday }

public class BusRouteAssignment
{
    public int Id { get; set; }
    public int BusRouteId { get; set; }
    public BusRoute? BusRoute { get; set; }
    public int BusId { get; set; }
    public Bus? Bus { get; set; }
    public bool IsManual { get; set; }
}

public class RouteDeparture
{
    public int Id { get; set; }
    public int BusRouteId { get; set; }
    public BusRoute? BusRoute { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] public TimeOnly DepartureTime { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] public TimeOnly TargetLectureTime { get; set; }
}

public enum TripStatus { Scheduled, Delayed, Departed, Arrived, Cancelled }

public class BusTrip
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int BusId { get; set; }
    [Range(1, int.MaxValue)] public int BusRouteId { get; set; }
    public Bus? Bus { get; set; }
    public BusRoute? BusRoute { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] public TimeOnly Departure { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] public TimeOnly Arrival { get; set; }
    [EnumDataType(typeof(TripDirection))] public TripDirection Direction { get; set; }
    [EnumDataType(typeof(TripStatus))] public TripStatus Status { get; set; }
}

public record TransportSchedule(List<Bus> Buses, List<BusRoute> Routes, List<BusTrip> Trips);

public enum BusIssueKind { Other, Delay, Stop, Schedule, Bus }

public class BusIssue
{
    public int Id { get; set; }
    [MaxLength(450)] public string ReporterId { get; set; } = "";
    public int BusRouteId { get; set; }
    public BusRoute Route { get; set; } = null!;
    [MaxLength(32)] public string? BusNumber { get; set; }
    public TimeOnly? Departure { get; set; }
    public TripDirection Direction { get; set; }
    [Required, MaxLength(1000)] public string Description { get; set; } = "";
    public Guid? SubmissionId { get; set; }
    public BusIssueKind Kind { get; set; }
    public DateTimeOffset? ReviewStartedAt { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
}
