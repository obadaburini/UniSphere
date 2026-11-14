using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UniSphere.Data;
using UniSphere.Models.Maintenance;
using UniSphere.Services;
using UniSphere.ViewModels.Maintenance;
using UniSphere.Constants;
using UniSphere.Services.Storage;

namespace UniSphere.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[EnableRateLimiting(RequestProtection.Read)]
public class MaintenanceController(ApplicationDbContext db, CampusDirectory directory, IStringLocalizer<SharedResource> text,
    ILogger<MaintenanceController> logger, MaintenancePhotoStorage photos, IBlobStorageService blobs,
    MaintenanceReportSubmissionService submissions) : Controller
{
    public async Task<IActionResult> Index(MaintenanceStatus? status, string? search, int page = 1, CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        if (!ModelState.IsValid || status.HasValue && !Enum.IsDefined(status.Value) || search?.Length > 150)
            return BadRequest(text["Choose valid maintenance filters."].Value);
        page = Math.Clamp(page, 1, 100000);
        search = search?.Trim();
        var query = db.MaintenanceReports.AsNoTracking().Where(x => x.ReporterUserId == userId);
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Description.Contains(search) || x.Building.Name.Contains(search)
            || x.RoomNumber != null && x.RoomNumber.Contains(search));
        var rows = await MaintenanceReportQueries.Project(query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 24).Take(25)).ToListAsync(cancellationToken);
        return View(new MaintenanceListViewModel
        {
            Reports = rows.Take(24).ToList(), Page = page, HasNextPage = rows.Count > 24,
            StatusFilter = status, Search = search
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? buildingId, CancellationToken cancellationToken)
    {
        var model = new MaintenanceCreateViewModel { SubmissionId = Guid.NewGuid() };
        if (buildingId.HasValue)
        {
            var building = await directory.PhysicalDestinationAsync(buildingId.Value, cancellationToken);
            if (building?.BuildingId is not int canonicalId) return NotFound();
            model.BuildingId = canonicalId;
            // SelectTagHelper otherwise prefers the original query-string ID over the canonical ID.
            ModelState.Remove(nameof(model.BuildingId));
        }
        await PopulateBuildings(model, cancellationToken);
        return View(model);
    }

    [HttpPost, EnableRateLimiting(RequestProtection.Upload)]
    [RequestSizeLimit(17 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 17 * 1024 * 1024)]
    public async Task<IActionResult> Create(MaintenanceCreateViewModel model, CancellationToken cancellationToken)
    {
        var wantsJson = Request.Headers["X-UniSphere-Maintenance-Report"] == "1";
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var previous = await submissions.FindExistingAsync(userId, model.SubmissionId, cancellationToken);
        if (previous.HasValue)
            return wantsJson ? Json(new { saved = true, created = false, id = previous.Value, redirectUrl = Url.Action(nameof(Details), new { id = previous.Value }) })
                : RedirectToAction(nameof(Details), new { id = previous.Value });
        var building = model.BuildingId > 0 ? await directory.PhysicalDestinationAsync(model.BuildingId, cancellationToken) : null;
        if (building?.BuildingId is not int) ModelState.AddModelError(nameof(model.BuildingId), text["Select a valid building."]);
        else if (model.BuildingId != building.BuildingId.Value)
        {
            model.BuildingId = building.BuildingId.Value;
            ModelState.Remove(nameof(model.BuildingId));
        }
        model.Floor = MaintenanceLocation.Clean(model.Floor);
        model.RoomNumber = MaintenanceLocation.Clean(model.RoomNumber);
        foreach (var field in new[] { (nameof(model.Floor), model.Floor), (nameof(model.RoomNumber), model.RoomNumber) })
            if (field.Item2?.Any(char.IsControl) == true) ModelState.AddModelError(field.Item1, text["Enter a valid location."]);
        if (model.Photos.Count > 3) ModelState.AddModelError(nameof(model.Photos), text["Attach up to 3 photos, each no larger than 5 MB."]);
        var validated = new List<byte[]>();
        if (ModelState.IsValid)
        {
            model.HasSimilar = await MaintenanceLocation.HasSimilarAsync(db, model, cancellationToken);
            if (!model.HasSimilar || model.ConfirmSimilar)
            {
                foreach (var file in model.Photos)
                {
                    try { validated.Add(await photos.ValidateAsync(file, cancellationToken)); }
                    catch (InvalidDataException ex) { ModelState.AddModelError(nameof(model.Photos), text[ex.Message]); }
                }
            }
        }
        if (model.HasSimilar && !model.ConfirmSimilar)
        {
            if (wantsJson) return Json(new { saved = false, hasSimilar = true, errors = ValidationErrors() });
            await PopulateBuildings(model, cancellationToken);
            return View(model);
        }
        if (ModelState.IsValid)
        {
            var report = new MaintenanceReport
            {
                ReporterUserId = userId, BuildingId = building!.BuildingId!.Value, Category = model.Category!.Value,
                Floor = model.Floor, LocationType = model.LocationType,
                LocationKey = MaintenanceLocation.Key(null, model.Floor, model.RoomNumber, model.LocationType), SubmissionId = model.SubmissionId ?? Guid.NewGuid(),
                RoomNumber = string.IsNullOrWhiteSpace(model.RoomNumber) ? null : model.RoomNumber.Trim(),
                Description = model.Description.Trim(), Status = MaintenanceStatus.Pending, CreatedAtUtc = DateTime.UtcNow
            };
            var result = await submissions.SubmitAsync(report, validated, cancellationToken);
            if (result.ReportId.HasValue)
            {
                if (wantsJson) return Json(new { saved = true, created = result.Created, id = result.ReportId.Value,
                    redirectUrl = Url.Action(nameof(Details), new { id = result.ReportId.Value }) });
                if (result.Created) TempData["SuccessMessage"] = "Your maintenance report was submitted successfully.";
                return RedirectToAction(nameof(Details), new { id = result.ReportId.Value });
            }
            if (result.SaveFailed)
                ModelState.AddModelError("", text["Your maintenance report could not be saved. Please try again."]);
        }
        if (wantsJson) return Json(new { saved = false, errors = ValidationErrors() });
        await PopulateBuildings(model, cancellationToken);
        return View(model);
    }

    private Dictionary<string, string[]> ValidationErrors() => ModelState
        .Where(entry => entry.Value?.Errors.Count > 0)
        .ToDictionary(entry => entry.Key, entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var report = await MaintenanceReportQueries.Project(db.MaintenanceReports.AsNoTracking()
            .Where(x => x.Id == id && x.ReporterUserId == userId)).SingleOrDefaultAsync(cancellationToken);
        if (report != null) await MaintenanceReportQueries.LoadActivityAsync(db, report, false, cancellationToken);
        return report == null ? NotFound() : View(report);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var report = await db.MaintenanceReports.AsNoTracking().Where(x => x.Id == id && x.ReporterUserId == userId)
            .Select(x => new MaintenanceEditViewModel { Id = x.Id, RowVersion = x.RowVersion, Category = x.Category,
                BuildingId = x.BuildingId, Floor = x.Floor, LocationType = x.LocationType, RoomNumber = x.RoomNumber, Description = x.Description })
            .SingleOrDefaultAsync(cancellationToken);
        if (report == null) return NotFound();
        await PopulateBuildings(report, cancellationToken);
        return View(report);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, MaintenanceEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var report = await db.MaintenanceReports.SingleOrDefaultAsync(x => x.Id == id && x.ReporterUserId == userId, cancellationToken);
        if (report == null) return NotFound();
        var building = model.BuildingId > 0 ? await directory.PhysicalDestinationAsync(model.BuildingId, cancellationToken) : null;
        if (building?.BuildingId is not int canonicalBuildingId) ModelState.AddModelError(nameof(model.BuildingId), text["Select a valid building."]);
        else if (model.BuildingId != canonicalBuildingId)
        {
            model.BuildingId = canonicalBuildingId;
            ModelState.Remove(nameof(model.BuildingId));
        }
        model.Floor = MaintenanceLocation.Clean(model.Floor);
        model.RoomNumber = MaintenanceLocation.Clean(model.RoomNumber);
        foreach (var field in new[] { (nameof(model.Floor), model.Floor), (nameof(model.RoomNumber), model.RoomNumber) })
            if (field.Item2?.Any(char.IsControl) == true) ModelState.AddModelError(field.Item1, text["Enter a valid location."]);
        if (!ModelState.IsValid)
        {
            await PopulateBuildings(model, cancellationToken);
            return View(model);
        }
        db.Entry(report).Property(x => x.RowVersion).OriginalValue = model.RowVersion;
        report.BuildingId = model.BuildingId;
        report.Category = model.Category!.Value;
        report.Floor = model.Floor;
        report.LocationType = model.LocationType;
        report.RoomNumber = model.RoomNumber;
        report.LocationKey = MaintenanceLocation.Key(null, model.Floor, model.RoomNumber, model.LocationType);
        report.Description = model.Description.Trim();
        report.UpdatedAtUtc = DateTime.UtcNow;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", text["This report was changed by someone else. Reload it and try again."]);
            var databaseValues = await db.Entry(report).GetDatabaseValuesAsync(cancellationToken);
            if (databaseValues == null) return NotFound();
            model.RowVersion = databaseValues.GetValue<byte[]>(nameof(MaintenanceReport.RowVersion))!;
            ModelState.Remove(nameof(model.RowVersion));
            await PopulateBuildings(model, cancellationToken);
            return View(model);
        }
        TempData["SuccessMessage"] = "Maintenance report updated successfully.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, byte[] rowVersion, CancellationToken cancellationToken)
    {
        if (rowVersion is not { Length: 8 }) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        var report = await db.MaintenanceReports.Include(x => x.Photos).Include(x => x.Notes).Include(x => x.History)
            .SingleOrDefaultAsync(x => x.Id == id && x.ReporterUserId == userId, cancellationToken);
        if (report == null) return NotFound();
        db.Entry(report).Property(x => x.RowVersion).OriginalValue = rowVersion;
        var storageKeys = report.Photos.Select(x => x.StorageKey).ToList();
        db.MaintenanceNotifications.RemoveRange(db.MaintenanceNotifications.Where(x => x.ReportId == id));
        db.MaintenanceReportNotes.RemoveRange(report.Notes);
        db.MaintenanceStatusHistory.RemoveRange(report.History);
        db.MaintenanceReportPhotos.RemoveRange(report.Photos);
        db.MaintenanceReports.Remove(report);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["ErrorMessage"] = "This report was changed. Review it before deleting.";
            return RedirectToAction(nameof(Details), new { id });
        }
        foreach (var key in storageKeys)
        {
            try { await blobs.DeleteAsync(key, CancellationToken.None); }
            catch (Exception ex) when (ex is IOException or Azure.RequestFailedException or Azure.Identity.AuthenticationFailedException)
            { logger.LogWarning("Deleted maintenance report {ReportId}, but photo cleanup was deferred ({FailureType}).", id, ex.GetType().Name); }
        }
        TempData["SuccessMessage"] = "Maintenance report deleted successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Similar([FromQuery] MaintenanceCreateViewModel model, CancellationToken ct)
    {
        if (model.BuildingId < 1 || model.Category == null || !Enum.IsDefined(model.Category.Value) || model.Floor?.Length > 60 || model.RoomNumber?.Length > 100 ||
            model.LocationType.HasValue && !Enum.IsDefined(model.LocationType.Value)) return BadRequest();
        var destination = await directory.PhysicalDestinationAsync(model.BuildingId, ct);
        if (destination?.BuildingId is not int id) return NotFound();
        model.BuildingId = id;
        return Json(new { hasSimilar = await MaintenanceLocation.HasSimilarAsync(db, model, ct) });
    }

    [HttpGet]
    public async Task<IActionResult> Photo(int id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var admin = RoleNames.CanMaintenance(User);
        var photo = await db.MaintenanceReportPhotos.AsNoTracking().Where(x => x.Id == id && x.ReportId != null && x.UploadCompleted && !x.CleanupClaimed &&
            (admin || x.Report!.ReporterUserId == userId)).Select(x => new { x.StorageKey }).SingleOrDefaultAsync(ct);
        if (photo == null) return NotFound();
        if (!System.Text.RegularExpressions.Regex.IsMatch(photo.StorageKey, @"\Amaintenance/[a-f0-9]{32}\.jpg\z")) return NotFound();
        try
        {
            var image = await blobs.OpenReadAsync(photo.StorageKey, null, ct);
            if (image?.Content == null) return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Disposition"] = "inline; filename=\"maintenance-photo.jpg\"";
            Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
            return File(image.Content, "image/jpeg");
        }
        catch (Exception ex) when (ex is IOException or Azure.RequestFailedException or Azure.Identity.AuthenticationFailedException)
        {
            logger.LogWarning("Maintenance photo read failed ({FailureType}).", ex.GetType().Name);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private async Task PopulateBuildings(MaintenanceCreateViewModel model, CancellationToken cancellationToken)
    {
        var buildings = (await directory.PhysicalAsync(cancellationToken)).Where(x => x.BuildingId.HasValue).ToList();
        model.Buildings = buildings.Select(x => new SelectListItem(text[x.Name] + " · " + x.Code, x.BuildingId!.Value.ToString())).ToList();
    }

    private async Task PopulateBuildings(MaintenanceEditViewModel model, CancellationToken cancellationToken)
    {
        var buildings = (await directory.PhysicalAsync(cancellationToken)).Where(x => x.BuildingId.HasValue).ToList();
        model.Buildings = buildings.Select(x => new SelectListItem(text[x.Name] + " · " + x.Code, x.BuildingId!.Value.ToString())).ToList();
    }
}
