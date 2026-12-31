using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using UniSphere;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;
using AdminCampusController = UniSphere.Areas.Admin.Controllers.CampusController;
using StudentCampusController = UniSphere.Controllers.CampusController;

if (args.Contains("--ui-transport")) { await UiRenderChecks.RunAsync(transportOnly: true); return; }
if (args.Contains("--ui-home-reference")) { await UiRenderChecks.RunAsync(homeReferenceOnly: true); return; }
if (args.Contains("--ui-campus-search")) { await UiRenderChecks.RunAsync(campusSearchOnly: true); return; }
if (args.Contains("--ui-profile")) { await UiRenderChecks.RunAsync(profileOnly: true); return; }
if (args.Contains("--development-check")) { await DevelopmentValidationChecks.RunAsync(args.Contains("--apply-development-migration"), args.Contains("--smtp-connection") || args.Contains("--smtp-tls-only") || args.Contains("--smtp-self-send"), args.Contains("--smtp-tls-only"), args.Contains("--smtp-self-send")); return; }
if (args.Contains("--request-protection")) { await RequestProtectionChecks.RunAsync(); return; }
if (args.Contains("--otp-migration")) { await EmailAuthChecks.CheckMigrationAsync(); return; }
if (args.Contains("--transportation-migration")) { await TransportationMigrationChecks.RunAsync(); return; }

if (args.Contains("--smtp"))
{
    var count = 0;
    await EmailAuthChecks.CheckSenderAsync((ok, name) => { if (!ok) throw new InvalidOperationException(name); Console.WriteLine("PASS: " + name); count++; });
    Console.WriteLine($"All {count} SMTP checks passed; transport intercepted, no real emails sent.");
    return;
}
if (args.Contains("--email-auth") || args.Contains("--email-auth-local") || args.Contains("--email-auth-existing"))
{
    await EmailAuthChecks.RunAsync(args.Contains("--email-auth-local") || args.Contains("--email-auth-existing"), args.Contains("--email-auth-existing"));
    return;
}

if (args.Contains("--registration-audit"))
{
    await RegistrationAuditChecks.RunAsync();
    return;
}

if (args.Contains("--platform-audit"))
{
    await PlatformAuditChecks.RunAsync();
    return;
}

if (args.Contains("--building-normalization"))
{
    await BuildingNormalizationChecks.RunAsync(args.Contains("--apply"));
    return;
}

if (args.Contains("--admin-campus-audit"))
{
    await AdminCampusChecks.AuditAsync(args.Contains("--repair"));
    return;
}

if (args.Contains("--campus-marker-icons")) { CampusMarkerIconChecks.Run(args.SkipWhile(x=>x!="--icon-css").Skip(1).FirstOrDefault()); return; }
if (args.FirstOrDefault(a=>a.StartsWith("--campus-marker-export=", StringComparison.Ordinal)) is string markerExport) { await CampusMarkerIconChecks.AuditAsync(markerExport.Split('=',2)[1]); return; }
if (args.Contains("--campus-marker-audit")) { await CampusMarkerIconChecks.AuditAsync(); return; }
if (args.Contains("--google-maps-read-only"))
{
    await GoogleMapsChecks.RunAsync();
    return;
}

if (args.Contains("--maintenance-apply-schema")) { await MaintenanceEnhancementChecks.InspectSchemaAsync(true); return; }

if (args.Contains("--maintenance-schema-status")) { await MaintenanceEnhancementChecks.InspectSchemaAsync(); return; }

if (args.Contains("--maintenance-browser")) { try { await MaintenanceChecks.RunAsync(true); } catch (Exception exception) { Console.Error.WriteLine(exception); Environment.ExitCode=1; } return; }

if (args.Contains("--maintenance-only")) { try { await MaintenanceChecks.RunAsync(); } catch (Exception exception) { Console.Error.WriteLine(exception); Environment.ExitCode = 1; } return; }

if (args.Contains("--ui-render") || args.Contains("--ui-home"))
{
    await UiRenderChecks.RunAsync(args.Contains("--ui-home"));
    return;
}

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + name);
    Console.WriteLine("PASS: " + name); checks++;
}
using var uploads = new UploadTestContext();
AdminCampusChecks.Validation(Check);
RealCampusChecks.Features(Check);
var outdoor = new EstimatedOutdoorRoutingService();
var estimate = await outdoor.RouteAsync(new(32.05903, 36.15590), new(32.06003, 36.15590), default);
Check(estimate.DistanceMeters is > 110 and < 113 && estimate.DurationMinutes == null, "Outdoor estimate uses meters and does not invent walking time");
Check(estimate.Points.Count == 2 && estimate.Label.Contains("Estimated"), "Outdoor fallback explicitly labels straight-line estimate");
Check(!new GeographicPoint(double.NaN, 36).IsValid && !new GeographicPoint(91, 36).IsValid, "Outdoor rejects non-finite and out-of-range coordinates");
Check(CampusDirectory.References.Count(r => r.Code.Length > 0) == 7, "Seven supplied physical building groups");
Check(CampusDirectory.References.Where(r => CampusDirectory.Matches(r, "IT")).Any(r => r.Key == "farouq"), "English IT alias maps to Farouq reference");
Check(CampusDirectory.References.Where(r => CampusDirectory.Matches(r, "صيد")).Any(r => r.Key == "khwarizmi"), "Partial Arabic faculty search");
Check(CampusDirectory.ReferenceFor(new Building { Code = "ه" })?.Key == "khwarizmi", "Arabic code normalization handles tatweel");
Check(CampusDirectory.FromBuilding(new Building { Id = 1, Code = "ل" }).Latitude == null, "Reference enrichment never invents coordinates");
await AdvancedCampusChecks.RunFileChecksAsync(uploads, Check);
await using var isolatedDatabase = args.Contains("--isolated-localdb") ? await CampusCheckDatabase.CreateAsync() : null;
var connection = isolatedDatabase?.ConnectionString ?? Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION")
    ?? "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereDb;Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var model = db.GetService<IDesignTimeModel>().Model;
bool Unique<T>(params string[] properties) => model.FindEntityType(typeof(T))!.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(properties));
Check(Unique<Building>("Code"), "Unique building code");
Check(!model.GetEntityTypes().Any(e => new[] { "Rooms", "Floors", "NavigationNodes", "NavigationEdges" }.Contains(e.GetTableName())), "No obsolete indoor tables in EF model");
Check(!model.GetEntityTypes().Any(e => e.GetTableName() == "Trips") && model.FindEntityType(typeof(UniSphere.Models.ApplicationUser)) != null, "Obsolete trips absent and Identity preserved");
var validation = new List<ValidationResult>();
var invalidBuilding = new BuildingFormViewModel { Name = "Building", Code = "B", Latitude = 10 };
Check(!Validator.TryValidateObject(invalidBuilding, new ValidationContext(invalidBuilding), validation, true), "Coordinate pair validation");
var services = new ServiceCollection().AddLogging().AddAuthorization().AddUniSphereLocalization().BuildServiceProvider();
var authorization = services.GetRequiredService<IAuthorizationService>();
var policyProvider = services.GetRequiredService<IAuthorizationPolicyProvider>();
var policy = (await AuthorizationPolicy.CombineAsync(policyProvider, typeof(AdminCampusController).GetCustomAttributes<AuthorizeAttribute>()))!;
ClaimsPrincipal Principal(string role) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "test"), new Claim(ClaimTypes.Role, role) }, "Checks"));
Check(!(await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, policy)).Succeeded, "Anonymous user denied Campus Admin");
Check(!(await authorization.AuthorizeAsync(Principal("Student"), null, policy)).Succeeded, "Student denied Campus Admin");
Check(!(await authorization.AuthorizeAsync(Principal("Driver"), null, policy)).Succeeded, "Driver denied Campus Admin");
Check((await authorization.AuthorizeAsync(Principal("SuperAdmin"), null, policy)).Succeeded, "Admin allowed Campus Admin");
Check(typeof(AdminCampusController).IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute)), "Campus mutations require anti-forgery validation");

if (args.Contains("--database") || isolatedDatabase != null)
{
    // All fixture writes use the existing database in a transaction that is rolled back.
    await using var transaction = await db.Database.BeginTransactionAsync();
    try
    {
        foreach(var roleName in new[]{"Student","SuperAdmin","Driver"})
            if(!await db.Roles.AnyAsync(r=>r.Name==roleName)) db.Roles.Add(new IdentityRole(roleName){NormalizedName=roleName.ToUpperInvariant()});
        await db.SaveChangesAsync();
        await AdminCampusChecks.Database(db, uploads, Check);
        await RealCampusChecks.Database(db, Check);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var building = new Building { Name = "Engineering " + suffix, Code = "CHECK-" + suffix };
        db.Buildings.Add(building); await db.SaveChangesAsync();
        var directory = new CampusDirectory(db);
        Check((await directory.SearchAsync("Engineering " + suffix, null, 1, 10, default)).Any(d => d.BuildingId == building.Id), "Autocomplete queries stored buildings");
        Check((await directory.SearchAsync(new string('x',151),null,1,10,default)).Count == 0, "Autocomplete rejects overlong input");
        // Exceed both the old directory page (24) and the suggestion ceiling (100).
        var listingPrefix = "DirectoryAll-" + suffix;
        var listingFixtures = Enumerable.Range(0, 106).Select(i => new Building
        {
            Name = listingPrefix + " " + i.ToString("D3"), Code = "DA-" + suffix + "-" + i,
            Category = "Directory fixture", IsActive = i < 105
        }).ToArray();
        db.Buildings.AddRange(listingFixtures); await db.SaveChangesAsync();
        Check((await directory.SearchAllAsync(listingPrefix, null, default)).Count == 105, "Directory includes every active match beyond old 24/100 limits");
        Check((await directory.SearchAsync(listingPrefix, null, 1, 10, default)).Count == 10, "Autocomplete keeps its separate ten-result allowance");
        Check((await directory.SearchAllAsync(listingPrefix, "No such category", default)).Count == 0, "Unpaged directory preserves category filtering");
        Check((await directory.SearchAllAsync(new string('x',151), null, default)).Count == 0, "Unpaged directory preserves search length validation");
        var campusText = services.GetRequiredService<IStringLocalizer<SharedResource>>();
        StudentCampusController CreateCampusController() => new(db, directory,
            new SecurityOfficeNavigation(db, new ConfigurationBuilder().Build()), campusText);
        var listingController = CreateCampusController();
        var listingResult = (ViewResult)await listingController.Directory(listingPrefix, null);
        Check(((IReadOnlyList<CampusDestination>)listingResult.Model!).Count == 105, "Directory MVC action passes all matching buildings to its view");
        db.Buildings.RemoveRange(listingFixtures); await db.SaveChangesAsync();
        var controller = CreateCampusController();
        Check(await controller.Index(null, building.Id) is RedirectToActionResult, "Legacy search redirects to Navigator");
        var directoryRedirect = (RedirectToActionResult)await controller.Index(listingPrefix, null);
        Check(!directoryRedirect.RouteValues!.ContainsKey("page"), "Legacy directory redirect no longer emits a page parameter");
        var admin = new AdminCampusController(db, uploads);
        Check(await admin.CreateBuilding(new BuildingFormViewModel { Name = "Duplicate", Code = building.Code.ToLowerInvariant() }) is ViewResult && !admin.ModelState.IsValid, "Duplicate building code shows validation");

        // Exercise the unchanged Account controller and Identity stores in this same rollback transaction.
        var identityServices = new ServiceCollection();
        identityServices.AddLogging();
        identityServices.AddUniSphereLocalization();
        identityServices.AddControllersWithViews();
        identityServices.AddSingleton(db);
        identityServices.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        identityServices.AddIdentity<UniSphere.Models.ApplicationUser, IdentityRole>(options =>
        {
            options.SignIn.RequireConfirmedAccount = false;
            options.Password.RequiredLength = 6;
            options.Password.RequireNonAlphanumeric = false;
        }).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders().AddSignInManager<StudentSignInManager>();
        using var identityProvider = identityServices.BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = identityProvider };
        identityProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        var users = identityProvider.GetRequiredService<UserManager<UniSphere.Models.ApplicationUser>>();
        var signIn = identityProvider.GetRequiredService<SignInManager<UniSphere.Models.ApplicationUser>>();
        var account = new UniSphere.Controllers.AccountController(users, signIn, StudentAuthTestSupport.Email(users, identityProvider), new StudentEmailCooldown())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext,
                RouteData = new Microsoft.AspNetCore.Routing.RouteData(),
                ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()
            }
        };
        var email = "12345678@zu.edu.jo";
        var password = "CampusCheck7!" + suffix;
        var registration = await account.Register(new UniSphere.ViewModels.Account.RegisterViewModel { FullName = "Campus Check", StudentId = "12345678", Email = email, Password = password, ConfirmPassword = password });
        Check(registration is RedirectToActionResult, "Existing Student registration succeeds");
        var student = (await users.FindByEmailAsync(email))!;
        Check(await users.IsInRoleAsync(student, "Student") && !await users.IsInRoleAsync(student, "Admin"), "Registration assigns only Student role");
        Check((await users.ConfirmEmailAsync(student, await users.GenerateEmailConfirmationTokenAsync(student))).Succeeded, "Student email confirmed before login");
        Check(await account.Logout() is RedirectToActionResult, "Existing logout succeeds");
        Check(await account.Login(new UniSphere.ViewModels.Account.LoginViewModel { Identifier = email, Password = password }, "/") is LocalRedirectResult, "Existing Student login succeeds");
        var dashboard = new UniSphere.Areas.Admin.Controllers.DashboardController(db)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var dashboardModel = (UniSphere.ViewModels.Admin.AdminDashboardViewModel)((ViewResult)await dashboard.Index()).Model!;
        Check(dashboardModel.TotalBuildings > 0 && dashboardModel.ActiveBuildings > 0, "Admin dashboard loads Campus counts");
        Check(await db.Users.CountAsync() >= 0, "Identity table queries successfully after module removal");
        await AdvancedCampusChecks.RunDatabaseChecksAsync(db, uploads, Check);
    }
    finally { await transaction.RollbackAsync(); }
    Console.WriteLine("Database fixture transaction rolled back.");
}
Console.WriteLine($"All {checks} checks passed.");

sealed class CampusCheckDatabase : IAsyncDisposable
{
    public string ConnectionString { get; } = "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereCampusChecks_" + Guid.NewGuid().ToString("N") + ";Trusted_Connection=True;TrustServerCertificate=True";
    private ApplicationDbContext Context() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options);
    public static async Task<CampusCheckDatabase> CreateAsync()
    {
        var fixture = new CampusCheckDatabase();
        await using var context = fixture.Context();
        await CampusMigrationChecks.RunAsync(context);
        return fixture;
    }
    public async ValueTask DisposeAsync()
    {
        await using var context = Context();
        await context.Database.EnsureDeletedAsync();
    }
}
