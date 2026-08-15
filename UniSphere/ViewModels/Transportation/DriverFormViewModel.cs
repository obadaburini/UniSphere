using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Transportation;
public class DriverFormViewModel
{
    public int Id { get; set; }
    [Required, StringLength(100), Display(Name = "Full name")] public string FullName { get; set; } = string.Empty;
    [Required, Display(Name = "User account")] public string ApplicationUserId { get; set; } = string.Empty;
    [Phone, StringLength(30), Display(Name = "Phone number")] public string? PhoneNumber { get; set; }
    [Required, StringLength(50), Display(Name = "License number")] public string LicenseNumber { get; set; } = string.Empty;
    [Display(Name = "Active")] public bool IsActive { get; set; } = true;
}
