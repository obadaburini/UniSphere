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

using UniSphere.ViewModels.Campus;
using UniSphere.Services;

// Render the real compiled views with isolated sample models and role principals.
// This does not run controllers, authenticate users, or access the database.
internal static class UiRenderChecks
{
    public static async Task RunAsync(bool homeOnly = false, bool profileOnly = false, bool campusSearchOnly = false, bool homeReferenceOnly = false, bool transportOnly = false, List<BusTrip>? transportTrips = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(UniSphere.Controllers.HomeController).Assembly.GetName().Name,
            ContentRootPath = System.IO.Path.GetFullPath("UniSphere")
        });
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>, HeaderFixtureUserManager>();
        builder.Services.AddSingleton(new UniSphere.Data.ApplicationDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<UniSphere.Data.ApplicationDbContext>().Options));
        builder.Services.AddUniSphereLocalization();
        builder.Services.AddSingleton(new MicrosoftUniversityOptions());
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
        async Task<string> Render(string role, string controller, string action, object? model = null, string area = "", string? artifact = null, string? verificationStudentId = null, bool deliveryFailed = false, string? returnUrl = null, string? invalidField = null, string? searchQuery = null, string? searchCategory = null, string? transportSection = null)
        {
            using var scope = app.Services.CreateScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Scheme = "http";
            http.Request.Host = new HostString("127.0.0.1", 5188);
            if (returnUrl != null) http.Request.QueryString = QueryString.Create("returnUrl", returnUrl);
            http.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "ui-review-only"),
                new Claim(ClaimTypes.Name, "campus.community.member@example.test"),
                new Claim(ClaimTypes.Role, role)
            }, "UiRenderFixture"));
            if (role == "Guest") http.Request.Headers.Cookie = "UniSphere.Guest=1";
            if (role is "Anonymous" or "Guest") http.User = new ClaimsPrincipal(new ClaimsIdentity());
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
            if (returnUrl != null) data["ReturnUrl"] = returnUrl;
            if (invalidField != null) data.ModelState.AddModelError(invalidField, "Required field.");
            if (verificationStudentId != null) {
                data["VerificationIdentifier"] = verificationStudentId;
                data.ModelState.AddModelError(string.Empty, scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<UniSphere.SharedResource>>()[action == "Login" ? "Your account has not been verified yet." : "An account already exists for this Student ID, but it has not been verified yet."].Value);
            }
            data["VerificationDeliveryFailed"] = deliveryFailed;
            data["ResetDeliveryFailed"] = deliveryFailed;
            if (controller == "Account" && action == "Profile") { data["CanChangePassword"] = true; data["CanChangeEmail"] = role == "Student"; }
            data["Entrances"] = new List<UniSphere.Models.Campus.CampusEntrance>();
            data["Page"] = 1;
            data["Search"] = searchQuery; data["Category"] = searchCategory;
            if (transportSection is not null) data["Section"] = transportSection;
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
            var standalone = controller == "Account" && action is "Login" or "Register" or "ForgotPassword" or "ResendVerification" or "ResetPassword" or "AuthNotice" or "VerifyEmail" or "VerifyResetCode" or "AccessDenied" or "GuestSignInRequired";
            Check(standalone ? html.Contains("auth-workspace") && !html.Contains("site-header") : html.Contains("site-header"), "Shared layout renders: " + role + "/" + controller + "/" + action);
            var expectedFooters = role == "Guest" || role == "Anonymous" && (standalone || controller is "Account" or "MicrosoftAccount") ? 0 : 1;
            Check(System.Text.RegularExpressions.Regex.Matches(html, "<footer class=\"site-footer home-footer\"").Count == expectedFooters, "Shared footer matches auth state: " + role + "/" + controller + "/" + action);
            return html;
        }
        if (transportOnly)
        {
            var bus = new Bus { Id = 1, Number = "U-01", Capacity = 45, DemoLatitude = 31.875, DemoLongitude = 36.008 };
            var route = new BusRoute { Id = 1, Arabic = "سحاب", English = "Sahab", PickupAr = "موقف سحاب",
                PickupEn = "Sahab stop", Latitude = 31.871, Longitude = 36.005, Area = TransportArea.Amman };
            route.Stops.Add(new BusStop { Id = 11, BusRouteId = route.Id, Sequence = 1, Arabic = "محطة إضافية",
                English = "Extra stop", Latitude = 31.88, Longitude = 36.01 });
            route.BusAssignments.Add(new BusRouteAssignment { Id = 1, BusRouteId = route.Id, BusId = bus.Id, Bus = bus });
            route.Departures.Add(new RouteDeparture { Id = 1, BusRouteId = route.Id,
                DepartureTime = new(7, 0), TargetLectureTime = new(8, 0) });
            var data = new TransportSchedule([bus], [route], [new BusTrip { Id = 1, Bus = bus, BusId = 1,
                BusRoute = route, BusRouteId = 1, Departure = new(7,10), Arrival = new(8,10) }]);
            var zarqa = new BusRoute { Id = 5, Arabic = "الزرقاء", English = "Zarqa", PickupAr = "موقف الزرقاء",
                PickupEn = "Zarqa stop", Latitude = 32.072, Longitude = 36.087, Area = TransportArea.Zarqa };
            var screenTrips = transportTrips ?? [new BusTrip { Id = 2, Bus = bus, BusId = 1,
                BusRoute = zarqa, BusRouteId = 5, Departure = new(6, 45), Arrival = new(7, 20) }, ..data.Trips];
            foreach (var culture in new[] { "ar", "en" })
            {
                System.Globalization.CultureInfo.CurrentCulture = new(culture);
                System.Globalization.CultureInfo.CurrentUICulture = new(culture);
                var home = await Render("Student", "Home", "Index");
                var card = home.Split("home-service-transport").Last().Split("</article>").First();
                Check(home.Contains("home-service-transport") && card.Contains("href=\"/Transportation\"") && home.Contains("transport-link"), "Transportation card and navigation " + culture);
                var guestHome = await Render("Guest", "Home", "Index");
                var guestCard = guestHome.Split("home-service-transport").Last().Split("</article>").First();
                Check(guestCard.Contains("href=\"/Transportation\"") && !guestCard.Contains("aria-haspopup"), "Guest home links directly to buses " + culture);
                var visitor = await Render("Guest", "Transportation", "Index",
                    new UniSphere.ViewModels.StudentTransportation(screenTrips.Select(t => t.BusRoute!).DistinctBy(r => r.Id).ToList(), screenTrips, []));
                Check(visitor.Contains("bus-login") && visitor.Contains("transport-link") && visitor.Contains("closest-bus") &&
                    !visitor.Contains("/Admin/Transportation"), "Guest read access and sign-in actions " + culture);
                var page = await Render("Student", "Transportation", "Index",
                    new UniSphere.ViewModels.StudentTransportation(screenTrips.Select(t => t.BusRoute!).DistinctBy(r => r.Id).ToList(), screenTrips, []));
                Check(page.Contains("bus-direction") && page.Contains("bus-data") && page.Contains("mobile-service-nav")
                    && page.Contains("nav-link active"), "Transportation controls and navigation " + culture);
                Check(page.Contains("07:10") && page.Contains("08:10") && page.Contains("31.871") &&
                    !page.Contains("/Admin/Transportation"), "Student timetable and coordinates " + culture);
                if (route.Stops.Count == 1)
                    route.Stops.Add(new BusStop { Id = 12, BusRouteId = 1, Sequence = 2, Arabic = "المكتبة", English = "Library", Latitude = 31.94, Longitude = 36.08 });
                var panel = await Render("TransportationAdmin", "Transportation", "Index", data, "Admin");
                Check(panel.Contains("transport-tabs") && panel.Contains("CreateRoute") && panel.Contains("EditRoute") &&
                    !panel.Contains("SaveBus") && !panel.Contains("SaveTrip") && panel.Contains("__RequestVerificationToken"), "Protected tabs and transport forms " + culture);
                Check(panel.Contains("route-search") && panel.Contains("<dd>3</dd>"),
                    "Dashboard counts the primary pickup exactly once " + culture);
                foreach (var section in new[] { "fleet", "stops", "trips" })
                {
                    var tab = await Render("TransportationAdmin", "Transportation", "Index", data, "Admin", artifact: section, transportSection: section);
                    var action = section switch { "fleet" => "SaveBus", "stops" => "SaveStop", _ => "SaveTrip" };
                    Check(tab.Contains(action) && tab.Contains("__RequestVerificationToken"), "Protected " + section + " tab " + culture);
                }
                route.Stops.RemoveAll(stop => stop.Id == 12);
                var editor = await Render("TransportationAdmin", "Transportation", "EditRoute", route, "Admin");
                var decodedEditor = System.Net.WebUtility.HtmlDecode(editor);
                Check(editor.Contains("route-pickup-map") && editor.Contains("SavePickupPoint") && editor.Contains("AddBusToRoute") &&
                    editor.Contains("SaveOperatingDays") && editor.Contains("SaveDeparture") && editor.Contains("__RequestVerificationToken"),
                    "Protected route editor, map and route-level schedule " + culture);
                Check(editor.Contains("primary-pickup-row") && decodedEditor.Contains(culture == "ar" ? "موقف سحاب" : "Sahab stop") &&
                    decodedEditor.Contains(culture == "ar" ? "محطة إضافية" : "Extra stop") &&
                    editor.Contains("routePickupEditor") && editor.Contains("31.871"),
                    "Primary pickup and additional stops render in the route editor " + culture);
                var localizedEditorTitle = culture == "ar" ? "إدارة المسار" : "Manage route";
                Check(System.Net.WebUtility.HtmlDecode(editor).Contains(localizedEditorTitle), "Localized route editor " + culture);
            }
            return;
        }
        if (homeReferenceOnly)
        {
            foreach(var culture in new[] { "ar", "en" })
            {
                System.Globalization.CultureInfo.CurrentCulture=new(culture);
                System.Globalization.CultureInfo.CurrentUICulture=new(culture);
                await Render("Student","Home","Index");
                await Render("Anonymous","Home","Index");
            }
            Console.WriteLine("Home reference views rendered in Arabic and English, signed in and signed out.");
            return;
        }
        if (campusSearchOnly)
        {
            var catalog=await CampusSearchChecks.RunAsync(output,Check);
            var searchText=app.Services.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<UniSphere.SharedResource>>();
            foreach(var culture in new[] { "ar", "en" })
            {
                System.Globalization.CultureInfo.CurrentCulture=new(culture);
                System.Globalization.CultureInfo.CurrentUICulture=new(culture);
                await Render("Student","Campus","Directory",catalog);
                await Render("Student","Campus","Directory",catalog.Where(b=>CampusSearch.Rank(b.SearchData,"صيد")>=0).ToList(),artifact:"DirectoryPartial",searchQuery:"صيد");
                var category=catalog.Single(b=>b.FacilityKey=="khwarizmi").Category;
                await Render("Student","Campus","Directory",catalog.Where(b=>b.Category==category).ToList(),artifact:"DirectoryCategory",searchCategory:category);
                await Render("Student","Campus","Map");
                await File.WriteAllTextAsync(Path.Combine(output,culture+"-campus-markers.json"),System.Text.Json.JsonSerializer.Serialize(catalog.Select(b=>b.Localize(searchText)),new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
            }
            Console.WriteLine("Campus search checked against current data; real Razor directory and navigation views rendered in both languages.");
            return;
        }
        if (profileOnly)
        {
            foreach (var culture in new[] { "ar", "en" })
            {
                System.Globalization.CultureInfo.CurrentCulture = new(culture);
                System.Globalization.CultureInfo.CurrentUICulture = new(culture);
                await Render("Student", "Account", "Profile", new UniSphere.ViewModels.Account.ProfileViewModel { FullName = "UniSphere Administrator", Email = "student@example.test", StudentId = "202300001" });
                await Render("Student", "Account", "ChangeEmail", new UniSphere.ViewModels.Account.ChangeEmailViewModel());
                await Render("Student", "Account", "ConfirmEmailChange", new UniSphere.ViewModels.Account.ConfirmEmailChangeViewModel { Email = "new@example.test", Token = "fixture-only" });
            }
            Console.WriteLine("Profile and email-change views rendered in Arabic and English.");
            return;
        }
        if (homeOnly)
        {
            foreach (var culture in new[] { "ar", "en" })
            foreach (var role in new[] { "Student", "SuperAdmin", "CampusAdmin", "LostFoundAdmin", "MaintenanceAdmin" })
            {
                System.Globalization.CultureInfo.CurrentCulture = new(culture);
                System.Globalization.CultureInfo.CurrentUICulture = new(culture);
                var home = await Render(role, "Home", "Index");
                Check(home.Contains("home-service-campus") && home.Contains("home-service-lost") && home.Contains("home-service-maintenance"), culture + "/" + role + " all services render");
                Check(home.Contains("href=\"/LostAndFound/Create\"") == (role is "Student" or "SuperAdmin"), culture + "/" + role + " student report creation permissions");
                Check(home.Contains(role is "SuperAdmin" or "LostFoundAdmin" ? "href=\"/Admin/LostAndFound\"" : "href=\"/LostAndFound\""), culture + "/" + role + " authorized lost and found destination");
                Check(home.Contains("primary-nav") && !home.Contains("nav-link dropdown-toggle"), culture + "/" + role + " independent campus header links");
                Check(home.Contains("href=\"/Campus/Directory\"") && home.Contains("href=\"/Campus/Map\"") && !home.Contains("href=\"#services\""), culture + "/" + role + " campus destinations remain without redundant services button");
                Check(home.Contains("home-footer") && home.Contains("href=\"/Home/Privacy\""), culture + "/" + role + " compact footer retains privacy");
                Check(!home.Contains("home-footer-more") && home.Contains("home-footer-link-grid"), culture + "/" + role + " quick links are visible without a disclosure menu");
                Check(System.Net.WebUtility.HtmlDecode(home).Contains(ProjectTeam.Supervisor), culture + "/" + role + " supervisor credit renders exactly");
                foreach (var member in ProjectTeam.Members)
                    Check(System.Net.WebUtility.HtmlDecode(home).Contains(member.Name) && home.Contains(member.StudentId), culture + "/" + role + " public credit preserves team member and university number");
            }
            await app.StopAsync();
            Console.WriteLine($"All {checks} focused home Razor checks passed.");
            return;
        }
        // Admin pages retain the public site header and expose one role-aware administration entry.
        foreach (var culture in new[] { "ar", "en" })
        {
            System.Globalization.CultureInfo.CurrentCulture = new(culture);
            System.Globalization.CultureInfo.CurrentUICulture = new(culture);
            foreach (var role in new[] { "CampusAdmin", "LostFoundAdmin", "MaintenanceAdmin" })
            {
                var controller = role == "CampusAdmin" ? "Campus" : role == "LostFoundAdmin" ? "LostAndFound" : "Maintenance";
                object model = role == "CampusAdmin" ? new UniSphere.ViewModels.Campus.CampusManagementViewModel() : role == "LostFoundAdmin" ? new List<UniSphere.Models.LostAndFound.LostAndFoundItem>() : new UniSphere.ViewModels.Maintenance.MaintenanceListViewModel();
                var html = await Render(role, controller, "Index", model, "Admin", artifact: "NavigationRole");
                var nav = System.Text.RegularExpressions.Regex.Match(html, "<ul[^>]*class=\"[^\"]*primary-nav[^\"]*\"[^>]*>.*?</ul>", System.Text.RegularExpressions.RegexOptions.Singleline).Value;
                Check(!html.Contains("workspace-bar") && html.Contains("header-section-divider"), culture + "/" + role + " one consistent site header");
                Check(nav.Contains("/Campus/Directory") && nav.Contains("/Campus/Map"), culture + "/" + role + " public campus services remain in header");
                Check(html.Contains("/Admin/" + controller), culture + "/" + role + " role-aware administration entry");
                Check(nav.Contains("/Admin/LostAndFound") == (role == "LostFoundAdmin"), culture + "/" + role + " authorized lost and found service destination");
                Check(nav.Contains("/Admin/Maintenance") == (role is "CampusAdmin" or "MaintenanceAdmin"), culture + "/" + role + " authorized maintenance service destination");
                Check(!nav.Contains("/Admin/Users"), culture + "/" + role + " superadmin account section hidden");
            }
        }
        foreach (var role in new[] { "Student", "SuperAdmin" })
        {
            var home = await Render(role, "Home", "Index");
            Check(home.Contains("account-menu") && home.Contains("href=\"/Account/Profile\"") && home.Contains("action=\"/Account/Logout\"") && home.Contains("__RequestVerificationToken"), role + " account dropdown exposes profile and preserves POST logout");
            Check(home.Contains("admin-nav-link") == (role == "SuperAdmin"), role + " Admin navigation visibility");
            Check(!home.Contains("href=\"/Trips/MyTrips\""), role + " My Trips absent after module removal");
            Check(!home.Contains("href=\"/Buses\"") && !home.Contains("href=\"/Trips\""), role + " Obsolete module links absent");
        }
        foreach (var culture in new[] { "ar", "en" })
        {
            System.Globalization.CultureInfo.CurrentCulture = new(culture);
            System.Globalization.CultureInfo.CurrentUICulture = new(culture);
            var createAdmin = await Render("SuperAdmin", "Users", "Create", new UniSphere.ViewModels.Admin.AdminUserForm(), "Admin");
            Check(createAdmin.Contains("value=\"MaintenanceAdmin\""), culture + " create administrator offers maintenance-only role");
            Check(System.Net.WebUtility.HtmlDecode(createAdmin).Contains(culture == "ar" ? "مسؤول الصيانة" : "Maintenance Administrator"), culture + " maintenance administrator responsibility is localized");
            var adminList = await Render("SuperAdmin", "Users", "Index", new List<UniSphere.ViewModels.Admin.AdminUserRow>
            {
                new("maintenance-review", "Maintenance review", "maintenance@example.test", "MaintenanceAdmin", true, false)
            }, "Admin", artifact: "MaintenanceOnly");
            Check(adminList.Contains("value=\"MaintenanceAdmin\" selected=\"selected\""), culture + " edit administrator preserves maintenance-only selection");
            var maintenanceHome = await Render("MaintenanceAdmin", "Home", "Index");
            Check(maintenanceHome.Contains("admin-nav-link") && maintenanceHome.Contains("href=\"/Admin/Maintenance\""), culture + " maintenance-only admin entry opens maintenance");
            Check(!maintenanceHome.Contains("href=\"/Admin/Campus\"") && !maintenanceHome.Contains("href=\"/Admin/LostAndFound\""), culture + " maintenance-only navigation hides unrelated admin destinations");
        }
        System.Globalization.CultureInfo.CurrentCulture = new("en");
        System.Globalization.CultureInfo.CurrentUICulture = new("en");
        await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel(), "Admin");
        await Render("Student", "Campus", "Map");
        await Render("Student", "Campus", "Directory", Array.Empty<UniSphere.Services.CampusDestination>());
        await Render("Student", "Campus", "Reference");
        var profile = await Render("Student", "Account", "Profile", new UniSphere.ViewModels.Account.ProfileViewModel
        {
            FullName = "Profile Student", StudentId = "202300001", Email = "student@example.test"
        });
        Check(profile.Contains("action=\"/Account/Profile\"") && profile.Contains("name=\"FullName\"") && profile.Contains("202300001") && profile.Contains("student@example.test"), "Profile renders editable name and read-only account identity");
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
            await Render("Student", "Home", "About");
            var privacy = await Render("Student", "Home", "Privacy");
            Check(System.Net.WebUtility.HtmlDecode(privacy).Contains(localizer["Privacy information"].Value), culture + " privacy heading uses the resource catalog");
            var errorPage = await Render("Student", "Shared", "Error", new UniSphere.Models.ErrorViewModel { RequestId = "review-reference" });
            Check(System.Net.WebUtility.HtmlDecode(errorPage).Contains(localizer["Something went wrong."].Value) && errorPage.Contains("review-reference"), culture + " error page localizes feedback and retains the request reference");
            await Render("Student", "Account", "ChangeEmail", new UniSphere.ViewModels.Account.ChangeEmailViewModel());
            await Render("Student", "Account", "ConfirmEmailChange", new UniSphere.ViewModels.Account.ConfirmEmailChangeViewModel());
            await Render("Student", "Maintenance", "Edit", new UniSphere.ViewModels.Maintenance.MaintenanceEditViewModel { Id=1, RowVersion=new byte[8] });
            var foundItem = new UniSphere.ViewModels.LostAndFound.LostAndFoundSummary(1, null, true, "Preview", "Campus", "Office", true, UniSphere.Models.LostAndFound.LostAndFoundStatus.Available, DateTime.UtcNow, "Owner", "Major", "Faculty", 1, "205", "Faculty", 32.059, 36.155);
            await Render("Student", "LostAndFound", "Details", foundItem);
            await Render("Student", "LostAndFound", "OfficeLocation", new UniSphere.ViewModels.LostAndFound.SecurityOfficeDetails(1,"Office","205","Faculty",32.059,36.155));
            await Render("Student", "LostAndFound", "Review", new UniSphere.ViewModels.LostAndFound.LostAndFoundForm { IsUniversityCard=true });
            await Render("SuperAdmin", "LostAndFound", "Details", new UniSphere.Models.LostAndFound.LostAndFoundItem {
                Id=1, User=new UniSphere.Models.ApplicationUser { FullName="Preview", Email="review@example.test", StudentId="202300001" },
                FoundLocation="Campus", SecurityOfficeId=1, SecurityOffice=new UniSphere.Models.LostAndFound.SecurityOffice { Id=1, Name="Office" },
                RowVersion=new byte[8], CreatedAt=DateTime.UtcNow }, "Admin");
            await Render("Student", "Maintenance", "Create", new UniSphere.ViewModels.Maintenance.MaintenanceCreateViewModel());
            await Render("Student", "Maintenance", "Index", new UniSphere.ViewModels.Maintenance.MaintenanceListViewModel());
            await Render("Student", "Maintenance", "Details", new UniSphere.ViewModels.Maintenance.MaintenanceDetailsViewModel { Id = 1, BuildingName = "Campus", Description = "Preview only", RowVersion = new byte[8] });
            await Render("SuperAdmin", "Maintenance", "Index", new UniSphere.ViewModels.Maintenance.MaintenanceListViewModel(), "Admin");
            await Render("SuperAdmin", "Maintenance", "Details", new UniSphere.ViewModels.Maintenance.MaintenanceAdminDetailsViewModel { RowVersion = new byte[8] }, "Admin");
            await Render("Student", "MaintenanceNotifications", "Index", new List<UniSphere.ViewModels.Maintenance.MaintenanceNotificationViewModel>());
            Check(localizer["كلية الزرقاء التقنية المتوسطة"].Value == (culture == "ar" ? "كلية الزرقاء التقنية المتوسطة" : "Zarqa Technical Intermediate College"), culture + " technical college resource translation");
            var dashboardHtml = await Render("SuperAdmin", "Dashboard", "Index", new UniSphere.ViewModels.Admin.AdminDashboardViewModel { TotalBuildings = 7, ActiveBuildings = 6 }, "Admin");
            Check(new[] { "/Admin/Campus", "/Admin/LostAndFound", "/Admin/Maintenance", "/Admin/Users" }.All(route => dashboardHtml.Contains("href=\"" + route + "\"")) && dashboardHtml.Contains("manageRoutes=true#campus-path-editor"), culture + " dashboard retains management and walking-path actions");
            foreach (var page in new[] { "Login", "Register" })
            {
                var auth = await Render("Anonymous", "Account", page, page == "Login" ? (object)new UniSphere.ViewModels.Account.LoginViewModel() : new UniSphere.ViewModels.Account.RegisterViewModel());
                var decodedAuth = System.Net.WebUtility.HtmlDecode(auth);
                Check(!decodedAuth.Contains("202301895") && !decodedAuth.Contains("admin@zu.edu.jo"), culture + " auth UI has no demo credentials");
                if(page == "Login") Check(decodedAuth.Contains(localizer["Enter your student ID or email"].Value), culture + " generic localized login placeholder");
                Check(auth.Contains("href=\"/Account/ResendVerification\"") && decodedAuth.Contains(localizer["Activate account"].Value) && decodedAuth.Contains(localizer["Already registered but not verified?"].Value), culture + " existing unverified account has an activation option on " + page);
                Check(auth.Contains("id=\"theme-toggle\"") && auth.Contains("language-switch") && !auth.Contains("site-header") && !auth.Contains("navbar-expand"), culture + " standalone auth controls without global navbar");
                Check(auth.Contains("data-password-toggle=\"Password\"") && (page != "Register" || auth.Contains("data-password-toggle=\"ConfirmPassword\"")), culture + " Task 3 accessible password controls on " + page);
                Check(auth.Contains("auth-brand") && !auth.Contains("account-benefits") && decodedAuth.Contains(localizer["Zarqa University"].Value), culture + " focused branded auth shell on " + page);
                Check(auth.Contains("data-auth-mode=\"" + page.ToLowerInvariant() + "\"") && auth.Contains("auth-switch-curtain") && auth.Contains("data-auth-switch"), culture + " direct auth URL renders correct switch mode and native links: " + page);
                var returnHtml = await Render("Anonymous", "Account", page, page == "Login" ? (object)new UniSphere.ViewModels.Account.LoginViewModel() : new UniSphere.ViewModels.Account.RegisterViewModel(), artifact: page + "Return", returnUrl: "/Campus/Map?buildingId=2&roomNumber=205");
                Check(returnHtml.Contains("returnUrl=%2FCampus%2FMap%3FbuildingId%3D2%26roomNumber%3D205") && returnHtml.Contains("__RequestVerificationToken"), culture + " auth form/switch links retain ReturnUrl and antiforgery: " + page);
                var invalidHtml = await Render("Anonymous", "Account", page, page == "Login" ? (object)new UniSphere.ViewModels.Account.LoginViewModel() : new UniSphere.ViewModels.Account.RegisterViewModel(), artifact: page + "Invalid", invalidField: page == "Login" ? "Identifier" : "StudentId");
                Check(invalidHtml.Contains("field-validation-error") && invalidHtml.Contains("Required field.") && invalidHtml.Contains("data-auth-mode=\"" + page.ToLowerInvariant() + "\""), culture + " invalid POST view keeps correct form and field errors: " + page);
                var blockedHtml = await Render("Anonymous", "Account", page, page == "Login" ? (object)new UniSphere.ViewModels.Account.LoginViewModel() : new UniSphere.ViewModels.Account.RegisterViewModel(), artifact: page + "Unverified", verificationStudentId: "202301895");
                var blockedText = System.Net.WebUtility.HtmlDecode(blockedHtml);
                Check(blockedHtml.Contains("class=\"mb-3 verification-recovery\"") && blockedHtml.Contains("/Account/ResendVerification?identifier=202301895") && blockedText.Contains(localizer["Activate account"].Value), culture + " unverified " + page + " has localized prefilled activation action");
                Check(blockedText.Contains(localizer[page == "Login" ? "Your account has not been verified yet." : "An account already exists for this Student ID, but it has not been verified yet."].Value) && (culture != "ar" || System.Text.RegularExpressions.Regex.IsMatch(blockedText, @"[\u0600-\u06ff]")), culture + " unverified " + page + " localized explanation renders");
                if (page == "Login") Check(auth.Contains("name=\"Identifier\"") && decodedAuth.Contains(localizer["Student ID or Email"].Value) && !auth.Contains("student-email-suffix"), culture + " login accepts StudentId or email");
                if (page == "Login")
                {
                    Check(System.Text.RegularExpressions.Regex.Matches(auth, "data-auth-switch").Count == 2 &&
                        auth.Contains("auth-mobile-switch") && auth.Contains("auth-welcome-switch") &&
                        auth.Contains("auth-welcome-ambient") && auth.Contains("auth-welcome-icon"),
                        culture + " login has registration links for mobile and desktop");
                    Check(auth.Contains("action=\"/Account/Guest\"") && decodedAuth.Contains(localizer["Continue as guest"].Value),
                        culture + " login offers localized guest entry");
                }
                else Check(auth.Contains("name=\"StudentId\"") && auth.Contains("name=\"Email\"") && !auth.Contains("student-email-suffix"), culture + " separate StudentId and email without suffix");
            }
            foreach (var (page, model) in new (string, object)[] {
                ("ForgotPassword", new UniSphere.ViewModels.Account.StudentEmailViewModel()),
                ("ResendVerification", new UniSphere.ViewModels.Account.StudentEmailViewModel()),
                ("ResetPassword", new UniSphere.ViewModels.Account.ResetPasswordViewModel { Identifier = "render@example.invalid", Grant = new string('A',64) }),
                ("AuthNotice", new UniSphere.ViewModels.Account.AuthNoticeViewModel("Check Your University Email", "Invalid or expired code. Request a new code.", true)) })
            {
                var recovery = await Render("Anonymous", "Account", page, model);
                if (page == "ForgotPassword") Check(!recovery.Contains("href=\"/Account/ResendVerification\"") && recovery.Contains("href=\"/Account/Login\""), culture + " forgot password offers only relevant navigation");
                if (culture == "ar") Check(localizer[page == "ForgotPassword" ? "Forgot your password?" : "Reset Password"].Value.Any(c => c >= '\u0600' && c <= '\u06ff') && !recovery.Contains("????"), "Arabic recovery resources contain real Arabic characters: " + page);
                Check(!recovery.Contains("site-header") && recovery.Contains("theme-toggle") && recovery.Contains("language-switch"), culture + " standalone recovery layout: " + page);
                Check(System.Net.WebUtility.HtmlDecode(recovery).Contains(localizer[page == "ForgotPassword" ? "Forgot your password?" : page == "AuthNotice" ? "Check Your University Email" : page == "ResetPassword" ? "Reset Password" : "Activate account"].Value), culture + " localized recovery heading: " + page);
                if (page is "ForgotPassword" or "ResendVerification") Check(recovery.Contains("name=\"Identifier\"") && recovery.Contains("__RequestVerificationToken"), culture + " identifier and antiforgery: " + page);
                if (page == "ResetPassword") Check(recovery.Contains("data-password-toggle=\"ConfirmPassword\"") && recovery.Contains("__RequestVerificationToken"), culture + " reset toggles and antiforgery");
            }
            foreach (var page in new[] { "VerifyEmail", "VerifyResetCode" })
            {
                var otp = await Render("Anonymous", "Account", page, new UniSphere.ViewModels.Account.EmailOtpViewModel { Identifier = "student@example.invalid" });
                Check(otp.Contains("autocomplete=\"one-time-code\"") && otp.Contains("inputmode=\"numeric\"") && otp.Contains("maxlength=\"6\"") && otp.Contains("pattern=\"[0-9]{6}\""), culture + " OTP supports six-digit paste and numeric keyboard: " + page);
                Check(otp.Contains("for=\"Code\"") && !otp.Contains("otp-field otp-enhanced"), culture + " OTP binding stays labelled and usable before JavaScript enhancement: " + page);
                Check(otp.Contains("data-val-regex-pattern=\"^[0-9]{6}$\"") && !otp.Contains("data-val-regex-pattern=\"\\A"), culture + " OTP regex is compatible with JavaScript validation: " + page);
                Check(otp.Contains("name=\"Identifier\"") && otp.Contains("__RequestVerificationToken") && !otp.Contains("student-email-suffix") && !otp.Contains("trycloudflare.com"), culture + " OTP forms protected and independent of public links: " + page);
                Check(System.Net.WebUtility.HtmlDecode(otp).Contains(localizer[page == "VerifyEmail" ? "Verify Your Email" : "Verify Reset Code"].Value), culture + " OTP title localized: " + page);
            }
            await Render("Anonymous", "Account", "AuthNotice", new UniSphere.ViewModels.Account.AuthNoticeViewModel("Password reset complete", "Your password has been reset successfully."), artifact: "ResetSuccess");
            await Render("Anonymous", "Account", "AccessDenied");
            var guestNotice = await Render("Anonymous", "Account", "GuestSignInRequired");
            Check(guestNotice.Contains("href=\"/Account/Login\"") && guestNotice.Contains("href=\"/Account/Register\"") &&
                System.Net.WebUtility.HtmlDecode(guestNotice).Contains(localizer["Sign-in required"].Value),
                culture + " guest notice offers localized sign-in and registration links");
            var failureHtml = await Render("Anonymous", "Account", "VerifyEmail", new UniSphere.ViewModels.Account.EmailOtpViewModel { Identifier = "student@example.invalid" }, artifact: "VerifyEmailDeliveryFailed", deliveryFailed: true);
            Check(System.Net.WebUtility.HtmlDecode(failureHtml).Contains(localizer["If the details match an eligible account, you will receive instructions to continue."].Value) && !failureHtml.Contains("alert-warning") && !failureHtml.Contains(">If an eligible account exists, a code was submitted"), culture + " OTP page renders localized neutral recovery guidance");
            var resetFailure = await Render("Anonymous", "Account", "VerifyResetCode", new UniSphere.ViewModels.Account.EmailOtpViewModel { Identifier = "student@example.invalid" }, deliveryFailed: true);
            Check(!resetFailure.Contains("alert-warning") && !resetFailure.Contains(">If an eligible account exists, a code was submitted"), culture + " Reset delivery failure does not claim success");
            var home = await Render("Anonymous", "Home", "Index");
            var hero = home[home.IndexOf("<section class=\"home-hero\"", StringComparison.Ordinal)..home.IndexOf("<section id=\"services\"", StringComparison.Ordinal)];
            Check(!hero.Contains("home-explore") && hero.Contains("welcome-heading") && hero.Contains("/images/campus/zarqa-university-gate.jpg"), culture + " reference hero uses original campus image without redundant CTA");
            Check(home.Contains("home-service-campus") && home.Contains("home-service-lost") && home.Contains("home-service-maintenance"), culture + " all three university services render");
            Check(home.Contains("href=\"/Maintenance/Create\"") && home.Contains("href=\"/Maintenance\""), culture + " maintenance links retain real controller routes");
            var reports = await Render("SuperAdmin", "LostAndFound", "Index", new List<UniSphere.Models.LostAndFound.LostAndFoundItem>(), "Admin");
            Check(reports.Contains("name=\"type\"") && reports.Contains("name=\"sort\"") && reports.Contains("value=\"cards\"") && reports.Contains("value=\"oldest\""), culture + " Task 9 server filter controls render");
            Check(dashboardHtml.Contains("admin-workspace") && dashboardHtml.Contains("admin.css") && dashboardHtml.Contains("dashboard-v2") && dashboardHtml.Contains(">6</strong>") && dashboardHtml.Contains("dashboard-statistics") && dashboardHtml.Contains("/Admin/LostAndFound"), culture + " Admin dashboard shows the active-building count and current management routes");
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
            Check(adminCampus.Contains("/Campus/Directory") && adminCampus.Contains("manageRoutes=true") &&
                !adminCampus.Contains("name=\"isActive\""), culture + " Admin Campus brings preview and routes together with one card action");
            var adminDirectory = await Render("SuperAdmin", "Campus", "Directory", Array.Empty<CampusDestination>());
            var studentDirectory = await Render("Student", "Campus", "Directory", Array.Empty<CampusDestination>());
            Check(adminDirectory.Contains("directory-admin-link") && !studentDirectory.Contains("directory-admin-link"), culture + " directory returns authorized admins to management");
            var library = adminBuildings.Single(b => b.Category == "Library");
            library.IsActive = false;
            var detail = await Render("SuperAdmin", "Campus", "BuildingDetails", new BuildingDetailsViewModel { Building = library }, "Admin");
            Check(detail.Contains("name=\"isActive\"") && detail.Contains("name=\"__RequestVerificationToken\""), culture + " Building activation remains protected on details");
            Check(detail.Contains("data-satellite-only=\"true\"") && detail.Contains("campus-map-data"), culture + " inactive Admin detail retains satellite marker");
            var create = await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel(), "Admin");
            var edit = await Render("SuperAdmin", "Campus", "BuildingForm", new BuildingFormViewModel { Id = library.Id, Name = library.Name, Code = library.Code, Category = library.Category, Latitude = library.Latitude, Longitude = library.Longitude, IsActive = false, ImagePath = "/favicon.ico" }, "Admin", "EditBuilding");
            foreach (var category in UniSphere.Models.Campus.CampusCategories.All)
                Check(create.Contains("value=\"" + category + "\"") && edit.Contains("value=\"" + category + "\""), culture + " dropdown supports " + category);
            Check(edit.Contains("selected=\"selected\" value=\"Library\"") || edit.Contains("value=\"Library\" selected=\"selected\""), culture + " Edit selects Library");
            Check(!edit.Contains("data-val-regex=\"The field Category"), culture + " no obsolete category regex");
            await Render("SuperAdmin", "CampusDirectory", "Index", campusBuilding, "Admin");
            await Render("SuperAdmin", "Users", "Create", new UniSphere.ViewModels.Admin.AdminUserForm(), "Admin");
            await Render("SuperAdmin", "Users", "Index", new List<UniSphere.ViewModels.Admin.AdminUserRow> { new("ui-review", "Campus Administrator", "review@example.test", "CampusAdmin", true, false) }, "Admin");
            var officeSetupHtml = await Render("SuperAdmin", "LostAndFound", "Setup", new UniSphere.ViewModels.LostAndFound.SecurityOfficeForm { Offices = [new() { Id=1, Name="Review office" }] }, "Admin");
            Check(officeSetupHtml.Contains("office-setup-grid") && officeSetupHtml.Contains("action=\"/Admin/LostAndFound/AddOffice\"") && officeSetupHtml.Contains("action=\"/Admin/LostAndFound/DeleteOffice/1\""), culture + " Setup retains Add/Delete POST routes");
            Check(officeSetupHtml.Contains("name=\"Name\"") && officeSetupHtml.Contains("data-valmsg-for=\"Name\"") && officeSetupHtml.Contains("__RequestVerificationToken"), culture + " Setup retains field validation and antiforgery");
            var emptySetup = await Render("SuperAdmin", "LostAndFound", "Setup", new UniSphere.ViewModels.LostAndFound.SecurityOfficeForm(), "Admin", artifact: "SetupEmpty");
            Check(emptySetup.Contains("office-empty") && !emptySetup.Contains("DeleteOffice/"), culture + " Setup empty state contains no invented settings");
            await Render("SuperAdmin", "CampusDelete", "Confirm", new UniSphere.Services.CampusDeleteResult("Building",1,campusBuilding.Name,null), "Admin");
            await Render("Student", "Campus", "Building", new BuildingDetailsViewModel { Building = campusBuilding });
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
        await SetCulture("en", "/Campus/Directory");
        Check((await client.GetStringAsync("/ui-culture-check")).Contains("\"en\""), "English culture cookie persists across requests");
        Check((await SetCulture("fr", "/")).StatusCode == System.Net.HttpStatusCode.BadRequest, "Unsupported culture rejected");
        Check((await SetCulture("en", "https://example.com")).Headers.Location?.OriginalString == "/", "External redirect rejected");
        Check((await SetCulture("en", "/", false)).StatusCode == System.Net.HttpStatusCode.BadRequest, "Culture POST requires antiforgery token");
        await app.StopAsync();
        await File.WriteAllLinesAsync(System.IO.Path.Combine(output, "manifest.txt"), renderedFiles.Distinct());
        Console.WriteLine($"All {checks} Razor UI checks passed. Artifacts: {output}");
    }
}

// Read-only identity fixture: rendering the account card never needs a real database.
internal sealed class HeaderFixtureUserManager : Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>
{
    public HeaderFixtureUserManager() : base(
        new Microsoft.AspNetCore.Identity.EntityFrameworkCore.UserStore<ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole, UniSphere.Data.ApplicationDbContext>(
            new UniSphere.Data.ApplicationDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<UniSphere.Data.ApplicationDbContext>().Options)),
        Microsoft.Extensions.Options.Options.Create(new Microsoft.AspNetCore.Identity.IdentityOptions()),
        new Microsoft.AspNetCore.Identity.PasswordHasher<ApplicationUser>(), [], [],
        new Microsoft.AspNetCore.Identity.UpperInvariantLookupNormalizer(), new Microsoft.AspNetCore.Identity.IdentityErrorDescriber(),
        new ServiceCollection().BuildServiceProvider(), Microsoft.Extensions.Logging.Abstractions.NullLogger<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>.Instance) { }
    public override Task<ApplicationUser?> GetUserAsync(ClaimsPrincipal principal) => Task.FromResult<ApplicationUser?>(new ApplicationUser
    {
        Id = "ui-review-only", FullName = principal.IsInRole("Student") ? "Campus Student" : "Campus Administrator",
        Email = principal.Identity?.Name, UserName = principal.Identity?.Name
    });
}
