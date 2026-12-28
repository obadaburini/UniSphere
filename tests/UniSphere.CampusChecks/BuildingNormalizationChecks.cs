using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

internal static class BuildingNormalizationChecks
{
    public static async Task RunAsync(bool apply)
    {
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("UniSphere"))
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", true)
            .AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
        var connection = Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION") ?? config.GetConnectionString("DefaultConnection");
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "SELECT OBJECT_NAME(parent_object_id) FROM sys.foreign_keys WHERE referenced_object_id = OBJECT_ID('Buildings')";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var table = reader.GetString(0);
                Require(new[] { "BuildingCodes", "BuildingContents", "BuildingAliases", "CampusEntrances" }.Contains(table), "Inspected building foreign key: " + table);
            }
        }
        var before = await CampusDirectory.WithStructure(db.Buildings).ToListAsync();
        var primary = before.Single(b => b.Code == "أ");
        var position = (primary.Latitude, primary.Longitude, primary.ImagePath);
        var contents = await db.BuildingContents.AsNoTracking().ToListAsync();
        var aliases = await db.BuildingAliases.AsNoTracking().ToListAsync();
        var entrances = await db.CampusEntrances.AsNoTracking().ToListAsync();
        var duplicates = before.Where(b => CampusBuildingNormalizer.CanonicalId(b) == null && b.Id != primary.Id && CampusDirectory.ReferenceFor(b)?.Key == "farouq").ToList();
        Console.WriteLine($"Before: Farouq canonical ID={primary.Id}, duplicate IDs={string.Join(',', duplicates.Select(b => b.Id))}, coordinates={primary.Latitude},{primary.Longitude}, image={primary.ImagePath ?? "default Farouq image"}.");
        foreach (var duplicate in duplicates)
            Console.WriteLine($"Duplicate {duplicate.Id}: additional codes={duplicate.AdditionalCodes.Count}, contents={duplicate.Contents.Count}, aliases={duplicate.Aliases.Count}, entrances={entrances.Count(e => e.BuildingId == duplicate.Id)}.");
        await ZarqaCampusSeeder.SeedAsync(db);
        Require(position == (primary.Latitude, primary.Longitude, primary.ImagePath), "Canonical A coordinates and image unchanged");
        Require(duplicates.All(b => !b.IsActive && CampusBuildingNormalizer.CanonicalId(b) == primary.Id), "Duplicate B archived without deleting metadata");
        Require(contents.All(c => db.BuildingContents.Any(x => x.Id == c.Id && x.Name == c.Name && x.Type == c.Type)), "All original content IDs, names and types retained");
        Require(aliases.All(a => db.BuildingAliases.Any(x => x.Id == a.Id && x.Name == a.Name)), "All original aliases retained");
        Require(entrances.All(e => db.CampusEntrances.Any(x => x.Id == e.Id && x.CampusNodeId == e.CampusNodeId)), "Entrance IDs and graph nodes retained");
        var directory = new CampusDirectory(db);
        var destinations = await directory.PhysicalAsync(default);
        foreach (var (key, codes) in new[] { ("farouq", "أ / ب"), ("khwarizmi", "د / هـ") })
        {
            var reference = CampusDirectory.References.Single(r => r.Key == key);
            var destination = destinations.Single(b => b.Name == reference.Name);
            Require(destination.Code == codes, key + " appears once with both persisted codes");
            Require(reference.Faculties.All(f => destination.Services.Contains(f)), key + " faculties retained");
            foreach (var code in reference.Codes)
                Require((await directory.SearchAsync(code, null, 1, 24, default))
                    .Single(b => b.Code.Split('/').Any(c => CampusDirectory.NormalizeCode(c) == CampusDirectory.NormalizeCode(code)))
                    .BuildingId == destination.BuildingId, "Code lookup " + code);
        }
        foreach (var duplicate in duplicates)
            Require((await directory.PhysicalDestinationAsync(duplicate.Id, default))?.BuildingId == primary.Id, "Legacy destination resolves to canonical ID");
        foreach (var archive in before.Where(b => CampusBuildingNormalizer.CanonicalId(b) == primary.Id))
        {
            Require((await directory.PhysicalDestinationAsync(archive.Id, default))?.BuildingId == primary.Id, "Existing archived ID resolves to Farouq");
            var starts = await db.CampusNodes.AsNoTracking().Where(n => n.IsActive).ToListAsync();
            if (starts.Count > 0)
            {
                var entrance = await db.CampusEntrances.Where(e => e.BuildingId == primary.Id && e.IsActive && e.CampusNode.IsActive).FirstOrDefaultAsync();
                var start = entrance?.CampusNodeId ?? starts.OrderBy(n => CampusPathService.DistanceMeters(primary.Latitude!.Value, primary.Longitude!.Value, n.Latitude, n.Longitude)).First().Id;
                var routed = await new CampusRoutingService(db, config).RouteAsync("building-" + archive.Id, start);
                Require(routed.DestinationKey == "building-" + primary.Id, "Task 10: direct routing API resolves archived B to canonical A");
            }
        }
        using var images = new UploadTestContext();
        var admin = new UniSphere.Areas.Admin.Controllers.CampusController(db, images);
        var result = (Microsoft.AspNetCore.Mvc.ViewResult)await admin.Index();
        var model = (UniSphere.ViewModels.Campus.CampusManagementViewModel)result.Model!;
        Require(model.Buildings.Count(b => CampusDirectory.ReferenceFor(b)?.Key == "farouq") == 1
            && model.Buildings.Count(b => CampusDirectory.ReferenceFor(b)?.Key == "khwarizmi") == 1,
            "Admin Campus Management lists one physical card per building");
        Require(!model.Buildings.Any(b => CampusBuildingNormalizer.CanonicalId(b) != null), "Archives excluded from Admin cards");
        var counts = (await db.Buildings.CountAsync(), await db.BuildingCodes.CountAsync(), await db.BuildingContents.CountAsync(), await db.BuildingAliases.CountAsync());
        await ZarqaCampusSeeder.SeedAsync(db);
        Require(counts == (await db.Buildings.CountAsync(), await db.BuildingCodes.CountAsync(), await db.BuildingContents.CountAsync(), await db.BuildingAliases.CountAsync()), "Repeated seeding is idempotent");
        if (apply) await transaction.CommitAsync(); else await transaction.RollbackAsync();
        Console.WriteLine(apply ? "Normalization committed; all checks passed." : "All normalization checks passed; database transaction rolled back.");
        if (!apply) await SplitKhwarizmiFixtureAsync(connection!);
    }
    private static async Task SplitKhwarizmiFixtureAsync(string connection)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var buildings = await CampusDirectory.WithStructure(db.Buildings).ToListAsync();
        var d = buildings.Single(b => b.Code == "د");
        var farouq = buildings.Single(b => b.Code == "أ");
        farouq.ImagePath = "/uploads/campus/buildings/canonical-fixture.png";
        foreach (var code in d.AdditionalCodes.Where(c => CampusDirectory.NormalizeCode(c.Value) == CampusDirectory.NormalizeCode("هـ")))
        {
            code.Value = "fixture-" + code.Id;
            code.IsActive = false;
        }
        await db.SaveChangesAsync();
        var h = new Building { Code = "هـ", Name = "Split wing fixture", Latitude = d.Latitude, Longitude = d.Longitude };
        h.Contents.Add(new() { Name = "Normalization fixture faculty", SeedKey = "content-0" });
        h.Aliases.Add(new() { Name = "Normalization fixture alias", SeedKey = "alias-0" });
        var collision = d.Contents.First();
        h.Contents.Add(new() { Name = collision.Name, Type = collision.Type });
        db.Buildings.Add(h);
        await db.SaveChangesAsync();
        buildings.Add(h);
        var contentId = h.Contents.First().Id;
        var aliasId = h.Aliases.First().Id;
        var node = new CampusNode { Latitude = d.Latitude!.Value, Longitude = d.Longitude!.Value };
        var entrance = new CampusEntrance { Building = h, CampusNode = node, Name = "Normalization fixture entrance" };
        db.CampusEntrances.Add(entrance);
        await db.SaveChangesAsync();
        await ZarqaCampusSeeder.SeedAsync(db);
        Require(!h.IsActive && CampusBuildingNormalizer.CanonicalId(h) == d.Id, "Split Khwarizmi H archived into D");
        Require(await db.BuildingContents.AnyAsync(c => c.Id == contentId && c.BuildingId == d.Id), "Conflicting seed keys safely transferred with content IDs retained");
        Require(await db.BuildingAliases.AnyAsync(a => a.Id == aliasId && a.BuildingId == d.Id), "Alias ID transferred from H");
        Require(entrance.BuildingId == d.Id && entrance.CampusNodeId == node.Id, "Entrance transferred with graph node unchanged");
        Require(h.Contents.Any(c => c.Name == collision.Name), "Colliding faculty metadata retained in archive");
        Require(farouq.ImagePath == "/uploads/campus/buildings/canonical-fixture.png", "Custom canonical Farouq image preserved");
        Require((await new CampusDirectory(db).PhysicalAsync(default)).Single(b => b.BuildingId == d.Id).Code == "د / هـ", "Split Khwarizmi codes display D / H once");
        await transaction.RollbackAsync();
        Console.WriteLine("Split-building fixture rolled back; no fixture data retained.");
    }
    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Console.WriteLine("PASS: " + label);
    }
}
