using System.Globalization;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

public class RoomFinderResult
{
    public Building? Building { get; set; }
    public Room? Room { get; set; }
    public int RoomNumber { get; set; }
    public int FloorIndex => RoomNumber / 100;
    public string FloorName => Room?.Floor.Name ?? RoomFinderService.FloorName(FloorIndex);
    public string? Message { get; set; }
}
public class RoomFinderService(ApplicationDbContext db)
{
    public static string FloorName(int floor) => floor switch { 0 => "Ground Floor", 1 => "First Floor", 2 => "Second Floor", 3 => "Third Floor", 4 => "Fourth Floor", 5 => "Fifth Floor", 6 => "Sixth Floor", 7 => "Seventh Floor", 8 => "Eighth Floor", 9 => "Ninth Floor", _ => $"Floor {floor}" };
    public static bool TryRoomNumber(string? value, out int number)
    {
        var text = string.Concat((value ?? "").Trim().Select(c => c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c));
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
    public async Task<RoomFinderResult> FindAsync(string? code, string? roomNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 30 || !TryRoomNumber(roomNumber, out var number))
            return new() { Message = "Enter a building code and a non-negative whole room number." };
        var normalized = CampusDirectory.NormalizeCode(code);
        var buildings = await CampusDirectory.WithStructure(db.Buildings.AsNoTracking().Where(b => b.IsActive)).ToListAsync(cancellationToken);
        var matches = buildings.Where(b => b.DisplayCodes.Any(c => CampusDirectory.NormalizeCode(c) == normalized)).ToList();
        if (matches.Count != 1) return new() { Message = matches.Count == 0 ? "Building code not found. Browse the Campus Directory for available codes." : "This code identifies multiple buildings. Please contact Campus administration." };
        var building = matches[0];
        var rooms = await db.Rooms.AsNoTracking().Include(r => r.Floor).Where(r => r.IsActive && r.Floor.IsActive && r.Floor.BuildingId == building.Id).ToListAsync(cancellationToken);
        var room = rooms.FirstOrDefault(r => TryRoomNumber(r.RoomNumber, out var stored) && stored == number);
        return new() { Building = building, Room = room, RoomNumber = number, Message = room == null ? "Detailed room information is not registered. The floor is derived from your room number." : null };
    }
}
