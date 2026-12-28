using System.ComponentModel.DataAnnotations;
namespace UniSphere.ViewModels.Account;

public class StudentEmailViewModel
{
    [Required, StringLength(256)]
    [Display(Name = "Student ID or Email")]
    public string Identifier { get; set; } = "";
}
public class EmailOtpViewModel : StudentEmailViewModel
{
    // This expression is also emitted into jQuery Validation and must use JavaScript-compatible anchors.
    [Required, StringLength(6, MinimumLength = 6, ErrorMessage = "Enter the 6-digit code."),
     RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Enter the 6-digit code.")]
    [Display(Name = "Verification code")]
    public string Code { get; set; } = "";
}
public class ResetPasswordViewModel : StudentEmailViewModel
{
    [Required, StringLength(128)]
    public string Grant { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(100, MinimumLength = 6)]
    [Display(Name = "New Password")]
    public string Password { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The password and confirmation password do not match.")]
    [Display(Name = "Confirm New Password")]
    public string ConfirmPassword { get; set; } = "";
}
public record AuthNoticeViewModel(string Title, string Message, bool ShowResend = false, bool ShowResetRequest = false);
