// Run from repository root after applying the development migration:
// dotnet run -c Release --project tests/UniSphere.CampusPathChecks
// Add -- --isolated-localdb to use a disposable test database instead of configured data.
// Database fixtures are rolled back. The isolated HTTP host never runs application seeding.
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root != null && !File.Exists(Path.Combine(root.FullName, "UniSphere.sln"))) root = root.Parent;
var config = new ConfigurationBuilder().SetBasePath(Path.Combine(root!.FullName, "UniSphere"))
    .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", true)
    .AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
await using var isolated = args.Contains("--isolated-localdb") ? await IsolatedRoutingDatabase.CreateAsync() : null;
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(isolated?.ConnectionString ?? config.GetConnectionString("DefaultConnection")).Options;
if (args.Contains("--serve-section-preview"))
{
    if (isolated == null) throw new InvalidOperationException("Section preview requires --isolated-localdb; shared databases are never used.");
    await SectionRoutingPreview.RunAsync(options, root.FullName);
    return;
}
if (args.Contains("--inspect-campus"))
{
    await using var inspect = new ApplicationDbContext(options);
    var stored = await CampusDirectory.WithStructure(inspect.Buildings.AsNoTracking()).OrderBy(b => b.Id).ToListAsync();
    foreach (var b in stored) Console.WriteLine($"Building {b.Id}: {b.Name}; codes {string.Join(" / ", b.DisplayCodes)}; active {b.IsActive}; coordinates {b.Latitude}, {b.Longitude}");
    var grouped = CampusDirectory.PhysicalDestinations(stored);
    Console.WriteLine($"Stored buildings: {stored.Count}; physical destinations: {grouped.Count}; Google Maps configuration present: {!string.IsNullOrWhiteSpace(config["GoogleMaps:ApiKey"])}");
    foreach (var b in grouped) Console.WriteLine($"Destination {b.BuildingId}: {b.Name}; {b.Code}");
    var entrances = await inspect.CampusEntrances.AsNoTracking().OrderBy(e => e.Id)
        .Select(e => new { e.Id, e.BuildingId, e.Name, e.CampusNodeId, e.IsActive }).ToListAsync();
    foreach (var e in entrances) Console.WriteLine($"Entrance {e.Id}: building {e.BuildingId}; {e.Name}; node {e.CampusNodeId}; active {e.IsActive}");
    return;
}
// Read-only diagnosis of configured data; exits before fixtures, hosting, or writes.
if (args.Contains("--inspect-network"))
{
    await using var inspectDb = new ApplicationDbContext(options);
    var nodes = await inspectDb.CampusNodes.AsNoTracking().Where(n => n.IsActive).OrderBy(n => n.Id).ToListAsync();
    var edges = await inspectDb.CampusEdges.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.Id)
        .Select(e => new { e.Id, e.StartNodeId, e.EndNodeId, e.DistanceMeters }).ToListAsync();
    var remaining = nodes.Select(n => n.Id).ToHashSet();
    var components = new List<List<int>>();
    while (remaining.Count > 0)
    {
        var component = new List<int>(); var queue = new Queue<int>();
        var first = remaining.Min(); remaining.Remove(first); queue.Enqueue(first);
        while (queue.TryDequeue(out var id))
        {
            component.Add(id);
            foreach (var edge in edges.Where(e => e.StartNodeId == id || e.EndNodeId == id))
            {
                var next = edge.StartNodeId == id ? edge.EndNodeId : edge.StartNodeId;
                if (remaining.Remove(next)) queue.Enqueue(next);
            }
        }
        components.Add(component.Order().ToList());
    }
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { ActiveNodes = nodes.Count, ActiveEdges = edges.Count, Components = components, Nodes = nodes.Select(n => new { n.Id, n.Latitude, n.Longitude }), Edges = edges }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    return;
}
var checks = 0;
void Check(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS " + message); checks++; }
CreateCampusSegment Segment(double a, double b, double c, double d) => new() { StartLatitude = a, StartLongitude = b, EndLatitude = c, EndLongitude = d };
await using (var db = new ApplicationDbContext(options))
{
    await using var transaction = await db.Database.BeginTransactionAsync();
    var paths = new CampusPathService(db);
    // Isolated coordinates avoid snapping to any real campus nodes; no test data is committed.
    var first = await paths.CreateAsync(Segment(-40, -70, -39.9999, -70));
    Check(first.DistanceMeters is > 11 and < 12, "Distance calculated geographically");
    var second = await paths.CreateAsync(Segment(-39.99989, -70, -39.9998, -70));
    Check(first.End.Id == second.Start.Id, "Nearby endpoint reuses a shared node");
    db.ChangeTracker.Clear();
    Check((await new CampusPathService(db).GetActiveAsync()).Any(e => e.Id == first.Id), "Saved segment reloads from database");
    foreach (var request in new[] { Segment(-40, -70, -39.9999, -70), Segment(-39.9999, -70, -40, -70), Segment(-40, -70, -40, -70), Segment(-40, -70, -39.99999, -70) })
    {
        var rejected = false;
        try { await paths.CreateAsync(request); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "Duplicate/reverse/same/snapped-same segment rejected");
    }
    Check(await paths.DeleteAsync(first.Id), "Segment soft-deleted");
    db.ChangeTracker.Clear();
    var active = await paths.GetActiveAsync();
    Check(!active.Any(e => e.Id == first.Id) && active.Any(e => e.Id == second.Id), "Delete hides only selected segment and retains shared path");
    Check(await db.CampusNodes.AnyAsync(n => n.Id == first.End.Id && n.IsActive), "Shared node remains active");
    Check((await paths.CreateAsync(Segment(-39.9999, -70, -40, -70))).Id == first.Id, "Recreating deleted physical path reactivates its stable identity");
    await CampusNetworkChecks.RunAsync(db, Check);
    await CampusRoutingChecks.RunAsync(db, Check);
    await EntranceStairsChecks.RunAsync(db, Check);
    await SectionRoutingChecks.RunAsync(db, Check);
    await transaction.RollbackAsync();
}

var builder = WebApplication.CreateBuilder();
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
// Sequential HTTP requests share a rollback transaction in this test host only.
await using var httpDb = new ApplicationDbContext(options);
await using var httpTransaction = await httpDb.Database.BeginTransactionAsync();
builder.Services.AddSingleton(httpDb);
builder.Services.AddIdentityCore<UniSphere.Models.ApplicationUser>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<CampusPathService>();
builder.Services.AddScoped<CampusRoutingService>();
builder.Services.AddScoped<CampusDirectory>();
builder.Services.AddScoped<SecurityOfficeNavigation>();
builder.Services.AddScoped<ICampusImageStorage, CampusImageStorage>();
builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("Test", _ => { });
builder.Services.AddAuthorization();
builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(CampusPathsController).Assembly);
await using var app = builder.Build();
app.UseRequestLocalization(); app.UseAuthentication(); app.UseAuthorization();
app.MapControllerRoute("areas", "{area:exists}/{controller=Campus}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller}/{action}/{id?}");
app.MapGet("/token", (HttpContext context, IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(context).RequestToken!);
await app.StartAsync();
var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(address) };
foreach (var role in new[] { "", "Student", "CampusAdmin", "SuperAdmin" })
{
    client.DefaultRequestHeaders.Remove("X-Test-Role");
    if (role != "") client.DefaultRequestHeaders.Add("X-Test-Role", role);
    Check((await client.GetAsync("/CampusPaths/ValidateNetwork")).StatusCode == (role == "" ? HttpStatusCode.Unauthorized : role == "Student" ? HttpStatusCode.Forbidden : HttpStatusCode.OK), role + " network validation is Admin-only");
    foreach (var action in new[] { "Create", "Delete?id=0", "SetStairs?id=0&isStairs=true" })
    {
        var response = await client.PostAsJsonAsync("/CampusPaths/" + action, new { });
        Check(response.StatusCode == (role == "" ? HttpStatusCode.Unauthorized : role == "Student" ? HttpStatusCode.Forbidden : HttpStatusCode.BadRequest), role + " access/antiforgery guard: " + action);
    }
}
var token = await client.GetStringAsync("/token");
client.DefaultRequestHeaders.Add("RequestVerificationToken", token);
var invalid = await client.PostAsJsonAsync("/CampusPaths/Create", new { });
Check(invalid.StatusCode == HttpStatusCode.BadRequest && (await invalid.Content.ReadAsStringAsync()).Contains("Select valid"), "Admin with antiforgery token reaches endpoint validation");
Check((await client.PostAsJsonAsync("/CampusPaths/Delete?id=0", new { })).StatusCode == HttpStatusCode.NotFound, "Admin with token reaches delete endpoint");
var createdResponse = await client.PostAsJsonAsync("/CampusPaths/Create", Segment(-41, -71, -40.9999, -71));
Check(createdResponse.IsSuccessStatusCode, "Admin creates segment through protected HTTP endpoint");
var created = (await createdResponse.Content.ReadFromJsonAsync<CampusPathEdgeDto>())!;
Check(!created.IsStairs, "HTTP new path defaults to non-stairs");
foreach (var marked in new[] { true, false })
{
    Check((await client.PostAsJsonAsync("/CampusPaths/SetStairs?id=" + created.Id + "&isStairs=" + marked, new { })).IsSuccessStatusCode,
        "Admin HTTP toggles stairs: " + marked);
    Check((await client.GetFromJsonAsync<List<CampusPathEdgeDto>>("/CampusPaths/List"))!.Single(e => e.Id == created.Id).IsStairs == marked,
        "Stair marking persists across HTTP reads");
}
Check(created.NetworkEdges!.Any(e => e.Id == created.Id), "HTTP save returns complete graph for post-split client refresh");
var joinedResponse = await client.PostAsJsonAsync("/CampusPaths/Create", Segment(-40.99989, -71, -40.9998, -71));
var joined = (await joinedResponse.Content.ReadFromJsonAsync<CampusPathEdgeDto>())!;
Check(created.End.Id == joined.Start.Id, "HTTP save snaps to shared database node");
foreach (var invalidSegment in new[] { Segment(-40.9999, -71, -41, -71), Segment(-41, -71, -41, -71) })
    Check((await client.PostAsJsonAsync("/CampusPaths/Create", invalidSegment)).StatusCode == HttpStatusCode.BadRequest, "HTTP rejects duplicate or same-node edge");
httpDb.ChangeTracker.Clear();
Check((await client.GetFromJsonAsync<List<CampusPathEdgeDto>>("/CampusPaths/List"))!.Any(e => e.Id == created.Id), "New read request reloads saved segment");
Check((await client.PostAsJsonAsync("/CampusPaths/Delete?id=" + created.Id, new { })).IsSuccessStatusCode, "Admin deletes segment through protected HTTP endpoint");
Check(!(await client.GetFromJsonAsync<List<CampusPathEdgeDto>>("/CampusPaths/List"))!.Any(e => e.Id == created.Id), "Deleted segment absent from subsequent read");
var routeBuilding = new UniSphere.Models.Campus.Building { Name = "HTTP routing fixture", Code = "HR-" + Guid.NewGuid().ToString("N")[..20], Latitude = joined.End.Latitude, Longitude = joined.End.Longitude };
httpDb.Buildings.Add(routeBuilding); await httpDb.SaveChangesAsync();
client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "Student");
var coordinateQuery = "&latitude=" + joined.Start.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture) + "&longitude=" + joined.Start.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
var routeResponse = await client.GetAsync("/CampusRouting/Route?destination=building-" + routeBuilding.Id + coordinateQuery + "&startNodeId=" + joined.End.Id);
var studentRoute = await routeResponse.Content.ReadFromJsonAsync<CampusRouteDto>();
Check(routeResponse.IsSuccessStatusCode && studentRoute!.EdgeIds.SequenceEqual(new[] { joined.Id }), "Student GET routes over saved graph without write access");
Check(studentRoute!.StartNodeId == joined.Start.Id, "Student coordinates override supplied testing node");
var httpNodeCount = await httpDb.CampusNodes.CountAsync();
var httpEdgeCount = await httpDb.CampusEdges.CountAsync();
var middleLatitude = (joined.Start.Latitude + joined.End.Latitude) / 2;
var middleLongitude = (joined.Start.Longitude + joined.End.Longitude) / 2;
var middleQuery = "&latitude=" + middleLatitude.ToString(System.Globalization.CultureInfo.InvariantCulture) +
    "&longitude=" + middleLongitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
var middleResponse = await client.GetAsync("/CampusRouting/Route?destination=building-" + routeBuilding.Id + middleQuery);
var middleRoute = await middleResponse.Content.ReadFromJsonAsync<CampusRouteDto>();
Check(middleResponse.IsSuccessStatusCode && middleRoute is { IsProjectedStart: true } &&
      middleRoute.StartNodeId < 0 && middleRoute.Points[0].Id == middleRoute.StartNodeId &&
      middleRoute.EdgeIds.SequenceEqual(new[] { joined.Id }) && middleRoute.TotalDistanceMeters < joined.DistanceMeters &&
      Math.Abs(middleRoute.SegmentDistancesMeters.Sum() - middleRoute.TotalDistanceMeters) < 1e-9,
    "HTTP response exposes projected start and partial edge weight to the browser");
Check(await httpDb.CampusNodes.CountAsync() == httpNodeCount && await httpDb.CampusEdges.CountAsync() == httpEdgeCount,
    "HTTP projected route never persists temporary graph elements");
Check((await client.GetAsync("/CampusRouting/Route?destination=building-" + routeBuilding.Id + "&startNodeId=" + joined.Start.Id)).StatusCode == HttpStatusCode.BadRequest,
    "Student cannot silently fall back to a manual/default start node without location");
Check((await client.PostAsJsonAsync("/CampusPaths/Delete?id=" + joined.Id, new { })).StatusCode == HttpStatusCode.Forbidden, "Student with token still cannot edit paths");
Check((await client.GetAsync("/CampusRouting/Starts")).IsSuccessStatusCode, "Student can read starting nodes");
Check((await client.PostAsJsonAsync("/CampusRouting/Route", new { })).StatusCode == HttpStatusCode.MethodNotAllowed, "Routing endpoint is GET-only");
var actionsHtml = await client.GetStringAsync("/routing-check/actions/" + routeBuilding.Id);
Check(actionsHtml.Contains("buildingId=" + routeBuilding.Id) && actionsHtml.Contains("Navigate on Campus"), "Existing Razor actions pass building destination directly to campus map");
Check(!actionsHtml.Contains("Google Maps directions") && !actionsHtml.Contains("Open in Google Maps") && actionsHtml.Contains("buildingId="), "Razor actions offer internal navigation only");
client.DefaultRequestHeaders.Remove("X-Test-Role");
Check((await client.GetAsync("/CampusPaths/List")).IsSuccessStatusCode, "Public read-only paths available");
if (isolated != null)
{
    var a = new UniSphere.Models.Campus.Building { Name = "مبنى الفاروق", Code = "أ", Latitude = 32.060526, Longitude = 36.156108 };
    var b = new UniSphere.Models.Campus.Building { Name = "مبنى الفاروق", Code = "ب", Latitude = 32.059900, Longitude = 36.155890 };
    var d = new UniSphere.Models.Campus.Building { Name = "مبنى الخوارزمي", Code = "د", Latitude = 32.058942, Longitude = 36.155241 };
    d.AdditionalCodes.Add(new() { Value = "هـ" });
    httpDb.Buildings.AddRange(a,b,d); await httpDb.SaveChangesAsync();
    var markers = (await client.GetFromJsonAsync<CampusDestination[]>("/Campus/Markers"))!;
    Check(markers.Count(x => x.Code == "أ / ب") == 1 && markers.Count(x => x.Code == "د / هـ") == 1, "HTTP markers group both multi-code physical buildings once");
    var oldWing = (await client.GetFromJsonAsync<CampusDestination>("/Campus/Destination?key=building-" + b.Id))!;
    Check(oldWing.BuildingId == a.Id && oldWing.Latitude == a.Latitude && oldWing.Longitude == a.Longitude, "Old Farouq B URL resolves to canonical A destination and verified point");
    var directoryHtml = await client.GetStringAsync("/Campus/Directory");
    Check(directoryHtml.Contains("buildingId=" + a.Id) && directoryHtml.Contains("buildingId=" + d.Id) && !directoryHtml.Contains("buildingId=" + b.Id), "Directory links preselect canonical destinations");
    var navigatorHtml = await client.GetStringAsync("/Campus/Map?buildingId=" + d.Id + "&roomNumber=205");
    var wingLinkHtml = await client.GetStringAsync("/Campus/Map?code=B&roomNumber=205");
    Check(wingLinkHtml.Contains("value=\"B205\""), "Existing separate code/room links preserve the requested wing in Navigator input");
    Check(navigatorHtml.Contains("data-destination=\"building-" + d.Id + "\"") && navigatorHtml.Contains("value=\"205\"") && !navigatorHtml.Contains("campus-finder-search"), "Navigator HTTP renders preselection and optional room without duplicate search");
    foreach (var url in new[] { "/Campus/FindRoom?code=B&roomNumber=205", "/Campus/Index?buildingId=" + a.Id })
    {
        var response = await client.GetAsync(url);
        Check(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.ToString().Contains("/Campus/Map"), "Legacy student route redirects to Navigator: " + url);
    }
    var searchHtml = await client.GetStringAsync("/Campus/Directory?search=Pharmacy");
    Check(searchHtml.Contains("buildingId=" + d.Id) && !searchHtml.Contains("buildingId=" + a.Id), "Directory retains English faculty alias search");
    Check(!httpDb.Model.GetEntityTypes().Any(e => e.GetTableName() == "Rooms"), "Student navigation works without a Rooms table");
    Check(navigatorHtml.Contains("id=\"finder-locate\"") && navigatorHtml.Contains("id=\"finder-pick-location\"") &&
          navigatorHtml.Contains("href=\"#navigator-planner\"") && navigatorHtml.Contains("id=\"navigator-fullscreen\"") &&
          navigatorHtml.Contains("id=\"navigator-voice\""), "Starting point, fullscreen and voice controls rendered");
    foreach (var number in new[] { 0,99,100,199,200,299,300,399,400,499 })
    {
        var guidance = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/Campus/RoomGuidance?roomNumber=" + number);
        Check(guidance.GetProperty("floor").GetInt32()==number/100, "HTTP room inference boundary " + number);
    }
    foreach (var number in new[] { "-1","500","501","1000","abc","1.5","1e2" })
    {
        foreach(var endpoint in new[]{"/Campus/RoomGuidance?", "/Campus/Map?", "/CampusRouting/Route?destination=building-"+a.Id+"&latitude=32.06&longitude=36.15&"})
        {
            // A bare alphabetic token is now section syntax; membership is validated once a building is selected.
            if (number == "abc" && endpoint == "/Campus/Map?") continue;
            Check((await client.GetAsync(endpoint+"roomNumber="+number)).StatusCode==HttpStatusCode.BadRequest,"HTTP invalid room rejected by "+endpoint+number);
        }
    }
    await SectionRoutingChecks.HttpAsync(httpDb, client, a, d, Check);
    await MissingEntranceSchemaChecks.RunAsync(httpDb, client, Check);
}
await app.StopAsync();
await httpTransaction.RollbackAsync();
Console.WriteLine($"{checks} checks passed; database test fixtures rolled back.");

// Test-only authentication in this standalone loopback host, never in the application.
sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["X-Test-Role"].ToString();
        if (role == "") return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "path-check"), new Claim(ClaimTypes.Role, role) }, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}

sealed class IsolatedRoutingDatabase : IAsyncDisposable
{
    public string ConnectionString { get; } = "Server=(localdb)\\MSSQLLocalDB;Database=UniSphereRoutingChecks_" + Guid.NewGuid().ToString("N") + ";Trusted_Connection=True;TrustServerCertificate=True";
    private ApplicationDbContext Context() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(ConnectionString).Options);
    public static async Task<IsolatedRoutingDatabase> CreateAsync()
    {
        var database = new IsolatedRoutingDatabase();
        await using var context = database.Context();
        await context.Database.EnsureCreatedAsync();
        return database;
    }
    public async ValueTask DisposeAsync()
    {
        await using var context = Context();
        await context.Database.EnsureDeletedAsync();
    }
}

// Render the actual shared actions partial without the application's layout or seeding.
[Microsoft.AspNetCore.Mvc.Route("routing-check/actions")]
public sealed class RoutingActionsCheckController(ApplicationDbContext db) : Microsoft.AspNetCore.Mvc.Controller
{
    [Microsoft.AspNetCore.Mvc.HttpGet("{id:int}")]
    public async Task<Microsoft.AspNetCore.Mvc.IActionResult> Actions(int id)
    {
        var building = await db.Buildings.SingleAsync(b => b.Id == id);
        return PartialView("~/Views/Campus/_NavigatorAction.cshtml", CampusDirectory.FromBuilding(building));
    }
}
