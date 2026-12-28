using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

namespace UniSphere.Controllers;

[Authorize(Roles = RoleNames.Student + "," + RoleNames.SuperAdmin)]
[AutoValidateAntiforgeryToken]
[EnableRateLimiting(UniSphere.Services.RequestProtection.Read)]
public class LostAndFoundController(ApplicationDbContext db, LostAndFoundWorkflow workflow, ILostAndFoundImageStorage storage) : Controller
{
    private IQueryable<LostAndFoundItem> OwnItems() => db.LostAndFoundItems
        .Where(x => x.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier));

    public static IQueryable<LostAndFoundSummary> StudentProjection(IQueryable<LostAndFoundItem> query, string? userId = null) => query.Select(x =>
        new LostAndFoundSummary(x.Id, x.IsUniversityCard ? null : "/LostAndFound/Image/" + x.Id, x.IsUniversityCard, x.Description,
            x.FoundLocation, x.SecurityOffice == null ? "" : x.SecurityOffice.Name, userId != null && x.UserId == userId, x.Status, x.CreatedAt,
            x.IsUniversityCard ? x.CardOwnerName : null, x.IsUniversityCard ? x.CardOwnerMajor : null,
            x.IsUniversityCard ? x.CardOwnerFaculty : null, x.SecurityOfficeId,
            x.SecurityOffice == null ? null : x.SecurityOffice.RoomCode, x.SecurityOffice == null ? null : x.SecurityOffice.Faculty,
            x.SecurityOffice == null ? null : x.SecurityOffice.Latitude, x.SecurityOffice == null ? null : x.SecurityOffice.Longitude));

    public async Task<IActionResult> Index(CancellationToken token, string? filter = null, int page = 1)
    {
        filter = filter?.Trim().ToLowerInvariant();
        if (filter is not ("mine" or "cards" or "other")) filter = "all";
        ViewData["Filter"] = filter;
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var items = db.LostAndFoundItems.AsNoTracking().Where(x => x.Status == LostAndFoundStatus.Available);
        items = filter switch
        {
            "mine" => items.Where(x => x.UserId == userId),
            "cards" => items.Where(x => x.IsUniversityCard),
            "other" => items.Where(x => !x.IsUniversityCard),
            _ => items
        };
        page = Math.Clamp(page, 1, 100000);
        ViewData["Page"] = page;
        var rows = await StudentProjection(items.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * 24).Take(25), userId).ToListAsync(token);
        ViewData["HasNextPage"] = rows.Count > 24;
        if (TempData["CreatedReportId"] is int createdId && rows.Take(24).Any(x => x.Id == createdId && x.IsOwner))
            ViewData["CreatedReportId"] = createdId;
        return View(rows.Take(24).ToList());
    }

    public async Task<IActionResult> Details(int id, CancellationToken token)
    {
        var item = await StudentProjection(db.LostAndFoundItems.AsNoTracking()
            .Where(x => x.Id == id && x.Status == LostAndFoundStatus.Available),
            User.FindFirstValue(ClaimTypes.NameIdentifier)).SingleOrDefaultAsync(token);
        return item == null ? NotFound() : View(item);
    }

    public async Task<IActionResult> Create(CancellationToken token) => await Form(new(), token);

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> OfficeLocation(int id, CancellationToken token)
    {
        var office = await db.LostAndFoundItems.AsNoTracking()
            .Where(x => x.Id == id && x.Status == LostAndFoundStatus.Available && x.SecurityOffice != null)
            .Select(x => new SecurityOfficeDetails(x.Id, x.SecurityOffice!.Name, x.SecurityOffice.RoomCode,
                x.SecurityOffice.Faculty, x.SecurityOffice.Latitude, x.SecurityOffice.Longitude)).SingleOrDefaultAsync(token);
        return office == null || !SecurityOfficePresentation.HasLocation(office.Latitude, office.Longitude)
            ? NotFound() : View("OfficeLocation", office);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Image(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsUniversityCard && x.Status == LostAndFoundStatus.Available, token);
        if (item == null) return NotFound();
        return await LostAndFoundImageResponse.CreateAsync(this, storage, item.ImagePath, false, token);
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Review(string reviewToken, int? id, CancellationToken token)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        if (id.HasValue && !await OwnItems().AnyAsync(x => x.Id == id, token)) return NotFound();
        var form = string.IsNullOrEmpty(reviewToken) ? null : workflow.GetReviewForm(reviewToken, userId, id ?? 0);
        if (form == null)
        {
            TempData["ErrorMessage"] = "The card review expired. Upload the image again.";
            return id.HasValue ? RedirectToAction(nameof(Edit), new { id, upload = true }) : RedirectToAction(nameof(Create));
        }
        return await Form(form, token);
    }

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024), EnableRateLimiting(UniSphere.Services.RequestProtection.Upload)]
    public async Task<IActionResult> Create(LostAndFoundForm form, CancellationToken token)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();
        if (ModelState.IsValid)
        {
            var item = new LostAndFoundItem { UserId = userId };
            var error = await workflow.SaveAsync(form, item, true, token);
            if (error == null)
            {
                if (Request.Headers["X-UniSphere-Report"] == "1")
                {
                    TempData["CreatedReportId"] = item.Id;
                    return Json(new { saved = true, id = item.Id, redirectUrl = Url.Action(nameof(Index), new { filter = "mine" }) });
                }
                return RedirectToAction(nameof(Details), new { id = item.Id });
            }
            if (error == LostAndFoundWorkflow.ReviewRequired && form.Image != null && form.ReviewReady)
            {
                if (Request.Headers["X-UniSphere-Report"] == "1")
                    return Json(new { saved = false, reviewUrl = Url.Action(nameof(Review), new { reviewToken = form.ReviewToken }) });
                return RedirectToAction(nameof(Review), new { reviewToken = form.ReviewToken });
            }
            if (form.ReviewReady) ModelState.Clear();
            if (error != LostAndFoundWorkflow.ReviewRequired) ModelState.AddModelError("", HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[error]);
        }
        return await Form(form, token);
    }

    public async Task<IActionResult> Edit(int id, CancellationToken token, bool upload = false)
    {
        var item = await OwnItems().SingleOrDefaultAsync(x => x.Id == id, token);
        if (item == null) return NotFound();
        var form = ToForm(item);
        if (upload) form.ReviewReady = false;
        return await Form(form, token);
    }

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024), EnableRateLimiting(UniSphere.Services.RequestProtection.Upload)]
    public async Task<IActionResult> Edit(int id, LostAndFoundForm form, CancellationToken token)
    {
        var item = await OwnItems().SingleOrDefaultAsync(x => x.Id == id, token);
        if (item == null) return NotFound();
        form.Id = id;
        form.ReviewReady = item.IsUniversityCard && form.IsUniversityCard == true && form.Image == null;
        form.StudentUniversityNumber = item.StudentUniversityNumber;
        ModelState.Remove(nameof(form.StudentUniversityNumber));
        if (ModelState.IsValid)
        {
            var error = await workflow.SaveAsync(form, item, false, token);
            if (error == null) return RedirectToAction(nameof(Details), new { id });
            if (error == LostAndFoundWorkflow.ReviewRequired && form.Image != null && form.ReviewReady)
                return RedirectToAction(nameof(Review), new { reviewToken = form.ReviewToken, id });
            if (form.ReviewReady) ModelState.Clear();
            if (error != LostAndFoundWorkflow.ReviewRequired) ModelState.AddModelError("", HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[error]);
        }
        return await Form(form, token);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken token)
    {
        var item = await OwnItems().SingleOrDefaultAsync(x => x.Id == id, token);
        if (item == null) return NotFound();
        if (!await workflow.DeleteAsync(item, token)) return Conflict("The report changed. Reload and try again.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> Form(LostAndFoundForm form, CancellationToken token)
    {
        if (HttpMethods.IsPost(Request.Method) && Request.Headers["X-UniSphere-Report"] == "1")
            return Json(new { saved = false, errors = ModelState.ToDictionary(x => x.Key, x => x.Value!.Errors.Select(e => e.ErrorMessage).ToArray()) });
        var uploader = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == User.FindFirstValue(ClaimTypes.NameIdentifier), token);
        form.UploaderName = uploader?.FullName;
        form.UploaderEmail = uploader?.Email;
        form.StudentUniversityNumber = UniSphere.Services.StudentEmail.StudentNumber(uploader) ?? "";
        form.ReviewReady = form.ReviewReady || !string.IsNullOrEmpty(form.ReviewToken);
        var existingOffice = form.Id.HasValue ? await OwnItems().Where(x => x.Id == form.Id).Select(x => x.SecurityOfficeId).SingleOrDefaultAsync(token) : null;
        form.Offices = await SecurityOfficePresentation.OptionsAsync(db, existingOffice, token);
        return View(form.ReviewReady ? "Review" : "Form", form);
    }

    public static LostAndFoundForm ToForm(LostAndFoundItem item) => new()
    {
        Id = item.Id, Description = item.Description, FoundLocation = item.FoundLocation,
        SecurityOfficeId = item.SecurityOfficeId, StudentUniversityNumber = item.StudentUniversityNumber,
        IsUniversityCard = item.IsUniversityCard, RowVersion = item.RowVersion,
        ReviewReady = item.IsUniversityCard, CardOwnerName = item.CardOwnerName,
        CardOwnerUniversityNumber = item.CardOwnerUniversityNumber, CardOwnerMajor = item.CardOwnerMajor,
        CardOwnerFaculty = item.CardOwnerFaculty
    };
}
