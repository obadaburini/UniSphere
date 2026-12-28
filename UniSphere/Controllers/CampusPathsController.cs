using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UniSphere.Constants;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Controllers;

[Authorize(Roles = RoleNames.CampusAccess), AutoValidateAntiforgeryToken]
public sealed class CampusPathsController(CampusPathService paths) : Controller
{
    [HttpGet, AllowAnonymous, EnableRateLimiting(RequestProtection.Read)]
    public async Task<IActionResult> List(CancellationToken ct) => Json(await paths.GetActiveAsync(ct));

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ValidateNetwork(CancellationToken ct) => Json(await paths.ValidateNetworkAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCampusSegment request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Select valid start and end points." });
        try { return Ok(await paths.CreateAsync(request, ct)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> SetStairs(int id, bool isStairs, CancellationToken ct) =>
        await paths.SetStairsAsync(id, isStairs, ct) ? Ok() : NotFound();

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await paths.DeleteAsync(id, ct) ? Ok() : NotFound(new { message = "This segment is no longer active. Reload the map." });
}
