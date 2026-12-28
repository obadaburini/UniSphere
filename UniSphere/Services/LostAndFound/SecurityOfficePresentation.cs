using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;

namespace UniSphere.Services.LostAndFound;

public static class SecurityOfficePresentation
{
    public static bool HasLocation(double? latitude, double? longitude) =>
        latitude is double lat && longitude is double lng && double.IsFinite(lat) && double.IsFinite(lng)
        && lat is >= -90 and <= 90 && lng is >= -180 and <= 180;

    public static string Label(SecurityOffice office) => string.Join(" · ",
        new[] { office.Name, office.Faculty, office.RoomCode }.Where(x => !string.IsNullOrWhiteSpace(x)));

    public static async Task<List<SelectListItem>> OptionsAsync(ApplicationDbContext db, int? existingOfficeId, CancellationToken ct)
    {
        // A historical assignment may be retained on edit, but cannot be chosen on a new report.
        var offices = await db.SecurityOffices.AsNoTracking()
            .Where(x => x.IsActive || x.Id == existingOfficeId).OrderBy(x => x.Name).ToListAsync(ct);
        return offices.Select(x => new SelectListItem(Label(x), x.Id.ToString())).ToList();
    }
}
