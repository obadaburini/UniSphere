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
}
