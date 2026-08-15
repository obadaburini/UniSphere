using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;

public class Bus
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    [Display(Name = "Bus number")]
    public string BusNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    [Display(Name = "Plate number")]
    public string PlateNumber { get; set; } = string.Empty;

    [Range(1, 200, ErrorMessage = "Capacity must be between 1 and 200 passengers.")]
    public int Capacity { get; set; }

    [EnumDataType(typeof(BusStatus))]
    public BusStatus Status { get; set; } = BusStatus.Available;
    public ICollection<Trip> Trips { get; set; } = [];
}
