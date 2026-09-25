using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

public record CampusReference(string Key, string Name, string Code, string[] Codes, string[] Faculties, string[] Aliases, bool OfficialNameConfirmed = true)
{
    public string Category => "Academic";
    public string Services => string.Join(" · ", Faculties);
    public string SeedReferenceKey => Key switch { "farouq" => "zarqa-farouq", "khwarizmi" => "zarqa-khwarizmi", "building-l" => "zarqa-l", "building-s" => "zarqa-sad", "qasasbeh" => "zarqa-kasasbeh", "building-tah" => "zarqa-dentistry", "building-ta" => "zarqa-t", _ => Key };
}
public record CampusDestination(string Key, int? BuildingId, string Name, string Code, string Category, string Services, double? Latitude, double? Longitude, string Url) {

    public string? CampusWalkingRouteUrl => BuildingId.HasValue ? "/Campus/Map?buildingId=" + BuildingId.Value : null;
}

public class CampusDirectory(ApplicationDbContext context)
{
    // Compatibility projection: old wing IDs remain intact for Admin, rooms and paths.
    // Prefer the canonical primary code, never average or invent coordinates.
    public static IReadOnlyList<CampusDestination> PhysicalDestinations(IEnumerable<Building> buildings) => buildings
        .Where(b => b.IsActive && NormalizeCode(b.Code) != "IT")
        .GroupBy(b => ReferenceFor(b)?.Key ?? "building-" + b.Id)
        .Select(group => {
            var reference = ReferenceFor(group.First());
            var b = group.OrderBy(b => reference != null && NormalizeCode(b.Code) == NormalizeCode(reference.Code) ? 0 : 1).ThenBy(b => b.Id).First();
            return new CampusDestination("building-" + b.Id, b.Id, reference?.Name ?? b.Name,
                string.Join(" / ", reference?.Codes ?? b.DisplayCodes.Distinct().ToArray()), b.Category,
                reference?.Services ?? string.Join(" · ", b.Contents.Where(c => c.IsActive).Select(c => c.Name)),
                b.Latitude, b.Longitude, "/Campus/Map?buildingId=" + b.Id);
        }).OrderBy(b => b.Name).ToList();

    public async Task<IReadOnlyList<CampusDestination>> PhysicalAsync(CancellationToken ct) =>
        PhysicalDestinations(await WithStructure(context.Buildings.AsNoTracking().Where(b => b.IsActive)).ToListAsync(ct));

    public static bool MatchesDestination(CampusDestination b, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        if (search.Length > 150) return false;
        return Normalize(b.Name + " " + b.Code + " " + b.Services).Contains(Normalize(search))
            || b.Code.Split('/').Any(code => NormalizeCode(code) == NormalizeCode(search))
            || References.Any(r => r.Name == b.Name && Matches(r, search));
    }

    public async Task<CampusDestination?> PhysicalDestinationAsync(int id, CancellationToken ct)
    {
        var buildings = await WithStructure(context.Buildings.AsNoTracking().Where(b => b.IsActive)).ToListAsync(ct);
        var building = buildings.FirstOrDefault(b => b.Id == id);
        if (building == null) return null;
        var reference = ReferenceFor(building);
        return PhysicalDestinations(buildings.Where(b => reference == null ? b.Id == id : ReferenceFor(b)?.Key == reference.Key)).FirstOrDefault();
    }
    // Supplied directory. Verified coordinates are maintained by ZarqaCampusSeeder.
    public static IReadOnlyList<CampusReference> References { get; } = new CampusReference[]
    {
        new("farouq", "مبنى الفاروق", "أ", ["أ", "ب"], ["كلية الشريعة", "كلية الآداب", "كلية تكنولوجيا المعلومات", "كلية العلوم التربوية"], ["IT", "Information Technology", "Farouq", "Sharia", "Arts", "Educational Sciences"]),
        new("khwarizmi", "مبنى الخوارزمي", "د", ["د", "هـ"], ["كلية التمريض", "كلية الصيدلة", "كلية العلوم"], ["Nursing", "Pharmacy", "Science", "Khwarizmi"]),
        new("building-l", "مبنى كلية الهندسة", "ل", ["ل"], ["كلية الهندسة التكنولوجية", "كلية الفنون والتصميم"], ["Engineering", "Engineering Technology", "Arts and Design"]),
        new("building-s", "كلية الصحافة والإعلام", "ص", ["ص"], ["كلية الصحافة والإعلام", "كلية الحقوق"], ["Media", "Journalism", "Law"]),
        new("qasasbeh", "مبنى الشهيد معاذ الكساسبة", "ق", ["ق"], ["كلية الاقتصاد والعلوم الإدارية", "كلية الدراسات العليا"], ["Business", "Administrative Sciences", "Economics", "Muath Al Kasasbeh", "Graduate Studies"]),
        new("building-tah", "كلية طب الأسنان", "ط", ["ط"], ["كلية طب الأسنان"], ["Dentistry"]),
        new("building-ta", "كلية العلوم المساندة", "ت", ["ت"], ["كلية العلوم المساندة"], ["Allied Sciences", "Supporting Sciences"])
    };
    public static string Normalize(string? value) => string.Join(" ", (value ?? "").Normalize().Replace("ـ", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    public static string NormalizeCode(string? value) => Normalize(value).Replace(" ", "") switch
    {
        "A" or "ا" or "إ" or "آ" => "أ", "B" => "ب", "D" => "د", "H" => "ه", "L" => "ل", "S" => "ص", "Q" => "ق", var code => code
    };
    public static bool Matches(CampusReference r, string search) => new[] { r.Name }.Concat(r.Codes).Concat(r.Faculties).Concat(r.Aliases).Any(v => Normalize(v).Contains(Normalize(search)));
    public static CampusReference? ReferenceFor(Building b) => References.FirstOrDefault(r =>
        r.SeedReferenceKey == b.ReferenceKey || r.Key == b.ReferenceKey
        || r.Codes.Any(c => b.DisplayCodes.Any(code => NormalizeCode(c) == NormalizeCode(code))));
    public static IQueryable<Building> WithStructure(IQueryable<Building> query) => query.Include(b => b.AdditionalCodes).Include(b => b.Contents).Include(b => b.Aliases).AsSplitQuery();
    public static IQueryable<Building> ApplySearch(IQueryable<Building> query, string search)
    {
        var term = Normalize(search); var code = NormalizeCode(search);
        return query.Where(b => b.Name.Replace("ـ", "").ToUpper().Contains(term)
            || b.Code.Replace("ـ", "").ToUpper() == code
            || b.AdditionalCodes.Any(c => c.IsActive && c.Value.Replace("ـ", "").ToUpper() == code)
            || b.Contents.Any(c => c.IsActive && c.Name.Replace("ـ", "").ToUpper().Contains(term))
            || b.Aliases.Any(a => a.IsActive && a.Name.Replace("ـ", "").ToUpper().Contains(term)));
    }
    public static CampusDestination FromBuilding(Building b) => new("building-" + b.Id, b.Id, b.Name, string.Join(" / ", b.DisplayCodes), b.Category, string.Join(" · ", b.Contents.Where(c => c.IsActive).Select(c => c.Name)), b.Latitude, b.Longitude, "/Campus/Building/" + b.Id);
    public async Task<IReadOnlyList<CampusDestination>> SearchAsync(string? search, string? category, int page, int size, CancellationToken cancellationToken, bool includeRooms = true)
    {
        if (search?.Length > 150) return [];
        var query = context.Buildings.AsNoTracking().Where(b => b.IsActive);
        if (!string.IsNullOrWhiteSpace(search)) query = ApplySearch(query, search);
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(b => b.Category == category);
        var buildings = await WithStructure(query).OrderBy(b => b.Name).ThenBy(b => b.Id).Skip((Math.Clamp(page, 1, 1000) - 1) * size).Take(size).ToListAsync(cancellationToken);
        var results = buildings.Select(FromBuilding).ToList();
        if (includeRooms && !string.IsNullOrWhiteSpace(search) && results.Count < size)
        {
            var term = Normalize(search);
            var rooms = await context.Rooms.AsNoTracking().Include(r => r.Floor).ThenInclude(f => f.Building)
                .Where(r => r.IsActive && r.Floor.IsActive && r.Floor.Building.IsActive && (r.Name.ToUpper().Contains(term) || r.RoomNumber.ToUpper().Contains(term)))
                .OrderBy(r => r.Id).Skip((Math.Clamp(page, 1, 1000) - 1) * size).Take(size - results.Count).ToListAsync(cancellationToken);
            results.AddRange(rooms.Select(r => new CampusDestination("room-" + r.Id, r.Floor.BuildingId, r.RoomNumber + " · " + r.Name, r.Floor.Building.Code, "Room", r.Floor.Building.Name + " · " + r.Floor.Name, r.Floor.Building.Latitude, r.Floor.Building.Longitude, "/Campus/Location/" + r.Id)));
        }
        return results;
    }
}
