using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.ViewModels.Admin;
using UniSphere.Services;


namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.SuperAdmin)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    public DashboardController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var buildings = await new CampusDirectory(_context).PhysicalAsync(HttpContext.RequestAborted);
        var model = AdminDashboardViewModel.FromDestinations(buildings);

        return View(model);
    }
}
