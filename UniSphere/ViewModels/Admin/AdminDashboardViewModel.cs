namespace UniSphere.ViewModels.Admin;

public class AdminDashboardViewModel
{
    public int TotalBuildings { get; set; }
    public int ActiveBuildings { get; set; }
    public int Colleges { get; set; }
    public int Facilities { get; set; }
    public int FoodFacilities { get; set; }
    public IReadOnlyList<CampusStatistic> Distribution { get; set; } = [];
    public int Users { get; set; }
    public int ActiveRouteSegments { get; set; }
    public int LostFoundReports { get; set; }
    public int MaintenanceReports { get; set; }
    public int PendingMaintenance { get; set; }
    public int InProgressMaintenance { get; set; }
    public int ResolvedMaintenance { get; set; }
    public int AvailableItems { get; set; }
    public int DeliveredItems { get; set; }
    public int RecentReportsCount => ReportDays.Sum(d => d.Maintenance + d.LostFound);
    public int AllReportsCount => LostFoundReports + MaintenanceReports;
    public IReadOnlyList<DashboardReportDay> ReportDays { get; set; } = [];
    public IReadOnlyList<DashboardReport> LatestReports { get; set; } = [];
    public IReadOnlyList<DashboardNotification> Notifications { get; set; } = [];
    public double? MaintenanceResolutionHours { get; set; }

    public static AdminDashboardViewModel FromDestinations(IReadOnlyList<UniSphere.Services.CampusDestination> buildings)
    {
        var academic = buildings.Count(b => b.Category == "Academic");
        var administrative = buildings.Count(b => b.Category == "Administration");
        var facilities = buildings.Count - academic - administrative;
        var parts = new[] { new CampusStatistic("Academic buildings", academic, "blue"), new CampusStatistic("Facilities and services", facilities, "green"), new CampusStatistic("Administrative buildings", administrative, "purple") };
        var percentages = parts.Select(p => buildings.Count == 0 ? 0 : (int)(100d * p.Count / buildings.Count)).ToArray();
        if (buildings.Count > 0)
            foreach (var index in Enumerable.Range(0, parts.Length).OrderByDescending(i => 100d * parts[i].Count / buildings.Count - percentages[i]).Take(100 - percentages.Sum()))
                percentages[index]++;
        return new()
        {
            TotalBuildings = buildings.Count, ActiveBuildings = buildings.Count,
            Colleges = buildings.SelectMany(b => b.Colleges).Select(c => c.Key).Distinct(StringComparer.Ordinal).Count(),
            Facilities = facilities, FoodFacilities = buildings.Count(b => b.Category == "Food"),
            Distribution = parts.Select((p, i) => p with { Percent = percentages[i] }).ToList()
        };
    }
}

public record CampusStatistic(string Label, int Count, string Color, int Percent = 0);
public record DashboardReportDay(DateTime DateUtc, int Maintenance, int LostFound);
public record DashboardReport(int Id, string Title, string Type, string Status, DateTime CreatedAtUtc);
public record DashboardNotification(long Id, string Building, string Kind, string? Status, DateTime CreatedAtUtc, bool Read);
