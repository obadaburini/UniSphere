using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;

public enum BusStatus
{
    Available,

    [Display(Name = "In Trip")]
    InTrip,

    Maintenance
}
