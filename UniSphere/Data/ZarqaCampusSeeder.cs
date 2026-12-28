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
        await CampusBuildingNormalizer.NormalizeAsync(db, buildings);
        buildings = buildings.Where(b => CampusBuildingNormalizer.CanonicalId(b) == null).ToList();
        foreach (var reference in CampusDirectory.References)
        {
            if (exclusions.Contains("building:" + reference.SeedReferenceKey)) continue;
            var building = buildings.FirstOrDefault(b => b.ReferenceKey == reference.SeedReferenceKey)
                ?? buildings.FirstOrDefault(b => new[] { b.Code }.Concat(b.AdditionalCodes.Select(c => c.Value))
                    .Any(code => reference.Codes.Any(c => CampusDirectory.NormalizeCode(code) == CampusDirectory.NormalizeCode(c))));
            (double Lat, double Lng)? coords = reference.SeedReferenceKey switch
            {
                "zarqa-kasasbeh" or "qasasbeh" => (32.05785927684588, 36.1557267290934),
                "zarqa-farouq" or "farouq" => (32.060526, 36.156108),
                "zarqa-l" or "building-l" => (32.059412, 36.156550),
                "zarqa-khwarizmi" or "khwarizmi" => (32.058942, 36.155241),
                "zarqa-dentistry" or "building-tah" => (32.057875, 36.152122),
                "zarqa-t" or "building-ta" => (32.058038, 36.154610),
                "zarqa-sad" or "building-s" => (32.059852, 36.157694),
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
            // Preserve names, relationships and existing coordinates. Only fill an empty pair.
            building.ReferenceKey ??= reference.SeedReferenceKey;
            if (coords != null && building.Latitude == null && building.Longitude == null)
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
            var technical = buildings.FirstOrDefault(b => b.ReferenceKey == "zarqa-technical" || b.DisplayCodes.Any(c => CampusDirectory.NormalizeCode(c) == "ز") || b.Name == "كلية الزرقاء التقنية المتوسطة");
            if (technical == null)
            {
                technical = new Building
                {
                    Name = "كلية الزرقاء التقنية المتوسطة",
                    Code = "ز",
                    ReferenceKey = "zarqa-technical",
                    Category = "Academic",
                    OfficialNameConfirmed = true,
                    Latitude = 32.058226,
                    Longitude = 36.153927
                };
                technical.Contents.Add(new BuildingContent { Name = "كلية الزرقاء التقنية المتوسطة", Type = BuildingContentType.Faculty, SeedKey = "content-technical" });
                db.Buildings.Add(technical);
                buildings.Add(technical);
            }
            else
            {
                technical.Latitude ??= 32.058226;
                technical.Longitude ??= 36.153927;
            }
        }
        // Reuse Buildings as the existing destination store. Equal coordinates do not imply equal places.
        foreach (var place in CampusPlaceSeeds.All)
        {
            if (exclusions.Contains("building:" + place.Key)) continue;
            var building = buildings.FirstOrDefault(b => AdminCampusPresentation.PlaceFor(b)?.Key == place.Key);
            if (building == null)
            {
                building = new Building
                {
                    Name = place.ArabicName, Code = place.Key, ReferenceKey = place.Key,
                    Category = place.Category, OfficialNameConfirmed = false,
                    Description = place.PlusCode != null ? "Plus Code: " + place.PlusCode : "User-supplied coordinates.",
                    Latitude = place.Latitude, Longitude = place.Longitude
                };
                db.Buildings.Add(building); buildings.Add(building);
            }
            building.ReferenceKey ??= place.Key;
            // Clear the sports hall's previous database photo once so the supplied
            // original in CampusDirectory is used. Later administrator uploads remain in place.
            const string sportsHallImageMarker = "image:zu-sports-hall:20261021";
            if (place.Key == "zu-sports-hall" && !exclusions.Contains(sportsHallImageMarker))
            {
                building.ImagePath = null;
                db.CampusSeedExclusions.Add(new CampusSeedExclusion { Key = sportsHallImageMarker });
            }
            if (building.Latitude == null && building.Longitude == null)
            {
                building.Latitude = place.Latitude; building.Longitude = place.Longitude;
            }
            const string aliasKey = "alias-english";
            if (!exclusions.Contains(place.Key + ":" + aliasKey) && !building.Aliases.Any(a => a.SeedKey == aliasKey || a.Name == place.EnglishName))
                building.Aliases.Add(new BuildingAlias { Name = place.EnglishName, SeedKey = aliasKey });
        }
        foreach (var building in buildings) AdminCampusPresentation.NormalizeKnownRecord(building);
        await db.SaveChangesAsync();
        if (transaction != null) await transaction.CommitAsync();
    }
}
