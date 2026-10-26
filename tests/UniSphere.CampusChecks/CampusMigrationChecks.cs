using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using UniSphere.Data;
using UniSphere.Models.Campus;

internal static class CampusMigrationChecks
{
    // Only called by the uniquely named disposable database factory.
    public static async Task RunAsync(ApplicationDbContext db)
    {
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS migration: " + message); }
        var migration = new UniSphere.Data.Migrations.RemoveIndoorRoomsAndFloors();
        Check(migration.UpOperations.All(o => o is DropTableOperation) && migration.UpOperations.Cast<DropTableOperation>().Select(o => o.Name)
            .SequenceEqual(new[] { "NavigationEdges", "NavigationNodes", "Rooms", "Floors" }), "Only the four obsolete indoor tables are dropped");
        var migrator = db.GetService<IMigrator>();
        const string previous = "20260924135347_AddCampusWalkingPaths";
        await migrator.MigrateAsync(previous);
        var building = new Building { Name = "Migration preservation", Code = "MIGRATION", Latitude = 32.059, Longitude = 36.155 };
        building.Contents.Add(new() { Name = "Preserved faculty" });
        building.Aliases.Add(new() { Name = "Preserved alias" });
        db.Buildings.Add(building); await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Floors (BuildingId, FloorNumber, Name, IsActive) VALUES ({building.Id}, 1, 'Obsolete floor', 1);
            DECLARE @floor int = SCOPE_IDENTITY();
            INSERT INTO Rooms (FloorId, RoomNumber, Name, RoomType, IsActive) VALUES (@floor, '105', 'Obsolete room', 0, 1);
            DECLARE @room int = SCOPE_IDENTITY();
            INSERT INTO NavigationNodes (FloorId, Name, X, Y, NodeType, RoomId) VALUES (@floor, 'Room', 0, 0, 0, @room);
            DECLARE @node int = SCOPE_IDENTITY();
            INSERT INTO NavigationNodes (FloorId, Name, X, Y, NodeType) VALUES (@floor, 'Entrance', 1, 1, 0);
            INSERT INTO NavigationEdges (FromNodeId, ToNodeId, Distance, IsAccessible) VALUES (@node, SCOPE_IDENTITY(), 10, 1);
            INSERT INTO CampusNodes (Latitude, Longitude, IsActive, CreatedAt) VALUES (32.059, 36.155, 1, SYSUTCDATETIME());
            DECLARE @start int = SCOPE_IDENTITY();
            INSERT INTO CampusNodes (Latitude, Longitude, IsActive, CreatedAt) VALUES (32.060, 36.155, 1, SYSUTCDATETIME());
            INSERT INTO CampusEdges (StartNodeId, EndNodeId, DistanceMeters, IsActive, CreatedAt) VALUES (@start, SCOPE_IDENTITY(), 111, 1, SYSUTCDATETIME());
            """);
        var nodes = await db.CampusNodes.AsNoTracking().OrderBy(n => n.Id).ToListAsync();
        var edges = await db.CampusEdges.AsNoTracking().OrderBy(e => e.Id).Select(e => new { e.Id, e.StartNodeId, e.EndNodeId, e.DistanceMeters, e.IsActive, e.CreatedAt }).ToListAsync();
        var before = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables WHERE name NOT IN ('Floors','Rooms','NavigationNodes','NavigationEdges') ORDER BY name").ToListAsync();
        await migrator.MigrateAsync("20260926175034_RemoveIndoorRoomsAndFloors");
        var after = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sys.tables ORDER BY name").ToListAsync();
        Check(before.SequenceEqual(after), "Every unrelated table, including Identity and Lost & Found, is retained");
        Check(await db.Buildings.AnyAsync(b => b.Id == building.Id && b.Latitude == 32.059 && b.Longitude == 36.155)
            && await db.BuildingContents.AnyAsync(c => c.BuildingId == building.Id && c.Name == "Preserved faculty")
            && await db.BuildingAliases.AnyAsync(a => a.BuildingId == building.Id && a.Name == "Preserved alias"), "Building IDs, coordinates, faculties and aliases preserved");
        foreach (var n in nodes) Check(await db.CampusNodes.AnyAsync(x => x.Id == n.Id && x.Latitude == n.Latitude && x.Longitude == n.Longitude && x.IsActive == n.IsActive && x.CreatedAt == n.CreatedAt), "Outdoor node preserved byte-for-value " + n.Id);
        foreach (var e in edges) Check(await db.CampusEdges.AnyAsync(x => x.Id == e.Id && x.StartNodeId == e.StartNodeId && x.EndNodeId == e.EndNodeId && x.DistanceMeters == e.DistanceMeters && x.IsActive == e.IsActive && x.CreatedAt == e.CreatedAt), "Outdoor edge preserved byte-for-value " + e.Id);
        await migrator.MigrateAsync(previous);
        Check(await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Rooms").SingleAsync() == 0, "Down restores schema, not deleted room data");
        await migrator.MigrateAsync("20260926175034_RemoveIndoorRoomsAndFloors");
        Check(await db.CampusEdges.CountAsync() == edges.Count && await db.Buildings.AnyAsync(b => b.Id == building.Id), "Down/Up round trip retains outdoor data");
        // This entire database is deleted after the suite. Remove this fixture so seed checks see a clean campus.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM CampusEdges; DELETE FROM CampusNodes;");
        db.BuildingContents.RemoveRange(await db.BuildingContents.Where(c => c.BuildingId == building.Id).ToListAsync());
        db.BuildingAliases.RemoveRange(await db.BuildingAliases.Where(c => c.BuildingId == building.Id).ToListAsync());
        await db.SaveChangesAsync(); db.Buildings.Remove(building); await db.SaveChangesAsync();
        await migrator.MigrateAsync();
        var sectionMigration = new UniSphere.Data.Migrations.AddCampusEntranceSections();
        Check(sectionMigration.UpOperations.Count == 1 && sectionMigration.UpOperations.Single() is CreateTableOperation table && table.Name == "CampusEntranceSections",
            "Section migration creates only the entrance-code mapping table, without guessing assignments");
        var sectionBuilding = new Building { Name = "Section migration fixture", Code = "SECTION-MIG" };
        var sectionNode = new CampusNode { Latitude = 32.06, Longitude = 36.15 };
        db.AddRange(sectionBuilding, sectionNode); await db.SaveChangesAsync();
        var entrance = new CampusEntrance { Building = sectionBuilding, CampusNode = sectionNode, Name = "Preserved entrance" };
        db.CampusEntrances.Add(entrance); await db.SaveChangesAsync();
        var latest = (await db.Database.GetAppliedMigrationsAsync()).Last();
        var previousSection = (await db.Database.GetAppliedMigrationsAsync()).Reverse().Skip(1).First();
        await migrator.MigrateAsync(previousSection);
        await migrator.MigrateAsync(latest);
        Check(await db.CampusEntrances.AnyAsync(e => e.Id == entrance.Id && e.CampusNodeId == sectionNode.Id && e.Name == "Preserved entrance") &&
            await db.Buildings.AnyAsync(b => b.Id == sectionBuilding.Id) && await db.CampusNodes.AnyAsync(n => n.Id == sectionNode.Id),
            "Section migration Down/Up preserves building, graph node and entrance IDs/data");
        Check((await db.CampusEntrances.AsNoTracking().Include(e => e.Sections).SingleAsync(e => e.Id == entrance.Id)).Sections.Count == 0,
            "Existing entrances remain explicitly unassigned after migration");
        db.CampusEntrances.Remove(entrance); await db.SaveChangesAsync();
        db.RemoveRange(sectionBuilding, sectionNode); await db.SaveChangesAsync();
    }
}
