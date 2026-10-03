using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UniSphere.Constants;
using UniSphere.Services;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.CampusAccess), AutoValidateAntiforgeryToken]
public class CampusDeleteController(CampusDeletionService deletion) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Confirm(string kind, int id)
    {
        var result = await deletion.InspectAsync(kind, id);
        return result == null ? NotFound() : View(result);
    }
    [HttpPost]
    public async Task<IActionResult> Delete(string kind, int id)
    {
        var error = await deletion.DeleteAsync(kind, id);
        if (error != null) { TempData["ErrorMessage"] = error; return RedirectToAction(nameof(Confirm), new { kind, id }); }
        TempData["SuccessMessage"] = "Campus record deleted.";
        return RedirectToAction("Index", "Campus");
    }
}
