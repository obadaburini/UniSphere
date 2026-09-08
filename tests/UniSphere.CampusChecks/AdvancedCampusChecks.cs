using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;

internal static class AdvancedCampusChecks
{
    public static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
    private static IFormFile File(byte[] bytes, string name) => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "ImageUpload", name);
    public static async Task RunFileChecksAsync(UploadTestContext storage, Action<bool, string> check)
    {
        var first = await storage.SaveAsync(File(Png, "../../outside.PNG"), false);
        var second = await storage.SaveAsync(File(Png, "../../outside.PNG"), true);
        check(first.StartsWith("/uploads/campus/buildings/") && second.StartsWith("/uploads/campus/floors/") && first != second, "Uploads use owned directories and unique names");
        check(!first.Contains("outside") && !first.Contains(".."), "Original upload filename is not trusted");
        check(System.IO.File.ReadAllBytes(storage.FullPath(first)).SequenceEqual(Png), "Uploaded PNG bytes saved successfully");
        foreach (var (bytes, name) in new[] { (Png, "script.svg"), ("<script>alert(1)</script>"u8.ToArray(), "fake.png"), (Array.Empty<byte>(), "empty.jpg"), (new byte[CampusImageStorage.MaxBytes + 1], "large.png") })
        {
            var rejected = false;
            try { await storage.SaveAsync(File(bytes, name), false); } catch (CampusImageException) { rejected = true; }
            check(rejected, "Reject unsafe upload: " + name);
        }
        check(CampusMapViewModel.FromBuildings(new[]
        {
            new Building { Id = 1, Latitude = 32, Longitude = 36 },
            new Building { Id = 2, Latitude = 91, Longitude = 36 },
            new Building { Id = 3, Latitude = double.NaN, Longitude = 36 },
            new Building { Id = 4, Latitude = 32, Longitude = null },
            new Building { Id = 5, Latitude = 32, Longitude = 36, IsActive = false }
        }).Markers.Select(b => b.Id).SequenceEqual(new[] { 1 }), "Map excludes inactive, missing, invalid, and non-finite coordinates");
        var invalidPoint = new NavigationPointFormViewModel { Name = "Point", FloorId = 1, X = -0.1, Y = 1.1 };
        check(!Validator.TryValidateObject(invalidPoint, new ValidationContext(invalidPoint), new List<ValidationResult>(), true), "Point coordinates must be normalized");
        var invalidEdge = new NavigationEdgeFormViewModel { FloorId = 1, FromNodeId = 1, ToNodeId = 1, Distance = 0 };
        check(!Validator.TryValidateObject(invalidEdge, new ValidationContext(invalidEdge), new List<ValidationResult>(), true), "Edge rejects zero distance and self-connections");
        using var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
        var policy = (await AuthorizationPolicy.CombineAsync(services.GetRequiredService<IAuthorizationPolicyProvider>(), typeof(UniSphere.Areas.Admin.Controllers.CampusMapController).GetCustomAttributes<AuthorizeAttribute>()))!;
        var authorization = services.GetRequiredService<IAuthorizationService>();
        foreach (var role in new[] { "Student", "Driver", "Admin" })
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role) }, "Checks"));
            check((await authorization.AuthorizeAsync(user, null, policy)).Succeeded == (role == "Admin"), "Map management authorization: " + role);
        }
        check(typeof(UniSphere.Areas.Admin.Controllers.CampusMapController).IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute)), "Map management requires anti-forgery");
    }

    public static async Task RunDatabaseChecksAsync(ApplicationDbContext db, UploadTestContext storage, Action<bool, string> check)
    {
        var code = "MAP-" + Guid.NewGuid().ToString("N")[..8];
        var building = new Building { Name = "IT Building " + code, Code = code, ImagePath = "/legacy/building.png" };
        var floor = new Floor { Building = building, Name = "Second Floor", FloorNumber = 2, FloorPlanImagePath = "/legacy/floor.png" };
        var room = new Room { Floor = floor, Name = "Programming Laboratory", RoomNumber = "C203", RoomType = RoomType.Laboratory };
        var otherFloor = new Floor { Building = building, Name = "Other Floor", FloorNumber = 3 };
        var isolated = new Building { Name = "IT Annex " + code, Code = code + "A" };
        db.AddRange(room, otherFloor, isolated); await db.SaveChangesAsync();
        var campus = new UniSphere.Controllers.CampusController(db);
        foreach (var term in new[] { "C203", "203", "program", "it building", code.ToLowerInvariant(), "second", "lab" })
            check(((CampusSearchViewModel)((ViewResult)await campus.Index(term, building.Id)).Model!).Rooms.Any(r => r.Id == room.Id), "Unified partial search: " + term);
        check(((CampusSearchViewModel)((ViewResult)await campus.Index("it annex", isolated.Id)).Model!).MatchingBuildings.Any(b => b.Id == isolated.Id), "Building search returns a building even without rooms");
        check(((CampusSearchViewModel)((ViewResult)await campus.Index(new string('x', 151), building.Id)).Model!).SearchMessage != null, "Overlong search returns clean validation");
        check(((CampusSearchViewModel)((ViewResult)await campus.Index("   ", building.Id)).Model!).Rooms.Count == 1, "Empty search remains safe");
        foreach (var type in Enum.GetValues<RoomType>())
        {
            room.RoomType = type; await db.SaveChangesAsync();
            check(((CampusSearchViewModel)((ViewResult)await campus.Index(CampusLabels.RoomTypeName(type).ToLowerInvariant(), building.Id)).Model!).Rooms.Count == 1, "Search room type: " + type);
        }
        check(((BuildingDetailsViewModel)((ViewResult)await campus.Building(building.Id)).Model!).ActiveRoomCount == 1, "Building hierarchy reports active room count");
        check(((RoomDetailsViewModel)((ViewResult)await campus.Location(room.Id)).Model!).NavigationNodeId == null, "Room without navigation point remains usable");

        var entrance = new NavigationNode { Floor = floor, Name = "Entrance", NodeType = NodeType.Entrance, X = .1, Y = .5 };
        var stairs = new NavigationNode { Floor = floor, Name = "Stairs", NodeType = NodeType.Stairs, X = .5, Y = .5 };
        var destination = new NavigationNode { Floor = floor, Name = "C203", NodeType = NodeType.Room, Room = room, X = .9, Y = .5 };
        var outside = new NavigationNode { Floor = otherFloor, Name = "External shortcut", NodeType = NodeType.Junction };
        db.AddRange(entrance, stairs, destination, outside); await db.SaveChangesAsync();
        db.NavigationEdges.AddRange(
            new NavigationEdge { FromNode = entrance, ToNode = stairs, Distance = 2, IsAccessible = false },
            new NavigationEdge { FromNode = stairs, ToNode = destination, Distance = 2, IsAccessible = false },
            new NavigationEdge { FromNode = entrance, ToNode = destination, Distance = 9 },
            new NavigationEdge { FromNode = entrance, ToNode = outside, Distance = .1 },
            new NavigationEdge { FromNode = outside, ToNode = destination, Distance = .1 });
        await db.SaveChangesAsync();
        var navigation = new CampusNavigationService(db);
        check((await navigation.FindShortestPathAsync(entrance.Id, destination.Id)).Any(n => n.Id == outside.Id), "Existing global Dijkstra still supports cross-floor paths");
        check((await navigation.FindFloorPathAsync(floor.Id, entrance.Id, destination.Id)).Select(n => n.Id).SequenceEqual(new[] { entrance.Id, stairs.Id, destination.Id }), "Floor preview cannot take an off-floor shortcut");
        check((await navigation.FindFloorPathAsync(floor.Id, entrance.Id, destination.Id, true)).Count == 2, "Floor accessible preview avoids stairs edges");
        var route = new FloorRouteRequest { FloorId = floor.Id, StartNodeId = entrance.Id, DestinationNodeId = destination.Id };
        var json = JsonSerializer.SerializeToElement(((JsonResult)await campus.RoutePreview(route, navigation, default)).Value);
        check(json.GetProperty("success").GetBoolean() && json.GetProperty("nodes").GetArrayLength() == 3, "Route preview endpoint returns ordered nodes");
        var accessibleEdge = await db.NavigationEdges.SingleAsync(e => e.FromNodeId == entrance.Id && e.ToNodeId == destination.Id);
        accessibleEdge.IsAccessible = false; await db.SaveChangesAsync(); route.Accessible = true;
        json = JsonSerializer.SerializeToElement(((JsonResult)await campus.RoutePreview(route, navigation, default)).Value);
        check(!json.GetProperty("success").GetBoolean() && json.GetProperty("message").GetString() == "No accessible route is currently available between these locations.", "No accessible path returns the required message");
        route.DestinationNodeId = outside.Id;
        check(await campus.RoutePreview(route, navigation, default) is BadRequestObjectResult, "Route endpoint rejects endpoints on another floor");
        var plans = new CampusPlanService(db);
        var plan = ((FloorDetailsViewModel)((ViewResult)await campus.Floor(floor.Id, plans, destination.Id)).Model!).Plan;
        check(plan.Nodes.Count == 3 && plan.SelectedNodeId == destination.Id && plan.Nodes.Any(n => n.RoomNumber == "C203"), "Floor viewer supplies normalized points and selected room");
        var mapAdmin = new UniSphere.Areas.Admin.Controllers.CampusMapController(db, plans);
        check(await mapAdmin.CreatePoint(new NavigationPointFormViewModel { FloorId = otherFloor.Id, Name = "Wrong room", X = .2, Y = .3, RoomId = room.Id, NodeType = NodeType.Room }) is ViewResult && !mapAdmin.ModelState.IsValid, "Admin cannot associate a room from another floor");
        mapAdmin.ModelState.Clear();
        check(await mapAdmin.CreateEdge(new NavigationEdgeFormViewModel { FloorId = floor.Id, FromNodeId = entrance.Id, ToNodeId = outside.Id, Distance = 1 }) is ViewResult && !mapAdmin.ModelState.IsValid, "Admin edge creation rejects cross-floor nodes");
        mapAdmin.ModelState.Clear();
        check(await mapAdmin.CreateEdge(new NavigationEdgeFormViewModel { FloorId = floor.Id, FromNodeId = entrance.Id, ToNodeId = entrance.Id, Distance = 0 }) is ViewResult && !mapAdmin.ModelState.IsValid, "Admin rejects self-edge and nonpositive distance");
        mapAdmin.ModelState.Clear();
        check(await mapAdmin.CreateEdge(new NavigationEdgeFormViewModel { FloorId = floor.Id, FromNodeId = entrance.Id, ToNodeId = stairs.Id, Distance = 1 }) is ViewResult && !mapAdmin.ModelState.IsValid, "Admin rejects duplicate directed connections");

        // Redirect helpers need MVC services for successful controller save actions.
        using var mvc = new ServiceCollection().AddLogging().AddControllersWithViews().Services.BuildServiceProvider();
        var admin = new UniSphere.Areas.Admin.Controllers.CampusController(db, storage)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = mvc }, RouteData = new Microsoft.AspNetCore.Routing.RouteData(), ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor() }
        };
        await admin.EditBuilding(building.Id, new BuildingFormViewModel { Id = building.Id, Code = code, Name = building.Name });
        check(building.ImagePath == "/legacy/building.png", "Building edit without upload preserves existing image");
        await admin.EditFloor(floor.Id, new FloorFormViewModel { Id = floor.Id, BuildingId = building.Id, Name = floor.Name, FloorNumber = 2 });
        check(floor.FloorPlanImagePath == "/legacy/floor.png", "Floor edit without upload preserves existing plan");
        await admin.EditBuilding(building.Id, new BuildingFormViewModel { Id = building.Id, Code = code, Name = building.Name, ImageUpload = File(Png, "new.png") });
        check(building.ImagePath!.StartsWith("/uploads/campus/buildings/") && System.IO.File.Exists(storage.FullPath(building.ImagePath)), "Building upload persists generated path");
        await admin.EditFloor(floor.Id, new FloorFormViewModel { Id = floor.Id, BuildingId = building.Id, Name = floor.Name, FloorNumber = 2, ImageUpload = File(Png, "plan.png") });
        check(floor.FloorPlanImagePath!.StartsWith("/uploads/campus/floors/"), "Floor upload persists generated path");
    }
}

internal sealed class UploadTestContext : ICampusImageStorage, IDisposable
{
    private readonly List<string> paths = new();
    private readonly string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "unisphere-image-checks", Guid.NewGuid().ToString("N"));
    private readonly CampusImageStorage storage;
    public UploadTestContext() { storage = new CampusImageStorage(new TestEnvironment { WebRootPath = root }); }
    public async Task<string> SaveAsync(IFormFile file, bool floorPlan, CancellationToken cancellationToken = default)
    { var path = await storage.SaveAsync(file, floorPlan, cancellationToken); paths.Add(path); return path; }
    public void DeleteNewUpload(string path) => storage.DeleteNewUpload(path);
    public string FullPath(string path) => System.IO.Path.Combine(root, path.TrimStart('/').Replace('/', System.IO.Path.DirectorySeparatorChar));
    public void Dispose() { foreach (var path in paths) storage.DeleteNewUpload(path); }
    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Checks";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
