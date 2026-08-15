using System.ComponentModel.DataAnnotations;
using UniSphere.Models;

namespace UniSphere.Models.Transportation;

public class DriverProfile
{
    public int Id { get; set; }
    [Required] public string ApplicationUserId { get; set; } = string.Empty;
    public ApplicationUser ApplicationUser { get; set; } = null!;
    [Phone, StringLength(30), Display(Name = "Phone number")] public string? PhoneNumber { get; set; }
    [Required, StringLength(50), Display(Name = "License number")] public string LicenseNumber { get; set; } = string.Empty;
    [Display(Name = "Active")] public bool IsActive { get; set; } = true;
    public ICollection<Trip> Trips { get; set; } = [];
}
