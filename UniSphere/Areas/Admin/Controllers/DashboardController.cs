using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.ViewModels.Admin;
using UniSphere.Models.Transportation;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            TotalBuildings = await _context.Buildings.CountAsync(),
            ActiveBuildings = await _context.Buildings.CountAsync(b => b.IsActive),
            TotalFloors = await _context.Floors.CountAsync(),
            TotalRooms = await _context.Rooms.CountAsync(),
            ActiveRooms = await _context.Rooms.CountAsync(r => r.IsActive),
            BusCount = await _context.Buses.CountAsync(),
            RouteCount = await _context.BusRoutes.CountAsync(),
            StationCount = await _context.Stations.CountAsync(),
            UserCount = await _userManager.Users.CountAsync(),
            TotalDrivers = await _context.DriverProfiles.CountAsync(),
            ActiveDrivers = await _context.DriverProfiles.CountAsync(x => x.IsActive),
            ScheduledTrips = await _context.Trips.CountAsync(x => x.Status == TripStatus.Scheduled),
            InProgressTrips = await _context.Trips.CountAsync(x => x.Status == TripStatus.InProgress),
            CompletedTrips = await _context.Trips.CountAsync(x => x.Status == TripStatus.Completed)
        };

        return View(model);
    }
}
