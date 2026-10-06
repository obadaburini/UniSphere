using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;

var builder = WebApplication.CreateBuilder(args);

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
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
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

builder.Services.Configure<UniSphere.Services.ApplicationFeatureOptions>(builder.Configuration.GetSection("Features"));
builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews().AddDataAnnotationsLocalization(options =>
    options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UniSphere.SharedResource)));
builder.Services.Configure<UniSphere.Services.LostAndFound.UniversityCardReaderOptions>(builder.Configuration.GetSection("UniversityCardReader"));
builder.Services.AddHttpClient<UniSphere.Services.LostAndFound.IUniversityCardReader, UniSphere.Services.LostAndFound.AzureUniversityCardReader>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<UniSphere.Services.Storage.IBlobStorageService, UniSphere.Services.Storage.BlobStorageService>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.ILostAndFoundImageStorage, UniSphere.Services.LostAndFound.LostAndFoundImageStorage>();
builder.Services.AddScoped<UniSphere.Services.LostAndFound.LostAndFoundWorkflow>();
builder.Services.AddScoped<UniSphere.Services.CampusDirectory>();
builder.Services.AddScoped<UniSphere.Services.CampusPathService>();
builder.Services.AddScoped<UniSphere.Services.CampusRoutingService>();
builder.Services.AddScoped<UniSphere.Services.CampusDeletionService>();
builder.Services.AddScoped<UniSphere.Services.IOutdoorRoutingService, UniSphere.Services.EstimatedOutdoorRoutingService>();
builder.Services.AddScoped<UniSphere.Services.ICampusImageStorage, UniSphere.Services.CampusImageStorage>();

var app = builder.Build();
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
app.UseStaticFiles();

app.UseRouting();
app.UseRequestLocalization();
app.UseMiddleware<UniSphere.Services.TransportationFeatureMiddleware>();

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
