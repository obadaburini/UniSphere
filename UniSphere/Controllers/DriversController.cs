using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.Transportation;
using UniSphere.ViewModels.Transportation;

namespace UniSphere.Controllers;

[Authorize(Roles = RoleNames.SuperAdmin)]
public class DriversController(ApplicationDbContext context, UserManager<ApplicationUser> userManager) : Controller
{
    public async Task<IActionResult> Index() => View(await context.DriverProfiles.AsNoTracking().Include(x => x.ApplicationUser).OrderBy(x => x.ApplicationUser.FullName).ToListAsync());

    public async Task<IActionResult> Details(int id)
    {
        var driver = await context.DriverProfiles.AsNoTracking().Include(x => x.ApplicationUser)
            .Include(x => x.Trips).ThenInclude(x => x.BusRoute).FirstOrDefaultAsync(x => x.Id == id);
        return driver is null ? NotFound() : View(driver);
    }

    [HttpGet]
    public IActionResult Create() => View(new CreateDriverViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateDriverViewModel model)
    {
        var email = model.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
            ModelState.AddModelError(nameof(model.Email), "An account with this email address already exists.");
        if (await context.DriverProfiles.AnyAsync(x => x.LicenseNumber == model.LicenseNumber))
            ModelState.AddModelError(nameof(model.LicenseNumber), "This license number is already in use.");
        if (!ModelState.IsValid) return View(model);

        await using var transaction = await context.Database.BeginTransactionAsync();
        var user = new ApplicationUser { FullName = model.FullName.Trim(), Email = email, UserName = email };
        try
        {
            var createResult = await userManager.CreateAsync(user, model.Password);
            if (!createResult.Succeeded) { await transaction.RollbackAsync(); AddIdentityErrors(createResult); return View(model); }
            var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Driver);
            if (!roleResult.Succeeded) { await transaction.RollbackAsync(); AddIdentityErrors(roleResult); return View(model); }

            var profile = new DriverProfile { ApplicationUserId = user.Id, PhoneNumber = model.PhoneNumber?.Trim(), LicenseNumber = model.LicenseNumber.Trim(), IsActive = model.IsActive };
            context.DriverProfiles.Add(profile);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = "Driver account created successfully.";
            return RedirectToAction(nameof(Details), new { id = profile.Id });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "The driver account could not be created. Verify the account and license information and try again.");
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var profile = await context.DriverProfiles.Include(x => x.ApplicationUser).FirstOrDefaultAsync(x => x.Id == id);
        if (profile is null) return NotFound();
        return View(new DriverFormViewModel { Id = profile.Id, ApplicationUserId = profile.ApplicationUserId, FullName = profile.ApplicationUser.FullName, PhoneNumber = profile.PhoneNumber, LicenseNumber = profile.LicenseNumber, IsActive = profile.IsActive });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DriverFormViewModel model)
    {
        if (id != model.Id) return NotFound();
        var profile = await context.DriverProfiles.Include(x => x.ApplicationUser).FirstOrDefaultAsync(x => x.Id == id);
        if (profile is null) return NotFound();
        if (await context.DriverProfiles.AnyAsync(x => x.Id != id && x.LicenseNumber == model.LicenseNumber))
            ModelState.AddModelError(nameof(model.LicenseNumber), "This license number is already in use.");
        if (!ModelState.IsValid) return View(model);
        profile.ApplicationUser.FullName = model.FullName.Trim();
        profile.PhoneNumber = model.PhoneNumber?.Trim();
        profile.LicenseNumber = model.LicenseNumber.Trim();
        profile.IsActive = model.IsActive;
        await context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Changes saved successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var profile = await context.DriverProfiles.FindAsync(id);
        if (profile is null) return NotFound();
        profile.IsActive = !profile.IsActive;
        await context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Driver {(profile.IsActive ? "activated" : "deactivated")} successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
    }
}
