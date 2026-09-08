namespace UniSphere.ViewModels.Admin;

public class AdminDashboardViewModel
{
    public int TotalBuildings { get; set; }
    public int ActiveBuildings { get; set; }
    public int TotalFloors { get; set; }
    public int TotalRooms { get; set; }
    public int ActiveRooms { get; set; }
    public int BusCount { get; set; }
    public int RouteCount { get; set; }
    public int StationCount { get; set; }
    public int UserCount { get; set; }
    public int TotalDrivers { get; set; }
    public int ActiveDrivers { get; set; }
    public int ScheduledTrips { get; set; }
    public int InProgressTrips { get; set; }
    public int CompletedTrips { get; set; }
}
