using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using UniSphere;
using UniSphere.Data;
using UniSphere.Services;

internal static class CampusMarkerIconChecks
{
    private static string ProjectDirectory()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "UniSphere.sln"))) directory = directory.Parent;
        return directory == null ? throw new InvalidOperationException("Run from the UniSphere repository.") : Path.Combine(directory.FullName, "UniSphere");
    }
    public static void Run(string? iconStylesheet)
    {
        var checks = 0;
        void Check(bool success, string label) { if (!success) throw new InvalidOperationException(label); Console.WriteLine("PASS: " + label); checks++; }
        foreach (var sample in new[] { ("Academic","bi-building"), ("Religious","bi-moon-stars"), ("Banking","bi-bank"), ("Health","bi-hospital"), ("Food","bi-cup-hot"), ("Library","bi-book"), ("Sports","bi-trophy"), ("Administration","bi-briefcase"), ("Parking","bi-p-square"), ("Gate","bi-door-open"), ("Entrance","bi-door-open"), ("Laboratory","bi-eyedropper"), ("Auditorium","bi-easel"), ("Unknown","bi-building") })
            Check(CampusMarkerIcons.Resolve(sample.Item1) == sample.Item2, "Facility metadata: " + sample.Item1);
        Check(CampusMarkerIcons.Resolve(null) == "bi-building" && CampusMarkerIcons.Resolve("") == "bi-building", "Missing metadata uses fallback");
        Check(CampusMarkerIcons.Resolve(" religious ") == "bi-moon-stars", "Category normalization handles surrounding whitespace/case");
        Check(CampusMarkerIcons.Resolve("<script>") == "bi-building", "Unknown/malicious category cannot supply markup");
        var reference = CampusDirectory.References[0];
        var first = new UniSphere.Models.Campus.Building { Id=901, Code=reference.Codes[0], Name=reference.Name, Category="Academic", Latitude=32.059, Longitude=36.155 };
        var wing = new UniSphere.Models.Campus.Building { Id=902, Code=reference.Codes[1], Name="Legacy wing", Category="Academic", Latitude=32.06, Longitude=36.156 };
        foreach (var faculty in reference.Faculties) first.Contents.Add(new() { Name=faculty, Type=UniSphere.Models.Campus.BuildingContentType.Faculty });
        wing.Contents.Add(new() { Name="Faculty of Arts", Type=UniSphere.Models.Campus.BuildingContentType.College });
        wing.Contents.Add(new() { Name="Inactive college", IsActive=false, Type=UniSphere.Models.Campus.BuildingContentType.College });
        wing.Contents.Add(new() { Name="Student service", Type=UniSphere.Models.Campus.BuildingContentType.StudentService });
        var physical = CampusDirectory.PhysicalDestinations([first, wing]);
        Check(physical.Count==1, "Legacy wings produce one physical marker");
        var multi=physical.Single();
        Check(multi.CollegeCount==reference.Faculties.Length && multi.Colleges.Select(c=>c.Key).Distinct().Count()==multi.CollegeCount, "Active college count deduplicates bilingual aliases and excludes services/inactive content");
        Check(multi.IconClass==CampusMarkerIcons.Fallback && multi.BuildingId==first.Id && multi.Latitude==first.Latitude && multi.Longitude==first.Longitude, "Multi-college marker uses building glyph and original identity/coordinates");
        Check(CampusMarkerIcons.ResolveCollege("Faculty of Information Technology").Key=="it" && CampusMarkerIcons.ResolveCollege("Fine Arts and Design").Key=="design", "Explicit discipline aliases do not confuse arts with design");
        Check(CampusMarkerIcons.ResolveCollege("Unknown <script>").IconClass=="bi-mortarboard", "Unknown college safely falls back");
        Check(CampusMarkerIcons.ResolveFacility("Administration","zu-admissions-finance")=="bi-wallet2" && CampusMarkerIcons.ResolveFacility("Other","zu-admissions-finance")==CampusMarkerIcons.Fallback, "Facility subtype requires matching persisted category");
        var plain=CampusDirectory.PhysicalDestinations([new UniSphere.Models.Campus.Building { Id=903, Code="CUSTOM", Name="Unknown", Category="Other" }]).Single();
        Check(plain.CollegeCount==0 && plain.IconClass==CampusMarkerIcons.Fallback, "Empty building does not invent colleges");
        var statistics=UniSphere.ViewModels.Admin.AdminDashboardViewModel.FromDestinations([multi, multi with { Key="another-building", BuildingId=904 }, plain]);
        Check(statistics.Colleges==multi.CollegeCount && statistics.TotalBuildings==3,"Dashboard deduplicates colleges across physical buildings");
        Check(statistics.Distribution.Sum(p=>p.Count)==statistics.TotalBuildings && statistics.Distribution.Sum(p=>p.Percent)==100,"Dashboard category counts and rounded percentages sum correctly");
        var emptyStatistics=UniSphere.ViewModels.Admin.AdminDashboardViewModel.FromDestinations([]);
        Check(emptyStatistics.TotalBuildings==0 && emptyStatistics.Distribution.All(p=>p.Percent==0),"Empty dashboard has zero counts and no invalid percentages");
        using var provider = new ServiceCollection().AddLogging().AddUniSphereLocalization().BuildServiceProvider();
        var text = provider.GetRequiredService<IStringLocalizer<SharedResource>>();
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var culture in new[] { "en", "ar" })
            {
                CultureInfo.CurrentUICulture = new CultureInfo(culture);
                foreach (var place in CampusPlaceSeeds.All)
                {
                    var arabic = new CampusDestination(place.Key, 1, place.ArabicName, "", place.Category, "", place.Latitude, place.Longitude, "/Campus/Map?buildingId=1");
                    var english = arabic with { Name = place.EnglishName };
                    var localized = arabic.Localize(text);
                    var localizedMulti=multi.Localize(text);
                    Check(localizedMulti.CollegeCount==multi.CollegeCount && localizedMulti.Colleges.Select(c=>c.Key).SequenceEqual(multi.Colleges.Select(c=>c.Key)) && localizedMulti.IconClass==multi.IconClass, "Localization preserves college count and icon identity: " + culture);
                    Check(arabic.IconClass == english.IconClass && localized.IconClass == arabic.IconClass, culture + " name-independent icon: " + place.Key);
                    Check(localized.BuildingId == arabic.BuildingId && localized.Latitude == arabic.Latitude && localized.Longitude == arabic.Longitude && localized.Url == arabic.Url, "Localization preserves marker identity/coordinates/link: " + place.Key);
                    var json = JsonSerializer.SerializeToElement(localized, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                    Check(json.GetProperty("iconClass").GetString() == CampusMarkerIcons.Resolve(place.Category), "Marker JSON exports resolved icon: " + place.Key);
                }
            }
            var medicalFaculty = new CampusDestination("academic", 2, "Medical Faculty / كلية الطب", "", "Academic", "", 32, 36, "/Campus/Map");
            Check(medicalFaculty.IconClass == "bi-building", "Medical academic faculty is not misclassified as a clinic by its name");
        }
        finally { CultureInfo.CurrentUICulture = previous; }
        if (iconStylesheet != null)
        {
            var css = File.ReadAllText(iconStylesheet) + File.ReadAllText(Path.Combine(ProjectDirectory(),"wwwroot","css","campus-icons.css"));
            Check(File.ReadAllText(Path.Combine(ProjectDirectory(), "Views", "Shared", "_Layout.cshtml")).Contains("bootstrap-icons/1.11.3/"), "Verification matches the exact referenced icon library version");
            foreach (var icon in CampusMarkerIcons.ByCategory.Values.Concat(multi.Colleges.Select(c=>c.IconClass)).Concat(new[] { "bi-gear", "bi-laptop", "bi-heart-pulse", "bi-us-tooth", "bi-us-compass", "bi-us-science", "bi-us-seating", "bi-capsule", "bi-book-half", "bi-mortarboard", "bi-bank", "bi-newspaper", "bi-palette", "bi-bar-chart", "bi-flower1", "bi-eyedropper", "bi-hospital", "bi-journal-bookmark", "bi-flower2", "bi-tools", "bi-people", "bi-wallet2", "bi-shield-check", "bi-journals", "bi-tree" }).Distinct())
                Check(css.Contains("." + icon + "::before"), "Icon exists in Bootstrap Icons 1.11.3: " + icon);
        }
        Console.WriteLine($"All {checks} campus marker icon checks passed.");
    }

    public static async Task AuditAsync(string? exportPath = null)
    {
        // Public campus metadata only. No application startup, seeding, migrations or SaveChanges.
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var configuration = new ConfigurationBuilder().SetBasePath(ProjectDirectory()).AddJsonFile("appsettings.json", true)
            .AddJsonFile("appsettings." + environment + ".json", true);
        if (environment == "Development") configuration.AddUserSecrets(typeof(ApplicationDbContext).Assembly, true);
        var settings = configuration.AddEnvironmentVariables().Build();
        var connection = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(settings.GetConnectionString("DefaultConnection")) { ConnectTimeout = 10 };
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var positions = await db.Buildings.AsNoTracking().Select(x => new { x.Id, x.Latitude, x.Longitude }).ToDictionaryAsync(x => x.Id, timeout.Token);
        var locations = await new CampusDirectory(db).PhysicalAsync(timeout.Token);
        if (exportPath != null)
        {
            using var localization = new ServiceCollection().AddLogging().AddUniSphereLocalization().BuildServiceProvider();
            var text=localization.GetRequiredService<IStringLocalizer<SharedResource>>();
            var original=CultureInfo.CurrentUICulture;
            var previews=new Dictionary<string, object>();
            try {
                foreach(var culture in new[] { "en", "ar" }) {
                    CultureInfo.CurrentUICulture=new(culture);
                    previews[culture]=locations.Select(b=>b.Localize(text)).ToList();
                }
            } finally { CultureInfo.CurrentUICulture=original; }
            await File.WriteAllTextAsync(exportPath,JsonSerializer.Serialize(previews,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        }
        foreach (var location in locations)
        {
            if (location.BuildingId is not int id || !positions.TryGetValue(id, out var original) || location.Latitude != original.Latitude || location.Longitude != original.Longitude)
                throw new InvalidOperationException("Physical marker identity/coordinates changed.");
            Console.WriteLine($"{id} | {location.Name} | {location.Category} | {location.IconClass} | positioned: {location.Latitude.HasValue && location.Longitude.HasValue}");
        }
        Console.WriteLine($"Read-only database audit: {locations.Count} physical destinations. Coordinates and IDs preserved. No database writes.");
    }
}
