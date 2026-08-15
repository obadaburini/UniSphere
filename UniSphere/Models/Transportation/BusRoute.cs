using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;

public class BusRoute
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public ICollection<RouteStation> RouteStations { get; set; } = [];
    public ICollection<Trip> Trips { get; set; } = [];
}
