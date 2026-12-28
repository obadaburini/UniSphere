using System.ComponentModel.DataAnnotations;

namespace UniSphere.Models.Campus;

// Persisted keys; translations belong in SharedResource, never in the database.
public static class CampusCategories
{
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]
    {
        "Academic", "Administration", "Student Services", "Health", "Sports", "Food",
        "Transportation", "Library", "Banking", "Religious", "Auditorium", "Services",
        "Campus Landmark", "Other"
    });

    public static bool IsSupported(string? value) => value != null && All.Contains(value, StringComparer.Ordinal);
}

public sealed class CampusCategoryAttribute : ValidationAttribute
{
    public CampusCategoryAttribute() : base("Select a supported campus category.") { }
    public override bool IsValid(object? value) => value is null || value is string category && CampusCategories.IsSupported(category);
}
