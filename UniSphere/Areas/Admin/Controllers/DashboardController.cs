using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.ViewModels.Admin;


namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.SuperAdmin)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    public DashboardController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            TotalBuildings = await _context.Buildings.CountAsync(b => b.ReferenceKey == null || !b.ReferenceKey.StartsWith(CampusBuildingNormalizer.ArchivePrefix)),
            ActiveBuildings = await _context.Buildings.CountAsync(b => b.IsActive && (b.ReferenceKey == null || !b.ReferenceKey.StartsWith(CampusBuildingNormalizer.ArchivePrefix)))
        };

        return View(model);
    }
}
