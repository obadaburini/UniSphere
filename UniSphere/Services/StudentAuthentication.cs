using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using UniSphere.Constants;
using UniSphere.Models;

namespace UniSphere.Services;

public static class StudentAuthentication
{
    public static async Task ValidateCookieAsync(CookieValidatePrincipalContext context)
    {
        await SecurityStampValidator.ValidatePrincipalAsync(context);
        if (context.Principal?.Identity?.IsAuthenticated != true) return;
        var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.GetUserAsync(context.Principal);
        if (user == null || (!user.EmailConfirmed && await RequiresConfirmationAsync(users, user)))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    }

    public static async Task<bool> RequiresConfirmationAsync(UserManager<ApplicationUser> users, ApplicationUser user)
    {
        var roles = await users.GetRolesAsync(user);
        return roles.Contains(RoleNames.Student) && !roles.Any(role => role is RoleNames.Admin or RoleNames.SuperAdmin or RoleNames.CampusAdmin or RoleNames.LostFoundAdmin or RoleNames.MaintenanceAdmin or RoleNames.TransportationAdmin);
    }
}

public sealed class StudentSignInManager(UserManager<ApplicationUser> users, IHttpContextAccessor context,
    IUserClaimsPrincipalFactory<ApplicationUser> claims, IOptions<IdentityOptions> options,
    ILogger<SignInManager<ApplicationUser>> logger, IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation) : SignInManager<ApplicationUser>(users, context, claims, options, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        await base.CanSignInAsync(user) && (!await StudentAuthentication.RequiresConfirmationAsync(UserManager, user) || user.EmailConfirmed);
}

// Separate named token providers preserve confirmation lifetime while limiting password resets.
public sealed class StudentResetTokenOptions : DataProtectionTokenProviderOptions
{
    public StudentResetTokenOptions() { Name = "StudentPasswordReset"; TokenLifespan = TimeSpan.FromHours(2); }
}
public sealed class StudentResetTokenProvider(Microsoft.AspNetCore.DataProtection.IDataProtectionProvider protection,
    IOptions<StudentResetTokenOptions> options, ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(protection, options, logger);

// Bounded, per-process cooldown applies to unknown IDs too. IP limiter provides a second layer.
public sealed class StudentEmailCooldown : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private readonly object gate = new();
    public bool TryAcquire(string studentId)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(studentId)));
        lock (gate)
        {
            if (cache.TryGetValue(key, out _)) return false;
            cache.Set(key, true, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1), Size = 1 });
            return true;
        }
    }
    public void Dispose() => cache.Dispose();
}
