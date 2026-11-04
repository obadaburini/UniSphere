using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UniSphere.Services;

internal static class RequestProtectionChecks
{
    public static async Task RunAsync()
    {
        var checks = 0;
        void Check(bool ok, string label) { if (!ok) throw new InvalidOperationException("FAILED: " + label); checks++; Console.WriteLine("PASS: " + label); }
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Configuration.Sources.Clear(); // No application startup, database, secrets or providers.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RequestProtection:ReadRequestsPerMinute"] = "2", ["RequestProtection:RoutesPerMinute"] = "2",
            ["RequestProtection:UploadsPerUserPerMinute"] = "2", ["RequestProtection:UploadsPerIpPerMinute"] = "3",
            ["RequestProtection:ConcurrentUploads"] = "1"
        });
        builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddUniSphereLocalization(); builder.Services.AddRequestProtection(builder.Configuration);
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(UniSphere.Controllers.CampusController).Assembly);
        builder.Services.AddAuthentication("Fixture").AddCookie("Fixture", options =>
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; });
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        app.Use(async (context, next) =>
        {
            // Test-only principal/IP injection; never present in the production pipeline.
            context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["X-Fixture-Ip"].FirstOrDefault() ?? "10.0.0.1");
            if (context.Request.Headers["X-Fixture-User"].FirstOrDefault() is string user)
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], "Fixture"));
            await next(context);
        });
        app.UseRouting(); app.UseRequestLocalization(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        app.MapControllerRoute("areas", "{area:exists}/{controller}/{action}/{id?}");
        app.MapControllerRoute("default", "{controller}/{action}/{id?}");
        foreach (var path in new[] { "/read/a", "/read/b" }) app.MapGet(path, () => Results.Ok()).RequireRateLimiting(RequestProtection.Read);
        app.MapGet("/route", () => Results.Ok()).RequireRateLimiting(RequestProtection.Route);
        app.MapGet("/other", () => Results.Ok());
        app.MapPost("/login", () => Results.Ok()).RequireRateLimiting("login");
        app.MapPost("/mail/{action}", () => Results.Ok()).RequireRateLimiting("student-email");
        foreach (var path in new[] { "/upload/a", "/upload/b", "/upload/hold" })
            app.MapPost(path, async (HttpContext context) =>
            {
                Interlocked.Increment(ref calls);
                if (context.Request.Path == "/upload/hold") { entered.TrySetResult(); await release.Task.WaitAsync(context.RequestAborted); }
                return Results.Ok();
            }).RequireRateLimiting(RequestProtection.Upload);
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()), Timeout = TimeSpan.FromSeconds(10) };
        async Task<HttpResponseMessage> Send(string path, string? user = null, string ip = "10.0.0.1", string accept = "application/json", string language = "en")
        {
            using var request = new HttpRequestMessage(path.StartsWith("/read") || path is "/route" or "/other" ? HttpMethod.Get : HttpMethod.Post, path);
            if (user != null) request.Headers.Add("X-Fixture-User", user);
            request.Headers.Add("X-Fixture-Ip", ip); request.Headers.Add("Accept", accept); request.Headers.Add("Accept-Language", language);
            request.Headers.Add("X-Forwarded-For", Guid.NewGuid().ToString()); // Cannot bypass a production quota.
            return await client.SendAsync(request);
        }
        async Task<bool> Status(string path, HttpStatusCode expected, string? user = null, string ip = "10.0.0.1")
        { using var response = await Send(path, user, ip); return response.StatusCode == expected; }
        try
        {
            var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).ToList();
            foreach (var (type, action) in new (Type, string)[]
            {
                (typeof(UniSphere.Controllers.LostAndFoundController), "Create"),
                (typeof(UniSphere.Controllers.LostAndFoundController), "Edit"),
                (typeof(UniSphere.Areas.Admin.Controllers.LostAndFoundController), "Edit"),
                (typeof(UniSphere.Controllers.MaintenanceController), "Create"),
                (typeof(UniSphere.Areas.Admin.Controllers.CampusController), "CreateBuilding"),
                (typeof(UniSphere.Areas.Admin.Controllers.CampusController), "EditBuilding")
            })
            {
                var matches = endpoints.Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } descriptor
                    && descriptor.ControllerTypeInfo.AsType() == type && descriptor.ActionName == action
                    && endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true).ToList();
                Check(matches.Count > 0 && matches.All(endpoint => endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == RequestProtection.Upload),
                    "Actual MVC upload policy overrides the class read policy: " + type.FullName + "." + action);
            }
            Check(await Status("/LostAndFound/Create", HttpStatusCode.Unauthorized), "Actual anonymous upload is denied by authorization before throttling or processing");
            Check(await Status("/read/a", HttpStatusCode.OK), "Normal anonymous read succeeds");
            Check(await Status("/read/b", HttpStatusCode.OK), "Read allowance is shared across actions");
            using (var rejected = await Send("/read/a"))
            {
                Check(rejected.StatusCode == HttpStatusCode.TooManyRequests, "Excess read returns 429 despite changing forwarded header");
                Check(rejected.Headers.RetryAfter?.Delta?.TotalSeconds is >= 1 and <= 60, "Retry-After describes the actual remaining read window");
                using var json = JsonDocument.Parse(await rejected.Content.ReadAsStringAsync());
                Check(json.RootElement.GetProperty("message").GetString()!.Contains("seconds") && json.RootElement.GetProperty("retryAfterSeconds").GetInt32() > 0, "API rejection supplies a JSON wait message");
                Check(rejected.Headers.CacheControl?.NoStore == true, "Rejections are not cached");
            }
            Check(await Status("/read/a", HttpStatusCode.OK, "student-a"), "Authenticated quota is independent of anonymous exhaustion");
            Check(await Status("/read/b", HttpStatusCode.OK, "student-a"), "Normal authenticated reads succeed");
            Check(await Status("/read/a", HttpStatusCode.TooManyRequests, "student-a", "10.0.0.2"), "User quota persists across IP changes");
            Check(await Status("/read/a", HttpStatusCode.OK, "student-b"), "Different students behind one IP have independent read allowances");
            Check(await Status("/route", HttpStatusCode.OK) && await Status("/route", HttpStatusCode.OK), "Route allowance is independent of read exhaustion");
            Check(await Status("/route", HttpStatusCode.TooManyRequests), "Excess routes are rejected");
            Check(await Status("/other", HttpStatusCode.OK), "Unrelated pages stay available after throttling");
            Check(await Status("/upload/a", HttpStatusCode.OK, "uploader", "10.0.1.1"), "Normal upload succeeds");
            Check(await Status("/upload/b", HttpStatusCode.OK, "uploader", "10.0.1.2"), "Upload allowance spans actions");
            var before = calls;
            Check(await Status("/upload/a", HttpStatusCode.TooManyRequests, "uploader", "10.0.1.3") && calls == before, "Excess upload cannot reach expensive processing or bypass its quota by changing IP");
            Check(await Status("/upload/a", HttpStatusCode.OK, "other-uploader", "10.0.1.3"), "Different uploader retains an independent allowance");
            for (var i = 0; i < 3; i++) Check(await Status("/upload/a", HttpStatusCode.OK, "ip-user-" + i, "10.0.2.1"), "Shared IP permits normal upload: " + i);
            Check(await Status("/upload/b", HttpStatusCode.TooManyRequests, "ip-user-4", "::ffff:10.0.2.1"), "Upload IP budget is shared across users and normalizes mapped IPv6");
            var held = Send("/upload/hold", "slow-user", "10.0.3.1");
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using (var busy = await Send("/upload/a", "busy-user", "10.0.3.2")) Check(busy.StatusCode == HttpStatusCode.TooManyRequests && busy.Headers.RetryAfter?.Delta == TimeSpan.FromSeconds(5), "Upload concurrency is bounded across users without queuing");
            Check(await Status("/read/a", HttpStatusCode.OK, "reader", "10.0.3.3"), "Slow uploads do not block unrelated reads");
            release.TrySetResult(); using (var completed = await held) Check(completed.IsSuccessStatusCode, "Existing upload completes normally");
            Check(await Status("/upload/a", HttpStatusCode.OK, "busy-user", "10.0.3.2"), "Completed upload releases its concurrency permit");
            using (var browser = await Send("/upload/a", "uploader", "10.0.4.1", "text/html", "ar")) Check(browser.StatusCode == HttpStatusCode.TooManyRequests && browser.Content.Headers.ContentType?.MediaType == "text/plain" && (await browser.Content.ReadAsStringAsync()).Contains("يرجى الانتظار"), "Browser forms receive a readable Arabic wait message");
            for (var i = 0; i < 20; i++) using (var response = await Send("/login", ip: "10.0.5.1")) Check(response.IsSuccessStatusCode, "Existing login allowance retained: " + i);
            using (var response = await Send("/login", ip: "10.0.5.1")) Check(response.StatusCode == HttpStatusCode.TooManyRequests && response.Headers.RetryAfter?.Delta?.TotalSeconds is > 60 and <= 900, "Login keeps its 15-minute limit and correct Retry-After");
            for (var i = 0; i < 5; i++) using (var response = await Send("/mail/VerifyEmail", ip: "10.0.6.1")) Check(response.IsSuccessStatusCode, "Existing email allowance retained: " + i);
            Check(await Status("/mail/VerifyEmail", HttpStatusCode.TooManyRequests, ip: "10.0.6.1") && await Status("/mail/ForgotPassword", HttpStatusCode.OK, ip: "10.0.6.1"), "Email actions keep their individual rate limits");
            Console.WriteLine($"All {checks} request protection checks passed. No application database or external provider used.");
        }
        finally { release.TrySetResult(); await app.StopAsync(); }
    }
}
