using System.ComponentModel.DataAnnotations;
namespace UniSphere.ViewModels.Admin;
public class AdminUserForm
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)] public string Password { get; set; } = "";
    [Required] public string Responsibility { get; set; } = "";
}
public record AdminUserRow(string Id, string FullName, string Email, string Responsibility, bool Active, bool Protected);
