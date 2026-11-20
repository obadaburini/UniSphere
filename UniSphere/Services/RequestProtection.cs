using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Localization;

namespace UniSphere.Services;

public sealed class RequestProtectionLimits
{
    public int ReadRequestsPerMinute { get; set; } = 180;
    public int RoutesPerMinute { get; set; } = 60;
    public int UploadsPerUserPerMinute { get; set; } = 8;
    public int UploadsPerIpPerMinute { get; set; } = 120;
    public int ConcurrentUploads { get; set; } = 4;
}

public static class RequestProtection
{
    public const string Read = "api-read";
    public const string Route = "campus-route";
    public const string Upload = "image-upload";
    public const string RetryMessage = "Too many requests. Please wait {0} seconds and try again.";

    public static IServiceCollection AddRequestProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection("RequestProtection").Get<RequestProtectionLimits>() ?? new();
        if (limits.ReadRequestsPerMinute < 1 || limits.RoutesPerMinute < 1 || limits.UploadsPerUserPerMinute < 1
            || limits.UploadsPerIpPerMinute < 1 || limits.ConcurrentUploads < 1)
            throw new InvalidOperationException("RequestProtection limits must be positive integers.");

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Read, context => Window(Client(context), limits.ReadRequestsPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(Route, context => Window(Client(context), limits.RoutesPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(Upload, _ => RateLimitPartition.GetNoLimiter("upload-policy"));
            // Authentication runs first. Quotas span all upload actions, including OCR drafts.
            // One concurrency partition bounds expensive processing across users on this instance.
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context => IsUpload(context)
                    ? RateLimitPartition.GetConcurrencyLimiter("uploads", _ => new ConcurrencyLimiterOptions
                        { PermitLimit = limits.ConcurrentUploads, QueueLimit = 0 })
                    : RateLimitPartition.GetNoLimiter("other")),
                PartitionedRateLimiter.Create<HttpContext, string>(context => IsUpload(context)
                    ? Window(Client(context), limits.UploadsPerUserPerMinute, TimeSpan.FromMinutes(1))
                    : RateLimitPartition.GetNoLimiter("other")),
                PartitionedRateLimiter.Create<HttpContext, string>(context => IsUpload(context)
                    ? Window(Ip(context), limits.UploadsPerIpPerMinute, TimeSpan.FromMinutes(1))
                    : RateLimitPartition.GetNoLimiter("other")));

            options.AddPolicy("login", context => Window(Ip(context), 20, TimeSpan.FromMinutes(15)));
            options.AddPolicy("student-email", context => Window(
                Ip(context) + ":" + context.Request.RouteValues["action"], 5, TimeSpan.FromMinutes(15)));
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (HttpMethods.IsPost(context.HttpContext.Request.Method) &&
                    context.HttpContext.Request.Path.Equals("/Account/ForgotPassword", StringComparison.OrdinalIgnoreCase))
                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("UniSphere.PasswordRecovery").LogInformation("Password reset request stopped: endpoint rate limit.");

                // A busy concurrency limiter cannot predict release; time windows provide RetryAfter.
                var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)) : 5;
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                response.Headers.CacheControl = "no-store";
                var text = context.HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
                var message = text[RetryMessage, seconds].Value;
                if (context.HttpContext.Request.Headers.Accept.Any(value => value?.Contains("text/html", StringComparison.OrdinalIgnoreCase) == true))
                {
                    response.ContentType = "text/plain; charset=utf-8";
                    await response.WriteAsync(message, cancellationToken);
                }
                else await response.WriteAsJsonAsync(new { message, retryAfterSeconds = seconds }, cancellationToken);
            };
        });
        return services;
    }

    private static bool IsUpload(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == Upload;

    // Do not trust a client-supplied forwarded header. Trusted proxies are configured separately.
    private static string Ip(HttpContext context) => context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";
    private static string Client(HttpContext context) => context.User.Identity?.IsAuthenticated == true
        && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is string id ? "user:" + id : "ip:" + Ip(context);

    private static RateLimitPartition<string> Window(string key, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            { PermitLimit = permits, Window = window, QueueLimit = 0, AutoReplenishment = true });
}
