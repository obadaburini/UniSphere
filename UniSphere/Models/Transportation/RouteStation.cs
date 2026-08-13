using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;

public class RouteStation
{
    public int BusRouteId { get; set; }
    public BusRoute BusRoute { get; set; } = null!;

    public int StationId { get; set; }
    public Station Station { get; set; } = null!;

    [Range(1, int.MaxValue, ErrorMessage = "Stop order must be 1 or greater.")]
    public int StopOrder { get; set; }
}
