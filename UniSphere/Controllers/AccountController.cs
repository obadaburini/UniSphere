using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.Services.Email;
using UniSphere.ViewModels.Account;

namespace UniSphere.Controllers;

[Authorize]
public class AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    StudentAuthEmailService email, StudentEmailCooldown cooldown, ILogger<AccountController>? logger = null) : Controller
{
    [AllowAnonymous, HttpGet]
    public IActionResult Register() => View();

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(model.StudentId ?? "", @"\A[0-9]{1,64}\z"))
            ModelState.AddModelError(nameof(model.StudentId), Text("Enter digits only for your Student ID."));
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(model.Email) || string.IsNullOrWhiteSpace(model.Email))
            ModelState.AddModelError(nameof(model.Email), Text("Enter a valid email address."));
        if (!ModelState.IsValid) return View(model);
        var existing = await users.Users.SingleOrDefaultAsync(x => x.StudentId == model.StudentId);
        // Reserve IDs belonging to legacy accounts even when a collision prevented automatic backfill.
        existing ??= await users.FindByEmailAsync(model.StudentId + "@zu.edu.jo") ?? await users.FindByEmailAsync(model.StudentId + "@edu.zu.jo");
        if (existing != null)
        {
            var pending = !existing.EmailConfirmed && await StudentAuthentication.RequiresConfirmationAsync(users, existing) &&
                !await users.IsLockedOutAsync(existing) && await users.CheckPasswordAsync(existing, model.Password);
            ModelState.AddModelError(nameof(model.StudentId), Text(pending
                ? "An account already exists for this Student ID, but it has not been verified yet."
                : "A student account with this Student ID already exists."));
            if (pending) ViewData["VerificationIdentifier"] = model.StudentId;
            return View(model);
        }
        var address = model.Email.Trim();
        var existingEmail = await users.FindByEmailAsync(address) ?? await users.FindByNameAsync(address);
        if (existingEmail != null)
        {
            ModelState.AddModelError(nameof(model.Email), Text("An account with this email already exists."));
            if (!existingEmail.EmailConfirmed && await StudentAuthentication.RequiresConfirmationAsync(users, existingEmail) &&
                !await users.IsLockedOutAsync(existingEmail) && await users.CheckPasswordAsync(existingEmail, model.Password))
                ViewData["VerificationIdentifier"] = existingEmail.Email;
            return View(model);
        }
        var user = new ApplicationUser { FullName = model.FullName.Trim(), StudentId = model.StudentId, Email = address, UserName = address, LockoutEnabled = true };
        IdentityResult created;
        try { created = await users.CreateAsync(user, model.Password); }
        catch (DbUpdateException) // Unique indexes also prevent simultaneous duplicate registrations.
        {
            ModelState.AddModelError(string.Empty, Text("An account with this Student ID or email already exists."));
            return View(model);
        }
        if (!created.Succeeded) { AddErrors(created); return View(model); }
        var role = await users.AddToRoleAsync(user, RoleNames.Student);
        if (!role.Succeeded) { await users.DeleteAsync(user); AddErrors(role); return View(model); }
        await email.SendConfirmationAsync(user, HttpContext.RequestAborted);
        TempData["OtpIdentifier"] = user.Email;
        return RedirectToAction(nameof(VerifyEmail));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null) { ViewData["ReturnUrl"] = returnUrl; return View(); }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public IActionResult Guest()
    {
        if (User.Identity?.IsAuthenticated != true)
            AuthenticationSessionPolicy.StartGuest(HttpContext);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous, HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult GuestSignInRequired(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
        return View();
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(model);
        var user = await ResolveAsync(model.Identifier);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, Text("Invalid login attempt."));
            return View(model);
        }
        var student = await StudentAuthentication.RequiresConfirmationAsync(users, user);
        {
            // Count failed passwords exactly once for every role, including legacy accounts.
            if (!await users.GetLockoutEnabledAsync(user) && !(await users.SetLockoutEnabledAsync(user, true)).Succeeded)
                return LoginError(model, "Invalid login attempt.");
            if (await users.IsLockedOutAsync(user)) return LoginError(model, "Your account has been temporarily locked for 1 hour because of repeated failed login attempts. You can use Forgot Password if needed.");
            if (!await users.CheckPasswordAsync(user, model.Password))
            {
                if (!(await users.AccessFailedAsync(user)).Succeeded) return LoginError(model, "Invalid login attempt.");
                if (await users.IsLockedOutAsync(user)) return LoginError(model, "Your account has been temporarily locked for 1 hour because of repeated failed login attempts. You can use Forgot Password if needed.");
                return LoginError(model, (await users.GetAccessFailedCountAsync(user)) switch
                {
                    3 => "Incorrect password. You have 2 attempts remaining before your account is temporarily locked.",
                    4 => "Incorrect password. You have 1 attempt remaining before your account is temporarily locked.",
                    _ => "Invalid login attempt."
                });
            }
        }
        var result = await signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded) return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action("Index", "Home")!);
        if (result.IsNotAllowed && student && !user.EmailConfirmed)
        {
            ModelState.AddModelError(string.Empty, Text("Your account has not been verified yet."));
            ViewData["VerificationIdentifier"] = model.Identifier.Trim();
            return View(model);
        }
        return LoginError(model, "Invalid login attempt.");
    }

    private IActionResult LoginError(LoginViewModel model, string message)
    {
        ModelState.AddModelError(string.Empty, Text(message));
        return View(nameof(Login), model);
    }

    private async Task<ApplicationUser?> ResolveAsync(string identifier)
    {
        identifier = identifier.Trim();
        if (System.Text.RegularExpressions.Regex.IsMatch(identifier, @"\A[0-9]+\z"))
        {
            var student = await users.Users.SingleOrDefaultAsync(x => x.StudentId == identifier);
            return student != null && await StudentAuthentication.RequiresConfirmationAsync(users, student) ? student : null;
        }
        return await users.FindByEmailAsync(identifier) ?? await users.FindByNameAsync(identifier);
    }
    private async Task<ApplicationUser?> StudentAsync(string identifier)
    {
        var user = await ResolveAsync(NormalizeRecoveryIdentifier(identifier));
        return user != null && await StudentAuthentication.RequiresConfirmationAsync(users, user) ? user : null;
    }

    private static string NormalizeRecoveryIdentifier(string identifier)
    {
        var value = identifier.Trim();
        // Arabic keyboards can enter either digit set. Leave email addresses and usernames untouched.
        if (!value.All(c => c is >= '0' and <= '9' or >= '\u0660' and <= '\u0669' or >= '\u06f0' and <= '\u06f9'))
            return value;
        return new string(value.Select(c => c switch
        {
            >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
            >= '\u06f0' and <= '\u06f9' => (char)('0' + c - '\u06f0'),
            _ => c
        }).ToArray());
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout() { await signIn.SignOutAsync(); return RedirectToAction("Index", "Home"); }

    [Authorize, HttpGet]
    public async Task<IActionResult> Profile()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        return View(await ProfileModelAsync(user));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024), EnableRateLimiting(RequestProtection.Upload)]
    public async Task<IActionResult> Profile(ProfileViewModel model, [FromServices] ProfilePhotoService photos, CancellationToken token)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (ModelState.IsValid)
        {
            try
            {
                var result = await photos.SaveAsync(user.Id, model.FullName, model.ProfilePhoto, model.RemoveProfilePhoto, token);
                if (result.Succeeded)
                {
                    TempData["SuccessMessage"] = "Your profile was updated successfully.";
                    if (Request.Headers["X-UniSphere-Profile"] == "1")
                        return Json(new { saved = true, redirectUrl = Url.Action(nameof(Profile)) });
                    return RedirectToAction(nameof(Profile));
                }
                AddErrors(result);
            }
            catch (InvalidDataException ex) { ModelState.AddModelError(nameof(model.ProfilePhoto), Text(ex.Message)); }
            catch (Exception ex) when (ex is IOException or Microsoft.EntityFrameworkCore.DbUpdateException)
            { ModelState.AddModelError(string.Empty, Text("Your profile could not be saved. Please try again.")); }
        }
        if (Request.Headers["X-UniSphere-Profile"] == "1")
            return Json(new { saved = false, errors = ModelState.ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()) });
        var current = await ProfileModelAsync(user);
        current.FullName = model.FullName;
        return View(current);
    }

    [Authorize, HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ProfilePhoto([FromServices] UniSphere.Services.LostAndFound.ILostAndFoundImageStorage images, CancellationToken token)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (string.IsNullOrEmpty(user.ProfileImagePath)) return NotFound();
        return await UniSphere.Services.LostAndFound.LostAndFoundImageResponse.CreateAsync(this, images, user.ProfileImagePath, true, token);
    }

    private async Task<ProfileViewModel> ProfileModelAsync(ApplicationUser user)
    {
        ViewData["CanChangePassword"] = await users.HasPasswordAsync(user);
        ViewData["CanChangeEmail"] = await StudentAuthentication.RequiresConfirmationAsync(users, user) && await users.HasPasswordAsync(user);
        return new ProfileViewModel
        {
            FullName = user.FullName,
            StudentId = user.StudentId,
            Email = user.Email ?? user.UserName ?? "",
            ProfileImageUrl = user.ProfileImagePath == null ? null : Url.Action(nameof(ProfilePhoto), new { v = Path.GetFileNameWithoutExtension(user.ProfileImagePath) })
        };
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> ChangeEmail()
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!await StudentAuthentication.RequiresConfirmationAsync(users, user) || !await users.HasPasswordAsync(user)) return Forbid();
        return View(new ChangeEmailViewModel());
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> ChangeEmail(ChangeEmailViewModel model, [FromServices] IEmailSender sender)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!await StudentAuthentication.RequiresConfirmationAsync(users, user) || !await users.HasPasswordAsync(user)) return Forbid();
        if (!ModelState.IsValid) return View(model);
        if (!await users.CheckPasswordAsync(user, model.CurrentPassword))
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), Text("Incorrect password."));
            return View(model);
        }
        var address = model.NewEmail.Trim();
        if (users.NormalizeEmail(address) == user.NormalizedEmail)
            ModelState.AddModelError(nameof(model.NewEmail), Text("Choose a different email address."));
        if (await users.FindByEmailAsync(address) != null || await users.FindByNameAsync(address) != null)
            ModelState.AddModelError(nameof(model.NewEmail), Text("An account with this email already exists."));
        if (!ModelState.IsValid) return View(model);
        if (!cooldown.TryAcquire("EmailChange:" + user.Id))
        {
            ModelState.AddModelError("", Text("Please wait a minute before requesting another email."));
            return View(model);
        }
        var token = await users.GenerateChangeEmailTokenAsync(user, address);
        var link = Url.Action(nameof(ConfirmEmailChange), "Account", new { email = address, token }, Request.Scheme)!;
        var instruction = Text("Confirm your new email address using the link below. Your current email stays active until you confirm.");
        var label = Text("Confirm email change");
        var html = "<p>" + System.Text.Encodings.Web.HtmlEncoder.Default.Encode(instruction) + "</p><p><a href=\""
            + System.Text.Encodings.Web.HtmlEncoder.Default.Encode(link) + "\">"
            + System.Text.Encodings.Web.HtmlEncoder.Default.Encode(label) + "</a></p>";
        bool sent;
        try { sent = await sender.SendAsync(address, "UniSphere - " + label, html, instruction + "\n\n" + link, HttpContext.RequestAborted); }
        catch (Exception ex) when (ex is not OperationCanceledException) { sent = false; }
        if (!sent)
        {
            ModelState.AddModelError("", Text("The verification email could not be sent. Please try again."));
            return View(model);
        }
        TempData["SuccessMessage"] = "Check your new email for the confirmation link. Your current email has not changed yet.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult ConfirmEmailChange(string email, string token)
        => View(new ConfirmEmailChangeViewModel { Email = email, Token = token });

    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> ConfirmEmailChange(ConfirmEmailChangeViewModel model, [FromServices] UniSphere.Data.ApplicationDbContext db)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!await StudentAuthentication.RequiresConfirmationAsync(users, user) || !await users.HasPasswordAsync(user)) return Forbid();
        if (!ModelState.IsValid) return View(model);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var owner = await users.FindByEmailAsync(model.Email) ?? await users.FindByNameAsync(model.Email);
        if (owner != null)
        {
            ModelState.AddModelError("", Text("This confirmation link is invalid, expired, or already used."));
            return View(model);
        }
        var previous = user.Email;
        var result = await users.ChangeEmailAsync(user, model.Email, model.Token);
        if (result.Succeeded && string.Equals(user.UserName, previous, StringComparison.OrdinalIgnoreCase))
            result = await users.SetUserNameAsync(user, model.Email);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", Text("This confirmation link is invalid, expired, or already used."));
            return View(model);
        }
        await transaction.CommitAsync();
        await signIn.RefreshSignInAsync(user);
        TempData["SuccessMessage"] = "Your email address was updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        if (!await users.HasPasswordAsync(user)) ModelState.AddModelError("", Text("This account uses external sign-in."));
        if (ModelState.IsValid && string.Equals(model.CurrentPassword, model.NewPassword, StringComparison.Ordinal))
            ModelState.AddModelError(nameof(model.NewPassword), Text("Choose a different password from your current password."));
        if (ModelState.IsValid)
        {
            var result = await users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (result.Succeeded)
            {
                await signIn.RefreshSignInAsync(user);
                if (Request.Headers["X-UniSphere-Password"] == "1")
                    return Json(new { changed = true, message = Text("Your password was changed successfully.") });
                TempData["SuccessMessage"] = "Your password was changed successfully.";
                return RedirectToAction(nameof(Profile));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("", Text(error.Code == "PasswordMismatch"
                    ? "Your current password is incorrect." : "The new password does not meet the password requirements."));
        }
        if (Request.Headers["X-UniSphere-Password"] == "1")
            return Json(new { changed = false, errors = ModelState.ToDictionary(x => x.Key,
                x => x.Value!.Errors.Select(e => Text(e.ErrorMessage)).ToArray()) });
        ViewData["PasswordErrors"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => Text(e.ErrorMessage)).ToArray();
        ModelState.Clear(); // Never redisplay submitted passwords.
        return View(nameof(Profile), await ProfileModelAsync(user));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult AccessDenied() => View();

    [AllowAnonymous, HttpGet]
    public IActionResult VerifyEmail()
    {
        return View(new EmailOtpViewModel { Identifier = TempData.Peek("OtpIdentifier") as string ?? "" });
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> VerifyEmail(EmailOtpViewModel model)
    {
        if (!ModelState.IsValid) return OtpFailure(model);
        var user = await StudentAsync(model.Identifier);
        if (user != null && await email.VerifyEmailAsync(user.Email!, model.Code, HttpContext.RequestAborted))
        {
            TempData.Remove("OtpIdentifier");
            // The code proves mailbox ownership once. Do not bypass lockout or existing two-factor requirements.
            if (await signIn.CanSignInAsync(user) && !await users.IsLockedOutAsync(user) && !await users.GetTwoFactorEnabledAsync(user))
            {
                await signIn.SignInAsync(user, isPersistent: false);
                return OtpSuccess("Index", "Home");
            }
            return OtpSuccess(nameof(Login), "Account");
        }
        ModelState.AddModelError(nameof(model.Code), Text("Invalid or expired code. Request a new code."));
        return OtpFailure(model);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ResendVerification(string? identifier = null) => View(new StudentEmailViewModel { Identifier = identifier is { Length: <= 256 } ? identifier : "" });
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> ResendVerification(StudentEmailViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await StudentAsync(model.Identifier);
        if (cooldown.TryAcquire("EmailVerification:" + (user?.Id ?? users.NormalizeEmail(model.Identifier.Trim()))))
            if (user != null && !user.EmailConfirmed) await email.SendConfirmationAsync(user, HttpContext.RequestAborted);
        TempData["OtpIdentifier"] = model.Identifier.Trim();
        TempData["OtpRequested"] = true;
        return RedirectToAction(nameof(VerifyEmail));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ForgotPassword() => View(new StudentEmailViewModel());
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> ForgotPassword(StudentEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            logger?.LogInformation("Password reset request stopped: invalid form.");
            return View(model);
        }
        var identifier = NormalizeRecoveryIdentifier(model.Identifier);
        var user = await ResolveAsync(identifier);
        if (!cooldown.TryAcquire("PasswordReset:" + (user?.Id ?? users.NormalizeEmail(identifier))))
            logger?.LogInformation("Password reset request stopped: request cooldown.");
        else if (user == null)
            logger?.LogInformation("Password reset request stopped: no matching account.");
        else
            await email.SendResetAsync(user, HttpContext.RequestAborted);
        TempData["OtpIdentifier"] = model.Identifier.Trim();
        TempData["OtpRequested"] = true;
        return RedirectToAction(nameof(VerifyResetCode));
    }
    [AllowAnonymous, HttpGet]
    public IActionResult VerifyResetCode()
    {
        return View(new EmailOtpViewModel { Identifier = TempData.Peek("OtpIdentifier") as string ?? "" });
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> VerifyResetCode(EmailOtpViewModel model)
    {
        if (!ModelState.IsValid) return OtpFailure(model);
        var user = await StudentAsync(model.Identifier);
        var grant = user == null ? null : await email.VerifyResetCodeAsync(user.Email!, model.Code, HttpContext.RequestAborted);
        if (grant != null)
        {
            TempData["ResetIdentifier"] = model.Identifier.Trim();
            TempData["ResetGrant"] = grant;
            return OtpSuccess(nameof(ResetPassword), "Account");
        }
        ModelState.AddModelError(nameof(model.Code), Text("Invalid or expired code. Request a new code."));
        return OtpFailure(model);
    }
    [AllowAnonymous, HttpGet]
    public IActionResult ResetPassword()
    {
        var grant = TempData["ResetGrant"] as string;
        var identifier = TempData["ResetIdentifier"] as string;
        return grant != null && identifier != null ? View(new ResetPasswordViewModel { Identifier = identifier, Grant = grant }) : RedirectToAction(nameof(ForgotPassword));
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("student-email")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await StudentAsync(model.Identifier);
        var result = user == null ? IdentityResult.Failed(new IdentityError { Code = "InvalidCode" }) :
            await email.ResetPasswordAsync(user.Email!, model.Grant, model.Password, HttpContext.RequestAborted);
        if (result.Succeeded) return RedirectToAction(nameof(PasswordResetComplete));
        ModelState.AddModelError(string.Empty, Text(result.Errors.Any(x => x.Code == "InvalidCode")
            ? "Invalid or expired code. Request a new code." : "Choose a stronger password that meets the password requirements."));
        return View(model);
    }
    [AllowAnonymous, HttpGet]
    public IActionResult PasswordResetComplete() => View("AuthNotice", new AuthNoticeViewModel("Password reset complete", "Your password has been reset successfully."));
    // Enhanced OTP forms wait for this explicit confirmation before animating.
    // Ordinary browser POSTs retain their original view/redirect behavior.
    private bool IsEnhancedOtp => Request.Headers["X-UniSphere-Otp"] == "1";
    private IActionResult OtpSuccess(string action, string controller) => IsEnhancedOtp
        ? Json(new { verified = true, redirectUrl = Url.Action(action, controller) })
        : RedirectToAction(action, controller);
    private IActionResult OtpFailure(EmailOtpViewModel model) => IsEnhancedOtp
        ? Json(new { verified = false, errors = ModelState.ToDictionary(entry => entry.Key,
            entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray()) })
        : View(model);
    private string Text(string key) => HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[key];
    private void AddErrors(IdentityResult result) { foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description); }
}
