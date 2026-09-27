using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using UniSphere.Data;
using UniSphere.Services;

internal static class CampusPlaceChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool,string> check)
    {
        var places = CampusPlaceSeeds.All;
        check(places.Count == 15 && places.Select(p => p.Key).Distinct().Count() == 15, "Fifteen distinct added destinations; outlier excluded");
        foreach(var place in places)
        {
            check(double.IsFinite(place.Latitude) && double.IsFinite(place.Longitude) && CampusPathService.DistanceMeters(32.059026,36.155899,place.Latitude,place.Longitude)<500, "Plus Code center is in campus area: " + place.Key);
            var building = await db.Buildings.SingleAsync(b => b.ReferenceKey == place.Key);
            check(building.Latitude == place.Latitude && building.Longitude == place.Longitude && building.Description.Contains(place.PlusCode), "Seed retains decoded center and source: " + place.Key);
            check((await new CampusDirectory(db).PhysicalAsync(default)).Any(p=>p.BuildingId==building.Id), "Place participates in existing directory: " + place.Key);
            check((await new CampusDirectory(db).SearchAsync(place.EnglishName,null,1,24,default)).Any(p=>p.BuildingId==building.Id), "English name searchable: " + place.Key);
        }
        var shared = places.Where(p=>p.PlusCode=="8G4R3563+3VH").Select(p=>p.Key).ToArray();
        check(await db.Buildings.CountAsync(b=>shared.Contains(b.ReferenceKey!))==3, "Three same-code service destinations remain separate");
        check(places.Count(p=>p.PlusCode=="8G4R3554+WHQ")==2,"Prayer rooms remain separate");
        using var services=new ServiceCollection().AddLogging().AddUniSphereLocalization().BuildServiceProvider();
        var text=services.GetRequiredService<IStringLocalizer<UniSphere.SharedResource>>();
        var saved=System.Globalization.CultureInfo.CurrentUICulture;
        try { foreach(var lang in new[]{"ar","en"}) {
            System.Globalization.CultureInfo.CurrentUICulture=new(lang);
            foreach(var place in places)check(text[place.ArabicName]==(lang=="ar"?place.ArabicName:place.EnglishName),lang+" place label: "+place.Key);
        }} finally {System.Globalization.CultureInfo.CurrentUICulture=saved;}
        // Isolated test graph only. Prove every destination uses ordered graph edges through the unchanged router.
        var config=new ConfigurationBuilder().Build();
        var routing=new CampusRoutingService(db,config);
        foreach(var place in places) {
            var start=new UniSphere.Models.Campus.CampusNode {Latitude=place.Latitude-.0002,Longitude=place.Longitude};
            var end=new UniSphere.Models.Campus.CampusNode {Latitude=place.Latitude,Longitude=place.Longitude};
            db.CampusNodes.AddRange(start,end);await db.SaveChangesAsync();
            var edge=new UniSphere.Models.Campus.CampusEdge {StartNodeId=start.Id,EndNodeId=end.Id,DistanceMeters=CampusPathService.DistanceMeters(start.Latitude,start.Longitude,end.Latitude,end.Longitude)};
            db.CampusEdges.Add(edge);await db.SaveChangesAsync();
            var id=await db.Buildings.Where(b=>b.ReferenceKey==place.Key).Select(b=>b.Id).SingleAsync();
            var route=await routing.RouteFromLocationAsync("building-"+id,start.Latitude,start.Longitude);
            check(route.Points.Count==2,"New destination follows connected graph: "+place.Key);
            db.CampusEdges.Remove(edge);await db.SaveChangesAsync();db.CampusNodes.RemoveRange(start,end);await db.SaveChangesAsync();
        }
    }
}
