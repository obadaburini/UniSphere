using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.Services;
using UniSphere.ViewModels.LostAndFound;

if (args.FirstOrDefault(a=>a.StartsWith("--motion-gifs=",StringComparison.Ordinal)) is string gifs) { await FeatureMotionRecordings.ExportAsync(gifs.Split('=',2)[1]); return; }
var checks = 0;
void Check(bool value, string label)
{
    if (!value) throw new InvalidOperationException("FAILED: " + label);
    Console.WriteLine("PASS: " + label);
    checks++;
}

var siteImprovements = args.Contains("--site-improvements-browser");
var profileFeedback = args.Contains("--profile-feedback-only") || args.Contains("--profile-feedback-browser") || siteImprovements;
var motionBrowser = args.Contains("--motion-browser") || args.Contains("--profile-feedback-browser") || siteImprovements;
var browserDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var imageChecksOnly = args.Contains("--image-checks-only");
if (args.Contains("--provider-checks-only"))
{
    await ProviderChecks.Run(Check);
    Console.WriteLine($"All {checks} isolated OCR provider checks passed.");
    return;
}
if (args.Contains("--cleanup-claims-migration"))
{
    await CleanupClaimsMigrationChecks.RunAsync(Check);
    Console.WriteLine($"All {checks} isolated cleanup migration checks passed.");
    return;
}
var reviewOnly = args.Contains("--card-review-only");
await ImageStreamingChecks.Run(Check);
var uploaderDetailsOnly = args.Contains("--uploader-details-only");
if (!imageChecksOnly && !reviewOnly && !uploaderDetailsOnly) await ProviderChecks.Run(Check);
var databaseName = "UniSphereLostAndFoundChecks_" + Guid.NewGuid().ToString("N");
var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION")
    ?? "Server=(localdb)\\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True") { InitialCatalog = databaseName };
var root = Path.Combine(Path.GetTempPath(), databaseName);
Directory.CreateDirectory(Path.Combine(root, "wwwroot"));
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ApplicationName = typeof(UniSphere.Controllers.LostAndFoundController).Assembly.GetName().Name,
    ContentRootPath = root, WebRootPath = Path.Combine(root, "wwwroot"), EnvironmentName = "Production"
});
builder.Logging.ClearProviders();
var storageLogs = new StorageLogCapture();
builder.Logging.AddProvider(storageLogs);
builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews();
if (motionBrowser || profileFeedback) {
    builder.Services.AddScoped<CampusDirectory>(); builder.Services.AddScoped<SecurityOfficeNavigation>();
    builder.Services.AddScoped<CampusPathService>();
    builder.Services.AddScoped<MaintenancePhotoStorage>();
    builder.Services.AddScoped<MaintenanceReportSubmissionService>();
    builder.Services.AddSingleton<StudentEmailCooldown>();
    builder.Services.AddScoped<UniSphere.Services.Email.StudentAuthEmailService>();
    builder.Services.Configure<UniSphere.Services.Email.EmailOptions>(_=>{});
    builder.Services.Configure<UniSphere.Services.Email.SmtpOptions>(_=>{});
    builder.Services.AddScoped<UniSphere.Services.Email.IEmailSender, UniSphere.Services.Email.SmtpEmailSender>();
    builder.Services.AddSingleton(new MicrosoftUniversityOptions());
}
if(siteImprovements) { builder.Services.AddSingleton<UniSphere.Services.Email.IEmailSender, SiteFixtureEmailSender>(); builder.Services.AddSingleton<UniSphere.Services.Email.IEmailOtpGenerator, SiteFixtureOtpGenerator>(); }
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddAuthentication("Fixture").AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>("Fixture", _ => { });
builder.Services.AddAuthorization();
if(profileFeedback) {
    builder.Services.AddAuthentication(options=>options.DefaultScheme="ProfileTest")
        .AddPolicyScheme("ProfileTest",null,options=>options.ForwardDefaultSelector=context=>context.Request.Headers.ContainsKey("X-Fixture-Role")?"Fixture":IdentityConstants.ApplicationScheme).AddIdentityCookies();
    builder.Services.Configure<IdentityOptions>(options=>options.ClaimsIdentity.UserIdClaimType=ClaimTypes.NameIdentifier);
}
builder.Services.AddScoped<ProfilePhotoService>();
builder.Services.AddScoped<ImageCleanup>();
var testIdentity = builder.Services.AddIdentityCore<ApplicationUser>().AddRoles<Microsoft.AspNetCore.Identity.IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddSignInManager();
if(siteImprovements) testIdentity.AddDefaultTokenProviders();
builder.Services.AddScoped<ICampusImageStorage, CampusImageStorage>();
var failure = new SaveFailure();
var metrics = new QueryMetrics();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection.ConnectionString).AddInterceptors(failure, metrics));
var reader = new FixtureReader();
builder.Services.AddSingleton<IUniversityCardReader>(reader);
var blobs = new FixtureBlobStorage();
builder.Services.AddSingleton<UniSphere.Services.Storage.IBlobStorageService>(blobs);
builder.Services.AddScoped<ILostAndFoundImageStorage, LostAndFoundImageStorage>();
builder.Services.AddScoped<LostAndFoundWorkflow>();
await using var app = builder.Build();
app.UseStaticFiles();
if(motionBrowser) {
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath("UniSphere/wwwroot")) });
    app.MapPost("/__motion/stop",()=>{browserDone.TrySetResult();return Results.Ok();});
    app.MapPost("/__motion/attention", async (HttpContext context, ApplicationDbContext fixtureDb) => {
        try {
        var lost = context.Request.Query["lost"].ToString();
        var maintenance = context.Request.Query["maintenance"].ToString();
        if (lost is not ("0" or "1" or "many") || maintenance is not ("0" or "1")) return Results.BadRequest();
        var lostItems = await fixtureDb.LostAndFoundItems.OrderByDescending(item => item.Id).ToListAsync();
        var maintenanceReports = await fixtureDb.MaintenanceReports.OrderByDescending(report => report.Id).ToListAsync();
        foreach (var item in lostItems) item.Status = LostAndFoundStatus.Delivered;
        foreach (var report in maintenanceReports) { report.Status = UniSphere.Models.Maintenance.MaintenanceStatus.Resolved; report.ResolvedAtUtc = DateTime.UtcNow; }
        foreach (var item in lostItems.Take(lost == "many" ? 2 : lost == "1" ? 1 : 0)) item.Status = LostAndFoundStatus.Available;
        if (maintenance == "1" && maintenanceReports.Count > 0) { maintenanceReports[0].Status = UniSphere.Models.Maintenance.MaintenanceStatus.Pending; maintenanceReports[0].ResolvedAtUtc = null; }
        await fixtureDb.SaveChangesAsync();
        return Results.Ok();
        } catch (Exception exception) { Console.Error.WriteLine(exception); return Results.Problem(exception.Message); }
    });
}
app.UseRouting();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.Urls.Add("http://127.0.0.1:0");
await using var scope = app.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var storage = scope.ServiceProvider.GetRequiredService<ILostAndFoundImageStorage>();
try
{
    if (imageChecksOnly)
    {
        await PhotoFormatChecks.Run(storage, scope.ServiceProvider.GetRequiredService<ICampusImageStorage>(), Check);
        Console.WriteLine($"All {checks} image checks passed.");
        return;
    }
    if (reviewOnly || uploaderDetailsOnly) await db.Database.MigrateAsync();
    else await UploaderMigrationChecks.RunAsync(db, Check);
    await BlobStorageChecks.Run(storage, blobs, root, Check);
    Check(storageLogs.Entries.Any(x => x.Level == LogLevel.Error && x.Exception is Azure.RequestFailedException),
        "Upload failure logs the original Azure exception");
    blobs.FailDelete = true;
    await storage.DeleteAsync("blob/items/" + Guid.NewGuid().ToString("N") + ".jpg");
    blobs.FailDelete = false;
    Check(storageLogs.Entries.Any(x => x.Level == LogLevel.Warning && x.Message.Contains("RequestFailedException")),
        "Cleanup failure logs its exception without failing the workflow");
    Check(!db.Database.HasPendingModelChanges(), "EF model matches migration snapshot");
    db.Users.AddRange(new ApplicationUser { Id = "reporter", Email = "202301183@zu.edu.jo", FullName = "Uploader name", UserName = "reporter", NormalizedUserName = "REPORTER" },
        new ApplicationUser { Id = "other", Email = "202399999@zu.edu.jo", UserName = "other", NormalizedUserName = "OTHER" });
    await db.SaveChangesAsync();
    await app.StartAsync();
    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() })
    { BaseAddress = new Uri(app.Urls.Single()) };
    string role = "Student", user = "reporter";
    async Task<HttpResponseMessage> Send(string path, HttpContent? content = null, string? etag = null)
    {
        using var request = new HttpRequestMessage(content == null ? HttpMethod.Get : HttpMethod.Post, path) { Content = content };
        if (role.Length > 0) { request.Headers.Add("X-Fixture-Role", role); request.Headers.Add("X-Fixture-User", user); }
        if (etag != null) request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        return await client.SendAsync(request);
    }
    async Task<string> Html(string path)
    {
        using var response = await Send(path);
        Check(response.StatusCode == HttpStatusCode.OK, "GET " + path);
        return await response.Content.ReadAsStringAsync();
    }
    string Input(string html, string name)
    {
        var tag = Regex.Match(html, "<input[^>]*name=\"" + name + "\"[^>]*>").Value;
        return WebUtility.HtmlDecode(Regex.Match(tag, "value=\"([^\"]*)\"").Groups[1].Value);
    }
    if (uploaderDetailsOnly)
    {
        var office = new SecurityOffice { Name = "Details test office" };
        db.SecurityOffices.Add(office);
        await db.SaveChangesAsync();
        var detailsCard = new LostAndFoundItem
        {
            UserId = "reporter", StudentUniversityNumber = "999999999", SecurityOfficeId = office.Id,
            IsUniversityCard = true, CardOwnerName = "Card owner name", CardOwnerUniversityNumber = "202212345",
            CardOwnerMajor = "Computing", CardOwnerFaculty = "Technology", FoundLocation = "Library",
            ImagePath = "private/details-card.jpg", CreatedAt = DateTime.UtcNow
        };
        var ordinary = new LostAndFoundItem
        {
            UserId = "reporter", StudentUniversityNumber = "999999999", SecurityOfficeId = office.Id,
            FoundLocation = "Library", ImagePath = "/uploads/details-item.jpg", CreatedAt = DateTime.UtcNow
        };
        db.LostAndFoundItems.AddRange(detailsCard, ordinary);
        await db.SaveChangesAsync();
        role = "LostFoundAdmin"; user = "other";
        string SubmittedBy(string html) => Regex.Match(html,
            "<section[^>]*aria-labelledby=\"submitted-by-heading\"[^>]*>[\\s\\S]*?</section>").Value;
        foreach (var item in new[] { detailsCard, ordinary })
        {
            var html = await Html($"/Admin/LostAndFound/Details/{item.Id}");
            var uploader = SubmittedBy(html);
            Check(uploader.Contains("Submitted By") && uploader.Contains("Full name") && uploader.Contains("Uploader name")
                && uploader.Contains("Uploader Student Number") && uploader.Contains("202301183")
                && uploader.Contains("Student university email") && uploader.Contains("202301183@zu.edu.jo"), "Labeled uploader account details appear for " + (item.IsUniversityCard ? "cards" : "ordinary items"));
            Check(!html.Contains("999999999") && !uploader.Contains("202399999"), "Uploader number comes from uploader email, not stored report data or viewing admin");
            Check(!uploader.Contains("Card owner name") && !uploader.Contains("202212345")
                && Regex.Matches(html, "id=\"submitted-by-heading\"").Count == 1 && !Regex.IsMatch(html, "<h2[^>]*>Reported By</h2>"), "Uploader has one distinct section without OCR owner data");
            Check(uploader.Contains("admin-detail-facts") && uploader.Contains("dir=\"ltr\"") && html.Contains("admin-details-grid"), "Uploader uses existing responsive facts layout and email direction");
            if (item.IsUniversityCard)
            {
                Check(html.Contains("Card owner name") && html.Contains("Computing") && html.Contains("Technology"), "Card owner details remain intact");
                Check(html.Contains("https://teams.microsoft.com/l/chat/0/0?users=202212345%40zu.edu.jo")
                    && html.Contains("&amp;message=Hello%20Card%20owner%20name") && html.Contains("data-copy-message")
                    && !html.Contains("users=202301183"), "Teams contact and copy-message behavior still target the card owner");
            }
        }
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
        var arabic = await Html($"/Admin/LostAndFound/Details/{detailsCard.Id}");
        var arabicUploader = WebUtility.HtmlDecode(SubmittedBy(arabic));
        Check(arabic.Contains("dir=\"rtl\"") && arabicUploader.Contains("مقدّم البلاغ") && arabicUploader.Contains("الاسم الكامل")
            && arabicUploader.Contains("الرقم الجامعي لمقدّم البلاغ") && arabicUploader.Contains("البريد الجامعي للطالب"), "Uploader labels use Arabic localization");
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "12345678@zu.edu.jo"));
        var updated = SubmittedBy(await Html($"/Admin/LostAndFound/Details/{detailsCard.Id}"));
        Check(updated.Contains("12345678@zu.edu.jo") && updated.Contains(">12345678</span>") && !updated.Contains("202301183"), "Uploader number follows the current account email, including eight-digit numbers");
        await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, (string?)null));
        var missing = WebUtility.HtmlDecode(SubmittedBy(await Html($"/Admin/LostAndFound/Details/{detailsCard.Id}")));
        Check(missing.Contains("Uploader name") && missing.Contains("—") && !missing.Contains("Student university email")
            && !missing.Contains("999999999") && !missing.Contains("202212345"), "Missing email omits email row and never substitutes report or OCR identity");
        await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "invalid@zu.edu.jo"));
        var invalid = WebUtility.HtmlDecode(SubmittedBy(await Html($"/Admin/LostAndFound/Details/{detailsCard.Id}")));
        Check(invalid.Contains(">—</span>") && !invalid.Contains("999999999") && !invalid.Contains("202212345"), "Invalid account email cannot produce an OCR-derived uploader number");
        role = "Student";
        using (var denied = await Send($"/Admin/LostAndFound/Details/{detailsCard.Id}"))
            Check(denied.StatusCode == HttpStatusCode.Forbidden, "Admin Details retains existing access control");
        var studentDetails = await Html($"/LostAndFound/Details/{detailsCard.Id}");
        Check(!studentDetails.Contains("Uploader name") && !studentDetails.Contains("invalid@zu.edu.jo") && !studentDetails.Contains("submitted-by-heading"), "Uploader identity remains absent from student Details");
        Check(reader.Calls == 0, "Displaying uploader details never invokes OCR");
        Console.WriteLine($"All {checks} uploader Details checks passed.");
        return;
    }
    async Task<HttpResponseMessage> Post(string path, Dictionary<string, string> values, string page,
        byte[]? image = null, string filename = "card.png", bool antiforgery = true, bool autoReview = true)
    {
        var html = await Html(page);
        using var form = new MultipartFormDataContent();
        foreach (var pair in values) form.Add(new StringContent(pair.Value), pair.Key);
        if (antiforgery) form.Add(new StringContent(Input(html, "__RequestVerificationToken")), "__RequestVerificationToken");
        if (!values.ContainsKey("RowVersion") && html.Contains("name=\"RowVersion\"")) form.Add(new StringContent(Input(html, "RowVersion")), "RowVersion");
        if (image != null) form.Add(new ByteArrayContent(image), "Image", filename);
        if (image == null && html.Contains("name=\"CardOwnerName\"") && values.GetValueOrDefault("IsUniversityCard") == "True")
        {
            foreach (var field in new[] { "CardOwnerName", "CardOwnerUniversityNumber", "CardOwnerMajor", "CardOwnerFaculty" })
                if (!values.ContainsKey(field)) form.Add(new StringContent(Input(html, field)), field);
            form.Add(new StringContent("true"), "ConfirmOwner");
        }
        var response = await Send(path, form);
        if (autoReview && image != null && response.StatusCode == HttpStatusCode.Redirect
            && response.Headers.Location?.OriginalString.Contains("/Review") == true)
        {
            var review = await Html(response.Headers.Location.OriginalString);
            var draft = Input(review, "ReviewToken");
            if (!string.IsNullOrEmpty(draft))
            {
                Check(review.Contains("name=\"CardOwnerName\"") && review.Contains("Correct any OCR mistakes"), "OCR results appear as editable fields after upload");
                using var confirmation = new MultipartFormDataContent();
                foreach (var pair in values.Where(x => !x.Key.StartsWith("CardOwner") && x.Key != "RowVersion")) confirmation.Add(new StringContent(pair.Value), pair.Key);
                foreach (var field in new[] { "ReviewToken", "CardOwnerName", "CardOwnerUniversityNumber", "CardOwnerMajor", "CardOwnerFaculty", "RowVersion", "__RequestVerificationToken" })
                    confirmation.Add(new StringContent(Input(review, field)), field);
                confirmation.Add(new StringContent("true"), "ConfirmOwner");
                response.Dispose();
                return await Send(path, confirmation);
            }
        }
        return response;
    }
    using var fixtureImage = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(160, 100, SixLabors.ImageSharp.Color.LightBlue);
    using var fixtureBytes = new MemoryStream();
    await fixtureImage.SaveAsync(fixtureBytes, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
    var png = fixtureBytes.ToArray();
    if (args.Contains("--cleanup-races-only"))
    {
        await CleanupRaceChecks.RunAsync(db, storage, blobs, png, Check);
        Console.WriteLine($"All {checks} cleanup race checks passed.");
        return;
    }
    if (args.Contains("--cleanup-retries-only"))
    {
        await CleanupRetryChecks.RunAsync(db, storage, blobs, png, Check);
        Console.WriteLine($"All {checks} cleanup retry checks passed.");
        return;
    }
    if (args.Contains("--audit-data"))
    {
        await AuditDataChecks.RunAsync(db, storage, reader, metrics, png, scope.ServiceProvider, Check);
        await CleanupRetryChecks.RunAsync(db, storage, blobs, png, Check);
        Console.WriteLine($"All {checks} audit data/cleanup checks passed.");
        return;
    }
    if (!reviewOnly) await PhotoFormatChecks.Run(storage, scope.ServiceProvider.GetRequiredService<ICampusImageStorage>(), Check);
    int Files() => blobs.Count;
    async Task<List<LostAndFoundItem>> Items() { db.ChangeTracker.Clear(); return await db.LostAndFoundItems.AsNoTracking().ToListAsync(); }
    Dictionary<string, string> Fields(bool? card = false, string number = "202301183")
    {
        var values = new Dictionary<string, string> { ["FoundLocation"] = "Library", ["SecurityOfficeId"] = "1", ["StudentUniversityNumber"] = number };
        if (card != null) values["IsUniversityCard"] = card.Value.ToString();
        return values;
    }
    if(profileFeedback) {
        await ProfileFeedbackChecks.RunAsync(db,scope.ServiceProvider,client.BaseAddress!,png,blobs,Check);
        if(!motionBrowser){Console.WriteLine($"All {checks} profile feedback checks passed; disposable database will be removed.");return;}
    }
    if (args.Contains("--report-motion-only") || motionBrowser)
    {
        db.SecurityOffices.Add(new SecurityOffice { Name="Motion check office", IsActive=true, Latitude=32.06, Longitude=36.15 }); await db.SaveChangesAsync();
        client.DefaultRequestHeaders.Add("X-UniSphere-Report","1");
        var before=await db.LostAndFoundItems.CountAsync();
        using(var invalid=await Post("/LostAndFound/Create",Fields(null),"/LostAndFound/Create",png)) {
            var payload=System.Text.Json.JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
            Check(payload.RootElement.GetProperty("saved").GetBoolean()==false && payload.RootElement.TryGetProperty("errors",out _),"Invalid submission returns errors, never success");
        }
        Check(await db.LostAndFoundItems.CountAsync()==before,"Invalid enhanced submission writes no report");
        using(var denied=await Post("/LostAndFound/Create",Fields(false),"/LostAndFound/Create",png,antiforgery:false))
            Check(denied.StatusCode==HttpStatusCode.BadRequest,"Enhanced form still requires antiforgery");
        using(var saved=await Post("/LostAndFound/Create",Fields(false),"/LostAndFound/Create",png)) {
            var payload=System.Text.Json.JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
            var id=payload.RootElement.GetProperty("id").GetInt32();
            Check(payload.RootElement.GetProperty("saved").GetBoolean() && await db.LostAndFoundItems.AnyAsync(x=>x.Id==id && x.UserId==user),"Success is returned only for a persisted report owned by the caller");
            Check(payload.RootElement.GetProperty("redirectUrl").GetString()=="/LostAndFound?filter=mine","Enhanced success navigates to the caller's report list");
            var list=await Html("/LostAndFound?filter=mine");
            Check(list.Contains("data-created-report=\"true\"") && list.Contains("Report saved successfully."),"New report list carries a server-confirmed success marker");
            Check(!(await Html("/LostAndFound?filter=mine")).Contains("data-created-report=\"true\""),"Success marker is consumed once, not replayed on refresh");
        }
        Check(await db.LostAndFoundItems.CountAsync()==before+1,"One accepted POST creates one report");
        Console.WriteLine($"All {checks} report motion integration checks passed; disposable database will be removed.");
        if(motionBrowser) {
            var markerFile = Path.Combine(Path.GetTempPath(),"unisphere-campus-markers.json");
            if (File.Exists(markerFile)) {
            var imported=System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(markerFile));
            foreach(var marker in imported.RootElement.GetProperty("en").EnumerateArray()) {
                var codes=marker.GetProperty("code").GetString()!.Split(" / ");
                var building=new UniSphere.Models.Campus.Building { Name=marker.GetProperty("name").GetString()!, Code=codes[0], ReferenceKey=codes[0].StartsWith("zu-",StringComparison.OrdinalIgnoreCase)?codes[0].ToLowerInvariant():null, Category=marker.GetProperty("category").GetString()!, Latitude=marker.GetProperty("latitude").GetDouble(), Longitude=marker.GetProperty("longitude").GetDouble(), ImagePath=marker.GetProperty("imagePath").ValueKind==System.Text.Json.JsonValueKind.String?marker.GetProperty("imagePath").GetString():null };
                foreach(var code in codes.Skip(1))building.AdditionalCodes.Add(new(){Value=code});
                foreach(var college in marker.GetProperty("colleges").EnumerateArray()) building.Contents.Add(new(){Name=college.GetProperty("name").GetString()!,Type=UniSphere.Models.Campus.BuildingContentType.College});
                db.Buildings.Add(building);
            }
            } else db.Buildings.Add(new UniSphere.Models.Campus.Building { Name="Science Building", Code="SCI", Category="Academic", Latitude=32.06, Longitude=36.08 });
            await db.SaveChangesAsync();
            var manager=app.Services.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();
            foreach(var r in new[]{"SuperAdmin","CampusAdmin","LostFoundAdmin","MaintenanceAdmin","Student","Admin"})await manager.CreateAsync(new(r));
            var userManager=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
            var dashboardUser = (await userManager.FindByIdAsync("reporter"))!;
            await userManager.AddToRoleAsync(dashboardUser,"SuperAdmin");
            Check((await userManager.AddPasswordAsync(dashboardUser,"Dashboard123!")).Succeeded, "Dashboard fixture user can change password");
            db.LostAndFoundItems.Add(new LostAndFoundItem {
                UserId="reporter", StudentUniversityNumber="202301183", IsUniversityCard=true,
                CardOwnerName="Fixture card owner", CardOwnerUniversityNumber="202211111",
                FoundLocation="Library entrance", ImagePath="private/dashboard-card.jpg",
                CreatedAt=DateTime.UtcNow.AddMinutes(-2)
            });
            db.MaintenanceReports.Add(new UniSphere.Models.Maintenance.MaintenanceReport {
                ReporterUserId = "reporter", BuildingId = await db.Buildings.Select(x => x.Id).FirstAsync(),
                Category = UniSphere.Models.Maintenance.MaintenanceCategory.ElectricityLighting,
                Description = "Dashboard maintenance verification", CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            Console.WriteLine("MOTION BROWSER READY: "+app.Urls.Single());
            await Task.WhenAny(browserDone.Task,Task.Delay(TimeSpan.FromMinutes(15)));
        }
        return;
    }
    bool ReviewSubmit(string html, string expected)
    {
        // Inspect the owning form, submit semantics, and accessible text; icons/whitespace are incidental.
        var form = Regex.Matches(html, "<form\\b[^>]*>[\\s\\S]*?</form>", RegexOptions.IgnoreCase)
            .Cast<Match>().SingleOrDefault(x => x.Value.Contains("name=\"ReviewToken\""));
        if (form == null || !Regex.IsMatch(form.Value, "action=\"/LostAndFound/Create\"")) return false;
        return Regex.Matches(form.Value, "<button\\b([^>]*)>([\\s\\S]*?)</button>", RegexOptions.IgnoreCase).Cast<Match>()
            .Any(x => Regex.IsMatch(x.Groups[1].Value, "type=\"submit\"") && WebUtility.HtmlDecode(Regex.Replace(x.Groups[2].Value, "<[^>]+>", "")).Trim() == expected);
    }
    if (reviewOnly)
    {
        db.SecurityOffices.Add(new SecurityOffice { Name = "Review test office" });
        await db.SaveChangesAsync();
        var upload = await Html("/LostAndFound/Create");
        Check(!upload.Contains("name=\"CardOwner") && upload.Contains("data-camera-open") && upload.Contains("data-image-input"),
            "Upload page preserves camera and file input without editable OCR fields");
        using var staged = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png, autoReview: false);
        Check(staged.StatusCode == HttpStatusCode.Redirect && staged.Headers.Location!.OriginalString.StartsWith("/LostAndFound/Review"), "OCR redirects to a separate Review page");
        Check((await Items()).Count == 0 && Files() == 0, "Upload does not persist a report or permanent image before confirmation");
        var reviewUrl = staged.Headers.Location!.OriginalString;
        var review = await Html(reviewUrl);
        foreach (var field in new[] { "CardOwnerName", "CardOwnerUniversityNumber", "CardOwnerMajor", "CardOwnerFaculty" })
            Check(review.Contains("name=\"" + field + "\""), "Review exposes editable " + field);
        Check(!review.Contains("data-image-input") && !review.Contains("data-camera-open") && ReviewSubmit(review, "Submit"), "Review has submission without upload controls");
        Check(Input(review, "CardOwnerName") == "Owner name" && Input(review, "FoundLocation") == "Library"
            && review.Contains("202301183") && review.Contains("Uploader name") && review.Contains("202301183@zu.edu.jo"), "Redirect preserves OCR, report data, and account-derived uploader identity");
        Check(Input(await Html(reviewUrl), "ReviewToken") == Input(review, "ReviewToken") && reader.Calls == 1, "Refreshing review does not rerun OCR or consume its draft");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
        var arabicReview = await Html(reviewUrl);
        Check(arabicReview.Contains("dir=\"rtl\"") && ReviewSubmit(arabicReview, "إرسال"), "Review remains localized in Arabic");
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        var values = Fields(true, "tampered");
        values["ReviewToken"] = Input(review, "ReviewToken");
        values["CardOwnerName"] = "Corrected owner";
        values["CardOwnerUniversityNumber"] = "202212345";
        values["CardOwnerMajor"] = "Corrected major";
        values["CardOwnerFaculty"] = "";
        values["ConfirmOwner"] = "true";
        values["UserId"] = "other";
        user = "other";
        using (var denied = await Send(reviewUrl)) Check(denied.StatusCode == HttpStatusCode.Redirect, "Another uploader cannot open a draft");
        using (var denied = await Post("/LostAndFound/Create", values, "/LostAndFound/Create"))
            Check(denied.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0, "Another uploader cannot submit a stolen draft");
        user = "reporter";
        using (var denied = await Post("/LostAndFound/Create", values, reviewUrl, antiforgery: false))
            Check(denied.StatusCode == HttpStatusCode.BadRequest, "Review submission requires antiforgery");
        values["CardOwnerUniversityNumber"] = "123";
        using (var invalid = await Post("/LostAndFound/Create", values, reviewUrl))
        {
            var html = await invalid.Content.ReadAsStringAsync();
            Check(invalid.StatusCode == HttpStatusCode.OK && html.Contains("Review card owner information") && Input(html, "CardOwnerName") == "Corrected owner"
                && !html.Contains("data-image-input") && (await Items()).Count == 0, "Invalid owner data stays editable on Review without losing corrections");
        }
        values["CardOwnerUniversityNumber"] = "202212345";
        values["CardOwnerMajor"] = new string('x', 201);
        using (var invalid = await Post("/LostAndFound/Create", values, reviewUrl))
            Check(invalid.StatusCode == HttpStatusCode.OK && (await invalid.Content.ReadAsStringAsync()).Contains("Review card owner information"), "Model validation also returns Review");
        values["CardOwnerMajor"] = "Corrected major";
        values["ConfirmOwner"] = "false";
        using (var unconfirmed = await Post("/LostAndFound/Create", values, reviewUrl))
            Check(unconfirmed.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0, "Review requires explicit confirmation");
        values["ConfirmOwner"] = "true";
        using (var saved = await Post("/LostAndFound/Create", values, reviewUrl))
            Check(saved.StatusCode == HttpStatusCode.Redirect && saved.Headers.Location!.OriginalString.Contains("/Details/"), "Review submission saves and redirects to Details");
        var item = (await Items()).Single();
        Check(item.UserId == "reporter" && item.StudentUniversityNumber == "202301183" && item.CardOwnerName == "Corrected owner"
            && item.CardOwnerMajor == "Corrected major" && item.CardOwnerFaculty == null && item.ImagePath.StartsWith("blob/private/"), "Corrected card owner, optional Faculty, private image, and authoritative uploader are saved");
        using (var consumed = await Send(reviewUrl)) Check(consumed.StatusCode == HttpStatusCode.Redirect, "Consumed draft returns to upload");
        using (var replay = await Post("/LostAndFound/Create", values, "/LostAndFound/Create"))
            Check(replay.StatusCode == HttpStatusCode.OK && (await Items()).Count == 1, "Review token cannot save twice");
        var editUrl = $"/LostAndFound/Edit/{item.Id}";
        Check((await Html(editUrl)).Contains("name=\"CardOwnerName\""), "Existing cards open owner review for editing");
        Check(!(await Html(editUrl + "?upload=true")).Contains("name=\"CardOwner"), "Replacement upload page has no editable owner fields");
        using (var replacement = await Post(editUrl, Fields(true), editUrl + "?upload=true", png, autoReview: false))
        {
            Check(replacement.StatusCode == HttpStatusCode.Redirect && replacement.Headers.Location!.OriginalString.Contains("/Review"), "Replacement image also redirects to Review");
            var replacementUrl = replacement.Headers.Location!.OriginalString;
            var replacementReview = await Html(replacementUrl);
            var editValues = Fields(true);
            foreach (var field in new[] { "ReviewToken", "CardOwnerName", "CardOwnerUniversityNumber", "CardOwnerMajor", "CardOwnerFaculty", "RowVersion" })
                editValues[field] = Input(replacementReview, field);
            editValues["ConfirmOwner"] = "true";
            using var updated = await Post(editUrl, editValues, replacementUrl);
            Check(updated.StatusCode == HttpStatusCode.Redirect && (await Items()).Count == 1, "Replacement review updates the existing report");
        }
        using (var expired = await Send("/LostAndFound/Review?reviewToken=missing"))
            Check(expired.StatusCode == HttpStatusCode.Redirect && expired.Headers.Location!.OriginalString == "/LostAndFound/Create", "Expired draft returns to upload");
        role = "LostFoundAdmin"; user = "other";
        var adminEditUrl = $"/Admin/LostAndFound/Edit/{item.Id}";
        using (var replacement = await Post(adminEditUrl, Fields(true), adminEditUrl + "?upload=true", png, autoReview: false))
        {
            Check(replacement.StatusCode == HttpStatusCode.Redirect && replacement.Headers.Location!.OriginalString.Contains("/Admin/LostAndFound/Review"), "Admin replacement uses the same separate Review flow");
            var adminReviewUrl = replacement.Headers.Location!.OriginalString;
            var adminReview = await Html(adminReviewUrl);
            Check(adminReview.Contains("202301183@zu.edu.jo") && adminReview.Contains("Uploader name"), "Admin review retains the original uploader identity");
            var editValues = Fields(true);
            foreach (var field in new[] { "ReviewToken", "CardOwnerName", "CardOwnerUniversityNumber", "CardOwnerMajor", "CardOwnerFaculty", "RowVersion" })
                editValues[field] = Input(adminReview, field);
            editValues["ConfirmOwner"] = "true";
            using var updated = await Post(adminEditUrl, editValues, adminReviewUrl);
            Check(updated.StatusCode == HttpStatusCode.Redirect && (await Items()).Single().UserId == "reporter", "Admin review saves without changing uploader ownership");
            role = "Student";
            using var denied = await Send(adminReviewUrl);
            Check(denied.StatusCode == HttpStatusCode.Forbidden, "Admin Review retains existing authorization");
        }
        role = "Student"; user = "reporter";
        reader.Result = new(false);
        using (var failed = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png, autoReview: false))
            Check(failed.StatusCode == HttpStatusCode.OK && !(await failed.Content.ReadAsStringAsync()).Contains("name=\"CardOwner"), "Failed OCR stays on upload without editable owner fields");
        var calls = reader.Calls;
        using (var ordinary = await Post("/LostAndFound/Create", Fields(false), "/LostAndFound/Create", png))
            Check(ordinary.StatusCode == HttpStatusCode.Redirect && reader.Calls == calls, "Non-card upload still saves without OCR review");
        Console.WriteLine($"All {checks} card review checks passed.");
        return;
    }
    foreach (var email in new[] { "12345678@zu.edu.jo", "202301183@zu.edu.jo", " 12345678@ZU.EDU.JO " })
        Check(StudentEmail.Number(email) != null, "University email accepted and normalized");
    foreach (var email in new[] { "student@gmail.com", "abc@zu.edu.jo", "123abc@zu.edu.jo", "12345678@gmail.com", "123@zu.edu.jo.evil", "١٢٣@zu.edu.jo" })
        Check(StudentEmail.Number(email) == null, "Invalid university email rejected");
    Check(StudentEmail.Number("12345678@zu.edu.jo") == "12345678", "Student number extracted");
    var createHtml = await Html("/LostAndFound/Create");
    // Export the actual Razor form with local assets for repeatable headless browser checks.
    var browserDirectory = Path.GetFullPath("artifacts/lost-and-found-ui");
    Directory.CreateDirectory(browserDirectory);
    var assetRoot = new Uri(Path.GetFullPath("UniSphere/wwwroot") + Path.DirectorySeparatorChar).AbsoluteUri;
    var browserScript = new Uri(Path.GetFullPath("tests/UniSphere.LostAndFoundChecks/BrowserChecks.js")).AbsoluteUri;
    var browserHtml = Regex.Replace(createHtml, "(src|href)=\"/(css|js|lib)/", match => match.Groups[1].Value + "=\"" + assetRoot + match.Groups[2].Value + "/");
    browserHtml = browserHtml.Replace("</body>", $"<script src=\"{browserScript}\"></script></body>");
    await File.WriteAllTextAsync(Path.Combine(browserDirectory, "create.html"), browserHtml);
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
    var arabicCreate = await Html("/LostAndFound/Create");
    await File.WriteAllTextAsync(Path.Combine(browserDirectory, "create-ar.html"), Regex.Replace(arabicCreate, "(src|href)=\"/(css|js|lib)/", match => match.Groups[1].Value + "=\"" + assetRoot + match.Groups[2].Value + "/"));
    client.DefaultRequestHeaders.AcceptLanguage.Clear();
    var studentHome = await Html("/");
    Check(studentHome.Contains("href=\"/LostAndFound\"") && !studentHome.Contains("Coming Soon"), "Home activates student LostAndFound link");
    Check(!Regex.IsMatch(createHtml, "<input[^>]*type=\"radio\"[^>]*checked"), "Create has no preselected Yes/No");
    Check(!createHtml.Contains("name=\"StudentUniversityNumber\"") && createHtml.Contains("202301183"), "Uploader number is account-derived display only");
    Check(!createHtml.Contains("name=\"CardOwner"), "Create has no editable extracted owner fields");
    var reportForm = Regex.Match(createHtml, "<form[^>]*data-report-form[^>]*>[\\s\\S]*?</form>").Value;
    var firstField = Regex.Match(reportForm, "<input[^>]*name=\"(?!__RequestVerificationToken)([^\"]*)\"[^>]*>").Groups[1].Value;
    Check(firstField == "IsUniversityCard" && createHtml.IndexOf("Is this item a university ID card?", StringComparison.Ordinal)
        < createHtml.IndexOf("data-image-input", StringComparison.Ordinal), "University-card question is first Create field");
    Check(createHtml.Contains("multipart/form-data") && createHtml.Contains("type=\"file\"") && createHtml.Contains("name=\"Image\"")
        && createHtml.Contains("for=\"Image\"") && createHtml.Contains("aria-describedby=\"image-help image-filename\""), "Styled upload retains labeled native input and multipart submission");
    Check(createHtml.Contains("data-submit-spinner") && createHtml.Contains("data-processing-status")
        && createHtml.Contains("role=\"status\""), "Create provides accessible processing indicator");
    var roleManager = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole>>();
    foreach (var responsibility in new[] { "SuperAdmin", "CampusAdmin", "LostFoundAdmin", "Student", "Admin" })
        await roleManager.CreateAsync(new(responsibility));
    foreach (var responsibility in new[] { "SuperAdmin", "CampusAdmin", "LostFoundAdmin", "Student", "Admin" })
    {
        role = responsibility;
        foreach (var target in new[] { ("/Admin/Campus", responsibility is "SuperAdmin" or "CampusAdmin"),
            ("/Admin/LostAndFound", responsibility is "SuperAdmin" or "LostFoundAdmin"), ("/Admin/Users", responsibility == "SuperAdmin"),
            ("/Admin/Users/Create", responsibility == "SuperAdmin") })
        {
            using var response = await Send(target.Item1);
            Check(response.StatusCode == (target.Item2 ? HttpStatusCode.OK : HttpStatusCode.Forbidden), responsibility + " authorization: " + target.Item1);
        }
    }
    role = "SuperAdmin";
    var adminCreateHtml = await Html("/Admin/Users/Create");
    Check(adminCreateHtml.Contains("<h1>Create Admin</h1>") && adminCreateHtml.Contains("<form method=\"post\""),
        "SuperAdmin can open the Create Admin form directly");
    foreach (var field in new[] { "FullName", "Email", "Password", "Responsibility" })
        Check(adminCreateHtml.Contains("name=\"" + field + "\""), "Create Admin contains " + field);
    Check(adminCreateHtml.Contains("value=\"CampusAdmin\"") && adminCreateHtml.Contains("value=\"LostFoundAdmin\""), "Create Admin offers both supported responsibilities");
    await File.WriteAllTextAsync(Path.Combine(browserDirectory, "admin-create.html"), adminCreateHtml);
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
    await File.WriteAllTextAsync(Path.Combine(browserDirectory, "admin-create-ar.html"), await Html("/Admin/Users/Create"));
    client.DefaultRequestHeaders.AcceptLanguage.Clear();
    var adminFields = new Dictionary<string, string> { ["FullName"] = "Campus operator", ["Email"] = "campus@example.com", ["Password"] = Guid.NewGuid().ToString("N") + "aA1!", ["Responsibility"] = "SuperAdmin" };
    using (var response = await Post("/Admin/Users/Create", adminFields, "/Admin/Users/Create"))
        Check(response.StatusCode == HttpStatusCode.OK && !await db.Users.AnyAsync(x => x.Email == "campus@example.com"), "Admin creation rejects arbitrary or SuperAdmin role");
    adminFields["Responsibility"] = "CampusAdmin";
    using (var response = await Post("/Admin/Users/Create", adminFields, "/Admin/Users/Create"))
        Check(response.StatusCode == HttpStatusCode.Redirect, "SuperAdmin creates a scoped administrator");
    var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
    var campusAdmin = (await users.FindByEmailAsync("campus@example.com"))!;
    Check(await users.IsInRoleAsync(campusAdmin, "CampusAdmin") && campusAdmin.PasswordHash != adminFields["Password"], "Scoped role assigned and password hashed");
    var oldStamp = campusAdmin.SecurityStamp;
    using (var response = await Post("/Admin/Users/Update", new() { ["id"] = campusAdmin.Id, ["responsibility"] = "LostFoundAdmin", ["active"] = "false" }, "/Admin/Users"))
        Check(response.StatusCode == HttpStatusCode.Redirect, "SuperAdmin changes responsibility and deactivates administrator");
    db.ChangeTracker.Clear(); campusAdmin = (await users.FindByIdAsync(campusAdmin.Id))!;
    Check(await users.IsInRoleAsync(campusAdmin, "LostFoundAdmin") && !await users.IsInRoleAsync(campusAdmin, "CampusAdmin") && await users.IsLockedOutAsync(campusAdmin) && campusAdmin.SecurityStamp != oldStamp,
        "Responsibility replaced, account disabled and existing session stamp revoked");
    role = "SuperAdmin";
    Check((await Html("/")).Contains("href=\"/Admin/LostAndFound\""), "Home directs Admin to management");
    using (var response = await Post("/Admin/LostAndFound/AddOffice", new()
    {
        ["Name"] = "Main security", ["Latitude"] = "32.060526", ["Longitude"] = "36.156108"
    }, "/Admin/LostAndFound/Setup"))
        Check(response.StatusCode == HttpStatusCode.Redirect, "Admin adds security office");
    Check(await db.SecurityOffices.CountAsync() == 1, "Office saved in database");
    role = "Student";
    var studentTokenPage = "/LostAndFound/Create";
    foreach (var action in new[] { "AddOffice", "DeleteOffice/1", "Delete/1", "Delivered/1", "Edit/1" })
    {
        using var denied = await Post("/Admin/LostAndFound/" + action, new(), studentTokenPage);
        Check(denied.StatusCode == HttpStatusCode.Forbidden, "Student denied Admin POST " + action);
    }
    foreach (var route in new[] { "/Admin/LostAndFound", "/Admin/LostAndFound/Setup", "/Admin/LostAndFound/CardImage/1" })
    { using var response = await Send(route); Check(response.StatusCode == HttpStatusCode.Forbidden, "Student denied " + route); }
    using (var response = await Post("/LostAndFound/Create", Fields(null), "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0, "Missing Yes/No rejected");
    using (var response = await Post("/LostAndFound/Create", Fields(), "/LostAndFound/Create"))
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0, "Image required");
    using (var response = await Post("/LostAndFound/Create", Fields(), "/LostAndFound/Create", png, antiforgery: false))
        Check(response.StatusCode == HttpStatusCode.BadRequest, "Create requires antiforgery token");
    foreach (var invalid in new[] { (png, "card.svg"), (new byte[20], "card.png"), (new byte[5 * 1024 * 1024 + 1], "large.png") })
    {
        using var response = await Post("/LostAndFound/Create", Fields(), "/LostAndFound/Create", invalid.Item1, invalid.Item2);
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0 && Files() == 0, "Invalid upload rejected and not stored: " + invalid.Item2);
    }
    reader.Result = FixtureReader.Valid;
    using (var staged = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png, autoReview: false))
    {
        Check(staged.StatusCode == HttpStatusCode.Redirect && (await Items()).Count == 0 && Files() == 0, "OCR review redirects without saving a report or permanent image");
        var reviewHtml = await Html(staged.Headers.Location!.OriginalString);
        await File.WriteAllTextAsync(Path.Combine(browserDirectory, "review.html"), reviewHtml);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
        await File.WriteAllTextAsync(Path.Combine(browserDirectory, "review-ar.html"), await Html(staged.Headers.Location.OriginalString));
        client.DefaultRequestHeaders.AcceptLanguage.Clear();
        var reviewFields = Fields(true, "tampered");
        reviewFields["ReviewToken"] = Input(reviewHtml, "ReviewToken");
        reviewFields["CardOwnerName"] = "Corrected after OCR"; reviewFields["CardOwnerUniversityNumber"] = "202212345";
        reviewFields["CardOwnerMajor"] = "Computing"; reviewFields["ConfirmOwner"] = "true";
        user = "other";
        using (var denied = await Post("/LostAndFound/Create", reviewFields, "/LostAndFound/Create"))
            Check(denied.StatusCode == HttpStatusCode.OK && (await Items()).Count == 0, "Another uploader cannot use a stolen review token");
        user = "reporter";
        using (var saved = await Post("/LostAndFound/Create", reviewFields, "/LostAndFound/Create"))
        {
            if (saved.StatusCode != HttpStatusCode.Redirect) await File.WriteAllTextAsync("artifacts/review-failure.html", await saved.Content.ReadAsStringAsync());
            Check(saved.StatusCode == HttpStatusCode.Redirect, "Review confirmation saves corrected OCR fields");
        }
        var reviewedCard = (await Items()).Single();
        Check(reviewedCard.CardOwnerName == "Corrected after OCR" && reviewedCard.StudentUniversityNumber == "202301183", "Corrected owner remains separate from authoritative uploader");
        using (var replay = await Post("/LostAndFound/Create", reviewFields, "/LostAndFound/Create"))
            Check(replay.StatusCode == HttpStatusCode.OK && (await Items()).Count == 1, "Consumed review token cannot be replayed");
        using var removed = await Post($"/LostAndFound/Delete/{reviewedCard.Id}", new(), $"/LostAndFound/Details/{reviewedCard.Id}");
        Check(removed.StatusCode == HttpStatusCode.Redirect, "Review fixture removed through ownership-protected action");
    }
    await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "12345678@zu.edu.jo"));
    using (var eight = await Post("/LostAndFound/Create", Fields(false, "999999999"), "/LostAndFound/Create", png))
        Check(eight.StatusCode == HttpStatusCode.Redirect, "Eight-digit university email creates report");
    var eightReport = (await Items()).Single();
    Check(eightReport.StudentUniversityNumber == "12345678", "Authenticated eight-digit uploader overrides posted number");
    using (var removed = await Post($"/LostAndFound/Delete/{eightReport.Id}", new(), $"/LostAndFound/Details/{eightReport.Id}"))
        Check(removed.StatusCode == HttpStatusCode.Redirect, "Eight-digit report fixture removed");
    await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "202301183@zu.edu.jo"));
    var callsBeforeNormal = reader.Calls;
    var normal = Fields();
    var fullDescription = "Full description retained in Details: " + new string('x', 1200);
    normal["Description"] = fullDescription;
    normal["StudentUniversityNumber"] = "tampered"; normal["UserId"] = "other"; normal["Status"] = "Delivered"; normal["CreatedAt"] = "2000-01-01"; normal["CardOwnerName"] = "Injected owner";
    using (var response = await Post("/LostAndFound/Create", normal, "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.Redirect, "Create normal item");
    var normalItem = (await Items()).Single();
    Check(normalItem.StudentUniversityNumber == "202301183" && normalItem.UserId == "reporter" && normalItem.Status == LostAndFoundStatus.Available && normalItem.CreatedAt.Year == DateTime.UtcNow.Year, "Sensitive POST values ignored");
    Check(!normalItem.IsUniversityCard && normalItem.CardOwnerName == null && reader.Calls == callsBeforeNormal, "No saves false and bypasses OCR");
    string ordinaryEtag;
    using (var image = await Send($"/LostAndFound/Image/{normalItem.Id}"))
    {
        ordinaryEtag = image.Headers.ETag!.ToString();
        Check(image.StatusCode == HttpStatusCode.OK && image.Headers.CacheControl?.Private == true
            && image.Headers.CacheControl.NoCache && image.Headers.CacheControl.NoStore == false,
            "Ordinary blob image permits only private browser storage with mandatory revalidation");
    }
    var downloads = blobs.BodyDownloads;
    foreach (var validator in new[] { ordinaryEtag, "W/" + ordinaryEtag })
    {
        using var image = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: validator);
        Check(image.StatusCode == HttpStatusCode.NotModified && image.Headers.ETag?.ToString() == ordinaryEtag
            && image.Headers.CacheControl?.Private == true && image.Headers.CacheControl.NoCache
            && (await image.Content.ReadAsByteArrayAsync()).Length == 0 && blobs.BodyDownloads == downloads,
            "Matching ETag revalidates without downloading a blob body: " + validator);
    }
    foreach (var validator in new[] { "\"stale\"", "invalid", "*", ordinaryEtag + ", \"another\"" })
    {
        using var image = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: validator);
        Check(image.StatusCode == HttpStatusCode.OK, "Stale or unsupported validator safely returns image: " + validator);
    }
    var readsBeforeDenied = blobs.StreamReads;
    foreach (var deniedRole in new[] { "", "Driver", "CampusAdmin", "Admin" })
    {
        role = deniedRole;
        using var image = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: ordinaryEtag);
        Check(image.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, "Ordinary image denies unauthorized role: " + deniedRole);
    }
    Check(blobs.StreamReads == readsBeforeDenied, "Cached validators cannot bypass authorization or access blob storage");
    await db.LostAndFoundItems.Where(x => x.Id == normalItem.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, LostAndFoundStatus.Delivered));
    role = "Student";
    using (var image = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: ordinaryEtag))
        Check(image.StatusCode == HttpStatusCode.NotFound && blobs.StreamReads == readsBeforeDenied,
            "Delivered image rejects cached validator before reading blob");
    await db.LostAndFoundItems.Where(x => x.Id == normalItem.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, LostAndFoundStatus.Available));
    role = "Student"; user = "other";
    using (var image = await Send($"/LostAndFound/Image/{normalItem.Id}"))
        Check(image.StatusCode == HttpStatusCode.OK && image.Headers.CacheControl?.Private == true && image.Headers.CacheControl.NoCache, "Another student receives ordinary image with mandatory private revalidation");
    user = "reporter";
    role = "LostFoundAdmin";
    using (var image = await Send($"/Admin/LostAndFound/Image/{normalItem.Id}"))
        Check(image.StatusCode == HttpStatusCode.OK, "Lost and Found admin receives ordinary blob image");
    downloads = blobs.BodyDownloads;
    using (var image = await Send($"/Admin/LostAndFound/Image/{normalItem.Id}", etag: ordinaryEtag))
        Check(image.StatusCode == HttpStatusCode.NotModified && blobs.BodyDownloads == downloads
            && image.Headers.CacheControl?.Private == true && image.Headers.CacheControl.NoCache,
            "Admin ordinary endpoint revalidates without downloading blob body");
    role = "Student";
    var baseline = Files();
    foreach (var result in new[]
    {
        new UniversityCardReadResult(true, null, "202212345", "Computing", "Technology"),
        new UniversityCardReadResult(true, "Owner name", null, "Computing", "Technology"),
        new UniversityCardReadResult(true, "Owner name", "123", "Computing", "Technology"),
        new UniversityCardReadResult(true, "Owner name", "202212345", null, "Technology"),
        new UniversityCardReadResult(true, "Owner name", "202212345", "Computing", new string('x', 201)),
        new UniversityCardReadResult(false),
        new UniversityCardReadResult(true, "Owner name", "202301183", "Computing", "Technology")
    })
    {
        reader.Result = result;
        using var response = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png);
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Count == 1 && Files() == baseline, "Invalid/missing OCR field or same reporter rejected without files: " + result);
    }
    reader.Result = FixtureReader.Valid with { Faculty = null };
    using (var response = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.Redirect, "Card without Faculty saves through the existing upload and OCR flow");
    var optionalFacultyCard = (await Items()).Single(x => x.IsUniversityCard);
    using (var ocrImage = SixLabors.ImageSharp.Image.Load(reader.LastImage!))
        Check(reader.LastContentType == "image/jpeg" && ocrImage.Width == 160 && ocrImage.Height == 100, "Existing OCR receives full normalized upload dimensions without a boundary or crop requirement");
    Check(optionalFacultyCard.CardOwnerFaculty == null && optionalFacultyCard.ImagePath.StartsWith("blob/private/"), "Missing Faculty remains optional and photo remains private");
    using (var response = await Post($"/LostAndFound/Edit/{optionalFacultyCard.Id}", Fields(true), $"/LostAndFound/Edit/{optionalFacultyCard.Id}"))
        Check(response.StatusCode == HttpStatusCode.Redirect, "Card without Faculty can be edited without replacing its image");
    using (var response = await Post($"/LostAndFound/Delete/{optionalFacultyCard.Id}", new(), $"/LostAndFound/Details/{optionalFacultyCard.Id}"))
        Check(response.StatusCode == HttpStatusCode.Redirect && Files() == baseline, "Optional Faculty fixture cleaned through ownership-protected delete");
    reader.Throw = true;
    using (var response = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.OK && Files() == baseline, "OCR exception handled gracefully without files");
    reader.Throw = false; reader.Result = FixtureReader.Valid;
    var callsBeforeNonCard = reader.Calls;
    reader.Result = new(false);
    using (var response = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png))
        Check((await response.Content.ReadAsStringAsync()).Contains("does not appear to be a valid university ID card")
            && reader.Calls == callsBeforeNonCard + 1 && (await Items()).Count == 1 && Files() == baseline,
            "Non-card image reaches server reader and is rejected with clear message, no row or file");
    reader.Result = FixtureReader.Valid;
    var cardValues = Fields(true); cardValues["CardOwnerUniversityNumber"] = "999999999"; cardValues["CardOwnerMajor"] = "Injected major";
    using (var response = await Post("/LostAndFound/Create", cardValues, "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.Redirect, "Valid card creates report");
    var card = (await Items()).Single(x => x.IsUniversityCard);
    var duplicateFiles = Files();
    foreach (var uploader in new[] { "reporter", "other" })
    {
        user = uploader;
        using var duplicate = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png, autoReview:false);
        var duplicateSummary = Regex.Match(System.Net.WebUtility.HtmlDecode(await duplicate.Content.ReadAsStringAsync()), "<div[^>]*data-valmsg-summary=\"true\"[^>]*>[\\s\\S]*?</div>").Value;
        Check(duplicate.StatusCode == HttpStatusCode.OK && duplicateSummary.Contains(LostAndFoundWorkflow.DuplicateCard)
            && (await Items()).Count == 2 && Files() == duplicateFiles, "Duplicate card upload rejected before review/storage for uploader " + uploader);
    }
    user = "reporter";
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
    using (var duplicate = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png, autoReview:false))
    {
        var duplicateSummary = Regex.Match(System.Net.WebUtility.HtmlDecode(await duplicate.Content.ReadAsStringAsync()), "<div[^>]*data-valmsg-summary=\"true\"[^>]*>[\\s\\S]*?</div>").Value;
        Check(duplicateSummary.Contains("هذه البطاقة الجامعية مرفوعة مسبقًا"), "Duplicate card error is localized in Arabic");
    }
    client.DefaultRequestHeaders.AcceptLanguage.Clear();
    using (var denied = await Send($"/Admin/LostAndFound/CardImage/{card.Id}"))
        Check(denied.StatusCode == HttpStatusCode.Forbidden, "Student denied real existing private card image");
    var reviewed = Fields(true);
    reviewed["CardOwnerName"] = "Corrected owner"; reviewed["CardOwnerUniversityNumber"] = "202301183";
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", reviewed, $"/LostAndFound/Edit/{card.Id}"))
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Single(x => x.Id == card.Id).CardOwnerName == "Owner name", "Final reviewed owner equal to uploader is rejected server-side");
    foreach (var invalidNumber in new[] { "12345678", "1234567890", "abcdefghi", "202212345@zu.edu.jo" })
    {
        reviewed["CardOwnerUniversityNumber"] = invalidNumber;
        using var rejected = await Post($"/LostAndFound/Edit/{card.Id}", reviewed, $"/LostAndFound/Edit/{card.Id}");
        Check(rejected.StatusCode == HttpStatusCode.OK && (await Items()).Single(x => x.Id == card.Id).CardOwnerUniversityNumber == "202212345", "Reviewed owner requires nine numeric digits: " + invalidNumber);
    }
    reviewed["CardOwnerUniversityNumber"] = "202212345";
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", reviewed, $"/LostAndFound/Edit/{card.Id}"))
        Check(response.StatusCode == HttpStatusCode.Redirect && (await Items()).Single(x => x.Id == card.Id).CardOwnerName == "Corrected owner", "Corrected OCR name is saved with distinct uploader identity");
    reviewed["CardOwnerName"] = "Owner name";
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", reviewed, $"/LostAndFound/Edit/{card.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Reviewed owner restored");
    var checkedHtml = await Html($"/LostAndFound/Edit/{card.Id}");
    Check(Input(checkedHtml, "IsUniversityCard") == "True" && checkedHtml.Contains("name=\"CardOwnerName\""), "Card edit preserves card type on the separate Review page");
    var replacementHtml = await Html($"/LostAndFound/Edit/{card.Id}?upload=true");
    var yesTag = Regex.Match(replacementHtml, "<input[^>]*id=\"card-yes\"[^>]*>").Value;
    var noTag = Regex.Match(replacementHtml, "<input[^>]*id=\"card-no\"[^>]*>").Value;
    Check(yesTag.Contains("checked") && !noTag.Contains("checked"), "Replacement upload preselects saved Yes");
    var invalidOffice = Fields(true); invalidOffice["SecurityOfficeId"] = "99999";
    using (var response = await Post("/LostAndFound/Create", invalidOffice, "/LostAndFound/Create", png))
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Count == 2, "Invalid security office rejected");
    Check(card.StudentUniversityNumber == "202301183" && card.CardOwnerUniversityNumber == "202212345" && card.CardOwnerMajor == "Computing", "OCR stored separately; client owner fields ignored");
    Check(card.ImagePath.StartsWith("blob/private/") && Directory.GetFiles(Path.Combine(root, "wwwroot"), "*", SearchOption.AllDirectories).Length == 0, "Card stored outside public web root");
    foreach (var path in new[] { "/LostAndFound", $"/LostAndFound/Details/{card.Id}", $"/LostAndFound/Edit/{card.Id}" })
    {
        var html = await Html(path);
        Check(!html.Contains(card.ImagePath) && !html.Contains("CardImage") && (path.Contains("/Edit/") || !html.Contains("202212345")), "Student HTML protects image and allows owner review only on own edit: " + path);
        if (!path.Contains("/Edit/", StringComparison.Ordinal))
            foreach (var allowed in new[] { "Owner name", "Computing", "Technology" })
                Check(html.Contains(allowed), "Student displays permitted owner field " + allowed + ": " + path);
    }
    var studentList = await Html("/LostAndFound");
    Check(!studentList.Contains(fullDescription) && (await Html($"/LostAndFound/Details/{normalItem.Id}")).Contains(fullDescription), "Student list omits long description; Details retains it in full");
    role = "SuperAdmin";
    Check((await Html($"/Admin/LostAndFound/Details/{normalItem.Id}")).Contains(fullDescription), "Admin Details retains full long description");
    role = "Student";
    async Task ExportCardLayout(string html, string name)
    {
        var localHtml = Regex.Replace(html, "(src|href)=\"/(css|js|lib)/", match => match.Groups[1].Value + "=\"" + assetRoot + match.Groups[2].Value + "/");
        var cardScript = new Uri(Path.GetFullPath("tests/UniSphere.LostAndFoundChecks/CardLayoutChecks.js")).AbsoluteUri;
        await File.WriteAllTextAsync(Path.Combine(browserDirectory, name + ".html"), localHtml.Replace("</body>", $"<script src=\"{cardScript}\"></script></body>"));
    }
    await ExportCardLayout(studentList, "student-cards");
    Check(studentList.Contains("col-12 col-md-6 col-xl-4") && studentList.Contains("lf-card") && !studentList.Contains("<table"), "Student list uses responsive report cards");
    foreach (var action in new[] { "Details", "Edit", "Delete" })
        Check(studentList.Contains($"/LostAndFound/{action}/{card.Id}"), "Student card includes " + action);
    using (var response = await Send("/" + card.ImagePath)) Check(response.StatusCode == HttpStatusCode.NotFound, "Private storage key cannot be retrieved as static file");
    using (var response = await Send($"/LostAndFound/Image/{card.Id}"))
        Check(response.StatusCode == HttpStatusCode.NotFound, "Ordinary image endpoint never serves card photos");
    user = "other";
    var sharedList = await Html("/LostAndFound");
    Check(sharedList.Contains($"/LostAndFound/Details/{card.Id}") && sharedList.Contains($"/LostAndFound/Details/{normalItem.Id}"), "Second student sees both shared available items");
    Check(sharedList.IndexOf($"id=\"item-{card.Id}\"", StringComparison.Ordinal) < sharedList.IndexOf($"id=\"item-{normalItem.Id}\"", StringComparison.Ordinal), "Shared feed is newest first");
    await ExportCardLayout(sharedList, "shared-cards");
    foreach (var filter in new[] { "all", "mine", "cards", "other", "invalid" })
    {
        var html = await Html("/LostAndFound?filter=" + filter);
        Check(html.Contains($"/LostAndFound/Details/{card.Id}") == (filter is "all" or "cards" or "invalid"), "Card filter membership: " + filter);
        Check(html.Contains($"/LostAndFound/Details/{normalItem.Id}") == (filter is "all" or "other" or "invalid"), "Normal filter membership: " + filter);
        Check(!html.Contains("202301183") && !html.Contains("202212345") && !html.Contains(card.ImagePath), "Shared filter excludes private data: " + filter);
        Check(!html.Contains($"/LostAndFound/Edit/{card.Id}") && !html.Contains($"/LostAndFound/Delete/{normalItem.Id}"), "Shared filter omits other user's management actions: " + filter);
        Check(html.Contains("aria-current=\"page\""), "Selected filter is indicated: " + filter);
        if (filter == "mine") Check(html.Contains("You have not reported any available items yet."), "My Reports empty state");
    }
    foreach (var item in new[] { card, normalItem })
    {
        var html = await Html($"/LostAndFound/Details/{item.Id}");
        Check(!html.Contains($"/LostAndFound/Edit/{item.Id}") && !html.Contains($"/LostAndFound/Delete/{item.Id}"), "Shared Details has no management actions");
        Check(!html.Contains("202301183") && !html.Contains("202212345") && !html.Contains(card.ImagePath) && !html.Contains("CardImage"), "Shared Details excludes protected and reporter data");
        using var deniedEdit = await Send($"/LostAndFound/Edit/{item.Id}");
        Check(deniedEdit.StatusCode == HttpStatusCode.NotFound, "Second student cannot edit either item");
        using var deniedDelete = await Post($"/LostAndFound/Delete/{item.Id}", new(), "/LostAndFound/Create");
        Check(deniedDelete.StatusCode == HttpStatusCode.NotFound, "Second student cannot delete either item");
    }
    var projection = await UniSphere.Controllers.LostAndFoundController.StudentProjection(db.LostAndFoundItems, "other").ToListAsync();
    var serialized = System.Text.Json.JsonSerializer.Serialize(projection);
    Check(!serialized.Contains("202301183") && !serialized.Contains("202212345") && !serialized.Contains(card.ImagePath) && projection.All(x => !x.IsOwner), "Student view models exclude private data and compute ownership from UserId");
    foreach (var action in new[] { "Edit" })
    { using var response = await Send($"/LostAndFound/{action}/{card.Id}"); Check(response.StatusCode == HttpStatusCode.NotFound, "Other user cannot " + action); }
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", Fields(), "/LostAndFound/Create", png)) Check(response.StatusCode == HttpStatusCode.NotFound, "Other user cannot POST edit");
    using (var response = await Post($"/LostAndFound/Delete/{card.Id}", new(), "/LostAndFound/Create")) Check(response.StatusCode == HttpStatusCode.NotFound, "Other user cannot POST delete");
    user = "reporter";
    var myReports = await Html("/LostAndFound?filter=mine");
    foreach (var item in new[] { card, normalItem })
        foreach (var action in new[] { "Details", "Edit", "Delete" })
            Check(myReports.Contains($"/LostAndFound/{action}/{item.Id}"), "Owner My Reports includes item and " + action);
    var edit = Fields(true); edit["Description"] = "Updated report"; edit["StudentUniversityNumber"] = "999999999";
    var staleVersion = Input(await Html($"/LostAndFound/Edit/{card.Id}"), "RowVersion");
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", edit, $"/LostAndFound/Edit/{card.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Owner edits own card without replacing image");
    Check((await Items()).Single(x => x.Id == card.Id).StudentUniversityNumber == "202301183", "Edit cannot change reporter identity number");
    var staleEdit = Fields(true); staleEdit["RowVersion"] = staleVersion; staleEdit["Description"] = "Stale overwrite";
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", staleEdit, $"/LostAndFound/Edit/{card.Id}", png))
        Check(response.StatusCode == HttpStatusCode.OK && (await Items()).Single(x => x.Id == card.Id).Description == "Updated report", "Stale edit cannot overwrite current data");
    reader.Result = FixtureReader.Valid with { Major = "New major" };
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", Fields(true), $"/LostAndFound/Edit/{card.Id}", png)) Check(response.StatusCode == HttpStatusCode.Redirect, "Card replacement succeeds");
    Check(await storage.ReadPrivateAsync(card.ImagePath, default) == null && (await Items()).Single(x => x.Id == card.Id).CardOwnerMajor == "New major", "Replacement removes old private image and refreshes owner data");
    card = (await Items()).Single(x => x.Id == card.Id);
    reader.Result = new(false);
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", Fields(true), $"/LostAndFound/Edit/{card.Id}", png)) Check(response.StatusCode == HttpStatusCode.OK, "Failed OCR edit rejected");
    Check((await Items()).Single(x => x.Id == card.Id).ImagePath == card.ImagePath && Files() == baseline + 1, "Failed OCR edit preserves original file and data");
    reader.Result = FixtureReader.Valid;
    using (var response = await Post($"/LostAndFound/Edit/{normalItem.Id}", Fields(true), $"/LostAndFound/Edit/{normalItem.Id}")) Check(response.StatusCode == HttpStatusCode.OK, "Normal-to-card transition requires new image");
    reader.Result = FixtureReader.Valid with { UniversityNumber = "202212346" };
    using (var response = await Post($"/LostAndFound/Edit/{normalItem.Id}", Fields(true), $"/LostAndFound/Edit/{normalItem.Id}", png)) Check(response.StatusCode == HttpStatusCode.Redirect, "Normal-to-card transition extracts");
    using (var response = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: ordinaryEtag)) Check(response.StatusCode == HttpStatusCode.NotFound, "Normal-to-card rejects cached ordinary image validator");
    using (var response = await Post($"/LostAndFound/Edit/{normalItem.Id}", Fields(), $"/LostAndFound/Edit/{normalItem.Id}")) Check(response.StatusCode == HttpStatusCode.OK, "Card-to-normal cannot expose existing card photo");
    var converted = (await Items()).Single(x => x.Id == normalItem.Id);
    using (var response = await Post($"/LostAndFound/Edit/{normalItem.Id}", Fields(), $"/LostAndFound/Edit/{normalItem.Id}", png)) Check(response.StatusCode == HttpStatusCode.Redirect, "Card-to-normal with replacement succeeds");
    var cleared = (await Items()).Single(x => x.Id == normalItem.Id);
    using (var response = await Send($"/LostAndFound/Image/{normalItem.Id}", etag: ordinaryEtag))
        Check(response.StatusCode == HttpStatusCode.OK && response.Headers.ETag?.ToString() != ordinaryEtag,
            "Replacement image returns new body and validator at the same endpoint");
    Check(cleared.CardOwnerName == null && cleared.CardOwnerUniversityNumber == null && cleared.CardOwnerMajor == null && cleared.CardOwnerFaculty == null && await storage.ReadPrivateAsync(converted.ImagePath, default) == null, "Card-to-normal clears all owner fields and removes private photo");
    reader.Result = FixtureReader.Valid with { UniversityNumber = "202212347" };
    failure.Fail = true;
    using (var response = await Post("/LostAndFound/Create", Fields(true), "/LostAndFound/Create", png)) Check(response.StatusCode == HttpStatusCode.OK, "Database save failure handled");
    failure.Fail = false;
    Check((await Items()).Count == 2 && Files() == baseline + 1, "Database failure removes newly stored file");
    reader.Result = FixtureReader.Valid;
    failure.Fail = true;
    using (var response = await Post($"/LostAndFound/Edit/{card.Id}", Fields(true), $"/LostAndFound/Edit/{card.Id}", png))
        Check(response.StatusCode == HttpStatusCode.OK, "Database replacement failure handled");
    failure.Fail = false;
    Check((await Items()).Single(x => x.Id == card.Id).ImagePath == card.ImagePath
        && await storage.ReadPrivateAsync(card.ImagePath, default) != null && Files() == baseline + 1,
        "Database replacement failure keeps original image and removes replacement");
    var sentinel = Path.Combine(root, "sentinel.txt"); await File.WriteAllTextAsync(sentinel, "keep");
    await storage.DeleteAsync("private/../../sentinel.txt"); await storage.DeleteAsync(sentinel); await storage.DeleteAsync("/uploads/lost-and-found/../sentinel.txt");
    Check(File.Exists(sentinel), "Storage rejects traversal and absolute paths");
    File.Delete(sentinel);
    role = "SuperAdmin";
    foreach (var action in new[] { $"Delete/{card.Id}", $"Delivered/{card.Id}", "DeleteOffice/1", "AddOffice" })
    {
        using var response = await Send("/Admin/LostAndFound/" + action);
        Check(response.StatusCode == HttpStatusCode.MethodNotAllowed, "Admin mutation requires POST: " + action);
    }
    foreach (var action in new[] { "DeleteOffice/1", "AddOffice" })
    {
        using var response = await Post("/Admin/LostAndFound/" + action, new() { ["Name"] = "Rejected office" }, "/Admin/LostAndFound/Setup", antiforgery: false);
        Check(response.StatusCode == HttpStatusCode.BadRequest, "Office mutation requires antiforgery: " + action);
    }
    var adminHtml = await Html($"/Admin/LostAndFound/Details/{card.Id}");
    Check(adminHtml.Contains("data-copy-message") && adminHtml.Contains("Hello Owner name,") && adminHtml.Contains("&amp;message=Hello%20Owner%20name"), "Admin has real owner draft, encoded Teams message, and copy fallback");
    Check(adminHtml.Contains("202212345@zu.edu.jo") && adminHtml.Contains("https://teams.microsoft.com/l/chat/0/0?users=202212345%40zu.edu.jo"), "Admin sees owner email and encoded Teams action");
    Check(!adminHtml.Contains("mailto:") && !adminHtml.Contains("users=202301183"), "Teams replaces mailto and never uses the reporting student's number");
    Check(adminHtml.Contains("lf-detail-media") && adminHtml.Contains("lf-detail-image"), "Admin image uses bounded responsive presentation");
    await db.LostAndFoundItems.Where(x => x.Id == normalItem.Id).ExecuteUpdateAsync(setters => setters.SetProperty(x => x.CreatedAt, DateTime.UtcNow.AddMinutes(1)));
    var adminList = await Html("/Admin/LostAndFound");
    await ExportCardLayout(adminHtml, "admin-details");
    client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
    var adminArabic = await Html($"/Admin/LostAndFound/Details/{card.Id}");
    Check(System.Net.WebUtility.HtmlDecode(adminArabic).Contains("مرحباً Owner name،"), "Teams draft follows Arabic website language");
    await ExportCardLayout(adminArabic, "admin-details-ar");
    client.DefaultRequestHeaders.AcceptLanguage.Clear();
    var cardPosition = adminList.IndexOf($"id=\"item-{card.Id}\"");
    var normalPosition = adminList.IndexOf($"id=\"item-{normalItem.Id}\"");
    Check(cardPosition >= 0 && normalPosition >= 0 && normalPosition < cardPosition, "Default newest sort places the newer ordinary report before the older card");
    role = "Student";
    Check(!(await Html($"/LostAndFound/Details/{card.Id}")).Contains("202212345@zu.edu.jo"), "Generated university email is absent from student details");
    role = "SuperAdmin";
    Check(adminList.Contains("lf-card") && adminList.Contains("col-12 col-md-6 col-xl-4") && !adminList.Contains("<table"), "Admin list uses matching responsive cards, not a table");
    Check(!adminList.Contains("202212345"), "Admin list excludes card-owner university number");
    var detailedNormal = await Html($"/Admin/LostAndFound/Details/{normalItem.Id}");
    Check(detailedNormal.Contains("Description") && !adminList.Contains("lf-description"), "Admin description remains in Details, not list cards");
    await ExportCardLayout(adminList, "admin-cards");
    foreach (var value in new[] { "Owner name", "New major", "Technology", $"/Admin/LostAndFound/CardImage/{card.Id}", "202301183" })
        Check(adminList.Contains(value), "Admin list includes owner/reporter data and protected image: " + value);
    foreach (var action in new[] { "Details", "Edit", "Delivered", "Delete" })
        Check(adminList.Contains($"/Admin/LostAndFound/{action}/{card.Id}"), "Admin card includes " + action);
    foreach (var value in new[] { "Reported By", "Card Owner", "Owner name", "202212345", "New major", "Technology", "CardImage" })
        Check(adminHtml.Contains(value), "Admin sees " + value);
    using (var response = await Send($"/Admin/LostAndFound/CardImage/{card.Id}"))
        Check(response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == "image/jpeg" && (await response.Content.ReadAsByteArrayAsync()).SequenceEqual((await storage.ReadPrivateAsync((await Items()).Single(x => x.Id == card.Id).ImagePath, default))!) && response.Headers.CacheControl?.NoStore == true, "Admin receives normalized private image with no-store");
    using (var response = await Send($"/Admin/LostAndFound/CardImage/{card.Id}", etag: "*"))
        Check(response.StatusCode == HttpStatusCode.OK && response.Headers.CacheControl?.NoStore == true
            && response.Headers.ETag == null, "Card images ignore conditional caching and retain no-store");
    foreach (var search in new[] { card.Id.ToString(), "202301183", "202212345" })
        Check((await Html("/Admin/LostAndFound?search=" + search)).Contains($"/Admin/LostAndFound/Details/{card.Id}"), "Admin search matches " + search);
    var sql = UniSphere.Areas.Admin.Controllers.LostAndFoundController.Search(db.LostAndFoundItems, "202212345").ToQueryString();
    Check(sql.Contains("WHERE") && sql.Contains("StudentUniversityNumber") && sql.Contains("CardOwnerUniversityNumber"), "Search translated to SQL before materialization");
    using (var response = await Post($"/Admin/LostAndFound/Delivered/{card.Id}", new(), $"/Admin/LostAndFound/Details/{card.Id}", antiforgery: false)) Check(response.StatusCode == HttpStatusCode.BadRequest, "Delivery requires antiforgery");
    using (var response = await Post($"/Admin/LostAndFound/Delivered/{card.Id}", new(), $"/Admin/LostAndFound/Details/{card.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Admin marks Delivered");
    Check((await Items()).Single(x => x.Id == card.Id).Status == LostAndFoundStatus.Delivered, "Delivered report retained in database");
    role = "Student";
    Check(!(await Html("/LostAndFound")).Contains($"/LostAndFound/Details/{card.Id}"), "Delivered report disappears from active student list");
    foreach (var student in new[] { "reporter", "other" })
    {
        user = student;
        foreach (var filter in new[] { "all", "mine", "cards", "other" })
            Check(!(await Html("/LostAndFound?filter=" + filter)).Contains($"/LostAndFound/Details/{card.Id}"), "Delivered excluded for " + student + " filter " + filter);
        using var response = await Send($"/LostAndFound/Details/{card.Id}");
        Check(response.StatusCode == HttpStatusCode.NotFound, "Delivered Details hidden from students: " + student);
    }
    user = "reporter";
    using (var response = await Post($"/LostAndFound/Delete/{normalItem.Id}", new(), $"/LostAndFound/Details/{normalItem.Id}", antiforgery: false)) Check(response.StatusCode == HttpStatusCode.BadRequest, "Student delete requires antiforgery");
    using (var response = await Post($"/LostAndFound/Delete/{normalItem.Id}", new(), $"/LostAndFound/Details/{normalItem.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Student deletes own item");
    using (var response = await Send($"/LostAndFound/Image/{cleared.Id}")) Check(response.StatusCode == HttpStatusCode.NotFound, "Student delete cleans public image");
    role = "SuperAdmin";
    using (var response = await Post("/Admin/LostAndFound/DeleteOffice/1", new(), "/Admin/LostAndFound/Setup")) Check(response.StatusCode == HttpStatusCode.OK && (await response.Content.ReadAsStringAsync()).Contains("currently used"), "Delivered reference blocks office deletion");
    using (var response = await Post("/Admin/LostAndFound/DeleteOffice/99999", new(), "/Admin/LostAndFound/Setup")) Check(response.StatusCode == HttpStatusCode.NotFound, "Invalid office ID returns 404");
    using (var response = await Post($"/Admin/LostAndFound/Edit/{card.Id}", Fields(true), $"/Admin/LostAndFound/Edit/{card.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Admin edits another user's report");
    using (var response = await Post($"/Admin/LostAndFound/Delete/{card.Id}", new(), $"/Admin/LostAndFound/Details/{card.Id}")) Check(response.StatusCode == HttpStatusCode.Redirect, "Admin deletes any report");
    Check((await Items()).Count == 0 && Files() == 0, "Admin deletion cleans protected image");
    role = "Student";
    foreach (var empty in new[] { ("all", "No available found items yet."), ("mine", "You have not reported any available items yet."), ("cards", "No available university cards were found."), ("other", "No other available items were found.") })
        Check((await Html("/LostAndFound?filter=" + empty.Item1)).Contains(empty.Item2), "Filter empty state: " + empty.Item1);
    role = "SuperAdmin";
    using (var response = await Post("/Admin/LostAndFound/DeleteOffice/1", new(), "/Admin/LostAndFound/Setup")) Check(response.StatusCode == HttpStatusCode.Redirect && await db.SecurityOffices.CountAsync() == 0, "Unused office deleted");
    foreach (var deniedRole in new[] { "", "Driver" })
    {
        role = deniedRole;
        using var response = await Send("/LostAndFound");
        Check(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, "Anonymous/driver denied student reports");
    }
    var main = new ApplicationUser { UserName = "main@example.test", Email = "main@example.test", FullName = "Main admin" };
    Check((await users.CreateAsync(main)).Succeeded && (await users.AddToRoleAsync(main, "Admin")).Succeeded, "Legacy main administrator fixture created");
    await DbInitializer.InitializeAsync(app.Services, seedCampus: false);
    await DbInitializer.InitializeAsync(app.Services);
    db.ChangeTracker.Clear(); main = (await users.FindByIdAsync(main.Id))!;
    Check(!await users.IsInRoleAsync(main, "SuperAdmin") && main.Email == "main@example.test", "Normal initialization never promotes or renames an existing administrator");
    var historyOffice = new SecurityOffice
    {
        Name = "History office", IsActive = true, Latitude = 32.060526, Longitude = 36.156108
    };
    db.SecurityOffices.Add(historyOffice); await db.SaveChangesAsync();
    db.LostAndFoundItems.Add(new LostAndFoundItem { UserId = "reporter", StudentUniversityNumber = "202301183", IsUniversityCard = true,
        CardOwnerName = "Historical owner", CardOwnerUniversityNumber = "202212345", CardOwnerMajor = "Computing",
        SecurityOfficeId = historyOffice.Id, FoundLocation = "Library", ImagePath = "private/historical.jpg", CreatedAt = DateTime.UtcNow });
    await db.SaveChangesAsync();
    var stoppedForUnreviewedReference = false;
    try { await StudentAccountCleanup.RunAsync(app.Services, null); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("unreviewed user foreign key"))
    { stoppedForUnreviewedReference = true; }
    Check(stoppedForUnreviewedReference && await db.Users.AnyAsync(x => x.Id == "reporter") &&
          await db.LostAndFoundItems.AnyAsync(x => x.UserId == "reporter" && x.ImagePath == "private/historical.jpg"),
        "Cleanup refuses unreviewed maintenance references without changing account or report data");
    try { await StudentAccountCleanup.RunAsync(app.Services, "not-used"); throw new Exception("Cleanup apply unexpectedly allowed"); }
    catch (InvalidOperationException ex) { Check(ex.Message.Contains("read-only"), "Cleanup apply is disabled before accessing the database"); }
    db.ChangeTracker.Clear();
    var historical = await db.LostAndFoundItems.SingleAsync();
    Check(await db.Users.AnyAsync(x => x.Id == "reporter") && await db.Users.AnyAsync(x => x.Id == "other"), "Cleanup never deletes accounts");
    Check(historical.UserId == "reporter" && historical.StudentUniversityNumber == "202301183" && historical.CardOwnerUniversityNumber == "202212345", "Read-only cleanup preserves submissions and ownership");
    await DuplicateCardChecks.RunAsync(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options, storage, png, historyOffice.Id, Check);
    Console.WriteLine($"All {checks} LostAndFound checks passed.");
}
finally
{
    await app.StopAsync();
    // Only the unique database created by this process is eligible for removal.
    if (!imageChecksOnly && db.Database.GetDbConnection().Database == databaseName && databaseName.StartsWith("UniSphereLostAndFoundChecks_"))
        await db.Database.EnsureDeletedAsync();
    var resolvedRoot = Path.GetFullPath(root);
    if (Path.GetDirectoryName(resolvedRoot) == Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)
        && Path.GetFileName(resolvedRoot) == databaseName) Directory.Delete(resolvedRoot, true);
}

sealed class FixtureReader : IUniversityCardReader
{
    public static UniversityCardReadResult Valid => new(true, "Owner name", "202212345", "Computing", "Technology");
    public UniversityCardReadResult Result { get; set; } = Valid;
    public int Calls { get; private set; }
    public byte[]? LastImage { get; private set; }
    public string? LastContentType { get; private set; }
    public bool Throw { get; set; }
    public Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken token)
    { Calls++; LastImage = image; LastContentType = contentType; return Throw ? throw new HttpRequestException("fixture") : Task.FromResult(Result); }
}

sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["X-Fixture-Role"].ToString();
        if (role.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
        var user = Request.Headers["X-Fixture-User"].ToString();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, user), new Claim(ClaimTypes.Name, user), new Claim(ClaimTypes.Role, role) }, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}

sealed class SaveFailure : SaveChangesInterceptor
{
    public bool Fail { get; set; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        => Fail && eventData.Context!.ChangeTracker.Entries<LostAndFoundItem>().Any(x => x.State is EntityState.Added or EntityState.Modified) ? throw new DbUpdateException("Injected save failure") : base.SavingChangesAsync(eventData, result, cancellationToken);
}

sealed class SiteFixtureEmailSender : UniSphere.Services.Email.IEmailSender { public Task<bool> SendAsync(string recipient,string subject,string html,string plainText,CancellationToken cancellationToken=default) => Task.FromResult(true); }
sealed class SiteFixtureOtpGenerator : UniSphere.Services.Email.IEmailOtpGenerator { private int next=410000; public string Generate()=>Interlocked.Increment(ref next).ToString("D6",System.Globalization.CultureInfo.InvariantCulture); }
