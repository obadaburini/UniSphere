using Microsoft.EntityFrameworkCore;
using UniSphere.Models.Campus;
using UniSphere.Services;

namespace UniSphere.Data;

public static class ZarqaCampusSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db)
    {
        // Serialize startup seeders, while allowing callers to own a test transaction.
        var ownsTransaction = db.Database.CurrentTransaction == null;
        await using var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'UniSphere.CampusDirectory.Seed', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 51002, 'Campus directory initialization lock could not be acquired.', 1;
            """);
        var exclusions = (await db.CampusSeedExclusions.Select(e => e.Key).ToListAsync()).ToHashSet();
        var buildings = await CampusDirectory.WithStructure(db.Buildings).ToListAsync();
        foreach (var reference in CampusDirectory.References)
        {
            if (exclusions.Contains("building:" + reference.SeedReferenceKey)) continue;
            var building = buildings.FirstOrDefault(b => b.ReferenceKey == reference.SeedReferenceKey)
                ?? buildings.FirstOrDefault(b => b.DisplayCodes.Any(code => reference.Codes.Any(c => CampusDirectory.NormalizeCode(code) == CampusDirectory.NormalizeCode(c))));
            (double Lat, double Lng)? coords = reference.SeedReferenceKey switch
            {
                "zarqa-kasasbeh" or "qasasbeh" => (32.0585, 36.1552),
                "zarqa-farouq" or "farouq" => (32.0592, 36.1565),
                "zarqa-l" or "building-l" => (32.0598, 36.1560),
                "zarqa-khwarizmi" or "khwarizmi" => (32.0594, 36.1553),
                "zarqa-dentistry" or "building-tah" => (32.0588, 36.1568),
                "zarqa-t" or "building-ta" => (32.0591, 36.1555),
                "zarqa-sad" or "building-s" => (32.0587, 36.1561),
                _ => null
            };
            if (building == null)
            {
                building = new Building
                {
                    Name = reference.Name,
                    Code = reference.Code,
                    ReferenceKey = reference.SeedReferenceKey,
                    Category = reference.Category,
                    OfficialNameConfirmed = reference.OfficialNameConfirmed,
                    Latitude = coords?.Lat,
                    Longitude = coords?.Lng
                };
                db.Buildings.Add(building); buildings.Add(building);
            }
            // Adopt known records without replacing Admin names, availability, images, floors or coordinates.
            building.ReferenceKey ??= reference.SeedReferenceKey;
            if (coords != null && building.Latitude == null)
            {
                building.Latitude = coords.Value.Lat;
                building.Longitude = coords.Value.Lng;
            }
            foreach (var code in reference.Codes)
            {
                var key = "code-" + code;
                if (!exclusions.Contains(reference.SeedReferenceKey + ":" + key) && !buildings.Any(b => new[] { b.Code }.Concat(b.AdditionalCodes.Select(c => c.Value)).Any(c => CampusDirectory.NormalizeCode(c) == CampusDirectory.NormalizeCode(code))))
                    building.AdditionalCodes.Add(new BuildingCode { Value = code, SeedKey = key });
            }
            foreach (var name in reference.Faculties)
            {
                var key = "content-" + Array.IndexOf(reference.Faculties, name);
                if (!exclusions.Contains(reference.SeedReferenceKey + ":" + key) && !building.Contents.Any(c => c.SeedKey == key || c.Name == name))
                    building.Contents.Add(new BuildingContent { Name = name, Type = BuildingContentType.Faculty, SeedKey = key });
            }
            foreach (var name in reference.Aliases)
            {
                var key = "alias-" + Array.IndexOf(reference.Aliases, name);
                if (!exclusions.Contains(reference.SeedReferenceKey + ":" + key) && !building.Aliases.Any(a => a.SeedKey == key || CampusDirectory.Normalize(a.Name) == CampusDirectory.Normalize(name)))
                    building.Aliases.Add(new BuildingAlias { Name = name, SeedKey = key });
            }
        }
        if (!exclusions.Contains("building:zarqa-technical"))
        {
            var technical = buildings.FirstOrDefault(b => b.ReferenceKey == "zarqa-technical" || b.Name == "كلية الزرقاء التقنية المتوسطة");
            if (technical == null)
            {
                technical = new Building
                {
                    Name = "كلية الزرقاء التقنية المتوسطة",
                    Code = "ز",
                    ReferenceKey = "zarqa-technical",
                    Category = "Academic",
                    OfficialNameConfirmed = true,
                    Latitude = 32.0579,
                    Longitude = 36.1548
                };
                technical.Contents.Add(new BuildingContent { Name = "كلية الزرقاء التقنية المتوسطة", Type = BuildingContentType.Faculty, SeedKey = "content-technical" });
                db.Buildings.Add(technical);
                buildings.Add(technical);
            }
            else if (technical.Latitude == null)
            {
                technical.Latitude = 32.0579;
                technical.Longitude = 36.1548;
            }
        }
        await db.SaveChangesAsync();
        if (transaction != null) await transaction.CommitAsync();
    }
}
