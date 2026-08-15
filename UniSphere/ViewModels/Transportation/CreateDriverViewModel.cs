using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Transportation;

public class CreateDriverViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required, StringLength(100, MinimumLength = 6), DataType(DataType.Password), Display(Name = "Initial password")]
    public string Password { get; set; } = string.Empty;
    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The password and confirmation password do not match."), Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
    [Phone, StringLength(30), Display(Name = "Phone number")] public string? PhoneNumber { get; set; }
    [Required, StringLength(50), Display(Name = "License number")] public string LicenseNumber { get; set; } = string.Empty;
    [Display(Name = "Active")] public bool IsActive { get; set; } = true;
}
