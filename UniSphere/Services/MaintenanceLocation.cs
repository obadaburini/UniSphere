using System.Text;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Maintenance;
using UniSphere.ViewModels.Maintenance;

namespace UniSphere.Services;

public static class MaintenanceLocation
{
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string Normalize(string? value) => string.Join(" ", (value ?? "").Normalize(NormalizationForm.FormKC)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    public static string? Key(string? section, string? floor, string? room, MaintenanceLocationType? type)
    {
        // Building + category alone is never sufficient. Require a room/exact location,
        // or a floor and a location type (e.g. the second-floor corridor).
        if (string.IsNullOrWhiteSpace(room) && (string.IsNullOrWhiteSpace(floor) || !type.HasValue)) return null;
        var encoded = System.Text.Json.JsonSerializer.Serialize(new[] { section, floor, room, type?.ToString() }.Select(Normalize));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(encoded)));
    }
    public static string[] Sections(CampusDestination destination)
    {
        var codes = destination.Code.Split('/').Select(x => CampusDirectory.NormalizeCode(x.Trim())).Distinct().ToArray();
        return codes.Length > 1 ? codes : [];
    }
    public static async Task<bool> HasSimilarAsync(ApplicationDbContext db, MaintenanceCreateViewModel model, CancellationToken ct)
    {
        var key = Key(model.Section, model.Floor, model.RoomNumber, model.LocationType);
        if (key == null || model.Category == null) return false;
        var query = db.MaintenanceReports.AsNoTracking().Where(x => x.BuildingId == model.BuildingId && x.Category == model.Category && x.Status != MaintenanceStatus.Resolved);
        if (await query.AnyAsync(x => x.LocationKey == key, ct)) return true;
        // Existing MVP rows are not rewritten. Compare only their location fields;
        // never load descriptions, photos, or reporter information for this check.
        await foreach (var row in query.Where(x => x.LocationKey == null).Select(x => new { x.Section, x.Floor, x.RoomNumber, x.LocationType }).AsAsyncEnumerable().WithCancellation(ct))
            if (Key(row.Section, row.Floor, row.RoomNumber, row.LocationType) == key) return true;
        return false;
    }
}
