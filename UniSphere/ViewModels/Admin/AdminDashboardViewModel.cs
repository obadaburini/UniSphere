namespace UniSphere.ViewModels.Admin;

public class AdminDashboardViewModel
{
    public int TotalBuildings { get; set; }
    public int ActiveBuildings { get; set; }
    public int Colleges { get; set; }
    public int Facilities { get; set; }
    public int FoodFacilities { get; set; }
    public IReadOnlyList<CampusStatistic> Distribution { get; set; } = [];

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
