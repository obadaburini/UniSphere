using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography.X509Certificates;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.Services.Storage;
using UniSphere;

var builder = WebApplication.CreateBuilder(args);
var onRender = builder.Configuration.GetValue<bool>("RENDER");
var disableDevelopmentDatabaseMaintenance = builder.Environment.IsDevelopment() &&
    builder.Configuration.GetValue<bool>("Development:DisableDatabaseMaintenance");
var trustedProxyNetworks = builder.Configuration.GetSection("ReverseProxy:KnownNetworks").Get<string[]>() ?? [];
if (trustedProxyNetworks.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = builder.Configuration.GetValue<int?>("ReverseProxy:ForwardLimit") ?? 1;
        foreach (var cidr in trustedProxyNetworks)
        {
            var network = System.Net.IPNetwork.Parse(cidr);
            options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(network.BaseAddress, network.PrefixLength));
        }
    });
}
// Keep authentication request details out of logs, including OTPs and reset grants.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Mvc", LogLevel.Warning);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

if (builder.Configuration.GetValue("DataProtection:PersistToSql", onRender))
{
    var protection = builder.Services.AddDataProtection().SetApplicationName("UniSphere")
        .PersistKeysToDbContext<ApplicationDbContext>();
    if (builder.Configuration["DataProtection:CertificatePath"] is { Length: > 0 } certificatePath)
    {
        protection.ProtectKeysWithCertificate(new X509Certificate2(certificatePath,
            builder.Configuration["DataProtection:CertificatePassword"], X509KeyStorageFlags.EphemeralKeySet));
    }
}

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
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
    .AddDefaultTokenProviders()
    .AddSignInManager<StudentSignInManager>()
    .AddTokenProvider<StudentResetTokenProvider>("StudentPasswordReset");

builder.Services.Configure<IdentityOptions>(options => options.Tokens.PasswordResetTokenProvider = "StudentPasswordReset");
builder.Services.AddUniversityMicrosoft(builder.Configuration);
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(24));
builder.Services.Configure<UniSphere.Services.Email.EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<UniSphere.Services.Email.SmtpOptions>(builder.Configuration.GetSection("Smtp"));
if (string.Equals(builder.Configuration["Email:Provider"], "Brevo", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.Configure<UniSphere.Services.Email.BrevoOptions>(builder.Configuration.GetSection("Brevo"));
    builder.Services.AddHttpClient<UniSphere.Services.Email.IEmailSender, UniSphere.Services.Email.BrevoEmailSender>(
        client => client.Timeout = TimeSpan.FromSeconds(15))
        .RedactLoggedHeaders(new[] { "api-key" })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
}
else
{
    builder.Services.AddScoped<UniSphere.Services.Email.IEmailSender, UniSphere.Services.Email.SmtpEmailSender>();
}
builder.Services.AddScoped<UniSphere.Services.Email.StudentAuthEmailService>();
builder.Services.AddSingleton<UniSphere.Services.Email.IEmailOtpGenerator, UniSphere.Services.Email.EmailOtpGenerator>();
builder.Services.AddSingleton<StudentEmailCooldown>();
builder.Services.AddRequestProtection(builder.Configuration);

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
        if (!context.Request.Path.StartsWithSegments("/Admin/LostAndFound/CardImage"))
            return AuthenticationSessionPolicy.RedirectToLoginAsync(context);
        context.Response.StatusCode = 404;
        return Task.CompletedTask;
    };
});

builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews(options => options.Filters.Add<NavigationReviewFilter>()).AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UniSphere.SharedResource)));
builder.Services.Configure<UniSphere.Services.LostAndFound.UniversityCardReaderOptions>(builder.Configuration.GetSection("UniversityCardReader"));
builder.Services.AddHttpClient<UniSphere.Services.LostAndFound.IUniversityCardReader, UniSphere.Services.LostAndFound.AzureUniversityCardReader>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
if (onRender)
{
    builder.Services.AddHttpClient("SupabaseStorage", client => client.Timeout = TimeSpan.FromSeconds(20))
        .RedactLoggedHeaders(new[] { "apikey" })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    builder.Services.AddSingleton<IBlobStorageService>(services => new SupabaseStorageService(
        services.GetRequiredService<IHttpClientFactory>(), builder.Configuration));
}
else
{
    builder.Services.AddSingleton<IBlobStorageService, BlobStorageService>();
}
builder.Services.AddScoped<UniSphere.Services.LostAndFound.ILostAndFoundImageStorage, UniSphere.Services.LostAndFound.LostAndFoundImageStorage>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.LostAndFoundWorkflow>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.ImageCleanup>();
if (!disableDevelopmentDatabaseMaintenance)
    builder.Services.AddHostedService<UniSphere.Services.LostAndFound.ImageCleanupWorker>();
builder.Services.AddScoped<UniSphere.Services.CampusDirectory>();
builder.Services.AddScoped<UniSphere.Services.ProfilePhotoService>();
builder.Services.AddScoped<UniSphere.Services.MaintenancePhotoStorage>();
builder.Services.AddScoped<UniSphere.Services.MaintenanceReportSubmissionService>();
if (!disableDevelopmentDatabaseMaintenance)
    builder.Services.AddHostedService<UniSphere.Services.MaintenancePhotoCleanupWorker>();
builder.Services.AddScoped<UniSphere.Services.CampusPathService>();
builder.Services.AddScoped<UniSphere.Services.CampusRoutingService>();
builder.Services.AddScoped<UniSphere.Services.SecurityOfficeNavigation>();
builder.Services.AddScoped<UniSphere.Services.CampusDeletionService>();
builder.Services.AddScoped<UniSphere.Services.IOutdoorRoutingService, UniSphere.Services.EstimatedOutdoorRoutingService>();
builder.Services.AddScoped<ICampusImageStorage>(services => new CampusImageStorage(
    services.GetRequiredService<IWebHostEnvironment>(),
    builder.Configuration.GetValue("CampusImages:UseBlobStorage", onRender)
        ? services.GetRequiredService<IBlobStorageService>() : null,
    services.GetRequiredService<ILogger<CampusImageStorage>>()));

var app = builder.Build();
if (trustedProxyNetworks.Length > 0)
    app.UseForwardedHeaders();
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

// Render redirects public HTTP at its edge and forwards to the container over HTTP.
if (!onRender)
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

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapGet("/uploads/campus/buildings/{filename}", CampusImageStorage.ReadBlobAsync);

if (!disableDevelopmentDatabaseMaintenance)
    await DbInitializer.InitializeAsync(app.Services);

app.Run();
