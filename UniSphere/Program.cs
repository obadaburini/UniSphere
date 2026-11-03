using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere;

var builder = WebApplication.CreateBuilder(args);
// Keep authentication request details out of logs, including OTPs and reset grants.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Mvc", LogLevel.Warning);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromHours(1);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddSignInManager<StudentSignInManager>()
    .AddTokenProvider<StudentResetTokenProvider>("StudentPasswordReset");

builder.Services.Configure<IdentityOptions>(options => options.Tokens.PasswordResetTokenProvider = "StudentPasswordReset");
builder.Services.AddUniversityMicrosoft(builder.Configuration);
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(24));
builder.Services.Configure<UniSphere.Services.Email.EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<UniSphere.Services.Email.SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<UniSphere.Services.Email.IEmailSender, UniSphere.Services.Email.SmtpEmailSender>();
builder.Services.AddScoped<UniSphere.Services.Email.StudentAuthEmailService>();
builder.Services.AddSingleton<UniSphere.Services.Email.IEmailOtpGenerator, UniSphere.Services.Email.EmailOtpGenerator>();
builder.Services.AddSingleton<StudentEmailCooldown>();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("login", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 20, Window = TimeSpan.FromMinutes(15), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("student-email", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        (context.Connection.RemoteIpAddress?.ToString() ?? "unknown") + ":" + context.Request.RouteValues["action"], _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
        { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0, AutoReplenishment = true }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.Headers.RetryAfter = "900";
        var text = context.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>();
        await context.HttpContext.Response.WriteAsync(text["Too many requests. Please try again later."], cancellationToken);
    };
});

builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

builder.Services.ConfigureApplicationCookie(options =>
{
    AuthenticationSessionPolicy.Configure(options);
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Events.OnValidatePrincipal = StudentAuthentication.ValidateCookieAsync;
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/Admin/LostAndFound/CardImage")) context.Response.StatusCode = 403;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/Admin/LostAndFound/CardImage")) context.Response.StatusCode = 404;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews().AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UniSphere.SharedResource)));
builder.Services.Configure<UniSphere.Services.LostAndFound.UniversityCardReaderOptions>(builder.Configuration.GetSection("UniversityCardReader"));
builder.Services.AddHttpClient<UniSphere.Services.LostAndFound.IUniversityCardReader, UniSphere.Services.LostAndFound.AzureUniversityCardReader>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<UniSphere.Services.Storage.IBlobStorageService, UniSphere.Services.Storage.BlobStorageService>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.ILostAndFoundImageStorage, UniSphere.Services.LostAndFound.LostAndFoundImageStorage>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.LostAndFoundWorkflow>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.ImageCleanup>();
builder.Services.AddHostedService<UniSphere.Services.LostAndFound.ImageCleanupWorker>();
builder.Services.AddScoped<UniSphere.Services.CampusDirectory>();
builder.Services.AddScoped<UniSphere.Services.MaintenancePhotoStorage>();
builder.Services.AddHostedService<UniSphere.Services.MaintenancePhotoCleanupWorker>();
builder.Services.AddScoped<UniSphere.Services.CampusPathService>();
builder.Services.AddScoped<UniSphere.Services.CampusRoutingService>();
builder.Services.AddScoped<UniSphere.Services.SecurityOfficeNavigation>();
builder.Services.AddScoped<UniSphere.Services.CampusDeletionService>();
builder.Services.AddScoped<UniSphere.Services.IOutdoorRoutingService, UniSphere.Services.EstimatedOutdoorRoutingService>();
builder.Services.AddScoped<UniSphere.Services.ICampusImageStorage, UniSphere.Services.CampusImageStorage>();

var app = builder.Build();
if (args.Contains("--seed-admin-only")) { await DbInitializer.InitializeAsync(app.Services, seedCampus: false, seedAdmin: true); return; }
var devCleanup = args.FirstOrDefault(x => x.StartsWith("--cleanup-development-users-", StringComparison.Ordinal));
if (devCleanup != null)
{
    var digest = devCleanup.StartsWith("--cleanup-development-users-apply=", StringComparison.Ordinal) ? devCleanup.Split('=', 2)[1] : null;
    if (digest == null && devCleanup != "--cleanup-development-users-report") throw new InvalidOperationException("Unknown cleanup command.");
    await DevelopmentUserCleanup.RunAsync(app.Services, digest); return;
}
var cleanup = args.FirstOrDefault(x => x.StartsWith("--cleanup-students-", StringComparison.Ordinal));
if (cleanup != null)
{
    var digest = cleanup.StartsWith("--cleanup-students-apply=", StringComparison.Ordinal) ? cleanup.Split('=', 2)[1] : null;
    if (digest == null && cleanup != "--cleanup-students-report") throw new InvalidOperationException("Unknown cleanup command.");
    await StudentAccountCleanup.RunAsync(app.Services, digest);
    return;
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/Account"))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
    }
    await next(context);
});
app.UseStaticFiles();

app.UseRouting();
app.UseRequestLocalization();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await DbInitializer.InitializeAsync(app.Services);

app.Run();
