using System.Collections.ObjectModel;

namespace UniSphere.Services;

// Presentation only: use persisted category keys, never translated location names,
// numeric building IDs, or routing nodes. Bootstrap Icons version: 1.11.3 (_Layout).
public static class CampusMarkerIcons
{
    public const string Fallback = "bi-building";
    public static IReadOnlyDictionary<string, string> ByCategory { get; } = new ReadOnlyDictionary<string, string>(
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Academic"] = Fallback,
            ["Religious"] = "bi-moon-stars",
            ["Banking"] = "bi-bank",
            ["Health"] = "bi-hospital",
            ["Food"] = "bi-cup-hot",
            ["Library"] = "bi-book",
            ["Sports"] = "bi-trophy",
            ["Administration"] = "bi-briefcase",
            ["Auditorium"] = "bi-easel",
            // Reserved facility-type metadata keys; no locations or database categories are added.
            ["Parking"] = "bi-p-square",
            ["Entrance"] = "bi-door-open",
            ["Gate"] = "bi-door-open",
            ["Laboratory"] = "bi-eyedropper" // bi-flask does not exist in 1.11.3.
        });

    public static string Resolve(string? category) =>
        ByCategory.TryGetValue(category?.Trim() ?? "", out var icon) ? icon : Fallback;

    // These keys identify supplied facilities, not translated display names.
    public static string ResolveFacility(string? category, string? referenceKey) => (category, referenceKey) switch
    {
        ("Administration", "zu-presidency") => "bi-bank",
        ("Administration", "zu-student-affairs") => "bi-people",
        ("Administration", "zu-admissions-finance") => "bi-wallet2",
        ("Administration", "zu-security-safety") => "bi-shield-check",
        ("Services", "zu-bookshop") => "bi-journals",
        ("Campus Landmark", "zu-square") => "bi-us-seating",
        _ => Resolve(category)
    };

    public static string? ResolveBuilding(string? referenceKey) => referenceKey switch
    {
        "building-ta" or "zarqa-t" => "bi-us-science",
        "building-l" or "zarqa-l" => "bi-us-compass",
        _ => null
    };

    public sealed record CollegeIcon(string Key, string IconClass);
    private static readonly IReadOnlyDictionary<string, CollegeIcon> CollegeNames = CreateCollegeNames();

    // Content SeedKey is local to each building (e.g. content-0), not a discipline ID.
    // Resolve explicit bilingual aliases before localization; never classify by substrings.
    public static CollegeIcon ResolveCollege(string? name) =>
        CollegeNames.TryGetValue(NormalizeCollege(name), out var icon)
            ? icon : new("unknown:" + NormalizeCollege(name), "bi-mortarboard");

    private static string NormalizeCollege(string? name) => CampusDirectory.Normalize(name)
        .Replace("أ", "ا").Replace("إ", "ا").Replace("آ", "ا");

    private static IReadOnlyDictionary<string, CollegeIcon> CreateCollegeNames()
    {
        var names = new Dictionary<string, CollegeIcon>(StringComparer.Ordinal);
        void Add(string key, string icon, params string[] aliases)
        {
            foreach (var alias in aliases)
            {
                names[NormalizeCollege(alias)] = new(key, icon);
                names[NormalizeCollege("Faculty of " + alias)] = new(key, icon);
                names[NormalizeCollege("College of " + alias)] = new(key, icon);
            }
        }
        Add("engineering", "bi-us-compass", "Engineering", "Engineering Technology", "كلية الهندسة", "كلية الهندسة التكنولوجية");
        Add("it", "bi-laptop", "Information Technology", "IT", "كلية تكنولوجيا المعلومات");
        Add("medicine", "bi-heart-pulse", "Medicine", "كلية الطب", "كلية الطب البشري");
        Add("dentistry", "bi-us-tooth", "Dentistry", "كلية طب الأسنان");
        Add("pharmacy", "bi-capsule", "Pharmacy", "كلية الصيدلة");
        Add("nursing", "bi-heart-pulse", "Nursing", "كلية التمريض");
        Add("arts", "bi-book", "Arts", "كلية الآداب");
        Add("sharia", "bi-book-half", "Sharia", "Islamic Studies", "كلية الشريعة");
        Add("education", "bi-mortarboard", "Educational Sciences", "Education", "كلية العلوم التربوية");
        Add("law", "bi-bank", "Law", "كلية الحقوق", "كلية القانون");
        Add("media", "bi-newspaper", "Journalism and Media", "Journalism and Mass Communication", "Media", "كلية الصحافة والإعلام");
        Add("design", "bi-palette", "Fine Arts and Design", "Arts and Design", "كلية الفنون والتصميم");
        Add("business", "bi-bar-chart", "Business and Economics", "Economics and Administrative Sciences", "Business", "كلية الاقتصاد والعلوم الإدارية");
        Add("agriculture", "bi-flower1", "Agriculture", "كلية الزراعة");
        Add("science", "bi-eyedropper", "Sciences", "Science", "كلية العلوم");
        Add("allied-medical", "bi-hospital", "Allied Medical Sciences", "كلية العلوم الطبية المساندة");
        Add("supporting-sciences", "bi-us-science", "Allied Sciences", "Supporting Sciences", "كلية العلوم المساندة");
        Add("technical-agriculture", "bi-flower2", "Middle Technical Agriculture", "كلية الزراعة التقنية المتوسطة");
        Add("technical", "bi-tools", "Zarqa Intermediate Technical College", "Zarqa Technical Intermediate College", "كلية الزرقاء التقنية المتوسطة", "الكلية الزرقاء التقنية");
        Add("graduate", "bi-mortarboard", "Graduate Studies", "كلية الدراسات العليا");
        return new ReadOnlyDictionary<string, CollegeIcon>(names);
    }
}
