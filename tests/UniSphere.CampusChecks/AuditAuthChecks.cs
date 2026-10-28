using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models;

internal static class AuditAuthChecks
{
    public static async Task RunAsync(ApplicationDbContext db, IServiceProvider services,
        Func<AccountController> controller, Action<bool, string> check)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var collision = new ApplicationUser { UserName = "bootstrap@example.invalid", Email = "bootstrap@example.invalid", FullName = "Fixture" };
        check((await users.CreateAsync(collision, "FixturePass123!")).Succeeded, "Bootstrap collision fixture created");
        await users.AddToRoleAsync(collision, "Student");
        var originalHash = collision.PasswordHash;
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AdminSeed:Email"] = collision.Email }).Build();
        try
        {
            await DbInitializer.SeedAdminAsync(users, config, NullLogger.Instance);
            throw new Exception("Email-only bootstrap unexpectedly succeeded");
        }
        catch (InvalidOperationException) { }
        check(!await users.IsInRoleAsync(collision, "SuperAdmin"), "Email collision cannot promote a student");
        config["AdminSeed:ApprovedUserId"] = collision.Id;
        await DbInitializer.SeedAdminAsync(users, config, NullLogger.Instance);
        await DbInitializer.SeedAdminAsync(users, config, NullLogger.Instance);
        await db.Entry(collision).ReloadAsync();
        check(await users.IsInRoleAsync(collision, "SuperAdmin") && collision.PasswordHash == originalHash && !collision.EmailConfirmed,
            "Explicit stable-ID bootstrap is idempotent and preserves existing credentials and confirmation");

        var freshConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminSeed:Email"] = "new-bootstrap@example.invalid", ["AdminSeed:Password"] = "FixturePass123!", ["AdminSeed:FullName"] = "New fixture"
        }).Build();
        await DbInitializer.SeedAdminAsync(users, freshConfig, NullLogger.Instance);
        var fresh = (await users.FindByEmailAsync("new-bootstrap@example.invalid"))!;
        check(await users.IsInRoleAsync(fresh, "SuperAdmin") && fresh.EmailConfirmed, "Explicit bootstrap creates an approved new administrator");
        freshConfig["AdminSeed:ApprovedUserId"] = fresh.Id;
        await DbInitializer.SeedAdminAsync(users, freshConfig, NullLogger.Instance);
        check(await db.Users.CountAsync(x => x.Email == fresh.Email) == 1, "Repeated bootstrap never creates duplicate administrators");

        // The only public state is the submitted identifier and the same redirect.
        foreach (var identifier in new[] { "missing@example.invalid", collision.Email!, fresh.Email! })
        {
            var c = controller();
            var result = await c.ForgotPassword(new() { Identifier = identifier });
            check(result is RedirectToActionResult { ActionName: "VerifyResetCode" } &&
                !c.TempData.ContainsKey("ResetDeliveryFailed"), "Recovery hides existence and eligibility: " + (identifier.StartsWith("missing") ? "missing" : "ineligible"));
            c.VerifyResetCode();
            check(!c.ViewData.ContainsKey("ResetDeliveryFailed"), "Recovery GET has no transport-state flag");
        }
        await users.DeleteAsync(collision);
        await users.DeleteAsync(fresh);
    }
}
