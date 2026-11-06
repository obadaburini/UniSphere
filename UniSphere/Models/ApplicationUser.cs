using Microsoft.AspNetCore.Identity;

namespace UniSphere.Models;

public class ApplicationUser : IdentityUser
{
    public string? StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.MaxLength(160)]
    public string? ProfileImagePath { get; set; }
}
