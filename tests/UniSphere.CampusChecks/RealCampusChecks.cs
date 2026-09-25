using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;

internal static class RealCampusChecks
{
    public static void Features(Action<bool, string> check)
    {
        check(!new ApplicationFeatureOptions().TransportationEnabled, "Transportation defaults to disabled");
        foreach (var controller in new[] { "Buses", "BusRoutes", "Stations", "Trips", "Drivers" })
            check(TransportationFeatureMiddleware.IsTransportationController(controller.ToLowerInvariant()), "Transportation gate covers " + controller);
        check(!TransportationFeatureMiddleware.IsTransportationController("Campus"), "Campus remains available");
        foreach (var controller in new[] { typeof(UniSphere.Areas.Admin.Controllers.CampusDeleteController), typeof(UniSphere.Areas.Admin.Controllers.CampusDirectoryController) })
        {
            check(controller.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Any(a => a.Roles == "Admin") && controller.IsDefined(typeof(Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute), true), "Directory mutation authorization and anti-forgery: " + controller.Name);
        }
        check(typeof(UniSphere.Areas.Admin.Controllers.CampusDeleteController).GetMethod("Delete")!.IsDefined(typeof(Microsoft.AspNetCore.Mvc.HttpPostAttribute), true), "Campus deletion requires POST");
        foreach (var (code, room, key, floor) in new[] { ("أ", "105", "farouq", 1), ("ب", "205", "farouq", 2), ("د", "305", "khwarizmi", 3), ("هـ", "101", "khwarizmi", 1), ("ل", "207", "building-l", 2), ("ق", "315", "qasasbeh", 3), ("ط", "105", "building-tah", 1) })
            check(CampusDirectory.ReferenceFor(new Building { Code = code })?.Key == key && NavigatorRoomNumber.TryParse(room, out var n) && n / 100 == floor, "Requested room interpretation: " + code + " + " + room);
        check(CampusDirectory.NormalizeCode(" hـ ") == "ه" && CampusDirectory.NormalizeCode(" ا ") == "أ", "Whitespace, English case and Arabic normalization");
        check(NavigatorRoomNumber.TryParse("١٠٥", out var arabic) && arabic == 105, "Arabic room digits");
        foreach (var input in new[] { "-1", "1.5", "", "1e2", "999999999999" }) check(!NavigatorRoomNumber.TryParse(input, out _), "Reject invalid room number: " + input);
        foreach (var number in new[] { 0, 99, 100, 199, 200, 499, 500, 1000 }) check(new NavigatorRoomNumber(number).FloorIndex == number / 100, "Floor boundary " + number);
    }
    public static async Task Database(ApplicationDbContext db, Action<bool, string> check)
    {
        var originalBuildings = await db.Buildings.AsNoTracking().Select(b => new { b.Id, b.Name }).ToListAsync();
        var originalContents = await db.BuildingContents.AsNoTracking().Select(c => new { c.Id, c.BuildingId, c.Name }).ToListAsync();
        var originalAliases = await db.BuildingAliases.AsNoTracking().Select(a => new { a.Id, a.BuildingId, a.Name }).ToListAsync();
        await ZarqaCampusSeeder.SeedAsync(db);
        check(originalBuildings.All(b => db.Buildings.Any(saved => saved.Id == b.Id && saved.Name == b.Name)), "Coordinate update preserves existing building IDs and names");
        check(originalContents.All(c => db.BuildingContents.Any(saved => saved.Id == c.Id && saved.BuildingId == c.BuildingId && saved.Name == c.Name))
            && originalAliases.All(a => db.BuildingAliases.Any(saved => saved.Id == a.Id && saved.BuildingId == a.BuildingId && saved.Name == a.Name)), "Physical grouping preserves all existing faculties and aliases on their original IDs");
        await CampusUpdateChecks.RunAsync(db, check);
        await VerifiedCoordinateChecks.RunAsync(db, check);
        var before = (await db.Buildings.CountAsync(), await db.BuildingCodes.CountAsync(), await db.BuildingContents.CountAsync(), await db.BuildingAliases.CountAsync());
        await ZarqaCampusSeeder.SeedAsync(db);
        check(before == (await db.Buildings.CountAsync(), await db.BuildingCodes.CountAsync(), await db.BuildingContents.CountAsync(), await db.BuildingAliases.CountAsync()), "Directory seeding is idempotent");
        var directory = new CampusDirectory(db);
        foreach (var (code, number, key, floor) in new[] { ("أ", "105", "farouq", 1), ("ب", "205", "farouq", 2), ("د", "305", "khwarizmi", 3), ("هـ", "101", "khwarizmi", 1), ("ل", "207", "building-l", 2), ("ق", "315", "qasasbeh", 3), ("ط", "105", "building-tah", 1) })
        {
            var found = (await directory.PhysicalAsync(default)).Single(b => b.Code.Split('/').Any(c => CampusDirectory.NormalizeCode(c) == CampusDirectory.NormalizeCode(code)));
            check(found.Name == CampusDirectory.References.Single(r => r.Key == key).Name && NavigatorRoomNumber.TryParse(number, out var roomNumber) && new NavigatorRoomNumber(roomNumber).FloorIndex == floor, "Database Navigator: " + code + " + " + number);
        }
        var farouq = await db.Buildings.SingleAsync(b => b.ReferenceKey == "zarqa-farouq");
        var roomCount = await db.Rooms.CountAsync();
        var missing = (await directory.PhysicalAsync(default)).Single(b => b.BuildingId == farouq.Id);
        check(missing.BuildingId == farouq.Id && await db.Rooms.CountAsync() == roomCount, "Unknown rooms identify the building without creating records");
        farouq.Latitude = 32.06; farouq.Longitude = 36.15; farouq.ImagePath = "/uploads/campus/buildings/retained.png";
        var floorEntity = new Floor { Building = farouq, FloorNumber = 8765, Name = "Stored floor name" };
        var room = new Room { Floor = floorEntity, RoomNumber = "876501", Name = "Stored room", Description = "Real room details" };
        db.Rooms.Add(room); await db.SaveChangesAsync();
        await ZarqaCampusSeeder.SeedAsync(db);
        check(farouq.Latitude == 32.06 && farouq.ImagePath.EndsWith("retained.png") && await db.Rooms.AnyAsync(r => r.Id == room.Id), "Seeder preserves existing coordinates, images, floors and rooms");
        var exact = await db.Rooms.Include(r => r.Floor).SingleAsync(r => r.Id == room.Id);
        check(exact.Name == "Stored room" && exact.Floor.Name == "Stored floor name", "Exact room retains real stored details");
        foreach (var term in new[] { "أ", "الفاروق", "تكنولوجيا المعلومات", "IT", "الصيدلة", "Pharmacy", "Dentistry", "Law" })
            check((await new CampusDirectory(db).SearchAsync(term, null, 1, 24, default, false)).Count > 0, "Directory search: " + term);
        var deletion = new CampusDeletionService(db);
        check((await deletion.InspectAsync("Building", farouq.Id))!.BlockReason != null, "Delete blocks dependent building");
        check((await deletion.InspectAsync("Floor", floorEntity.Id))!.BlockReason != null, "Delete blocks floor with room");
        var node = new NavigationNode { Floor = floorEntity, Room = room, Name = "Room point", NodeType = NodeType.Room };
        var other = new NavigationNode { Floor = floorEntity, Name = "Entrance" };
        var edge = new NavigationEdge { FromNode = other, ToNode = node, Distance = 1 };
        db.Add(edge); await db.SaveChangesAsync();
        check((await deletion.InspectAsync("Room", room.Id))!.BlockReason != null && (await deletion.InspectAsync("NavigationNode", node.Id))!.BlockReason != null, "Delete blocks room and node dependencies");
        check(await deletion.DeleteAsync("NavigationEdge", edge.Id) == null && await deletion.DeleteAsync("NavigationNode", node.Id) == null && await deletion.DeleteAsync("Room", room.Id) == null, "Delete succeeds after removing dependencies");
        var alias = await db.BuildingAliases.FirstAsync(a => a.BuildingId == farouq.Id && a.Name == "Farouq");
        var aliasId = alias.Id;
        check(await deletion.DeleteAsync("BuildingAlias", aliasId) == null, "Delete seeded alias");
        await ZarqaCampusSeeder.SeedAsync(db);
        check(!await db.BuildingAliases.AnyAsync(a => a.BuildingId == farouq.Id && a.Name == alias.Name), "Seeding respects intentional Admin deletions");
        var codeEntry = await db.BuildingCodes.FirstAsync(c => c.Value == "هـ");
        var contentEntry = await db.BuildingContents.FirstAsync(c => c.BuildingId == farouq.Id && c.Name == "كلية الشريعة");
        check(await deletion.DeleteAsync("BuildingCode", codeEntry.Id) == null && await deletion.DeleteAsync("BuildingContent", contentEntry.Id) == null, "Admin can delete building codes and faculties");
        await ZarqaCampusSeeder.SeedAsync(db);
        check(!await db.BuildingCodes.AnyAsync(c => c.BuildingId == codeEntry.BuildingId && c.Value == codeEntry.Value) && !await db.BuildingContents.AnyAsync(c => c.BuildingId == farouq.Id && c.Name == contentEntry.Name), "Deleted codes and faculties are not recreated");
        var emptyBuilding = new Building { Name = "Disposable deletion fixture", Code = "DEL-" + Guid.NewGuid().ToString("N")[..8] };
        db.Buildings.Add(emptyBuilding); await db.SaveChangesAsync();
        check(await deletion.DeleteAsync("Building", emptyBuilding.Id) == null && !await db.Buildings.AnyAsync(b => b.Id == emptyBuilding.Id), "Empty building deletion succeeds");
        foreach (var enabled in new[] { false, true })
        {
            var called = false; var http = new DefaultHttpContext(); http.Request.RouteValues["controller"] = "Trips";
            await new TransportationFeatureMiddleware(_ => { called = true; return Task.CompletedTask; }).InvokeAsync(http, new FeatureSnapshot(enabled));
            check(called == enabled && (enabled || http.Response.StatusCode == 404), "Transportation middleware enabled=" + enabled);
        }
    }
    private sealed class FeatureSnapshot(bool enabled) : IOptionsSnapshot<ApplicationFeatureOptions>
    {
        public ApplicationFeatureOptions Value => new() { TransportationEnabled = enabled };
        public ApplicationFeatureOptions Get(string? name) => Value;
    }
}
