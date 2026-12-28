using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

// Disposable local preview of real controllers/views/JS/routing; never runs production startup or seeding.
internal static class SectionRoutingPreview
{
    public static async Task RunAsync(DbContextOptions<ApplicationDbContext> options, string root)
    {
        await using var db = new ApplicationDbContext(options);
        var origin = new CampusNode { Latitude = 32.059, Longitude = 36.1559 };
        db.CampusNodes.Add(origin); await db.SaveChangesAsync();
        var scenarios = new List<object>();
        foreach (var (first, second, key, latitude) in new[] { ("أ", "ب", "zarqa-farouq", 32.0592), ("د", "هـ", "zarqa-khwarizmi", 32.0588) })
        {
            var building = new Building { Name = CampusDirectory.References.Single(r => r.SeedReferenceKey == key).Name, Code = first, ReferenceKey = key,
                Latitude = latitude, Longitude = 36.1561, AdditionalCodes = [new() { Value = second }] };
            var a = new CampusNode { Latitude = latitude, Longitude = 36.1561 };
            var b = new CampusNode { Latitude = latitude, Longitude = 36.1557 };
            db.AddRange(building, a, b); await db.SaveChangesAsync();
            foreach (var node in new[] { a, b }) db.CampusEdges.Add(new() { StartNodeId = origin.Id, EndNodeId = node.Id,
                DistanceMeters = CampusPathService.DistanceMeters(origin.Latitude, origin.Longitude, node.Latitude, node.Longitude) });
            var entranceA = new CampusEntrance { Building = building, CampusNode = a, Name = "Fixture " + first, Sections = [new() { Code = CampusDirectory.NormalizeCode(first) }] };
            var entranceB = new CampusEntrance { Building = building, CampusNode = b, Name = "Fixture " + second, Sections = [new() { Code = CampusDirectory.NormalizeCode(second) }] };
            db.AddRange(entranceA, entranceB); await db.SaveChangesAsync();
            scenarios.Add(new { BuildingId = building.Id, Section = first, TargetNodeId = a.Id, TargetEntranceId = entranceA.Id, OriginLatitude = b.Latitude, OriginLongitude = b.Longitude });
            scenarios.Add(new { BuildingId = building.Id, Section = second, TargetNodeId = b.Id, TargetEntranceId = entranceB.Id, OriginLatitude = a.Latitude, OriginLongitude = a.Longitude });
        }
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(CampusController).Assembly.GetName().Name,
            ContentRootPath = Path.Combine(root, "UniSphere"), WebRootPath = Path.Combine(root, "UniSphere/wwwroot") });
        builder.Logging.ClearProviders();
        builder.Services.AddScoped(_ => new ApplicationDbContext(options));
        builder.Services.AddIdentityCore<UniSphere.Models.ApplicationUser>().AddEntityFrameworkStores<ApplicationDbContext>();
        builder.Services.AddScoped<CampusRoutingService>(); builder.Services.AddScoped<CampusPathService>(); builder.Services.AddScoped<CampusDirectory>();
        builder.Services.AddScoped<ICampusImageStorage, CampusImageStorage>();
        builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("Test", _ => { });
        builder.Services.AddAuthorization(); builder.Services.AddUniSphereLocalization();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(CampusController).Assembly);
        await using var app = builder.Build();
        app.UseStaticFiles(); app.UseRequestLocalization(); app.UseAuthentication(); app.UseAuthorization();
        app.MapControllerRoute("areas", "{area:exists}/{controller=Campus}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Campus}/{action=Map}/{id?}");
        app.MapGet("/section-preview-fixtures", () => scenarios);
        Console.WriteLine("Section preview: http://127.0.0.1:5198/Campus/Map (isolated fixture mappings, not verified real entrances)");
        await app.RunAsync("http://127.0.0.1:5198");
    }
}
