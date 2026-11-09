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
public record CampusCollege(string Key, string Name, string IconClass);
public record CampusDestination(string Key, int? BuildingId, string Name, string Code, string Category, string Services, double? Latitude, double? Longitude, string Url) {
    public string IconClass => CampusMarkerIcons.ResolveBuilding(FacilityKey) ?? (CollegeCount > 1 ? CampusMarkerIcons.Fallback
        : CollegeCount == 1 ? Colleges[0].IconClass : CampusMarkerIcons.ResolveFacility(Category, FacilityKey));
    [System.Text.Json.Serialization.JsonIgnore]
    public string CardIconClass => CampusMarkerIcons.ResolveBuilding(FacilityKey) ?? Colleges.FirstOrDefault()?.IconClass ?? IconClass;
    public IReadOnlyList<CampusCollege> Colleges { get; init; } = [];
    public int CollegeCount => Colleges.Count;
    [System.Text.Json.Serialization.JsonIgnore]
    public string? FacilityKey { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> SearchAliases { get; init; } = [];
    public string? ImagePath { get; init; }
    public string? CampusWalkingRouteUrl => BuildingId.HasValue ? "/Campus/Map?buildingId=" + BuildingId.Value : null;
}

public class CampusDirectory(ApplicationDbContext context)
{
    // User-supplied building photographs; keep administrator uploads when configured.
    public static string? BuildingImage(Building building) => !string.IsNullOrWhiteSpace(building.ImagePath)
        ? building.ImagePath
        : (ReferenceFor(building)?.Key ?? building.ReferenceKey) switch
        {
            "khwarizmi" or "zarqa-khwarizmi" => "/images/campus/user-supplied/khwarizmi-building.jpg",
            "building-l" => "/images/campus/engineering-building.png",
            "building-s" => "/images/campus/user-supplied/law-media-building.png",
            "qasasbeh" => "/images/campus/qasasbeh-building.png",
            "building-tah" => "/images/campus/dentistry-building.png",
            "zu-library" => "/images/campus/library-building.png",
            "zu-bookshop" => "/images/campus/user-supplied/bookshop.png",
            "zu-quds-hall" => "/images/campus/user-supplied/al-quds-hall.jpeg",
            "zu-zarki-theater" => "/images/campus/user-supplied/zarki-theater.png",
            "zu-presidency" => "/images/campus/user-supplied/presidency-building.png",
            "zu-student-affairs" => "/images/campus/user-supplied/student-affairs-building.png",
            "zu-islamic-bank" => "/images/campus/user-supplied/islamic-bank.jpeg",
            "zu-sports-hall" => "/images/campus/user-supplied/sports-hall.jpg",
            "zu-health-center" => "/images/campus/user-supplied/health-center.jpg",
            "zu-square" => "/images/campus/user-supplied/campus-square.jpg",
            "zu-admissions-finance" => "/images/campus/admissions-building.png",
            "zarqa-technical" => "/images/campus/user-supplied/technical-college.webp",
            _ => null
        };
    // Compatibility grouping until startup normalizes legacy wing records.
    // Prefer the canonical primary code, never average or invent coordinates.
    public static IReadOnlyList<CampusDestination> PhysicalDestinations(IEnumerable<Building> buildings) => buildings
        .Where(b => b.IsActive && NormalizeCode(b.Code) != "IT")
        .GroupBy(b => ReferenceFor(b)?.Key ?? "building-" + b.Id)
        .Select(group => {
            var reference = ReferenceFor(group.First());
            var b = group.OrderBy(b => reference != null && NormalizeCode(b.Code) == NormalizeCode(reference.Code) ? 0 : 1).ThenBy(b => b.Id).First();
            var colleges = group.SelectMany(x => x.Contents)
                .Where(c => c.IsActive && c.Type is BuildingContentType.Faculty or BuildingContentType.College)
                .Select(c => new { Content = c, Icon = CampusMarkerIcons.ResolveCollege(c.Name) })
                .GroupBy(c => c.Icon.Key, StringComparer.Ordinal)
                .Select(g => new CampusCollege(g.Key, g.First().Content.Name, g.First().Icon.IconClass)).ToList();
            return new CampusDestination("building-" + b.Id, b.Id, reference?.Name ?? b.Name,
                string.Join(" / ", b.DisplayCodes.Concat(group.Where(x => x != b).SelectMany(x => x.DisplayCodes)).Distinct()), b.Category,
                string.Join(" · ", group.SelectMany(x => x.Contents).Where(c => c.IsActive).Select(c => c.Name).Distinct()),
                b.Latitude, b.Longitude, "/Campus/Map?buildingId=" + b.Id) { Colleges = colleges, FacilityKey = reference?.Key ?? b.ReferenceKey, ImagePath = BuildingImage(b), SearchAliases = group.SelectMany(x => x.Aliases).Where(a => a.IsActive).Select(a => a.Name).ToList() };
        }).OrderBy(b => b.Name).ToList();

    public async Task<IReadOnlyList<CampusDestination>> PhysicalAsync(CancellationToken ct) =>
        PhysicalDestinations(await WithStructure(context.Buildings.AsNoTracking().Where(b => b.IsActive)).ToListAsync(ct));

    public static bool MatchesDestination(CampusDestination b, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;
        if (search.Length > 150) return false;
        return b.SearchAliases.Any(a => Normalize(a).Contains(Normalize(search)))
            || Normalize(b.Name + " " + b.Code + " " + b.Services).Contains(Normalize(search))
            || b.Code.Split('/').Any(code => NormalizeCode(code) == NormalizeCode(search))
            || References.Any(r => r.Name == b.Name && Matches(r, search))
            || CampusPlaceSeeds.All.Any(p => p.ArabicName == b.Name && Normalize(p.EnglishName + " " + p.ArabicName).Contains(Normalize(search)));
    }

    public async Task<CampusDestination?> PhysicalDestinationAsync(int id, CancellationToken ct)
    {
        var building = await context.Buildings.AsNoTracking().Include(b => b.AdditionalCodes).SingleOrDefaultAsync(b => b.Id == id, ct);
        if (building == null) return null;
        if (CampusBuildingNormalizer.CanonicalId(building) is int canonicalId)
            building = await context.Buildings.AsNoTracking().Include(b => b.AdditionalCodes).SingleOrDefaultAsync(b => b.Id == canonicalId, ct);
        if (building == null || !building.IsActive) return null;
        var reference = ReferenceFor(building);
        var query = context.Buildings.AsNoTracking().Where(b => b.IsActive);
        if (reference == null) query = query.Where(b => b.Id == building.Id);
        else
        {
            var normalizedCodes = reference.Codes.Select(NormalizeCode).ToHashSet();
            var codes = reference.Codes.Concat(new[] { "A", "B", "D", "H", "L", "S", "Q", "ا", "إ", "آ", "ه" }
                .Where(c => normalizedCodes.Contains(NormalizeCode(c)))).Select(c => c.Replace("ـ", "")).Distinct().ToArray();
            query = query.Where(b => b.Id == building.Id || b.ReferenceKey == reference.Key || b.ReferenceKey == reference.SeedReferenceKey
                || codes.Contains(b.Code.Replace("ـ", "").ToUpper()) || b.AdditionalCodes.Any(c => c.IsActive && codes.Contains(c.Value.Replace("ـ", "").ToUpper())));
        }
        return PhysicalDestinations(await WithStructure(query).ToListAsync(ct)).FirstOrDefault();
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
    public static CampusDestination FromBuilding(Building b) => new("building-" + b.Id, b.Id, b.Name, string.Join(" / ", b.DisplayCodes), b.Category, string.Join(" · ", b.Contents.Where(c => c.IsActive).Select(c => c.Name)), b.Latitude, b.Longitude, "/Campus/Building/" + b.Id) { ImagePath = BuildingImage(b) };
    public Task<IReadOnlyList<CampusDestination>> SearchAsync(string? search, string? category, int page, int size, CancellationToken cancellationToken)
        => SearchCoreAsync(search, category, page, Math.Clamp(size, 1, 100), cancellationToken);

    public Task<IReadOnlyList<CampusDestination>> SearchAllAsync(string? search, string? category, CancellationToken cancellationToken)
        => SearchCoreAsync(search, category, 1, null, cancellationToken);

    private async Task<IReadOnlyList<CampusDestination>> SearchCoreAsync(string? search, string? category, int page, int? size, CancellationToken cancellationToken)
    {
        if (search?.Length > 150) return [];
        // Select physical groups using a small identity/code catalog, then load their
        // presentation data. Directory requests include every match; suggestions remain bounded.
        var active = context.Buildings.AsNoTracking().Where(b => b.IsActive);
        var catalog = await active.Select(b => new Building { Id = b.Id, Name = b.Name, Code = b.Code,
            ReferenceKey = b.ReferenceKey, Category = b.Category, IsActive = true,
            AdditionalCodes = b.AdditionalCodes.Where(c => c.IsActive).ToList() }).ToListAsync(cancellationToken);
        HashSet<int>? matched = null;
        if (!string.IsNullOrWhiteSpace(search))
            matched = (await ApplySearch(active, search).Select(b => b.Id).ToListAsync(cancellationToken)).ToHashSet();
        var groups = catalog.Where(b => NormalizeCode(b.Code) != "IT")
            .GroupBy(b => ReferenceFor(b)?.Key ?? "building-" + b.Id)
            .Select(group => {
                var reference = ReferenceFor(group.First());
                var primary = group.OrderBy(b => reference != null && NormalizeCode(b.Code) == NormalizeCode(reference.Code) ? 0 : 1).ThenBy(b => b.Id).First();
                return new { Rows = group, Primary = primary, Name = reference?.Name ?? primary.Name, Reference = reference };
            })
            .Where(g => (string.IsNullOrWhiteSpace(category) || g.Primary.Category == category) &&
                (matched == null || g.Rows.Any(b => matched.Contains(b.Id)) || (g.Reference != null && Matches(g.Reference, search!))
                    || MatchesDestination(FromBuilding(g.Primary), search)))
            .OrderBy(g => g.Name).ThenBy(g => g.Primary.Id).AsEnumerable();
        if (size.HasValue) groups = groups.Skip((Math.Clamp(page, 1, 1000) - 1) * size.Value).Take(size.Value);
        var selected = groups.SelectMany(g => g.Rows.Select(b => b.Id)).ToArray();
        if (selected.Length == 0) return [];
        return PhysicalDestinations(await WithStructure(active.Where(b => selected.Contains(b.Id))).ToListAsync(cancellationToken));
    }
}
