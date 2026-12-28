using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Localization;
using UniSphere.Models;
using UniSphere.Services;

namespace UniSphere.Controllers;

[AllowAnonymous, Route("Account")]
public sealed class MicrosoftAccountController(MicrosoftUniversityOptions settings, MicrosoftUniversityAccounts accounts,
    SignInManager<ApplicationUser> signIn, IStringLocalizer<SharedResource> text) : Controller
{
    [HttpPost("MicrosoftLogin"), ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> MicrosoftLogin(string? returnUrl = null)
    {
        if (!settings.IsReady) return Failure("Microsoft sign-in is not configured yet. Please use your existing account.");
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        var target = Url.Action(nameof(MicrosoftCallback), "MicrosoftAccount", new { returnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null })!;
        return Challenge(signIn.ConfigureExternalAuthenticationProperties(MicrosoftUniversityAuthentication.Scheme, target), MicrosoftUniversityAuthentication.Scheme);
    }

    [HttpGet("MicrosoftCallback"), EnableRateLimiting("login")]
    public async Task<IActionResult> MicrosoftCallback(string? returnUrl = null)
    {
        try
        {
            if (!settings.IsReady) return Failure();
            var info = await signIn.GetExternalLoginInfoAsync();
            if (info == null || info.LoginProvider != MicrosoftUniversityAuthentication.Scheme) return Failure();
            ApplicationUser? user;
            try { user = await accounts.ResolveAsync(info.Principal, info.ProviderKey); }
            catch (DbUpdateException) { return Failure(); }
            catch (SqlException exception) when (exception.Number == 1205) { return Failure(); }
            catch (InvalidOperationException exception) when (exception.GetBaseException() is SqlException { Number: 1205 }) { return Failure(); }
            if (user == null) return Failure();
            var result = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: false);
            if (!result.Succeeded) return Failure();
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action("Index", "Home")!);
        }
        finally { await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme); }
    }

    [HttpGet("MicrosoftLoginFailed")]
    public IActionResult MicrosoftLoginFailed() => Failure();

    [HttpGet("MicrosoftConsentRequired")]
    public IActionResult MicrosoftConsentRequired() => Failure("University Microsoft access requires approval or assignment by your university administrator. Please contact them and try again after they approve the app.");

    private IActionResult Failure(string message = "Microsoft sign-in could not be completed. Use a university member account ending in @zu.edu.jo. Existing accounts with the same email are not linked automatically.")
    {
        TempData["MicrosoftLoginError"] = text[message].Value;
        return RedirectToAction("Login", "Account");
    }
}
