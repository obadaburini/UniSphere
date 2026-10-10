using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.CampusAccess), AutoValidateAntiforgeryToken]
public class CampusDirectoryController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(int buildingId)
    {
        var building = await CampusDirectory.WithStructure(db.Buildings.AsNoTracking()).SingleOrDefaultAsync(b => b.Id == buildingId);
        if (building != null && CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            return RedirectToAction(nameof(Index), new { buildingId = canonicalId });
        return building == null ? NotFound() : View(building);
    }
    [HttpPost]
    public async Task<IActionResult> Add(int buildingId, string kind, string? value, BuildingContentType type = BuildingContentType.Faculty)
    {
        var building = await db.Buildings.FindAsync(buildingId);
        if (building == null) return NotFound();
        buildingId = CampusBuildingNormalizer.CanonicalId(building) ?? buildingId;
        value = value?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > (kind == "BuildingCode" ? 30 : 150) || !Enum.IsDefined(type))
            TempData["ErrorMessage"] = "Enter a valid code or name within the field length limit.";
        else
        {
            switch (kind)
            {
                case "BuildingCode":
                    value = CampusDirectory.NormalizeCode(value);
                    var codes = (await db.Buildings.Select(b => b.Code).ToListAsync()).Concat(await db.BuildingCodes.Select(c => c.Value).ToListAsync());
                    if (codes.Any(c => CampusDirectory.NormalizeCode(c) == value) || value.IndexOfAny([',', '/', '،', ';']) >= 0) { TempData["ErrorMessage"] = "This code is already assigned, or contains multiple codes."; return RedirectToAction(nameof(Index), new { buildingId }); }
                    db.BuildingCodes.Add(new() { BuildingId = buildingId, Value = value }); break;
                case "BuildingContent": db.BuildingContents.Add(new() { BuildingId = buildingId, Name = value, Type = type }); break;
                case "BuildingAlias": db.BuildingAliases.Add(new() { BuildingId = buildingId, Name = value }); break;
                default: return BadRequest();
            }
            try { await db.SaveChangesAsync(); TempData["SuccessMessage"] = "Directory entry added."; }
            catch (DbUpdateException) { TempData["ErrorMessage"] = "This directory entry already exists or conflicts with another entry."; }
        }
        return RedirectToAction(nameof(Index), new { buildingId });
    }
}
