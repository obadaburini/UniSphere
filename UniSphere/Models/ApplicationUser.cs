using Microsoft.AspNetCore.Identity;

namespace UniSphere.Models;

public class ApplicationUser : IdentityUser
{
    public string? StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public Transportation.DriverProfile? DriverProfile { get; set; }
}
