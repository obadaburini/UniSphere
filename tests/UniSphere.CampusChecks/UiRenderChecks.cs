using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UniSphere.Models;
using UniSphere.Models.Transportation;
using UniSphere.ViewModels.Campus;
using UniSphere.Services;

// Render the real compiled views with isolated sample models and role principals.
// This does not run controllers, authenticate users, or access the database.
internal static class UiRenderChecks
{
    public static async Task RunAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(UniSphere.Controllers.HomeController).Assembly.GetName().Name,
            ContentRootPath = System.IO.Path.GetFullPath("UniSphere")
        });
        builder.Logging.ClearProviders();
        builder.Services.AddUniSphereLocalization();
        builder.Services.AddControllersWithViews().AddDataAnnotationsLocalization(options =>
            options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UniSphere.SharedResource)));
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        await using var app = builder.Build();
        app.UseRequestLocalization();
        app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.MapGet("/ui-culture-check", (Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, HttpContext context) =>
            Results.Json(new { culture = System.Globalization.CultureInfo.CurrentUICulture.Name,
                token = antiforgery.GetAndStoreTokens(context).RequestToken }));
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        var output = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "unisphere-ui-render");
        Directory.CreateDirectory(output);
        var renderedFiles = new List<string>();
        var checks = 0;
        void Check(bool value, string label)
        {
            if (!value) throw new InvalidOperationException(label);
            Console.WriteLine("PASS: " + label);
            checks++;
        }
        async Task<string> Render(string role, string controller, string action, object? model = null, string area = "", string? artifact = null)
        {
            using var scope = app.Services.CreateScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Scheme = "http";
            http.Request.Host = new HostString("127.0.0.1", 5188);
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "ui-review-only"),
                new Claim(ClaimTypes.Name, "campus.community.member@example.test"),
                new Claim(ClaimTypes.Role, role)
            }, "UiRenderFixture"));
            if (role == "Anonymous") http.User = new ClaimsPrincipal(new ClaimsIdentity());
            var route = new RouteData();
            route.Values["controller"] = controller;
            route.Values["action"] = action;
            route.Values["area"] = area;
            http.Request.RouteValues = route.Values;
            http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(), "UI render fixture"));
            var context = new ActionContext(http, route, new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
            var engine = scope.ServiceProvider.GetRequiredService<ICompositeViewEngine>();
            var view = engine.GetView(null, (area == "" ? "/Views/" : "/Areas/" + area + "/Views/") + controller + "/" + action + ".cshtml", true);
            if (!view.Success) throw new InvalidOperationException(string.Join(",", view.SearchedLocations));
            await using var writer = new StringWriter();
            var data = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) { Model = model };
            data["Entrances"] = new List<UniSphere.Models.Campus.CampusEntrance>();
            data["EntranceNodes"] = new List<UniSphere.Models.Campus.CampusNode>();
            var temp = new TempDataDictionary(http, scope.ServiceProvider.GetRequiredService<ITempDataProvider>());
            await view.View.RenderAsync(new ViewContext(context, view.View, data, temp, writer, new HtmlHelperOptions()));
            var html = writer.ToString();
            // Saved artifacts use the existing preview for CSS, icons and Bootstrap.
            var fileName = (role == "SuperAdmin" ? "Admin" : role) + "-" + area + controller + "-" + (artifact ?? action) + ".html";
            if (System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en")
                await File.WriteAllTextAsync(System.IO.Path.Combine(output, fileName), html.Replace("<head>", "<head><base href=\"http://127.0.0.1:5188/\">"));
            renderedFiles.Add(fileName);
            await File.WriteAllTextAsync(System.IO.Path.Combine(output,
                System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName + "-" + fileName), html);
            Check(controller == "Account" && (action is "Login" or "Register") ? html.Contains("auth-workspace") && !html.Contains("site-header") : html.Contains("product-footer"), "Shared layout renders: " + role + "/" + controller + "/" + action);
            return html;
        }
        foreach (var role in new[] { "Student", "SuperAdmin", "Driver" })
        {
            var home = await Render(role, "Home", "Index");
            Check(home.Contains("account-menu") && home.Contains("action=\"/Account/Logout\"") && home.Contains("__RequestVerificationToken"), role + " account dropdown preserves POST logout and antiforgery");
            Check(home.Contains("admin-nav-link") == (role == "SuperAdmin"), role + " Admin navigation visibility");
            Check(!home.Contains("href=\"/Trips/MyTrips\""), role + " My Trips hidden while Transportation disabled");
            Check(!home.Contains("href=\"/Buses\"") && !home.Contains("href=\"/Trips\""), role + " Transportation links hidden");
        }
        var bus = new Bus { Id = 1, BusNumber = "U-01", PlateNumber = "Review vehicle", Capacity = 40 };
        var routeModel = new BusRoute { Id = 1, Name = "University Route", Description = "UI review sample" };
        var station = new Station { Id = 1, Name = "Main Gate" };
        var trip = new Trip { Id = 1, Bus = bus, BusRoute = routeModel, DriverProfile = new DriverProfile { ApplicationUser = new ApplicationUser { FullName = "Review Driver" } }, DepartureDateTime = DateTime.Today.AddHours(8), ExpectedArrivalDateTime = DateTime.Today.AddHours(9) };
        foreach (var role in new[] { "Student", "SuperAdmin" })
        {
            await Render(role, "Buses", "Index", new List<Bus> { bus });
            await Render(role, "BusRoutes", "Index", new List<BusRoute> { routeModel });
            await Render(role, "Stations", "Index", new List<Station> { station });
            await Render(role, "Trips", "Index", new List<Trip> { trip });
            foreach (var item in new (string Controller, object Model)[] { ("Buses", bus), ("BusRoutes", new UniSphere.ViewModels.Transportation.BusRouteDetailsViewModel { Route = routeModel }), ("Stations", station), ("Trips", trip) })
            {
                var html = await Render(role, item.Controller, "Details", item.Model);
                Check(html.Contains("page-back") && html.Contains("aria-current=\"page\""), item.Controller + " has explicit back navigation and breadcrumbs");
            }
        }
        var driverTrip = await Render("Driver", "Trips", "Details", trip);
        Check(driverTrip.Contains("href=\"/Trips/MyTrips\" class=\"back-link page-back\""), "Driver trip back link returns to My Trips");
        await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel(), "Admin");
        await Render("Student", "Campus", "Map");
        await Render("Student", "Campus", "Directory", Array.Empty<UniSphere.Services.CampusDestination>());
        await Render("Student", "Campus", "Reference");
        var campusBuilding=new UniSphere.Models.Campus.Building {Id=1,Name="Directory review",Code="A"};
        await Render("SuperAdmin","CampusDirectory","Index",campusBuilding,"Admin");
        await Render("SuperAdmin","CampusDelete","Confirm",new UniSphere.Services.CampusDeleteResult("Building",1,campusBuilding.Name,"Contains dependent faculties."),"Admin");
        await Render("Student", "Home", "LostFound");
        await Render("SuperAdmin", "Dashboard", "Index", new UniSphere.ViewModels.Admin.AdminDashboardViewModel(), "Admin");
        await Render("SuperAdmin", "Campus", "Index", new CampusManagementViewModel { Buildings = new[] { campusBuilding } }, "Admin");
        await Render("SuperAdmin", "Campus", "BuildingDetails", new BuildingDetailsViewModel { Building = campusBuilding }, "Admin");
        foreach (var role in new[] { "Student", "SuperAdmin" })
        {
            var mapHtml = await Render(role, "Campus", "Map");
            Check(mapHtml.Contains("id=\"campus-path-editor\"") == (role == "SuperAdmin"), role + " path editor role separation");
            Check(mapHtml.Contains("data-is-admin=\"" + (role == "SuperAdmin" ? "true" : "false") + "\""), role + " server-rendered map role");
            Check(mapHtml.Contains("Set Location Manually") && mapHtml.Contains("walking-route-distance") && mapHtml.Contains("walking-route-time"), role + " navigation controls and metrics");
            Check(!mapHtml.Contains(">Calculate Route<") && !mapHtml.Contains("Start Node"), role + " no calculate button or node selector");
        }
        await Render("Student", "Campus", "Building", new BuildingDetailsViewModel { Building = campusBuilding });
        await Render("Student", "Account", "Login", new UniSphere.ViewModels.Account.LoginViewModel());
        await Render("Student", "Account", "Register", new UniSphere.ViewModels.Account.RegisterViewModel());
        foreach (var positioned in new[] { false, true })
        {
            // In-memory view models only; these are never stored in the campus database.
            campusBuilding.Latitude = positioned ? 32.0592 : null;
            campusBuilding.Longitude = positioned ? 36.1565 : null;
            foreach (var (action, model) in new (string, object)[] {
                ("Directory", new[] { UniSphere.Services.CampusDirectory.FromBuilding(campusBuilding) }),
                ("Building", new BuildingDetailsViewModel { Building = campusBuilding }) })
            {
                var html = await Render("Student", "Campus", action, model);
                Check(!html.Contains("Google Maps directions") && !html.Contains("Open in Google Maps"), action + " coordinate-dependent actions: " + positioned);
                Check(html.Contains("Navigate on Campus"), action + " always offers internal navigation");
                Check(html.Contains("Navigate on Campus") && html.Contains("buildingId=1"), action + " retains internal map destination");
            }
        }
        var directoryBuildings = UniSphere.Services.CampusDirectory.References.Select((r,i) => new UniSphere.Models.Campus.Building { Id = i + 1, Code = r.Code, Name = r.Name }).ToArray();
        await Render("Student", "Campus", "Directory", UniSphere.Services.CampusDirectory.PhysicalDestinations(directoryBuildings));
        foreach (var culture in new[] { "en", "ar" })
        {
            System.Globalization.CultureInfo.CurrentCulture = new(culture);
            System.Globalization.CultureInfo.CurrentUICulture = new(culture);
            var localizer = app.Services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<UniSphere.SharedResource>>();
            Check(localizer["كلية الزرقاء التقنية المتوسطة"].Value == (culture == "ar" ? "كلية الزرقاء التقنية المتوسطة" : "Zarqa Technical Intermediate College"), culture + " technical college resource translation");
            var dashboardHtml = await Render("SuperAdmin", "Dashboard", "Index", new UniSphere.ViewModels.Admin.AdminDashboardViewModel { TotalBuildings = 7, ActiveBuildings = 6, UserCount = 321 }, "Admin");
            Check(dashboardHtml.Contains("/Campus/Map?manageRoutes=true#campus-path-editor"), culture + " Task 1 direct route editor link");
            foreach (var page in new[] { "Login", "Register" })
            {
                var auth = await Render("Anonymous", "Account", page, page == "Login" ? (object)new UniSphere.ViewModels.Account.LoginViewModel() : new UniSphere.ViewModels.Account.RegisterViewModel());
                var decodedAuth = System.Net.WebUtility.HtmlDecode(auth);
                Check(auth.Contains("id=\"theme-toggle\"") && auth.Contains("language-switch") && !auth.Contains("site-header") && !auth.Contains("navbar-expand"), culture + " standalone auth controls without global navbar");
                Check(auth.Contains("data-password-toggle=\"Password\"") && (page != "Register" || auth.Contains("data-password-toggle=\"ConfirmPassword\"")), culture + " Task 3 accessible password controls on " + page);
                Check(decodedAuth.Contains(localizer["One Smart Platform"].Value) && decodedAuth.Contains(localizer["Report lost or found items and recover your belongings."].Value), culture + " Task 5 balanced auth messaging on " + page);
                if (page == "Login") Check(decodedAuth.IndexOf(localizer["New student?"].Value, StringComparison.Ordinal) > decodedAuth.IndexOf("bi-box-arrow-in-right", StringComparison.Ordinal), culture + " Task 2 registration CTA follows Sign In");
                else Check(auth.Contains("name=\"StudentId\"") && !auth.Contains("name=\"Email\"") && decodedAuth.Contains("@edu.zu.jo"), culture + " Task 4 ID field and fixed suffix");
            }
            var home = await Render("Anonymous", "Home", "Index");
            Check(!home.Contains("href=\"#services\""), culture + " Task 7 hero scroll buttons removed");
            var reports = await Render("SuperAdmin", "LostAndFound", "Index", new List<UniSphere.Models.LostAndFound.LostAndFoundItem>(), "Admin");
            Check(reports.Contains("name=\"type\"") && reports.Contains("name=\"sort\"") && reports.Contains("value=\"cards\"") && reports.Contains("value=\"oldest\""), culture + " Task 9 server filter controls render");
            Check(dashboardHtml.Contains("admin-workspace") && dashboardHtml.Contains("admin.css") && dashboardHtml.Contains(">321</strong>") && dashboardHtml.Contains("/Admin/LostAndFound"), culture + " Admin dashboard uses actual model counts and existing management routes");
            var adminBuildings = UniSphere.Data.CampusPlaceSeeds.All.Select((p, i) => new UniSphere.Models.Campus.Building
            {
                Id = i + 100, Name = p.ArabicName, Code = p.Key, ReferenceKey = p.Key,
                Category = p.Category, Latitude = p.Latitude, Longitude = p.Longitude,
                Aliases = new List<UniSphere.Models.Campus.BuildingAlias> { new() { Name = "AliasRegression" } },
                Contents = new List<UniSphere.Models.Campus.BuildingContent> { new() { Name = "FacultyRegression" } }
            }).ToArray();
            var adminCampus = await Render("SuperAdmin", "Campus", "Index", new CampusManagementViewModel { Buildings = adminBuildings }, "Admin");
            Check(adminCampus.Contains("css/campus-directory.css") && adminCampus.Contains("directory-photo") &&
                adminCampus.Contains("building-code") && adminCampus.Contains("directory-card-actions"),
                culture + " Admin Campus cards reuse directory design and include image, code, and admin actions");
            Check(adminCampus.Contains("name=\"isActive\"") && adminCampus.Contains("name=\"__RequestVerificationToken\""),
                culture + " Admin Campus card activation action remains protected");
            var library = adminBuildings.Single(b => b.Category == "Library");
            library.IsActive = false;
            var detail = await Render("SuperAdmin", "Campus", "BuildingDetails", new BuildingDetailsViewModel { Building = library }, "Admin");
            Check(detail.Contains("data-satellite-only=\"true\"") && detail.Contains("campus-map-data"), culture + " inactive Admin detail retains satellite marker");
            var create = await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel(), "Admin");
            var edit = await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel { Id = library.Id, Name = library.Name, Code = library.Code, Category = library.Category, Latitude = library.Latitude, Longitude = library.Longitude, IsActive = false, ImagePath = "/favicon.ico" }, "Admin", "EditBuilding");
            foreach (var category in UniSphere.Models.Campus.CampusCategories.All)
                Check(create.Contains("value=\"" + category + "\"") && edit.Contains("value=\"" + category + "\""), culture + " dropdown supports " + category);
            Check(edit.Contains("selected=\"selected\" value=\"Library\"") || edit.Contains("value=\"Library\" selected=\"selected\""), culture + " Edit selects Library");
            Check(!edit.Contains("data-val-regex=\"The field Category"), culture + " no obsolete category regex");
            await Render("SuperAdmin", "CampusDirectory", "Index", campusBuilding, "Admin");
            foreach (var (controller, action, model) in new (string, string, object?)[] {
                ("Home", "Index", null),
                ("Campus", "Directory", CampusDirectory.PhysicalDestinations(directoryBuildings)),
                ("Campus", "Map", null),
                ("Account", "Login", new UniSphere.ViewModels.Account.LoginViewModel()),
                ("Account", "Register", new UniSphere.ViewModels.Account.RegisterViewModel()),
                ("LostAndFound", "Index", new List<UniSphere.ViewModels.LostAndFound.LostAndFoundSummary>()),
                ("LostAndFound", "Form", new UniSphere.ViewModels.LostAndFound.LostAndFoundForm { Id = 1 }) })
            {
                var html = await Render("Student", controller, action, model);
                var decoded = System.Net.WebUtility.HtmlDecode(html);
                Check(html.Contains($"lang=\"{culture}\"") && html.Contains($"dir=\"{(culture == "ar" ? "rtl" : "ltr")}\""), culture + " direction: " + controller + "/" + action);
                if (controller == "Campus" && action == "Map")
                {
                    var match = System.Text.RegularExpressions.Regex.Match(html, "<script id=\"campus-voice-translations\" type=\"application/json\">(.*?)</script>");
                    using var catalog = System.Text.Json.JsonDocument.Parse(match.Groups[1].Value);
                    Check(catalog.RootElement.GetProperty("ar").GetProperty("Turn right").GetString() == "انعطف يميناً"
                        && catalog.RootElement.GetProperty("en").GetProperty("Turn right").GetString() == "Turn right",
                        culture + " navigation includes both real speech catalogs");
                }
                Check(decoded.Contains(culture == "ar" ? "جامعة الزرقاء" : "Zarqa University"), culture + " real resource lookup: " + controller + "/" + action);
                Check(html.IndexOf("theme-init.js", StringComparison.Ordinal) < html.IndexOf("site.css", StringComparison.Ordinal), "Theme initialization precedes styles");
                if (controller == "LostAndFound" && action == "Form") Check(html.Contains("action=\"/LostAndFound/Edit/1\""), "Localized form preserves Edit route");
                if (controller == "Campus" && action == "Directory") Check(decoded.Contains(culture == "ar" ? "مبنى الفاروق" : "Al-Farouq Building"), culture + " building labels");
            }
        }
        System.Globalization.CultureInfo.CurrentCulture = new("en");
        System.Globalization.CultureInfo.CurrentUICulture = new("en");
        // Exercise cookie persistence, antiforgery and redirect validation through the real middleware/controller.
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new System.Net.CookieContainer() }) { BaseAddress = new Uri(app.Urls.First()) };
        var probe = System.Text.Json.JsonDocument.Parse(await client.GetStringAsync("/ui-culture-check"));
        var token = probe.RootElement.GetProperty("token").GetString()!;
        async Task<HttpResponseMessage> SetCulture(string culture, string returnUrl, bool withToken = true) => await client.PostAsync("/Culture/Set", new FormUrlEncodedContent(new Dictionary<string, string> {
            ["culture"] = culture, ["returnUrl"] = returnUrl, ["__RequestVerificationToken"] = withToken ? token : "" }));
        var switched = await SetCulture("ar", "/Campus/Map?buildingId=3&roomNumber=205");
        Check(switched.StatusCode == System.Net.HttpStatusCode.Redirect && switched.Headers.Location?.OriginalString == "/Campus/Map?buildingId=3&roomNumber=205", "Language switch retains destination and room query");
        Check((await client.GetStringAsync("/ui-culture-check")).Contains("\"ar\""), "Culture cookie persists across requests");
        Check((await SetCulture("fr", "/")).StatusCode == System.Net.HttpStatusCode.BadRequest, "Unsupported culture rejected");
        Check((await SetCulture("en", "https://example.com")).Headers.Location?.OriginalString == "/", "External redirect rejected");
        Check((await SetCulture("en", "/", false)).StatusCode == System.Net.HttpStatusCode.BadRequest, "Culture POST requires antiforgery token");
        await app.StopAsync();
        await File.WriteAllLinesAsync(System.IO.Path.Combine(output, "manifest.txt"), renderedFiles.Distinct());
        Console.WriteLine($"All {checks} Razor UI checks passed. Artifacts: {output}");
    }
}
