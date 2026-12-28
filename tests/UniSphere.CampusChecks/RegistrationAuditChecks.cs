using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.ViewModels.Account;

internal static class RegistrationAuditChecks
{
    public static async Task RunAsync()
    {
        void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); Console.WriteLine("PASS: " + label); }
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("UniSphere")).AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", true).AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION") ?? config.GetConnectionString("DefaultConnection")).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var collection = new ServiceCollection().AddLogging().AddUniSphereLocalization();
        collection.AddControllersWithViews(); collection.AddSingleton(db);
        collection.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        collection.AddIdentity<ApplicationUser, IdentityRole>(options => { options.User.RequireUniqueEmail = true; options.SignIn.RequireConfirmedAccount = false; options.Password.RequiredLength = 6; options.Password.RequireNonAlphanumeric = false; }).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders().AddSignInManager<StudentSignInManager>();
        using var services = collection.BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync("Student")) await roles.CreateAsync(new IdentityRole("Student"));
        var signIn = services.GetRequiredService<SignInManager<ApplicationUser>>();
        UniSphere.Controllers.AccountController Controller() => new(users, signIn, StudentAuthTestSupport.Email(users, services), new StudentEmailCooldown()) { ControllerContext = new() {
            HttpContext = http, RouteData = new Microsoft.AspNetCore.Routing.RouteData(),
            ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor() } };
        var id = "9" + DateTime.UtcNow.Ticks;
        const string password = "AuditPass123!";
        var form = new RegisterViewModel { FullName = "Rollback-only registration audit", StudentId = id, Email = "registration-" + id + "@example.invalid", Password = password, ConfirmPassword = password };
        Check(await Controller().Register(form) is RedirectToActionResult, "Task 4: real Identity registration succeeds");
        var user = await users.FindByEmailAsync(form.Email);
        Check(user != null && user.UserName == form.Email && user.StudentId == id && await users.IsInRoleAsync(user, "Student"), "Task 4: entered email, separate StudentId and Student-only role persisted");
        var duplicate = Controller();
        Check(await duplicate.Register(form) is ViewResult && !duplicate.ModelState.IsValid, "Task 4: duplicate student registration rejected");
        var legacyId = "8" + DateTime.UtcNow.Ticks;
        var legacy = new ApplicationUser { UserName = legacyId + "@edu.zu.jo", Email = legacyId + "@edu.zu.jo", FullName = "Rollback-only legacy fixture" };
        Check((await users.CreateAsync(legacy, password)).Succeeded, "Legacy account fixture created inside transaction");
        var legacyDuplicate = Controller();
        Check(await legacyDuplicate.Register(new() { FullName = form.FullName, StudentId = legacyId, Email = "legacyduplicate@example.invalid", Password = password, ConfirmPassword = password }) is ViewResult && !legacyDuplicate.ModelState.IsValid, "Task 4: legacy email cannot create a duplicate Student ID");
        Check(!user!.EmailConfirmed && await Controller().Login(new() { Identifier = id, Password = password }, "/") is ViewResult, "Unconfirmed student cannot sign in");
        Check((await users.ConfirmEmailAsync(user, await users.GenerateEmailConfirmationTokenAsync(user))).Succeeded, "Student confirmed with Identity token");
        Check(await Controller().Login(new() { Identifier = id, Password = password }, "/") is LocalRedirectResult, "Task 4: login with independent StudentId succeeds");
        Check(await Controller().Login(new() { Identifier = legacy.Email!, Password = password }, "/") is LocalRedirectResult, "Existing legacy account login preserved");
        var office = new UniSphere.Models.LostAndFound.SecurityOffice { Name = "Rollback-only filter audit " + id };
        var fixtures = Enumerable.Range(0, 3).Select(i => new UniSphere.Models.LostAndFound.LostAndFoundItem {
            UserId = user!.Id, SecurityOffice = office, ImagePath = "/uploads/audit-fixture.jpg", FoundLocation = "Rollback-only fixture",
            StudentUniversityNumber = id, IsUniversityCard = i != 1, CreatedAt = new DateTime(2026, 1, 1).AddDays(i) }).ToArray();
        db.LostAndFoundItems.AddRange(fixtures); await db.SaveChangesAsync();
        foreach (var type in new[] { "all", "cards", "items" }) foreach (var sort in new[] { "newest", "oldest" })
        {
            var admin = new UniSphere.Areas.Admin.Controllers.LostAndFoundController(db, null!, null!);
            var result = (ViewResult)await admin.Index(id, default, type, sort);
            var found = (List<UniSphere.Models.LostAndFound.LostAndFoundItem>)result.Model!;
            var expected = fixtures.Where(x => type == "all" || x.IsUniversityCard == (type == "cards"));
            expected = sort == "oldest" ? expected.OrderBy(x => x.CreatedAt) : expected.OrderByDescending(x => x.CreatedAt);
            Check(found.Select(x => x.Id).SequenceEqual(expected.Select(x => x.Id)), "Task 9: SQL search + " + type + " + " + sort);
            Check((string?)admin.ViewData["Type"] == type && (string?)admin.ViewData["Sort"] == sort && (string?)admin.ViewData["Search"] == id, "Task 9: selected query state retained");
        }
        await transaction.RollbackAsync();
        Console.WriteLine("Identity audit passed; all account fixtures rolled back.");
    }
}
