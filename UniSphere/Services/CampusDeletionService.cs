using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

public record CampusDeleteResult(string Kind, int Id, string Name, string? BlockReason);
public class CampusDeletionService(ApplicationDbContext db)
{
    private Task<object?> Find(string kind, int id) => kind switch
    {
        "Building" => db.FindAsync(typeof(Building), id).AsTask(), "BuildingCode" => db.FindAsync(typeof(BuildingCode), id).AsTask(),
        "BuildingContent" => db.FindAsync(typeof(BuildingContent), id).AsTask(), "BuildingAlias" => db.FindAsync(typeof(BuildingAlias), id).AsTask(),
        "Floor" => db.FindAsync(typeof(Floor), id).AsTask(), "Room" => db.FindAsync(typeof(Room), id).AsTask(),
        "NavigationNode" => db.FindAsync(typeof(NavigationNode), id).AsTask(), "NavigationEdge" => db.FindAsync(typeof(NavigationEdge), id).AsTask(),
        _ => Task.FromResult<object?>(null)
    };
    public async Task<CampusDeleteResult?> InspectAsync(string kind, int id)
    {
        var entity = await Find(kind, id);
        if (entity == null) return null;
        var name = entity switch { Building b => b.Name, BuildingCode c => c.Value, BuildingContent c => c.Name, BuildingAlias a => a.Name, Floor f => f.Name, Room r => r.RoomNumber + " · " + r.Name, NavigationNode n => n.Name, _ => "Connection " + id };
        string? reason = entity switch
        {
            Building when await db.Floors.AnyAsync(f => f.BuildingId == id) => "This building cannot be deleted because it still contains floors and rooms. Remove dependent records first or deactivate the building.",
            Building when await db.BuildingCodes.AnyAsync(c => c.BuildingId == id) || await db.BuildingContents.AnyAsync(c => c.BuildingId == id) || await db.BuildingAliases.AnyAsync(c => c.BuildingId == id) => "Remove this building's additional codes, faculties / entities, and aliases first.",
            Floor when await db.Rooms.AnyAsync(r => r.FloorId == id) || await db.NavigationNodes.AnyAsync(n => n.FloorId == id) => "This floor still contains rooms or navigation nodes. Remove them first or deactivate the floor.",
            Room when await db.NavigationNodes.AnyAsync(n => n.RoomId == id) => "This room is linked to navigation nodes. Remove those links first or deactivate the room.",
            NavigationNode when await db.NavigationEdges.AnyAsync(e => e.FromNodeId == id || e.ToNodeId == id) => "This navigation node has connections. Delete its navigation edges first.",
            _ => null
        };
        return new(kind, id, name, reason);
    }
    public async Task<string?> DeleteAsync(string kind, int id)
    {
        var state = await InspectAsync(kind, id);
        if (state == null) return "This record no longer exists.";
        if (state.BlockReason != null) return state.BlockReason;
        var entity = (await Find(kind, id))!;
        var seed = entity switch
        {
            Building b => b.ReferenceKey == null ? null : "building:" + b.ReferenceKey,
            BuildingCode c => await SeedKey(c.BuildingId, c.SeedKey),
            BuildingContent c => await SeedKey(c.BuildingId, c.SeedKey),
            BuildingAlias a => await SeedKey(a.BuildingId, a.SeedKey), _ => null
        };
        if (seed != null && !await db.CampusSeedExclusions.AnyAsync(e => e.Key == seed)) db.CampusSeedExclusions.Add(new() { Key = seed });
        db.Remove(entity);
        try { await db.SaveChangesAsync(); return null; }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return "The record could not be deleted because its dependencies changed. Refresh and remove dependent records first."; }
    }
    private async Task<string?> SeedKey(int buildingId, string? key)
    {
        var reference = await db.Buildings.Where(b => b.Id == buildingId).Select(b => b.ReferenceKey).SingleAsync();
        return reference == null || key == null ? null : reference + ":" + key;
    }
}
