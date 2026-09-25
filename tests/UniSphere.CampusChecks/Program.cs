using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;
using AdminCampusController = UniSphere.Areas.Admin.Controllers.CampusController;
using StudentCampusController = UniSphere.Controllers.CampusController;

if (args.Contains("--google-maps-read-only"))
{
    await GoogleMapsChecks.RunAsync();
    return;
}

if (args.Contains("--ui-render"))
{
    await UiRenderChecks.RunAsync();
    return;
}

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + name);
    Console.WriteLine("PASS: " + name); checks++;
}
using var uploads = new UploadTestContext();
RealCampusChecks.Features(Check);
var outdoor = new EstimatedOutdoorRoutingService();
var estimate = await outdoor.RouteAsync(new(32.05903, 36.15590), new(32.06003, 36.15590), default);
Check(estimate.DistanceMeters is > 110 and < 113 && estimate.DurationMinutes == null, "Outdoor estimate uses meters and does not invent walking time");
Check(estimate.Points.Count == 2 && estimate.Label.Contains("Estimated"), "Outdoor fallback explicitly labels straight-line estimate");
Check(!new GeographicPoint(double.NaN, 36).IsValid && !new GeographicPoint(91, 36).IsValid, "Outdoor rejects non-finite and out-of-range coordinates");
Check(CampusDirectory.References.Count(r => r.Code.Length > 0) == 7, "Seven supplied physical building groups");
Check(CampusDirectory.References.Where(r => CampusDirectory.Matches(r, "IT")).Any(r => r.Key == "farouq"), "English IT alias maps to Farouq reference");
Check(CampusDirectory.References.Where(r => CampusDirectory.Matches(r, "صيد")).Any(r => r.Key == "khwarizmi"), "Partial Arabic faculty search");
Check(CampusDirectory.ReferenceFor(new Building { Code = "ه" })?.Key == "khwarizmi", "Arabic code normalization handles tatweel");
Check(CampusDirectory.FromBuilding(new Building { Id = 1, Code = "ل" }).Latitude == null, "Reference enrichment never invents coordinates");
await AdvancedCampusChecks.RunFileChecksAsync(uploads, Check);
var nodes = Enumerable.Range(1, 5).Select(id => new NavigationNode { Id = id, Name = $"Node {id}" }).ToArray();
NavigationEdge Edge(int from, int to, double distance, bool accessible = true) => new() { FromNodeId = from, ToNodeId = to, Distance = distance, IsAccessible = accessible };
var edges = new[] { Edge(1, 2, 1, false), Edge(2, 4, 1), Edge(1, 3, 3), Edge(3, 4, 2), Edge(1, 4, 10), Edge(3, 1, 0) };
int[] Path(int start, int end, bool accessible = false) => CampusNavigationService.FindShortestPath(nodes, edges, start, end, accessible).Select(n => n.Id).ToArray();
Check(Path(1, 4).SequenceEqual(new[] { 1, 2, 4 }), "Dijkstra chooses shortest weighted route");
Check(Path(1, 4, true).SequenceEqual(new[] { 1, 3, 4 }), "Accessible route avoids inaccessible shortcut");
Check(Path(1, 1).SequenceEqual(new[] { 1 }), "Same endpoint returns one node");
Check(Path(1, 5).Length == 0 && Path(99, 1).Length == 0, "Unreachable and missing endpoints return empty paths");
Check(Path(4, 1).Length == 0, "Edges are directed");
Check(CampusNavigationService.FindShortestPath(nodes, new[] { Edge(1, 2, 0), Edge(2, 1, 0), Edge(2, 4, 1) }, 1, 4).Count == 3, "Zero-weight cycles terminate");
foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
{
    var rejected = false;
    try { CampusNavigationService.FindShortestPath(nodes, new[] { Edge(1, 2, invalid) }, 1, 2); }
    catch (ArgumentException) { rejected = true; }
    Check(rejected, $"Reject invalid distance {invalid}");
}

await using var isolatedDatabase = args.Contains("--isolated-localdb") ? await CampusCheckDatabase.CreateAsync() : null;
var connection = isolatedDatabase?.ConnectionString ?? Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION")
    ?? "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereDb;Trusted_Connection=True;TrustServerCertificate=True";
await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
var model = db.GetService<IDesignTimeModel>().Model;
bool Unique<T>(params string[] properties) => model.FindEntityType(typeof(T))!.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(properties));
Check(Unique<Building>("Code"), "Unique building code");
Check(Unique<Floor>("BuildingId", "FloorNumber"), "Unique floor number per building");
Check(Unique<Room>("FloorId", "RoomNumber"), "Unique room number per floor");
Check(model.FindEntityType(typeof(NavigationNode))!.GetForeignKeys().Any(f => f.PrincipalEntityType.ClrType == typeof(Room) && f.Properties.Select(p => p.Name).SequenceEqual(new[] { "RoomId", "FloorId" })), "Node-room relationship enforces same floor");
Check(model.FindEntityType(typeof(NavigationEdge))!.GetCheckConstraints().Any(c => c.Name == "CK_NavigationEdge_NoSelfConnection"), "Database prevents self-connections");
Check(new[] { typeof(Building), typeof(Floor), typeof(Room), typeof(NavigationNode), typeof(NavigationEdge) }.All(t => model.FindEntityType(t)!.GetForeignKeys().All(f => f.DeleteBehavior == DeleteBehavior.Restrict)), "Campus relationships restrict hard deletes");
Check(model.FindEntityType(typeof(UniSphere.Models.Transportation.Trip)) != null && model.FindEntityType(typeof(UniSphere.Models.ApplicationUser)) != null, "Transportation and Identity remain in the same model");
var validation = new List<ValidationResult>();
var invalidBuilding = new BuildingFormViewModel { Name = "Building", Code = "B", Latitude = 10 };
Check(!Validator.TryValidateObject(invalidBuilding, new ValidationContext(invalidBuilding), validation, true), "Coordinate pair validation");
var invalidRoom = new RoomFormViewModel { RoomNumber = "R1", Name = "Room", RoomType = (RoomType)999 };
Check(!Validator.TryValidateObject(invalidRoom, new ValidationContext(invalidRoom), new List<ValidationResult>(), true), "Invalid room type rejected");

var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
var authorization = services.GetRequiredService<IAuthorizationService>();
var policyProvider = services.GetRequiredService<IAuthorizationPolicyProvider>();
var policy = (await AuthorizationPolicy.CombineAsync(policyProvider, typeof(AdminCampusController).GetCustomAttributes<AuthorizeAttribute>()))!;
ClaimsPrincipal Principal(string role) => new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "test"), new Claim(ClaimTypes.Role, role) }, "Checks"));
Check(!(await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), null, policy)).Succeeded, "Anonymous user denied Campus Admin");
Check(!(await authorization.AuthorizeAsync(Principal("Student"), null, policy)).Succeeded, "Student denied Campus Admin");
Check(!(await authorization.AuthorizeAsync(Principal("Driver"), null, policy)).Succeeded, "Driver denied Campus Admin");
Check((await authorization.AuthorizeAsync(Principal("Admin"), null, policy)).Succeeded, "Admin allowed Campus Admin");
Check(typeof(AdminCampusController).IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute)), "Campus mutations require anti-forgery validation");

if (args.Contains("--database") || isolatedDatabase != null)
{
    // All fixture writes use the existing database in a transaction that is rolled back.
    await using var transaction = await db.Database.BeginTransactionAsync();
    try
    {
        foreach(var roleName in new[]{"Student","Admin","Driver"})
            if(!await db.Roles.AnyAsync(r=>r.Name==roleName)) db.Roles.Add(new IdentityRole(roleName){NormalizedName=roleName.ToUpperInvariant()});
        await db.SaveChangesAsync();
        await RealCampusChecks.Database(db, Check);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var building = new Building { Name = "Engineering " + suffix, Code = "CHECK-" + suffix };
        var floor = new Floor { Building = building, FloorNumber = 2, Name = "Second Floor" };
        var room = new Room { Floor = floor, RoomNumber = "C203", Name = "Teaching Laboratory", RoomType = RoomType.Laboratory };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        var controller = new StudentCampusController(db);
        var directory = new CampusDirectory(db);
        var suggestions = await directory.SearchAsync("Teaching", null, 1, 10, default);
        Check(suggestions.Any(d => d.Key == "room-" + room.Id), "Outdoor autocomplete queries stored room names in SQL");
        Check((await directory.SearchAsync("IT", null, 1, 10, default)).Any(d => d.Key == "reference-farouq" || d.Code.Contains("أ")), "Outdoor autocomplete returns official IT faculty reference");
        Check((await directory.SearchAsync(new string('x',151),null,1,10,default)).Count == 0, "Outdoor autocomplete rejects overlong input");
        Check(await controller.Destination("room-" + room.Id,default) is JsonResult, "Room map deep link resolves active room and building");
        foreach (var term in new[] { "c203", "teaching", "engineering", building.Code.ToLowerInvariant(), "laboratory" })
        {
            var result = (RedirectToActionResult)await controller.Index(term, building.Id);
            Check(result.ActionName == "Map" && (int)result.RouteValues!["buildingId"]! == building.Id, "Legacy search redirects with destination: " + term);
        }
        room.RoomType = RoomType.ProfessorOffice; await db.SaveChangesAsync();
        Check(await controller.Index("office", building.Id) is RedirectToActionResult, "Office category search");
        room.RoomType = RoomType.Clinic; await db.SaveChangesAsync();
        Check(await controller.Index("facility", building.Id) is RedirectToActionResult, "Facility category search");
        foreach (var level in new[] { "room", "floor", "building" })
        {
            room.IsActive = level != "room"; floor.IsActive = level != "floor"; building.IsActive = level != "building";
            await db.SaveChangesAsync();
            Check(await controller.Index(null, building.Id) is RedirectToActionResult, "Inactive " + level + " hides rooms");
            Check(await controller.Location(room.Id) is NotFoundResult, "Inactive " + level + " blocks direct location URL");
        }
        room.IsActive = floor.IsActive = building.IsActive = true; await db.SaveChangesAsync();
        var admin = new AdminCampusController(db, uploads);
        var duplicate = await admin.CreateBuilding(new BuildingFormViewModel { Name = "Duplicate", Code = building.Code.ToLowerInvariant() });
        Check(duplicate is ViewResult && !admin.ModelState.IsValid, "Duplicate building code shows validation");
        admin.ModelState.Clear();
        Check(await admin.CreateFloor(new FloorFormViewModel { BuildingId = building.Id, FloorNumber = 2, Name = "Duplicate" }) is ViewResult && !admin.ModelState.IsValid, "Duplicate floor number shows validation");
        admin.ModelState.Clear();
        Check(await admin.CreateRoom(new RoomFormViewModel { FloorId = floor.Id, RoomNumber = "c203", Name = "Duplicate" }) is ViewResult && !admin.ModelState.IsValid, "Duplicate room number shows validation");
        var a = new NavigationNode { Floor = floor, Name = "Entrance" };
        var b = new NavigationNode { Floor = floor, Name = "Hallway", X = 0.5, Y = 0.5 };
        var c = new NavigationNode { Floor = floor, Room = room, Name = "Room", X = 1, Y = 1 };
        db.NavigationNodes.AddRange(a, b, c); await db.SaveChangesAsync();
        db.NavigationEdges.AddRange(new NavigationEdge { FromNode = a, ToNode = b, Distance = 1, IsAccessible = false }, new NavigationEdge { FromNode = b, ToNode = c, Distance = 1 }, new NavigationEdge { FromNode = a, ToNode = c, Distance = 5 });
        await db.SaveChangesAsync();
        var navigation = new CampusNavigationService(db);
        Check((await navigation.FindShortestPathAsync(a.Id, c.Id)).Select(n => n.Id).SequenceEqual(new[] { a.Id, b.Id, c.Id }), "Async database Dijkstra route");
        Check((await navigation.FindShortestPathAsync(a.Id, c.Id, true)).Count == 2, "Async accessible database route");
        floor.IsActive = false; await db.SaveChangesAsync();
        Check((await navigation.FindShortestPathAsync(a.Id, c.Id)).Count == 0, "Routing excludes inactive locations");
        async Task RejectSql(FormattableString sql, string name)
        {
            var rejected = false;
            try { await db.Database.ExecuteSqlInterpolatedAsync(sql); }
            catch (SqlException e) when (e.Number is 547 or 2601 or 2627) { rejected = true; }
            Check(rejected, name);
        }
        await RejectSql($"INSERT INTO NavigationEdges (FromNodeId, ToNodeId, Distance, IsAccessible) VALUES ({a.Id}, {a.Id}, {1d}, {true})", "SQL rejects self-connections");
        await RejectSql($"INSERT INTO NavigationEdges (FromNodeId, ToNodeId, Distance, IsAccessible) VALUES ({c.Id}, {a.Id}, {-1d}, {true})", "SQL rejects negative distances");
        var otherFloor = new Floor { Building = building, FloorNumber = 3, Name = "Third Floor" };
        db.Floors.Add(otherFloor); await db.SaveChangesAsync();
        await RejectSql($"INSERT INTO NavigationNodes (FloorId, Name, X, Y, NodeType, RoomId) VALUES ({otherFloor.Id}, {"Invalid room link"}, {0d}, {0d}, {3}, {room.Id})", "SQL rejects room-node links across floors");
        await RejectSql($"INSERT INTO Floors (BuildingId, FloorNumber, Name, IsActive) VALUES ({building.Id}, {2}, {"Duplicate"}, {true})", "SQL enforces unique floor numbers");
        await RejectSql($"INSERT INTO Rooms (FloorId, RoomNumber, Name, RoomType, IsActive) VALUES ({floor.Id}, {"c203"}, {"Duplicate"}, {0}, {true})", "SQL enforces case-insensitive room uniqueness");
        await RejectSql($"DELETE FROM Buildings WHERE Id = {building.Id}", "SQL prevents deleting a building with floors");

        // Exercise the unchanged Account controller and Identity stores in this same rollback transaction.
        var identityServices = new ServiceCollection();
        identityServices.AddLogging();
        identityServices.AddControllersWithViews();
        identityServices.AddSingleton(db);
        identityServices.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        identityServices.AddIdentity<UniSphere.Models.ApplicationUser, IdentityRole>(options =>
        {
            options.SignIn.RequireConfirmedAccount = false;
            options.Password.RequiredLength = 6;
            options.Password.RequireNonAlphanumeric = false;
        }).AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        using var identityProvider = identityServices.BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = identityProvider };
        identityProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;
        var users = identityProvider.GetRequiredService<UserManager<UniSphere.Models.ApplicationUser>>();
        var signIn = identityProvider.GetRequiredService<SignInManager<UniSphere.Models.ApplicationUser>>();
        var account = new UniSphere.Controllers.AccountController(users, signIn)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext,
                RouteData = new Microsoft.AspNetCore.Routing.RouteData(),
                ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()
            }
        };
        var email = $"campus-check-{suffix}@example.invalid";
        var password = "CampusCheck7!" + suffix;
        var registration = await account.Register(new UniSphere.ViewModels.Account.RegisterViewModel { FullName = "Campus Check", Email = email, Password = password, ConfirmPassword = password });
        Check(registration is RedirectToActionResult, "Existing Student registration succeeds");
        var student = (await users.FindByEmailAsync(email))!;
        Check(await users.IsInRoleAsync(student, "Student") && !await users.IsInRoleAsync(student, "Admin"), "Registration assigns only Student role");
        Check(await account.Logout() is RedirectToActionResult, "Existing logout succeeds");
        Check(await account.Login(new UniSphere.ViewModels.Account.LoginViewModel { Email = email, Password = password }, "/") is LocalRedirectResult, "Existing Student login succeeds");
        var dashboard = new UniSphere.Areas.Admin.Controllers.DashboardController(db, users);
        var dashboardModel = (UniSphere.ViewModels.Admin.AdminDashboardViewModel)((ViewResult)await dashboard.Index()).Model!;
        Check(dashboardModel.TotalBuildings > 0 && dashboardModel.TotalFloors > 0 && dashboardModel.TotalRooms > 0, "Admin dashboard loads Campus and Transportation counts");
        Check(await db.Buses.CountAsync() >= 0 && await db.Trips.CountAsync() >= 0 && await db.Users.CountAsync() >= 0, "Existing transportation and Identity tables query successfully");
        await AdvancedCampusChecks.RunDatabaseChecksAsync(db, uploads, Check);
    }
    finally { await transaction.RollbackAsync(); }
    Console.WriteLine("Database fixture transaction rolled back.");
}
Console.WriteLine($"All {checks} checks passed.");

sealed class CampusCheckDatabase : IAsyncDisposable
{
    public string ConnectionString { get; } = "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereCampusChecks_" + Guid.NewGuid().ToString("N") + ";Trusted_Connection=True;TrustServerCertificate=True";
    private ApplicationDbContext Context() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options);
    public static async Task<CampusCheckDatabase> CreateAsync()
    {
        var fixture = new CampusCheckDatabase();
        await using var context = fixture.Context();
        await context.Database.MigrateAsync();
        return fixture;
    }
    public async ValueTask DisposeAsync()
    {
        await using var context = Context();
        await context.Database.EnsureDeletedAsync();
    }
}
