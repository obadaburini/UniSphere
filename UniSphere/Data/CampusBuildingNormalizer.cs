using Microsoft.EntityFrameworkCore;
using UniSphere.Models.Campus;
using UniSphere.Services;

namespace UniSphere.Data;

public static class CampusBuildingNormalizer
{
    public const string ArchivePrefix = "merged-building-";
    public static int? CanonicalId(Building building) =>
        building.ReferenceKey?.StartsWith(ArchivePrefix, StringComparison.Ordinal) == true
        && int.TryParse(building.ReferenceKey[ArchivePrefix.Length..], out var id) ? id : null;

    // Caller owns the serializable seed transaction and application lock.
    public static async Task NormalizeAsync(ApplicationDbContext db, List<Building> buildings)
    {
        // Defer merges until wing ownership can be preserved in the new relation.
        if (!await CampusEntranceSchema.SectionsAvailableAsync(db)) return;
        foreach (var reference in CampusDirectory.References.Where(r => r.Key is "farouq" or "khwarizmi"))
        {
            var candidates = buildings.Where(b => CanonicalId(b) == null && CampusDirectory.ReferenceFor(b)?.Key == reference.Key).ToList();
            // Never substitute a secondary wing's location for the verified primary location.
            var canonical = candidates.FirstOrDefault(b => CampusDirectory.NormalizeCode(b.Code) == CampusDirectory.NormalizeCode(reference.Code));
            if (canonical == null)
            {
                if (candidates.Count > 0) throw new InvalidOperationException($"Cannot normalize {reference.Key} without its primary {reference.Code} record. Preserve and review the existing location first.");
                continue;
            }
            foreach (var duplicate in candidates.Where(b => b != canonical))
            {
                var oldCode = duplicate.Code;
                duplicate.Code = "merged-" + duplicate.Id;
                duplicate.ReferenceKey = ArchivePrefix + canonical.Id;
                duplicate.IsActive = false;
                // Release ownership before assigning the wing code; SQL triggers enforce ownership.
                await db.SaveChangesAsync();
                foreach (var code in duplicate.AdditionalCodes.ToList())
                {
                    if (canonical.AdditionalCodes.Any(c => c.SeedKey == code.SeedKey)) code.SeedKey = null;
                    code.Building = canonical;
                    duplicate.AdditionalCodes.Remove(code);
                    canonical.AdditionalCodes.Add(code);
                }
                if (!canonical.DisplayCodes.Any(c => CampusDirectory.NormalizeCode(c) == CampusDirectory.NormalizeCode(oldCode)))
                    canonical.AdditionalCodes.Add(new BuildingCode { Value = oldCode,
                        SeedKey = canonical.AdditionalCodes.Any(c => c.SeedKey == "code-" + oldCode) ? null : "code-" + oldCode });
                foreach (var content in duplicate.Contents.ToList())
                {
                    var existing = canonical.Contents.FirstOrDefault(c => CampusDirectory.Normalize(c.Name) == CampusDirectory.Normalize(content.Name));
                    // Keep colliding records on the archive, including their IDs and metadata.
                    if (existing != null) { existing.IsActive |= content.IsActive; continue; }
                    if (canonical.Contents.Any(c => c.SeedKey == content.SeedKey)) content.SeedKey = null;
                    content.Building = canonical;
                    duplicate.Contents.Remove(content);
                    canonical.Contents.Add(content);
                }
                foreach (var alias in duplicate.Aliases.ToList())
                {
                    var existing = canonical.Aliases.FirstOrDefault(a => CampusDirectory.Normalize(a.Name) == CampusDirectory.Normalize(alias.Name));
                    if (existing != null) { existing.IsActive |= alias.IsActive; continue; }
                    if (canonical.Aliases.Any(a => a.SeedKey == alias.SeedKey)) alias.SeedKey = null;
                    alias.Building = canonical;
                    duplicate.Aliases.Remove(alias);
                    canonical.Aliases.Add(alias);
                }
                foreach (var entrance in await db.CampusEntrances.Include(e => e.Sections).Where(e => e.BuildingId == duplicate.Id).ToListAsync())
                {
                    // Ownership before merging proves this wing; never infer a wing from a name or location.
                    if (entrance.Sections.Count == 0)
                        entrance.Sections.Add(new CampusEntranceSection { Code = CampusDirectory.NormalizeCode(oldCode) });
                    entrance.Building = canonical;
                }
                await db.SaveChangesAsync();
            }
            canonical.ReferenceKey = reference.SeedReferenceKey;
            // Only strip a known wing suffix; custom canonical names survive.
            if (reference.Codes.Any(c => canonical.Name == reference.Name + " - " + c)) canonical.Name = reference.Name;
            await db.SaveChangesAsync();
        }
    }
}
