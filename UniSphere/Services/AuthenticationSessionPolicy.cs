using Microsoft.AspNetCore.Authentication.Cookies;

namespace UniSphere.Services;

public static class AuthenticationSessionPolicy
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);
    public static void Configure(CookieAuthenticationOptions options)
    {
        // Identity's IsPersistent flag controls browser persistence; no credentials are stored here.
        options.ExpireTimeSpan = Lifetime;
        options.SlidingExpiration = true;
    }
}
