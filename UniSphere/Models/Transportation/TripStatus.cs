using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Transportation;
public enum TripStatus
{
    Scheduled,
    [Display(Name = "In Progress")] InProgress,
    Completed,
    Cancelled
}
