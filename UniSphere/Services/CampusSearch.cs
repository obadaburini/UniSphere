using System.Globalization;
using System.Resources;
using System.Text;
using UniSphere.Data;

namespace UniSphere.Services;

public sealed record CampusSearchData(IReadOnlyList<string> Names, IReadOnlyList<string> Codes, IReadOnlyList<string> Related);

// Search normalization is deliberately separate from canonical code/identity matching.
public static class CampusSearch
{
    private static readonly ResourceManager Resources = new("UniSphere.Resources.SharedResource", typeof(SharedResource).Assembly);
    public static string Normalize(string? value)
    {
        var result = new StringBuilder();
        foreach (var c in (value ?? "").Normalize(NormalizationForm.FormKC))
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (c == '\u0640' || category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) continue;
            result.Append(c switch { 'أ' or 'إ' or 'آ' or 'ٱ' => 'ا', 'ة' => 'ه', _ => c });
        }
        return string.Join(" ", result.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    }

    private static IReadOnlyList<string> Bilingual(IEnumerable<string> values) => values.Where(v => !string.IsNullOrWhiteSpace(v))
        .SelectMany(v => new[] { v, Resources.GetString(v, CultureInfo.GetCultureInfo("en")) ?? v,
            Resources.GetString(v, CultureInfo.GetCultureInfo("ar")) ?? v }).Distinct(StringComparer.Ordinal).ToArray();

    public static CampusSearchData Index(CampusDestination b, IEnumerable<string>? sourceNames = null)
    {
        var reference = CampusDirectory.References.FirstOrDefault(r => r.Key == b.FacilityKey || r.SeedReferenceKey == b.FacilityKey || r.Name == b.Name);
        var place = CampusPlaceSeeds.All.FirstOrDefault(p => p.Key == b.FacilityKey || p.ArabicName == b.Name || p.EnglishName == b.Name);
        IEnumerable<string> names = new[] { b.Name };
        if (reference != null) names = names.Append(reference.Name);
        if (place != null) names = names.Concat([place.ArabicName, place.EnglishName]);
        var codes = b.Code.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Concat(reference?.Codes ?? []).ToList();
        // Existing Latin section codes remain searchable without changing their stored values.
        foreach (var latin in new[] { "A", "B", "D", "H", "L", "S", "Q" })
            if (codes.Any(code => CampusDirectory.NormalizeCode(code) == CampusDirectory.NormalizeCode(latin))) codes.Add(latin);
        var related = b.Services.Split(" · ", StringSplitOptions.RemoveEmptyEntries)
            .Concat(b.Colleges.Select(c => c.Name)).Concat(b.SearchAliases).Concat(sourceNames ?? [])
            .Concat(reference?.Faculties ?? []).Concat(reference?.Aliases ?? []);
        return new(Bilingual(names), codes.Distinct().ToArray(), Bilingual(related));
    }

    // Prefix name, contained name/code, then related faculty/service/alias.
    public static int Rank(CampusSearchData data, string? query)
    {
        if (query?.Length > 150) return -1;
        var term = Normalize(query);
        if (term.Length == 0) return 0;
        var names = data.Names.Select(Normalize).ToArray();
        if (names.Any(n => n.StartsWith(term, StringComparison.Ordinal))) return 0;
        if (names.Any(n => n.Contains(term, StringComparison.Ordinal)) || data.Codes.Any(c => Normalize(c).Contains(term, StringComparison.Ordinal))) return 1;
        var related = data.Related.Select(Normalize).ToArray();
        if (related.Any(n => n.Contains(term, StringComparison.Ordinal))) return 2;
        var all = string.Join(" ", names.Concat(data.Codes.Select(Normalize)).Concat(related));
        return term.Split(' ').All(t => all.Contains(t, StringComparison.Ordinal)) ? 2 : -1;
    }
}
