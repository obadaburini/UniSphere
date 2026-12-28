using UniSphere.Models.Campus;
using UniSphere.Services;
internal static class GoogleMapsChecks
{
    public static Task RunAsync()
    {
        var a = new Building { Id=11, Code="أ", Name="Old Farouq A", Latitude=32.060526, Longitude=36.156108 };
        var b = new Building { Id=12, Code="ب", Name="Old Farouq B", Latitude=32.059900, Longitude=36.155890 };
        var d = new Building { Id=13, Code="د", Name="Khwarizmi", Latitude=32.058942, Longitude=36.155241 };
        var h = new Building { Id=14, Code="هـ", Name="Old Khwarizmi H" };
        foreach (var name in CampusDirectory.References.Single(r => r.Key == "farouq").Faculties)
            a.Contents.Add(new BuildingContent { Name = name });
        var destinations = CampusDirectory.PhysicalDestinations(new[] { b,h,a,d });
        if(destinations.Count != 2) throw new Exception("Physical buildings must appear exactly once.");
        var farouq=destinations.Single(x=>x.BuildingId==11);
        if(farouq.Code != "أ / ب" || farouq.Latitude != a.Latitude || farouq.Longitude != a.Longitude || !farouq.Services.Contains("تكنولوجيا المعلومات")) throw new Exception("Farouq grouping must preserve the canonical coordinates and faculties.");
        if(destinations.Single(x=>x.BuildingId==13).Code != "د / هـ") throw new Exception("Khwarizmi grouping failed.");
        if(b.Latitude != 32.059900 || b.Code != "ب") throw new Exception("Grouping must not mutate legacy records.");
        if(!farouq.Url.EndsWith("buildingId=11")) throw new Exception("Internal preselection must use a stable ID.");
        if(CampusDirectory.PhysicalDestinations(new[]{new Building { Id=99,Code="IT",Name="Legacy IT" }}).Count != 0) throw new Exception("Legacy IT must not reappear.");
        Console.WriteLine("PASS: Physical grouping, aliases, coordinate preservation, faculties, internal preselection and legacy IT exclusion.");
        return Task.CompletedTask;
    }
}
