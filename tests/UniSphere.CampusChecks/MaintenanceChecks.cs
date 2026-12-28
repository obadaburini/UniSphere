using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.Campus;
using UniSphere.Models.Maintenance;
using UniSphere.Services;

// Real MVC/SQL Server integration in a hard-wired disposable LocalDB only.
internal static class MaintenanceChecks
{
    public static async Task RunAsync(bool browserFixture = false)
    {
        var databaseName = "UniSphereMaintenanceChecks_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = databaseName,
            IntegratedSecurity = true, TrustServerCertificate = true
        };
        void GuardDatabase()
        {
            if (connection.DataSource != @"(localdb)\MSSQLLocalDB" || connection.InitialCatalog != databaseName ||
                !Guid.TryParseExact(databaseName["UniSphereMaintenanceChecks_".Length..], "N", out _))
                throw new InvalidOperationException("Maintenance tests refuse a non-disposable database.");
        }
        GuardDatabase();
        MaintenanceFixtureAuthentication.BrowserFixtureEnabled = browserFixture;
        var browserDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var checks = 0;
        void Check(bool value, string label)
        {
            if (!value) throw new InvalidOperationException("FAILED: " + label);
            checks++; Console.WriteLine("PASS: " + label);
        }
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "UniSphere.sln"))) root = root.Parent;
        if (root == null) { root = new DirectoryInfo(Directory.GetCurrentDirectory()); while (root != null && !File.Exists(Path.Combine(root.FullName, "UniSphere.sln"))) root = root.Parent; }
        if (root == null) throw new InvalidOperationException("Run maintenance checks from the UniSphere repository.");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(UniSphere.Controllers.MaintenanceController).Assembly.GetName().Name,
            ContentRootPath = Path.Combine(root!.FullName, "UniSphere"), EnvironmentName = "Production"
        });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection.ConnectionString));
        builder.Services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        builder.Services.AddAuthentication("MaintenanceFixture").AddScheme<AuthenticationSchemeOptions, MaintenanceFixtureAuthentication>("MaintenanceFixture", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddUniSphereLocalization();
        builder.Services.AddScoped<CampusDirectory>();
        var blobs = new MaintenanceMemoryBlobs();
        builder.Services.AddSingleton<UniSphere.Services.Storage.IBlobStorageService>(blobs);
        builder.Services.AddScoped<MaintenancePhotoStorage>();
        builder.Services.AddScoped<MaintenanceReportSubmissionService>();
        builder.Services.AddControllersWithViews().AddDataAnnotationsLocalization(options =>
            options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UniSphere.SharedResource)));
        await using var app = builder.Build();
        app.UseStaticFiles();
        app.UseRouting(); app.UseRequestLocalization(); app.UseAuthentication(); app.UseAuthorization();
        if (browserFixture) { app.MapGet("/__fixture/{role}", (string role, HttpContext http) => { if (role is not ("Student" or "CampusAdmin")) return Results.NotFound(); http.Response.Cookies.Append("MaintenanceFixtureRole", role, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict }); return Results.Redirect(role == "CampusAdmin" ? "/Admin/Maintenance" : "/Maintenance"); }); app.MapPost("/__fixture/stop", () => { browserDone.TrySetResult(); return Results.Ok(); }); }
        app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.Urls.Add("http://127.0.0.1:0");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options;
        await using var db = new ApplicationDbContext(options);
        var databaseCreated = false;
        try
        {
            Check(!await db.Database.CanConnectAsync(), "Unique disposable database does not already exist");
            GuardDatabase();
            databaseCreated = await db.Database.EnsureCreatedAsync(); // No migration or application initializer is executed.
            Check(databaseCreated, "Disposable schema was created by this test run");
            await MaintenanceEnhancementChecks.VerifyMigrationUpgradeAsync(db, Check);
            Check(!db.Database.HasPendingModelChanges(), "Maintenance model matches generated migration snapshot");
            foreach (var id in new[] { "user-a", "user-b", "campus-manager", "super-manager", "lost-manager", "legacy-manager" })
                db.Users.Add(new ApplicationUser { Id=id, UserName=id, NormalizedUserName=id.ToUpperInvariant(), FullName="Fixture " + id, Email=id+"@example.test" });
            var building = new Building { Name="Maintenance fixture building", Code="MNT-FIXTURE" };
            var inactive = new Building { Name="Inactive fixture", Code="MNT-INACTIVE", IsActive=false };
            db.Buildings.AddRange(building, inactive); await db.SaveChangesAsync();
            var archived = new Building { Name="Archived fixture", Code="MNT-ARCHIVE", IsActive=false, ReferenceKey=CampusBuildingNormalizer.ArchivePrefix+building.Id };
            db.Buildings.Add(archived); await db.SaveChangesAsync();
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            HttpClient Client(string? id = null, string role = "Student")
            {
                var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false }) { BaseAddress=new Uri(address) };
                if(id != null) { client.DefaultRequestHeaders.Add("X-Maintenance-User",id); client.DefaultRequestHeaders.Add("X-Maintenance-Role",role); }
                return client;
            }
            using var anonymous = Client(); using var user = Client("user-a"); using var other = Client("user-b");
            using var admin = Client("campus-manager","CampusAdmin"); using var super = Client("super-manager","SuperAdmin");
            using var lost = Client("lost-manager","LostFoundAdmin"); using var legacy = Client("legacy-manager","Admin");
            async Task<string> Html(HttpClient client, string path)
            {
                using var response = await client.GetAsync(path);
                if(!response.IsSuccessStatusCode) throw new InvalidOperationException("GET failed: "+path+" ("+(int)response.StatusCode+")");
                return await response.Content.ReadAsStringAsync();
            }
            string Input(string html, string field) => WebUtility.HtmlDecode(Regex.Match(html,"name=\""+Regex.Escape(field)+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
            Dictionary<string,string> Fields(int? buildingId = null) => new()
            {
                ["BuildingId"]=(buildingId ?? building.Id).ToString(), ["Category"]="1",
                ["RoomNumber"]="Fixture room", ["Description"]="Maintenance integration fixture <script>unsafe()</script>"
            };
            async Task<HttpResponseMessage> Post(HttpClient client, string path, Dictionary<string,string> fields, string formPage, bool token = true)
            {
                if(token) fields["__RequestVerificationToken"] = Input(await Html(client,formPage),"__RequestVerificationToken");
                return await client.PostAsync(path,new FormUrlEncodedContent(fields));
            }
            async Task<MaintenanceReport> Report(int id)
            {
                db.ChangeTracker.Clear(); return await db.MaintenanceReports.AsNoTracking().SingleAsync(x=>x.Id==id);
            }
            foreach(var route in new[]{"/Maintenance","/Maintenance/Create","/Admin/Maintenance"})
            {
                using var denied = await anonymous.GetAsync(route); Check(denied.StatusCode==HttpStatusCode.Unauthorized,"Anonymous denied "+route);
            }
            using(var denied=await anonymous.PostAsync("/Maintenance/Create",new FormUrlEncodedContent(Fields())))
                Check(denied.StatusCode==HttpStatusCode.Unauthorized,"Anonymous cannot submit a report");
            var page = await Html(user,"/Maintenance/Create?buildingId="+archived.Id);
            Check(Regex.IsMatch(page,"value=\""+building.Id+"\"[^>]*selected") || Regex.IsMatch(page,"selected[^>]*value=\""+building.Id+"\""),"Archived building prefill resolves to canonical directory building");
            using(var denied=await Post(user,"/Maintenance/Create",Fields(),"/Maintenance/Create",false)) Check(denied.StatusCode==HttpStatusCode.BadRequest,"Create requires antiforgery");
            var valid=Fields(archived.Id);valid["ReporterUserId"]="user-b";valid["Status"]="2";valid["ResolvedAtUtc"]="2000-01-01";
            using(var saved=await Post(user,"/Maintenance/Create",valid,"/Maintenance/Create"))
                Check(saved.StatusCode==HttpStatusCode.Redirect,"Authenticated user submits a valid maintenance report");
            db.ChangeTracker.Clear(); var report=await db.MaintenanceReports.AsNoTracking().SingleAsync(); var reportId=report.Id;
            Check(report.ReporterUserId=="user-a" && report.Status==MaintenanceStatus.Pending && report.ResolvedAtUtc==null,"Reporter and initial status cannot be spoofed");
            Check(report.BuildingId==building.Id,"Stored building relationship uses canonical identity");
            var own=await Html(user,"/Maintenance/Details/"+reportId);
            Check(own.Contains("&lt;script&gt;")&&!own.Contains("<script>unsafe()"),"Description is HTML encoded");
            Check(!Regex.Match(own, "<dl class=\"maintenance-facts\">(.*?)</dl>", RegexOptions.Singleline).Value.Contains("user-a@example.test"),"Regular details do not render reporter-specific email fields");
            using(var denied=await other.GetAsync("/Maintenance/Details/"+reportId))Check(denied.StatusCode==HttpStatusCode.NotFound,"User B cannot view user A report");
            Check(!(await Html(other,"/Maintenance")).Contains("id=\"maintenance-"+reportId+"\""),"My Reports is ownership filtered");
            foreach(var invalid in new[]{("BuildingId","999999"),("BuildingId",inactive.Id.ToString()),("Category","99"),("Category",""),("Description",""),("Description","   "),("RoomNumber",new string('x',101))})
            {
                var fields=Fields();fields[invalid.Item1]=invalid.Item2;
                using var rejected=await Post(user,"/Maintenance/Create",fields,"/Maintenance/Create");
                Check(rejected.StatusCode==HttpStatusCode.OK && await db.MaintenanceReports.CountAsync()==1,"Server rejects invalid "+invalid.Item1);
            }
            foreach(var client in new[]{user,lost,legacy})
            {
                using var denied=await client.GetAsync("/Admin/Maintenance");Check(denied.StatusCode==HttpStatusCode.Forbidden,"Unrelated/legacy roles denied maintenance administration");
                using var blocked=await client.PostAsync("/Admin/Maintenance/UpdateStatus/"+reportId,new FormUrlEncodedContent(new Dictionary<string,string>{{"Status","2"}}));
                Check(blocked.StatusCode==HttpStatusCode.Forbidden,"Unauthorized role cannot update maintenance status");
            }
            using(var nonexistent=await user.PostAsync("/Maintenance/UpdateStatus/"+reportId,new FormUrlEncodedContent(new Dictionary<string,string>{{"Status","2"}})))
                Check(nonexistent.StatusCode==HttpStatusCode.NotFound,"Regular controller exposes no status update action");
            foreach(var client in new[]{admin,super})Check((await Html(client,"/Admin/Maintenance/Details/"+reportId)).Contains("user-a@example.test"),"Authorized Admin can view reporter details");
            var detailsUrl="/Admin/Maintenance/Details/"+reportId;
            var initialVersion=Input(await Html(admin,detailsUrl),"RowVersion");
            using(var blocked=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+reportId,new(){{"Status","2"},{"RowVersion",initialVersion}},detailsUrl,false))
                Check(blocked.StatusCode==HttpStatusCode.BadRequest,"Status update requires antiforgery");
            foreach(var invalid in new[]{"99",""})
            {
                using var rejected=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+reportId,new(){{"Status",invalid},{"RowVersion",initialVersion}},detailsUrl);
                Check(rejected.StatusCode==HttpStatusCode.OK && (await Report(reportId)).Status==MaintenanceStatus.Pending,"Invalid/missing status rejected");
            }
            async Task Update(string status)
            {
                var version=Input(await Html(admin,detailsUrl),"RowVersion");
                using var updated=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+reportId,new(){{"Status",status},{"RowVersion",version}},detailsUrl);
                Check(updated.StatusCode==HttpStatusCode.Redirect,"Authorized status update: "+status);
            }
            await Update("1"); Check((await Report(reportId)).UpdatedAtUtc.HasValue,"Status update records UTC update timestamp");
            await Update("2"); report=await Report(reportId);Check(report.ResolvedAtUtc.HasValue,"Resolving sets ResolvedAtUtc");
            var resolvedAt=report.ResolvedAtUtc;await Update("2");Check((await Report(reportId)).ResolvedAtUtc==resolvedAt,"Repeated resolved status preserves resolution time");
            using(var conflict=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+reportId,new(){{"Status","0"},{"RowVersion",initialVersion}},detailsUrl))
                Check(conflict.StatusCode==HttpStatusCode.Conflict && (await Report(reportId)).Status==MaintenanceStatus.Resolved,"Stale status form returns conflict without overwriting latest state");
            await Update("0");Check((await Report(reportId)).ResolvedAtUtc==null,"Reopening clears ResolvedAtUtc");
            Check((await Html(admin,"/Admin/Maintenance?status=0&category=1&search=integration")).Contains("id=\"maintenance-"+reportId+"\""),"Admin filters and search retain matching report");
            Check(!(await Html(admin,"/Admin/Maintenance?status=2")).Contains("id=\"maintenance-"+reportId+"\""),"Status filter excludes nonmatching report");
            using(var invalidFilter=await admin.GetAsync("/Admin/Maintenance?category=99"))Check(invalidFilter.StatusCode==HttpStatusCode.BadRequest,"Undefined filter enum rejected");
            foreach(var culture in new[]{"en","ar"})
            {
                user.DefaultRequestHeaders.AcceptLanguage.Clear();user.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
                admin.DefaultRequestHeaders.AcceptLanguage.Clear();admin.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
                foreach(var route in new[]{"/Maintenance","/Maintenance/Create", "/Maintenance/Details/"+reportId})
                {
                    var html=await Html(user,route);Check(html.Contains("dir=\""+(culture=="ar"?"rtl":"ltr")+"\""),culture+" regular page direction: "+route);
                    var key = route.Contains("Create") ? "Report an Issue" : route.Contains("Details") ? "Maintenance report #{0}" : "Maintenance Reports";
                    var resources = System.Xml.Linq.XDocument.Load(Path.Combine(root.FullName, "UniSphere", "Resources", culture == "ar" ? "SharedResource.ar.resx" : "SharedResource.resx"));
                    var expected = resources.Root!.Elements("data").Single(x => (string?)x.Attribute("name") == key).Element("value")!.Value;
                    Check(WebUtility.HtmlDecode(html).Contains(string.Format(expected, reportId)), culture + " localized maintenance text");
                    Check(!html.Contains("href=\"/Admin/Maintenance\""),"Regular navigation does not expose Admin maintenance links");
                }
                foreach(var route in new[]{"/Admin/Maintenance",detailsUrl})Check((await Html(admin,route)).Contains("dir=\""+(culture=="ar"?"rtl":"ltr")+"\""),culture+" Admin page direction");
            }
            Check(db.Model.FindEntityType(typeof(MaintenanceReport))!.GetForeignKeys().All(x=>x.DeleteBehavior==DeleteBehavior.Restrict),"Maintenance history uses restrictive user/building foreign keys");
            db.MaintenanceReports.Add(new MaintenanceReport{ReporterUserId="user-a",BuildingId=building.Id,Category=(MaintenanceCategory)99,Description="Invalid enum fixture",CreatedAtUtc=DateTime.UtcNow});
            try { await db.SaveChangesAsync();Check(false,"Database rejects invalid category"); }
            catch(DbUpdateException){db.ChangeTracker.Clear();Check(true,"Database enforces category constraint");}
            foreach (var invalid in new[] { (Status: (MaintenanceStatus)99, Resolved: (DateTime?)null), (Status: MaintenanceStatus.Resolved, Resolved: (DateTime?)null), (Status: MaintenanceStatus.Pending, Resolved: (DateTime?)DateTime.UtcNow) })
            {
                db.MaintenanceReports.Add(new MaintenanceReport { ReporterUserId="user-a", BuildingId=building.Id, Category=MaintenanceCategory.Other, Description="Invalid state fixture", Status=invalid.Status, ResolvedAtUtc=invalid.Resolved, CreatedAtUtc=DateTime.UtcNow });
                try { await db.SaveChangesAsync(); Check(false,"Database rejects invalid state"); }
                catch (DbUpdateException) { db.ChangeTracker.Clear(); Check(true,"Database enforces status/resolution constraint"); }
            }
            for (var number=0; number<25; number++) db.MaintenanceReports.Add(new MaintenanceReport { ReporterUserId="user-a", BuildingId=building.Id, Category=MaintenanceCategory.AirConditioning, Description="Pagination fixture", CreatedAtUtc=DateTime.UtcNow.AddMinutes(number+1) });
            await db.SaveChangesAsync();
            var firstPage = await Html(user,"/Maintenance"); var secondPage = await Html(user,"/Maintenance?page=2");
            var firstIds = Regex.Matches(firstPage,"id=\"maintenance-(\\d+)\"").Select(x=>x.Groups[1].Value).ToArray();
            var secondIds = Regex.Matches(secondPage,"id=\"maintenance-(\\d+)\"").Select(x=>x.Groups[1].Value).ToArray();
            Check(firstIds.Length==24 && secondIds.Length==2 && !firstIds.Intersect(secondIds).Any(),"Own report pagination has stable non-overlapping pages");
            var filteredPage = WebUtility.HtmlDecode(await Html(admin,"/Admin/Maintenance?status=0&category=1&search=Pagination"));
            var nextLink = Regex.Matches(filteredPage,"href=\"([^\"]+)\"").Select(x=>x.Groups[1].Value).Single(x=>x.Contains("page=2"));
            Check(nextLink.Contains("status=") && nextLink.Contains("category=") && nextLink.Contains("search=Pagination"),"Admin pagination preserves filters and search");
            using (var missingVersion=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+reportId,new(){{"Status","2"}},detailsUrl))
                Check(missingVersion.StatusCode==HttpStatusCode.OK && (await Report(reportId)).Status==MaintenanceStatus.Pending,"Missing concurrency version cannot change status");
            await MaintenanceEnhancementChecks.RunAsync(db, app.Services, user, other, admin, super, lost, anonymous, blobs, Check);
            await MaintenanceAdminChecks.RunAsync(db, app.Services, super, Check);
            Console.WriteLine($"All {checks} maintenance checks passed; disposable database will be deleted.");
            if (browserFixture) { Console.WriteLine("BROWSER FIXTURE READY: " + address + "/__fixture/Student"); await Task.WhenAny(browserDone.Task, Task.Delay(TimeSpan.FromMinutes(10))); }
        }
        finally
        {
            await app.StopAsync();
            if (databaseCreated) { GuardDatabase(); Check(await db.Database.EnsureDeletedAsync(), "Disposable maintenance database deleted"); }
        }
    }
}

internal sealed class MaintenanceFixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    public static bool BrowserFixtureEnabled { get; set; }
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var id=Request.Headers["X-Maintenance-User"].ToString();
        var role=Request.Headers["X-Maintenance-Role"].ToString();
        if (string.IsNullOrEmpty(id) && BrowserFixtureEnabled && Request.Cookies.TryGetValue("MaintenanceFixtureRole", out var fixtureRole)) { role=fixtureRole; id=fixtureRole=="CampusAdmin"?"campus-manager":fixtureRole=="Student"?"user-a":""; }
        if(string.IsNullOrEmpty(id))return Task.FromResult(AuthenticateResult.NoResult());
        var principal=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,id),new Claim(ClaimTypes.Name,id),new Claim(ClaimTypes.Role,role)},Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal,Scheme.Name)));
    }
}
