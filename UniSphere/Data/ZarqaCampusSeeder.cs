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
        var sharedFarouq = buildings.SingleOrDefault(b => CampusDirectory.NormalizeCode(b.Code) == "أ"
            && b.AdditionalCodes.Any(c => CampusDirectory.NormalizeCode(c.Value) == "ب"));
        var splitBlocked = sharedFarouq != null && (await db.Floors.AnyAsync(f => f.BuildingId == sharedFarouq.Id)
            || exclusions.Contains("building:zarqa-farouq-b") || exclusions.Contains("building:zarqa-farouq"));
        if (splitBlocked)
            Console.Error.WriteLine("Campus seed: Farouq shares أ/ب and has floors or a seed exclusion. Review ownership before splitting; its coordinates were left unchanged.");
        else if (sharedFarouq != null)
        {
            // Convert the secondary code to a primary code in the same transaction.
            // Code-ownership triggers require removing the old representation first.
            // Existing faculties and aliases remain on the original building ID.
            var code = sharedFarouq.AdditionalCodes.Single(c => CampusDirectory.NormalizeCode(c.Value) == "ب");
            var wing = new Building
            {
                Name = sharedFarouq.Name, Code = "ب", ReferenceKey = "zarqa-farouq-b",
                Category = sharedFarouq.Category, OfficialNameConfirmed = sharedFarouq.OfficialNameConfirmed,
                IsActive = sharedFarouq.IsActive && code.IsActive
            };
            sharedFarouq.AdditionalCodes.Remove(code);
            db.BuildingCodes.Remove(code);
            await db.SaveChangesAsync();
            db.Buildings.Add(wing);
            buildings.Add(wing);
        }
        foreach (var reference in CampusDirectory.References)
        {
            if (exclusions.Contains("building:" + reference.SeedReferenceKey)) continue;
            if (reference.SeedReferenceKey == "zarqa-farouq-b"
                && (splitBlocked || exclusions.Contains("zarqa-farouq:code-ب") || exclusions.Contains("building:zarqa-farouq"))) continue;
            var building = buildings.FirstOrDefault(b => b.ReferenceKey == reference.SeedReferenceKey)
                ?? buildings.FirstOrDefault(b => new[] { b.Code }.Concat(b.AdditionalCodes.Select(c => c.Value))
                    .Any(code => reference.Codes.Any(c => CampusDirectory.NormalizeCode(code) == CampusDirectory.NormalizeCode(c))));
            (double Lat, double Lng)? coords = reference.SeedReferenceKey switch
            {
                "zarqa-kasasbeh" or "qasasbeh" => (32.05785927684588, 36.1557267290934),
                "zarqa-farouq" or "farouq" => (32.060526, 36.156108),
                "zarqa-farouq-b" => (32.059900, 36.155890),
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
            // Preserve names and relationships; verified coordinates replace older values.
            building.ReferenceKey ??= reference.SeedReferenceKey;
            if (coords != null && !(building == sharedFarouq && splitBlocked))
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
                technical.Latitude = 32.058226;
                technical.Longitude = 36.153927;
            }
        }
        await db.SaveChangesAsync();
        if (transaction != null) await transaction.CommitAsync();
    }
}
