using Microsoft.AspNetCore.Mvc.Rendering;
using UniSphere.Models.Transportation;

namespace UniSphere.ViewModels.Transportation;

public class BusRouteDetailsViewModel
{
    public BusRoute Route { get; set; } = null!;
    public AddStationViewModel NewStation { get; set; } = new();
    public IReadOnlyList<SelectListItem> AvailableStations { get; set; } = [];
}
