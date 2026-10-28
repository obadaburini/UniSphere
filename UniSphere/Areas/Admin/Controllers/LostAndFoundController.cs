using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.LostFoundAccess), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LostAndFoundController(ApplicationDbContext db, LostAndFoundWorkflow workflow, ILostAndFoundImageStorage storage) : Controller
{
    public static IQueryable<LostAndFoundItem> Search(IQueryable<LostAndFoundItem> items, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return items;
        search = search.Trim();
        var id = int.TryParse(search, out var parsed) ? parsed : -1;
        return items.Where(x => x.Id == id || x.StudentUniversityNumber.Contains(search)
            || (x.CardOwnerUniversityNumber != null && x.CardOwnerUniversityNumber.Contains(search)));
    }

    public static IQueryable<LostAndFoundItem> FilterAndSort(IQueryable<LostAndFoundItem> items, string? search, string? type, string? sort)
    {
        items = Search(items, search);
        if (type == "cards") items = items.Where(x => x.IsUniversityCard);
        if (type == "items") items = items.Where(x => !x.IsUniversityCard);
        return sort == "oldest" ? items.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            : items.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);
    }

    public async Task<IActionResult> Index(string? search, CancellationToken token, string type = "all", string sort = "newest", int page = 1)
    {
        ViewData["Search"] = search;
        ViewData["Type"] = type is "cards" or "items" ? type : "all";
        ViewData["Sort"] = sort == "oldest" ? sort : "newest";
        page = Math.Clamp(page, 1, 100000);
        ViewData["Page"] = page;
        var rows = await FilterAndSort(db.LostAndFoundItems.AsNoTracking().Include(x => x.SecurityOffice), search, type, sort)
            .Skip((page - 1) * 24).Take(25).ToListAsync(token);
        ViewData["HasNextPage"] = rows.Count > 24;
        return View(rows.Take(24).ToList());
    }

    public async Task<IActionResult> Details(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.AsNoTracking().Include(x => x.SecurityOffice).Include(x => x.User).SingleOrDefaultAsync(x => x.Id == id, token);
        return item == null ? NotFound() : View(item);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> CardImage(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsUniversityCard, token);
        if (item == null) return NotFound();
        return await LostAndFoundImageResponse.CreateAsync(this, storage, item.ImagePath, true, token);
    }

    [HttpGet]
    public async Task<IActionResult> Image(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsUniversityCard, token);
        if (item == null) return NotFound();
        return await LostAndFoundImageResponse.CreateAsync(this, storage, item.ImagePath, false, token);
    }

    public async Task<IActionResult> Edit(int id, CancellationToken token, bool upload = false)
    {
        var item = await db.LostAndFoundItems.FindAsync([id], token);
        if (item == null) return NotFound();
        var form = UniSphere.Controllers.LostAndFoundController.ToForm(item);
        if (upload) form.ReviewReady = false;
        return await Form(form, token);
    }

    [HttpGet]
    public async Task<IActionResult> Review(int id, string reviewToken, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.FindAsync([id], token);
        if (item == null) return NotFound();
        var form = string.IsNullOrEmpty(reviewToken) ? null : workflow.GetReviewForm(reviewToken, item.UserId, id);
        if (form == null)
        {
            TempData["ErrorMessage"] = "The card review expired. Upload the image again.";
            return RedirectToAction(nameof(Edit), new { id, upload = true });
        }
        return await Form(form, token);
    }

    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, LostAndFoundForm form, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.FindAsync([id], token);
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

    private async Task<IActionResult> Form(LostAndFoundForm form, CancellationToken token)
    {
        var uploader = await db.LostAndFoundItems.Where(x => x.Id == form.Id).Select(x => x.User).FirstOrDefaultAsync(token);
        form.UploaderName = uploader?.FullName;
        form.UploaderEmail = uploader?.Email;
        form.StudentUniversityNumber = UniSphere.Services.StudentEmail.StudentNumber(uploader) ?? "";
        form.ReviewReady = form.ReviewReady || !string.IsNullOrEmpty(form.ReviewToken);
        form.Offices = await db.SecurityOffices.OrderBy(x => x.Name).Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync(token);
        return View(form.ReviewReady ? "~/Views/LostAndFound/Review.cshtml" : "~/Views/LostAndFound/Form.cshtml", form);
    }

    [HttpPost]
    public async Task<IActionResult> Delivered(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.FindAsync([id], token);
        if (item == null) return NotFound();
        item.Status = LostAndFoundStatus.Delivered;
        item.UpdatedAt = DateTime.UtcNow;
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException) { return Conflict("The report changed. Reload and try again."); }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken token)
    {
        var item = await db.LostAndFoundItems.FindAsync([id], token);
        if (item == null) return NotFound();
        if (!await workflow.DeleteAsync(item, token)) return Conflict("The report changed. Reload and try again.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Setup(CancellationToken token) => await Offices(new(), token);

    [HttpPost]
    public async Task<IActionResult> AddOffice(SecurityOfficeForm form, CancellationToken token)
    {
        if (ModelState.IsValid)
        {
            var office = new SecurityOffice { Name = form.Name.Trim() };
            db.SecurityOffices.Add(office);
            try { await db.SaveChangesAsync(token); return RedirectToAction(nameof(Setup)); }
            catch (DbUpdateException)
            {
                db.Entry(office).State = EntityState.Detached;
                ModelState.AddModelError("", Text("The office could not be added. Check whether that name already exists."));
            }
        }
        return await Offices(form, token);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteOffice(int id, CancellationToken token)
    {
        var office = await db.SecurityOffices.FindAsync([id], token);
        if (office == null) return NotFound();
        const string used = "This security office cannot be deleted because it is currently used by Lost and Found items.";
        if (await db.LostAndFoundItems.AnyAsync(x => x.SecurityOfficeId == id, token)) ModelState.AddModelError("", Text(used));
        else
        {
            db.SecurityOffices.Remove(office);
            try { await db.SaveChangesAsync(token); return RedirectToAction(nameof(Setup)); }
            catch (DbUpdateException) { db.Entry(office).State = EntityState.Unchanged; ModelState.AddModelError("", used); }
        }
        return await Offices(new(), token);
    }

    private string Text(string key) => HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>>()[key];

    private async Task<IActionResult> Offices(SecurityOfficeForm form, CancellationToken token)
    {
        form.Offices = await db.SecurityOffices.AsNoTracking().OrderBy(x => x.Name).ToListAsync(token);
        return View("Setup", form);
    }
}
