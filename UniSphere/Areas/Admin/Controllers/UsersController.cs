using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.ViewModels.Admin;
namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.SuperAdmin), AutoValidateAntiforgeryToken]
public class UsersController(UserManager<ApplicationUser> users, ApplicationDbContext db, IStringLocalizer<SharedResource> text) : Controller
{
    private static bool Allowed(string role) => role is RoleNames.CampusAdmin or RoleNames.LostFoundAdmin or RoleNames.MaintenanceAdmin or RoleNames.TransportationAdmin;
    public async Task<IActionResult> Index()
    {
        var accounts = new Dictionary<string, AdminUserRow>();
        foreach (var role in new[] { RoleNames.CampusAdmin, RoleNames.LostFoundAdmin, RoleNames.MaintenanceAdmin, RoleNames.TransportationAdmin, RoleNames.Admin, RoleNames.SuperAdmin })
            foreach (var user in await users.GetUsersInRoleAsync(role))
                accounts[user.Id] = new(user.Id, user.FullName, user.Email ?? "", role,
                    !await users.IsLockedOutAsync(user), role == RoleNames.SuperAdmin);
        return View(accounts.Values.OrderBy(x => x.FullName).ToList());
    }
    [HttpGet] public IActionResult Create() => View(new AdminUserForm());
    [HttpPost] public async Task<IActionResult> Create(AdminUserForm form)
    {
        if (!Allowed(form.Responsibility)) ModelState.AddModelError(nameof(form.Responsibility), text["Select a valid administrator responsibility."]);
        if (!ModelState.IsValid) return View(form);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var email = StudentEmail.Normalize(form.Email);
        var user = new ApplicationUser { FullName = form.FullName.Trim(), Email = email, UserName = email, LockoutEnabled = true };
        var result = await users.CreateAsync(user, form.Password);
        if (result.Succeeded) result = await users.AddToRoleAsync(user, form.Responsibility);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError("", text["The administrator could not be saved. Check the email and password requirements."]);
            return View(form);
        }
        await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
    [HttpPost] public async Task<IActionResult> Update(string id, string responsibility, bool active)
    {
        if (!Allowed(responsibility)) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        var roles = await users.GetRolesAsync(user);
        if (roles.Contains(RoleNames.SuperAdmin) || !roles.Any(x => x is RoleNames.Admin or RoleNames.CampusAdmin or RoleNames.LostFoundAdmin or RoleNames.MaintenanceAdmin or RoleNames.TransportationAdmin)) return Forbid();
        var result = await users.RemoveFromRolesAsync(user, roles.Where(x => x is RoleNames.Admin or RoleNames.CampusAdmin or RoleNames.LostFoundAdmin or RoleNames.MaintenanceAdmin or RoleNames.TransportationAdmin));
        if (result.Succeeded) result = await users.AddToRoleAsync(user, responsibility);
        if (result.Succeeded) result = await users.SetLockoutEnabledAsync(user, true);
        if (result.Succeeded) result = await users.SetLockoutEndDateAsync(user, active ? null : DateTimeOffset.MaxValue);
        if (result.Succeeded) result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "The administrator could not be saved. Check the email and password requirements.";
        }
        else await transaction.CommitAsync();
        return RedirectToAction(nameof(Index));
    }
}
