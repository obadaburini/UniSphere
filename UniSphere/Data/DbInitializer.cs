using Microsoft.AspNetCore.Identity;
using UniSphere.Constants;
using UniSphere.Models;

namespace UniSphere.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeed");

        string[] roleNames = [RoleNames.Student, RoleNames.Driver, RoleNames.Admin];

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

        await SeedAdminAsync(userManager, configuration, logger);
        await WarnIfMultipleAdminsAsync(userManager, logger);
        await ZarqaCampusSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static async Task SeedAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var email = configuration["AdminSeed:Email"]?.Trim();
        var password = configuration["AdminSeed:Password"];
        var fullName = configuration["AdminSeed:FullName"]?.Trim();

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(fullName))
        {
            logger.LogWarning(
                "System Admin creation was skipped because AdminSeed:Email, AdminSeed:Password, or AdminSeed:FullName is missing.");
            return;
        }

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName
            };

            var createResult = await userManager.CreateAsync(admin, password);
            if (!createResult.Succeeded)
            {
                logger.LogError(
                    "System Admin account could not be created: {Errors}",
                    string.Join("; ", createResult.Errors.Select(error => error.Description)));
                return;
            }

            logger.LogInformation("System Admin account {AdminEmail} was created.", email);
        }

        if (!await userManager.IsInRoleAsync(admin, RoleNames.Admin))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, RoleNames.Admin);
            if (!roleResult.Succeeded)
            {
                logger.LogError(
                    "The Admin role could not be assigned to {AdminEmail}: {Errors}",
                    email,
                    string.Join("; ", roleResult.Errors.Select(error => error.Description)));
            }
        }
    }

    private static async Task WarnIfMultipleAdminsAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger)
    {
        var admins = await userManager.GetUsersInRoleAsync(RoleNames.Admin);
        if (admins.Count > 1)
        {
            logger.LogWarning(
                "UniSphere expects one system Admin, but {AdminCount} Admin users currently exist. Review development data manually; no accounts were changed or deleted.",
                admins.Count);
        }
    }
}
