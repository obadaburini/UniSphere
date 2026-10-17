using Microsoft.AspNetCore.Identity;
using UniSphere.Constants;
using UniSphere.Models;

namespace UniSphere.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, bool seedCampus = true)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeed");

        string[] roleNames = [RoleNames.Student, RoleNames.Driver, RoleNames.Admin, RoleNames.SuperAdmin, RoleNames.CampusAdmin, RoleNames.LostFoundAdmin];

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

        if (seedCampus) await ZarqaCampusSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public const string AdminEmail = "admin@zu.edu.jo";

    public static async Task SeedAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var configuredEmail = configuration["AdminSeed:Email"]?.Trim();
        var email = AdminEmail;
        var password = configuration["AdminSeed:Password"];
        var fullName = configuration["AdminSeed:FullName"]?.Trim();

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            // Reuse the configured old administrator, or a single unambiguous top-level account.
            var existing = (await userManager.GetUsersInRoleAsync(RoleNames.Admin))
                .Concat(await userManager.GetUsersInRoleAsync(RoleNames.SuperAdmin)).DistinctBy(x => x.Id).ToList();
            var configured = string.IsNullOrWhiteSpace(configuredEmail) ? null : await userManager.FindByEmailAsync(configuredEmail);
            admin = configured != null && existing.Any(x => x.Id == configured.Id) ? configured
                : existing.Count == 1 ? existing[0] : null;
            if (admin != null)
            {
                admin.Email = email;
                admin.UserName = email;
                admin.EmailConfirmed = true;
                Ensure(await userManager.UpdateAsync(admin));
                Ensure(await userManager.UpdateSecurityStampAsync(admin));
            }
            else
            {
                if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fullName))
                    throw new InvalidOperationException("Configure AdminSeed:Password and AdminSeed:FullName in User Secrets before creating the primary administrator.");
                admin = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FullName = fullName,
                    EmailConfirmed = true
                };

                Ensure(await userManager.CreateAsync(admin, password));

                logger.LogInformation("System Admin account {AdminEmail} was created.", email);
            }
        }

        if (!admin.EmailConfirmed || admin.UserName != email)
        {
            admin.EmailConfirmed = true;
            admin.UserName = email;
            Ensure(await userManager.UpdateAsync(admin));
        }
        foreach (var role in new[] { RoleNames.Admin, RoleNames.SuperAdmin })
            if (!await userManager.IsInRoleAsync(admin, role)) Ensure(await userManager.AddToRoleAsync(admin, role));
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("Administrator seed failed: " + string.Join(", ", result.Errors.Select(x => x.Code)));
    }

}
