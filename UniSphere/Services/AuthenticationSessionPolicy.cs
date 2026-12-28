using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;

namespace UniSphere.Services;

public static class AuthenticationSessionPolicy
{
    private const string GuestCookie = "UniSphere.Guest";

    public static bool IsGuest(HttpContext context) =>
        context.User.Identity?.IsAuthenticated != true && context.Request.Cookies[GuestCookie] == "1";

    public static void StartGuest(HttpContext context)
    {
        context.Response.Cookies.Append(GuestCookie, "1", new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/"
        });
    }

    public static Task RedirectToLoginAsync(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (IsGuest(context.HttpContext))
        {
            context.Response.Headers.CacheControl = "no-store";
            var acceptsHtml = context.Request.GetTypedHeaders().Accept
                .Any(type => type.MediaType.Equals("text/html", StringComparison.OrdinalIgnoreCase) && type.Quality != 0);
            if (!HttpMethods.IsGet(context.Request.Method) || !acceptsHtml)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            // Preserve the service path without carrying arbitrary query parameters into auth pages.
            var returnUrl = context.Request.PathBase.Add(context.Request.Path).Value;
            context.Response.Redirect(context.Request.PathBase + "/Account/GuestSignInRequired" +
                QueryString.Create("returnUrl", returnUrl));
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    }

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);
    public static void Configure(CookieAuthenticationOptions options)
    {
        // Identity's IsPersistent flag controls browser persistence; no credentials are stored here.
        options.ExpireTimeSpan = Lifetime;
        options.SlidingExpiration = true;
    }
}
