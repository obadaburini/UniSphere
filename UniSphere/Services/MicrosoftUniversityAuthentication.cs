using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Services;

public sealed class MicrosoftUniversityOptions
{
    public bool Enabled { get; set; }
    // The app registration lives here; users are authorized by UniversityTenantId below.
    public string RegistrationTenantId { get; set; } = "";
    public string UniversityTenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public bool IsReady => Enabled && Guid.TryParse(RegistrationTenantId, out var registration) && registration != Guid.Empty
        && Guid.TryParse(UniversityTenantId, out var university) && university != Guid.Empty
        && Guid.TryParse(ClientId, out var client) && client != Guid.Empty && !string.IsNullOrWhiteSpace(ClientSecret);
}

public static class MicrosoftUniversityAuthentication
{
    public const string Scheme = "MicrosoftUniversity";
    public const string CallbackPath = "/signin-microsoft";

    public static IServiceCollection AddUniversityMicrosoft(this IServiceCollection services, IConfiguration config)
    {
        var settings = config.GetSection("Authentication:Microsoft").Get<MicrosoftUniversityOptions>() ?? new();
        services.AddSingleton(settings);
        services.AddScoped<MicrosoftUniversityAccounts>();
        if (!settings.IsReady) return services;
        services.AddAuthentication().AddOpenIdConnect(Scheme, "Microsoft", options =>
        {
            options.SignInScheme = IdentityConstants.ExternalScheme;
            // The multitenant registration can live in a tenant we own. Only the
            // university tenant is accepted by the issuer validator and claim check.
            options.Authority = "https://login.microsoftonline.com/organizations/v2.0";
            options.ClientId = settings.ClientId;
            options.ClientSecret = settings.ClientSecret;
            options.CallbackPath = CallbackPath;
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.UsePkce = true;
            options.RequireHttpsMetadata = true;
            options.MapInboundClaims = false;
            // Re-check the validated issuer when consuming Identity's protected external cookie.
            options.ClaimActions.Remove("iss");
            options.SaveTokens = false;
            options.GetClaimsFromUserInfoEndpoint = false;
            options.Scope.Clear();
            foreach (var scope in new[] { "openid", "profile", "email" }) options.Scope.Add(scope);
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.IssuerValidator = (issuer, token, _) =>
                ValidateUniversityIssuer(issuer, token, settings);
            options.TokenValidationParameters.ValidateAudience = true;
            options.TokenValidationParameters.ValidateLifetime = true;
            options.TokenValidationParameters.NameClaimType = "name";
            // Provider roles are never application roles. Identity builds the final application principal.
            options.TokenValidationParameters.RoleClaimType = "unisphere-unused-provider-role";
            options.Events.OnTokenValidated = context =>
            {
                var universityIdentity = ReadIdentity(context.Principal, settings);
                if (universityIdentity == null) context.Fail("University account required.");
                else
                {
                    var identity = (ClaimsIdentity)context.Principal!.Identity!;
                    foreach (var claim in identity.FindAll(ClaimTypes.NameIdentifier).ToArray()) identity.RemoveClaim(claim);
                    identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, universityIdentity.Key));
                }
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = async context =>
            {
                context.HandleResponse();
                await context.HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
                var description = context.Failure?.Message ?? "";
                var needsAdmin = new[] { "AADSTS90093", "AADSTS90094", "AADSTS65001", "AADSTS50105" }
                    .Any(code => description.Contains(code, StringComparison.Ordinal));
                context.Response.Redirect(needsAdmin ? "/Account/MicrosoftConsentRequired" : "/Account/MicrosoftLoginFailed");
            };
        });
        return services;
    }

    private static string ValidateUniversityIssuer(string issuer, SecurityToken token, MicrosoftUniversityOptions settings)
    {
        var tenantClaims = token switch
        {
            JsonWebToken jwt => jwt.Claims.Where(c => c.Type == "tid").Select(c => c.Value).ToArray(),
            JwtSecurityToken jwt => jwt.Claims.Where(c => c.Type == "tid").Select(c => c.Value).ToArray(),
            _ => []
        };
        if (Guid.TryParse(settings.UniversityTenantId, out var expected) && expected != Guid.Empty
            && tenantClaims.Length == 1 && Guid.TryParse(tenantClaims[0], out var actual) && actual == expected
            && issuer == $"https://login.microsoftonline.com/{expected:D}/v2.0") return issuer;
        throw new SecurityTokenInvalidIssuerException("The token was not issued by the configured university tenant.");
    }

    // Only call with the principal from the validated OIDC handler / protected external cookie.
    // Email is an eligibility condition, never the account's identity or an account-linking key.
    public static UniversityMicrosoftIdentity? ReadIdentity(ClaimsPrincipal? principal, MicrosoftUniversityOptions settings)
    {
        string? One(string name) => principal?.FindAll(name).Select(c => c.Value).ToArray() is { Length: 1 } values ? values[0] : null;
        if (principal?.Identity?.IsAuthenticated != true || !Guid.TryParse(settings.UniversityTenantId, out var expected)
            || !Guid.TryParse(One("tid"), out var tenant) || tenant != expected
            || !Guid.TryParse(One("oid"), out var oid) || oid == Guid.Empty || One("acct") != "0"
            || One("iss") != $"https://login.microsoftonline.com/{expected:D}/v2.0") return null;
        var email = One("email");
        if (email == null || !MailAddress.TryCreate(email, out var address)
            || address.Address != email || !string.Equals(address.Host, "zu.edu.jo", StringComparison.OrdinalIgnoreCase)
            || email.Any(char.IsWhiteSpace)) return null;
        return new($"{tenant:D}:{oid:D}", email, One("name") ?? "");
    }
}

public sealed record UniversityMicrosoftIdentity(string Key, string Email, string FullName);

public sealed class MicrosoftUniversityAccounts(ApplicationDbContext db, UserManager<ApplicationUser> users,
    MicrosoftUniversityOptions settings)
{
    public async Task<ApplicationUser?> ResolveAsync(ClaimsPrincipal principal, string providerKey)
    {
        var identity = MicrosoftUniversityAuthentication.ReadIdentity(principal, settings);
        if (identity == null || providerKey != identity.Key) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existing = await users.FindByLoginAsync(MicrosoftUniversityAuthentication.Scheme, identity.Key);
        if (existing != null)
        {
            // Do not allow a privileged account to enter through this experimental student-only path.
            if ((await users.GetRolesAsync(existing)).Any(r => r != RoleNames.Student)) return null;
            await transaction.CommitAsync();
            return existing;
        }
        // Never attach to an existing local user just because their email matches.
        if (await users.FindByEmailAsync(identity.Email) != null || await users.FindByNameAsync(identity.Email) != null) return null;
        var user = new ApplicationUser
        {
            UserName = "ms-" + identity.Key.Replace(':', '-'), Email = identity.Email,
            FullName = identity.FullName.Length <= 256 ? identity.FullName : identity.FullName[..256],
            EmailConfirmed = true, LockoutEnabled = true
        };
        // Identity's unique normalized username and provider/key PK protect simultaneous first logins.
        // All three writes commit together; failures cannot leave orphaned accounts.
        if (!(await users.CreateAsync(user)).Succeeded
            || !(await users.AddLoginAsync(user, new UserLoginInfo(MicrosoftUniversityAuthentication.Scheme, identity.Key, "Microsoft"))).Succeeded
            || !(await users.AddToRoleAsync(user, RoleNames.Student)).Succeeded) return null;
        await transaction.CommitAsync();
        return user;
    }
}
