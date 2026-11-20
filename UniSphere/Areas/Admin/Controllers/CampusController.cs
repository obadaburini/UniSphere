using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.ViewModels.Campus;
using UniSphere.Services;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.CampusAccess)]
[AutoValidateAntiforgeryToken]
[EnableRateLimiting(RequestProtection.Read)]
[RequestSizeLimit(6 * 1024 * 1024)]
[RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
public class CampusController(ApplicationDbContext context, ICampusImageStorage images) : Controller
{
    public async Task<IActionResult> Index() => View(new CampusManagementViewModel
    {
        Buildings = await CampusDirectory.WithStructure(context.Buildings.AsNoTracking()
            .Where(b => b.ReferenceKey == null || !b.ReferenceKey.StartsWith(CampusBuildingNormalizer.ArchivePrefix))).OrderBy(b => b.Name).ToListAsync()
    });

    public async Task<IActionResult> BuildingDetails(int id)
    {
        var building = await UniSphere.Services.CampusDirectory.WithStructure(context.Buildings.AsNoTracking()).SingleOrDefaultAsync(b => b.Id == id);
        if (building != null && CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            return RedirectToAction(nameof(BuildingDetails), new { id = canonicalId });
        if (building == null) return NotFound();
        var sectionsAvailable = await CampusEntranceSchema.SectionsAvailableAsync(context, HttpContext?.RequestAborted ?? default);
        ViewBag.EntranceSectionsAvailable = sectionsAvailable;
        var entrances = context.CampusEntrances.AsNoTracking().Where(e => e.BuildingId == id);
        if (sectionsAvailable) entrances = entrances.Include(e => e.Sections);
        ViewBag.Entrances = await entrances.OrderBy(e => e.Id).ToListAsync();
        ViewBag.EntranceNodes = await context.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id).ToListAsync();
        return building == null ? NotFound() : View(new BuildingDetailsViewModel { Building = building });
    }

    [HttpPost]
    public async Task<IActionResult> SaveEntrance(int buildingId, CampusEntranceForm model)
    {
        var building = await context.Buildings.FindAsync(buildingId);
        if (building == null) return NotFound();
        buildingId = CampusBuildingNormalizer.CanonicalId(building) ?? buildingId;
        building = await context.Buildings.Include(b => b.AdditionalCodes).SingleAsync(b => b.Id == buildingId);
        var sections = (model.SectionCodes ?? []).Select(NavigatorRoomInput.NormalizeSectionCode).Distinct().ToArray();
        var sectionsAvailable = await CampusEntranceSchema.SectionsAvailableAsync(context, HttpContext?.RequestAborted ?? default);
        if (!sectionsAvailable && sections.Length > 0)
        {
            TempData["EntranceError"] = CampusEntranceSchema.AdminMessage;
            return RedirectToAction(nameof(BuildingDetails), new { id = buildingId });
        }
        if (sections.Any(code => !NavigatorRoomInput.CodesFor(building).Contains(code)))
        {
            TempData["EntranceError"] = NavigatorRoomInput.WrongBuildingMessage;
            return RedirectToAction(nameof(BuildingDetails), new { id = buildingId });
        }
        if (!ModelState.IsValid ||
            !await context.CampusNodes.AnyAsync(n => n.Id == model.CampusNodeId && n.IsActive))
        {
            TempData["EntranceError"] = "Select an active walking node and use at most 150 characters for the entrance name.";
            return RedirectToAction(nameof(BuildingDetails), new { id = buildingId });
        }
        var entranceQuery = context.CampusEntrances.AsQueryable();
        if (sectionsAvailable) entranceQuery = entranceQuery.Include(e => e.Sections);
        var entrance = model.Id == 0 ? new CampusEntrance { BuildingId = buildingId } :
            await entranceQuery.SingleOrDefaultAsync(e => e.Id == model.Id && e.BuildingId == buildingId);
        if (entrance == null) return NotFound();
        entrance.Name = string.IsNullOrWhiteSpace(model.Name) ? null : model.Name.Trim();
        entrance.CampusNodeId = model.CampusNodeId;
        entrance.IsActive = model.IsActive;
        foreach (var section in entrance.Sections.Where(s => !sections.Contains(s.Code)).ToList()) entrance.Sections.Remove(section);
        foreach (var code in sections.Where(code => !entrance.Sections.Any(s => s.Code == code)))
            entrance.Sections.Add(new UniSphere.Models.Campus.CampusEntranceSection { Code = code });
        if (model.Id == 0) context.CampusEntrances.Add(entrance);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(BuildingDetails), new { id = buildingId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteEntrance(int buildingId, int id)
    {
        var entrance = await context.CampusEntrances.SingleOrDefaultAsync(e => e.Id == id && e.BuildingId == buildingId);
        if (entrance == null) return NotFound();
        context.CampusEntrances.Remove(entrance);
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(BuildingDetails), new { id = buildingId });
    }

    public IActionResult CreateBuilding() => View("BuildingForm", new BuildingFormViewModel());

    [HttpPost]
    [EnableRateLimiting(RequestProtection.Upload)]
    public async Task<IActionResult> CreateBuilding(BuildingFormViewModel model)
    {
        model.ImagePath = null;
        model.Code = CampusDirectory.NormalizeCode(model.Code); model.Name = (model.Name?.Trim() ?? "");
        await ValidateBuilding(model);
        if (!ModelState.IsValid) return View("BuildingForm", model);
        var building = new Building();
        Apply(model, building);
        context.Buildings.Add(building);
        if (!await SaveWithImageAsync(model.ImageUpload, path => building.ImagePath = path)) return View("BuildingForm", model);
        return RedirectToAction(nameof(BuildingDetails), new { id = building.Id });
    }

    public async Task<IActionResult> EditBuilding(int id)
    {
        var b = await context.Buildings.FindAsync(id);
        if (b != null && CampusBuildingNormalizer.CanonicalId(b) is int canonicalId)
            return RedirectToAction(nameof(EditBuilding), new { id = canonicalId });
        return b == null ? NotFound() : View("BuildingForm", new BuildingFormViewModel { Id = b.Id, Name = b.Name, Code = b.Code, Description = b.Description, Latitude = b.Latitude, Longitude = b.Longitude, ImagePath = CampusDirectory.BuildingImage(b), IsActive = b.IsActive, OfficialNameConfirmed = b.OfficialNameConfirmed, Category = b.Category });
    }

    [HttpPost]
    [EnableRateLimiting(RequestProtection.Upload)]
    public async Task<IActionResult> EditBuilding(int id, BuildingFormViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var building = await context.Buildings.FindAsync(id);
        if (building == null) return NotFound();
        if (CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            return RedirectToAction(nameof(BuildingDetails), new { id = canonicalId });
        model.ImagePath = building.ImagePath;
        ModelState.Remove(nameof(model.ImagePath));
        // An unchanged stable identifier must survive an ordinary metadata edit verbatim.
        model.Code = string.Equals(model.Code?.Trim(), building.Code, StringComparison.Ordinal)
            ? building.Code : CampusDirectory.NormalizeCode(model.Code);
        model.Name = (model.Name?.Trim() ?? "");
        await ValidateBuilding(model);
        if (!ModelState.IsValid) return View("BuildingForm", model);
        var previousImagePath = building.ImagePath;
        Apply(model, building);
        if (!await SaveWithImageAsync(model.ImageUpload, path => building.ImagePath = path)) return View("BuildingForm", model);
        if (previousImagePath != building.ImagePath)
            await images.DeleteUnreferencedImageAsync(context, previousImagePath);
        return RedirectToAction(nameof(BuildingDetails), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SetBuildingActive(int id, bool isActive)
    {
        var building = await context.Buildings.FindAsync(id);
        if (building == null) return NotFound();
        if (CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            return RedirectToAction(nameof(BuildingDetails), new { id = canonicalId });
        building.IsActive = isActive;
        await context.SaveChangesAsync();
        return RedirectToAction(nameof(BuildingDetails), new { id });
    }

    private async Task ValidateBuilding(BuildingFormViewModel model)
    {
        var codes = (await context.Buildings.Where(b => b.Id != model.Id).Select(b => b.Code).ToListAsync())
            .Concat(await context.BuildingCodes.Select(c => c.Value).ToListAsync());
        if (codes.Any(code => CampusDirectory.NormalizeCode(code) == CampusDirectory.NormalizeCode(model.Code)))
            ModelState.AddModelError(nameof(model.Code), "A building with this code already exists.");
    }

    private async Task<bool> SaveAsync()
    {
        try { await context.SaveChangesAsync(); return true; }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 or 51001 })
        {
            ModelState.AddModelError("", "Another record already uses this code or number. Choose a unique value.");
            return false;
        }
    }

    private async Task<bool> SaveWithImageAsync(IFormFile? upload, Action<string> setPath)
    {
        string? newPath = null;
        var saved = false;
        try
        {
            if (upload != null)
            {
                newPath = await images.SaveAsync(upload, HttpContext?.RequestAborted ?? default);
                setPath(newPath);
            }
            saved = await SaveAsync();
            return saved;
        }
        catch (CampusImageException exception)
        {
            ModelState.AddModelError("ImageUpload", exception.Message);
            return false;
        }
        catch (IOException)
        {
            ModelState.AddModelError("ImageUpload", "The image could not be saved. Please try again.");
            return false;
        }
        finally
        {
            if (!saved && newPath != null) await images.DeleteNewUploadAsync(newPath);
        }
    }

    private static void Apply(BuildingFormViewModel m, Building b)
    {
        b.OfficialNameConfirmed = m.OfficialNameConfirmed; b.Category = m.Category;
        b.Name = m.Name.Trim(); b.Code = m.Code.Trim(); b.Description = m.Description?.Trim() ?? "";
        b.Latitude = m.Latitude; b.Longitude = m.Longitude; b.ImagePath = m.ImagePath; b.IsActive = m.IsActive;
    }
}
