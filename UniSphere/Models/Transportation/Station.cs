using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UniSphere.Models.Transportation;

public class Station
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(-90, 90)]
    [Column(TypeName = "decimal(9,6)")]
    public decimal? Latitude { get; set; }

    [Range(-180, 180)]
    [Column(TypeName = "decimal(9,6)")]
    public decimal? Longitude { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public ICollection<RouteStation> RouteStations { get; set; } = [];
}
