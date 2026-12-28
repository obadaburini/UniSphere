using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Account;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Enter your current password."), StringLength(512), DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
    [Required(ErrorMessage = "Enter a new password."), StringLength(100, MinimumLength = 6, ErrorMessage = "The new password must contain 6 to 100 characters."), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";
    [Required(ErrorMessage = "Confirm your new password."), Compare(nameof(NewPassword), ErrorMessage = "The new passwords do not match."), DataType(DataType.Password)]
    public string ConfirmNewPassword { get; set; } = "";
}
