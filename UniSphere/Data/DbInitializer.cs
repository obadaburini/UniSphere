using Microsoft.AspNetCore.Identity;
using UniSphere.Constants;
using UniSphere.Models;

namespace UniSphere.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, bool seedCampus = true, bool seedAdmin = false)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeed");

        string[] roleNames = [RoleNames.Student, RoleNames.Admin, RoleNames.SuperAdmin, RoleNames.CampusAdmin, RoleNames.LostFoundAdmin, RoleNames.MaintenanceAdmin, RoleNames.TransportationAdmin];

        foreach (var roleName in roleNames)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(error => error.Description));
                    throw new InvalidOperationException($"Could not create role '{roleName}': {errors}");
                }
            }
        }

        if (seedAdmin) await SeedAdminAsync(userManager, configuration, logger);

        if (seedCampus) await ZarqaCampusSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public const string AdminEmail = "admin@zu.edu.jo";

    public static async Task SeedAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var email = configuration["AdminSeed:Email"]?.Trim() ?? AdminEmail;
        var approvedId = configuration["AdminSeed:ApprovedUserId"]?.Trim();
        ApplicationUser? admin;
        if (!string.IsNullOrWhiteSpace(approvedId))
        {
            admin = await userManager.FindByIdAsync(approvedId)
                ?? throw new InvalidOperationException("Approved administrator ID was not found.");
            // Approval uses stable identity. Never rewrite existing credentials or profile data.
        }
        else
        {
            admin = await userManager.FindByEmailAsync(email);
            if (admin != null)
                throw new InvalidOperationException("Email is already registered. Explicit AdminSeed:ApprovedUserId is required for an existing account.");
            var password = configuration["AdminSeed:Password"];
            var fullName = configuration["AdminSeed:FullName"]?.Trim();
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fullName))
                throw new InvalidOperationException("Configure AdminSeed:Password and AdminSeed:FullName securely before creating an administrator.");
            admin = new ApplicationUser { UserName = email, Email = email, FullName = fullName,
                EmailConfirmed = true, LockoutEnabled = true };
            Ensure(await userManager.CreateAsync(admin, password));
            logger.LogInformation("Administrator bootstrap created an account. Retain its stable ID for subsequent explicit bootstrap runs.");
        }
        foreach (var role in new[] { RoleNames.Admin, RoleNames.SuperAdmin })
            if (!await userManager.IsInRoleAsync(admin, role)) Ensure(await userManager.AddToRoleAsync(admin, role));
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Administrator seed failed: " + string.Join(", ", result.Errors.Select(x => x.Code)));
    }

}
