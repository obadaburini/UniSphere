using System.ComponentModel.DataAnnotations;
namespace UniSphere.ViewModels.Account;
public class LoginViewModel
{
    [Required, StringLength(256)]
    [Display(Name = "Student ID or Email")]
    public string Identifier { get; set; } = "";
    [Required, DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = "";
    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }
}
