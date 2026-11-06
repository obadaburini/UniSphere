using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Account;

public class ProfileViewModel
{
    [Required, StringLength(100), Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    public string? StudentId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string RoleLabel { get; set; } = string.Empty;
    public IFormFile? ProfilePhoto { get; set; }
    public bool RemoveProfilePhoto { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string? ProfileImageUrl { get; set; }
}
