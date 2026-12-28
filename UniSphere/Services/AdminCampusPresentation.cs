using System.Text.RegularExpressions;
using UniSphere.Data;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

public static class AdminCampusPresentation
{
    public static CampusPlaceSeeds.Place? PlaceFor(Building building) => CampusPlaceSeeds.All.FirstOrDefault(p =>
        string.Equals(p.Key, building.ReferenceKey, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(p.Key, building.Code, StringComparison.OrdinalIgnoreCase));

    public static string DisplayName(Building building)
    {
        if (!string.IsNullOrWhiteSpace(building.Name) &&
            !string.Equals(building.Name.Trim(), building.Code, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(building.Name.Trim(), building.ReferenceKey, StringComparison.OrdinalIgnoreCase)) return building.Name;
        return PlaceFor(building)?.ArabicName ?? CampusDirectory.ReferenceFor(building)?.Name ?? building.Name;
    }

    public static string? PlusCode(Building building)
    {
        var match = Regex.Match(building.Description ?? "", @"\b[23456789CFGHJMPQRVWX]{8}\+[23456789CFGHJMPQRVWX]{2,3}\b", RegexOptions.IgnoreCase);
        return match.Success ? match.Value : PlaceFor(building)?.PlusCode;
    }

    public static string SearchText(Building building)
    {
        var place = PlaceFor(building);
        var reference = CampusDirectory.ReferenceFor(building);
        return string.Join(" ", new[] { building.Name, DisplayName(building), building.Code, building.Category,
            PlusCode(building), place?.EnglishName, place?.ArabicName, reference?.Name }
            .Concat(building.DisplayCodes).Concat(building.Aliases.Where(a => a.IsActive).Select(a => a.Name))
            .Concat(building.Contents.Where(c => c.IsActive).Select(c => c.Name))
            .Concat(reference?.Aliases ?? []).Concat(reference?.Faculties ?? []));
    }

    // Repair only reference-backed legacy placeholders. Keep custom names, IDs and coordinates.
    public static void NormalizeKnownRecord(Building building)
    {
        building.Name = DisplayName(building);
        var expected = PlaceFor(building)?.Category ?? CampusDirectory.ReferenceFor(building)?.Category;
        if (expected != null && (building.Category == "Other" || !CampusCategories.IsSupported(building.Category)
            || building.Category == "Student Services" && expected is "Services" or "Religious"))
            building.Category = expected;
        else if (building.Category == "Bank") building.Category = "Banking";
    }
}
