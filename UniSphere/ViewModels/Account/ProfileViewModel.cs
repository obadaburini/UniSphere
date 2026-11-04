using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Account;

public class ProfileViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    public string? StudentId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string RoleLabel { get; set; } = string.Empty;
}
