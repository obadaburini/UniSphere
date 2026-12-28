using System.ComponentModel.DataAnnotations;

namespace UniSphere.ViewModels.Account;

public sealed class ChangeEmailViewModel
{
    [Required, EmailAddress, StringLength(254), Display(Name = "New email address")]
    public string NewEmail { get; set; } = "";

    [Required, StringLength(512), DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";
}

public sealed class ConfirmEmailChangeViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    [Required, StringLength(4096)]
    public string Token { get; set; } = "";
}
