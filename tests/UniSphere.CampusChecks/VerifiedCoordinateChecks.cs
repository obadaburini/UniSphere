using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using UniSphere;
internal static class VerifiedCoordinateChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool,string> check)
    {
        var before = await db.Buildings.AsNoTracking().Select(b=>new { b.Id,b.Latitude,b.Longitude }).ToListAsync();
        using var services = new ServiceCollection().AddLogging().AddUniSphereLocalization().BuildServiceProvider();
        var controller = new CampusController(db, new CampusDirectory(db),
            new SecurityOfficeNavigation(db, new ConfigurationBuilder().Build()),
            services.GetRequiredService<IStringLocalizer<SharedResource>>());
        var markers = ((IEnumerable<CampusDestination>)((JsonResult)await controller.Markers(default)).Value!).ToList();
        check(markers.Count(m=>m.Code.Contains("أ")) == 1, "Farouq appears once");
        check(markers.Count(m=>m.Code.Contains("د")) == 1, "Khwarizmi appears once");
        foreach(var b in await CampusDirectory.WithStructure(db.Buildings.AsNoTracking().Where(b=>b.IsActive && b.Code != "IT")).ToListAsync())
        {
            var selected = (CampusDestination)((JsonResult)await controller.Destination("building-"+b.Id,default)).Value!;
            check(markers.Any(m=>m.BuildingId==selected.BuildingId), "Legacy ID resolves to a canonical marker");
            var stored=before.Single(x=>x.Id==selected.BuildingId);
            check(stored.Latitude==selected.Latitude && stored.Longitude==selected.Longitude,"Selected coordinates remain exactly as stored");
        }
        var after=await db.Buildings.AsNoTracking().Select(b=>new {b.Id,b.Latitude,b.Longitude}).ToListAsync();
        check(before.SequenceEqual(after),"Navigation does not modify any coordinates");
    }
}
