using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniSphere.Data;
using UniSphere.Models.Campus;

internal static class CampusUpdateChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        check(!await db.Buildings.AnyAsync(b => b.Code == "IT" && b.Name == "Faculty of Information Technology"), "Legacy IT building is absent from the migrated database");
        var legacy = new Building { Code = "IT", Name = "Faculty of Information Technology" };
        var floor = new Floor { Building = legacy, Name = "Legacy floor", FloorNumber = 1 };
        var room = new Room { Floor = floor, RoomNumber = "105", Name = "Legacy room" };
        var node = new NavigationNode { Floor = floor, Room = room, Name = "Legacy node" };
        var keep = new Building { Code = "KEEP-" + Guid.NewGuid().ToString("N")[..8], Name = "Faculty of Information Technology", Latitude = 32.06, Longitude = 36.15, ImagePath = "/retained.png" };
        var keepFloor = new Floor { Building = keep, Name = "Keep floor" };
        var keepNode = new NavigationNode { Floor = keepFloor, Name = "Keep node" };
        var edge = new NavigationEdge { FromNode = keepNode, ToNode = node, Distance = 1 };
        legacy.AdditionalCodes.Add(new() { Value = "OLD-" + Guid.NewGuid().ToString("N")[..8] });
        legacy.Contents.Add(new() { Name = "Legacy faculty" }); legacy.Aliases.Add(new() { Name = "Legacy alias" });
        db.Add(edge); await db.SaveChangesAsync();
        var migration = new UniSphere.Data.Migrations.UpdateCampusNamesAndRemoveLegacyIT();
        foreach (var sql in migration.UpOperations.OfType<SqlOperation>()) await db.Database.ExecuteSqlRawAsync(sql.Sql);
        db.ChangeTracker.Clear();
        check(!await db.Buildings.AnyAsync(b => b.Id == legacy.Id) && !await db.Floors.AnyAsync(f => f.Id == floor.Id) && !await db.Rooms.AnyAsync(r => r.Id == room.Id), "Cleanup deletes only the targeted building hierarchy");
        check(!await db.NavigationNodes.AnyAsync(n => n.Id == node.Id) && !await db.NavigationEdges.AnyAsync(e => e.Id == edge.Id) && await db.NavigationNodes.AnyAsync(n => n.Id == keepNode.Id), "Cleanup removes incident edges while preserving other building nodes");
        var retained = await db.Buildings.AsNoTracking().SingleAsync(b => b.Id == keep.Id);
        check(retained.Latitude == 32.06 && retained.Longitude == 36.15 && retained.ImagePath == "/retained.png" && retained.Name == keep.Name, "Exact code-and-name predicate preserves other buildings and coordinates");
        foreach (var (code, name) in new[] { ("ت", "كلية العلوم المساندة"), ("ص", "كلية الصحافة والإعلام"), ("ط", "كلية طب الاسنان"), ("ل", "مبنى كلية الهندسة") })
        {
            check(await db.Buildings.AnyAsync(b => b.Code == code && b.Name == name && b.OfficialNameConfirmed), "Requested building name: " + code);
        }
        foreach (var sql in migration.UpOperations.OfType<SqlOperation>()) await db.Database.ExecuteSqlRawAsync(sql.Sql);
        check(await db.Buildings.AnyAsync(b => b.Id == keep.Id), "Repeated cleanup is safe");
    }
}
