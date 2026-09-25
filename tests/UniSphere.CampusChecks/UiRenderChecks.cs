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
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        await using var app = builder.Build();
        app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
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
        async Task<string> Render(string role, string controller, string action, object? model = null, string area = "")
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
            var temp = new TempDataDictionary(http, scope.ServiceProvider.GetRequiredService<ITempDataProvider>());
            await view.View.RenderAsync(new ViewContext(context, view.View, data, temp, writer, new HtmlHelperOptions()));
            var html = writer.ToString();
            // Saved artifacts use the existing preview for CSS, icons and Bootstrap.
            var fileName = role + "-" + area + controller + "-" + action + ".html";
            await File.WriteAllTextAsync(System.IO.Path.Combine(output, fileName), html.Replace("<head>", "<head><base href=\"http://127.0.0.1:5188/\">"));
            renderedFiles.Add(fileName);
            Check(html.Contains("product-footer"), "Shared layout renders: " + role + "/" + controller + "/" + action);
            return html;
        }
        foreach (var role in new[] { "Student", "Admin", "Driver" })
        {
            var home = await Render(role, "Home", "Index");
            Check(home.Contains("account-menu") && home.Contains("action=\"/Account/Logout\"") && home.Contains("__RequestVerificationToken"), role + " account dropdown preserves POST logout and antiforgery");
            Check(home.Contains("admin-nav-link") == (role == "Admin"), role + " Admin navigation visibility");
            Check(!home.Contains("href=\"/Trips/MyTrips\""), role + " My Trips hidden while Transportation disabled");
            Check(!home.Contains("href=\"/Buses\"") && !home.Contains("href=\"/Trips\""), role + " Transportation links hidden");
        }
        var bus = new Bus { Id = 1, BusNumber = "U-01", PlateNumber = "Review vehicle", Capacity = 40 };
        var routeModel = new BusRoute { Id = 1, Name = "University Route", Description = "UI review sample" };
        var station = new Station { Id = 1, Name = "Main Gate" };
        var trip = new Trip { Id = 1, Bus = bus, BusRoute = routeModel, DriverProfile = new DriverProfile { ApplicationUser = new ApplicationUser { FullName = "Review Driver" } }, DepartureDateTime = DateTime.Today.AddHours(8), ExpectedArrivalDateTime = DateTime.Today.AddHours(9) };
        foreach (var role in new[] { "Student", "Admin" })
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
        await Render("Admin", "Campus", "BuildingForm", new BuildingFormViewModel(), "Admin");
        await Render("Student", "Campus", "Map");
        await Render("Student", "Campus", "Directory", Array.Empty<UniSphere.Services.CampusDestination>());
        await Render("Student", "Campus", "Reference");
        await Render("Student", "Campus", "FindRoom", new UniSphere.Services.RoomFinderResult());
        var campusBuilding=new UniSphere.Models.Campus.Building {Id=1,Name="Directory review",Code="A"};
        await Render("Admin","CampusDirectory","Index",campusBuilding,"Admin");
        await Render("Admin","CampusDelete","Confirm",new UniSphere.Services.CampusDeleteResult("Building",1,campusBuilding.Name,"Contains dependent floors."),"Admin");
        await Render("Student", "Home", "LostFound");
        await Render("Admin", "Dashboard", "Index", new UniSphere.ViewModels.Admin.AdminDashboardViewModel(), "Admin");
        await Render("Admin", "Campus", "Index", new CampusManagementViewModel { Buildings = new[] { campusBuilding } }, "Admin");
        await Render("Admin", "Campus", "BuildingDetails", new BuildingDetailsViewModel { Building = campusBuilding }, "Admin");
        var fixtureFloor = new UniSphere.Models.Campus.Floor { Id = 1, Building = campusBuilding, BuildingId = 1, Name = "First Floor", FloorNumber = 1 };
        var fixtureRoom = new UniSphere.Models.Campus.Room { Id = 1, Floor = fixtureFloor, FloorId = 1, Name = "Registered room", RoomNumber = "105" };
        await Render("Admin", "Campus", "FloorDetails", new FloorDetailsViewModel { Floor = fixtureFloor }, "Admin");
        await Render("Admin", "Campus", "RoomDetails", new RoomDetailsViewModel { Room = fixtureRoom }, "Admin");
        await Render("Admin", "CampusMap", "Index", new FloorDetailsViewModel { Floor = fixtureFloor }, "Admin");
        foreach (var role in new[] { "Student", "Admin" })
        {
            var mapHtml = await Render(role, "Campus", "Map");
            Check(mapHtml.Contains("id=\"campus-path-editor\"") == (role == "Admin"), role + " path editor role separation");
            Check(mapHtml.Contains("data-is-admin=\"" + (role == "Admin" ? "true" : "false") + "\""), role + " server-rendered map role");
            Check(mapHtml.Contains("Set Location Manually") && mapHtml.Contains("walking-route-distance") && mapHtml.Contains("walking-route-time"), role + " navigation controls and metrics");
            Check(!mapHtml.Contains(">Calculate Route<") && !mapHtml.Contains("Start Node"), role + " no calculate button or node selector");
        }
        await Render("Student", "Campus", "Building", new BuildingDetailsViewModel { Building = campusBuilding });
        await Render("Student", "Campus", "FindRoom", new UniSphere.Services.RoomFinderResult { Building = campusBuilding, RoomNumber = 105, Message = "Detailed room information is not registered." });
        await Render("Student", "Campus", "Index", new CampusSearchViewModel());
        await Render("Student", "Account", "Login", new UniSphere.ViewModels.Account.LoginViewModel());
        foreach (var positioned in new[] { false, true })
        {
            // In-memory view models only; these are never stored in the campus database.
            campusBuilding.Latitude = positioned ? 32.0592 : null;
            campusBuilding.Longitude = positioned ? 36.1565 : null;
            foreach (var (action, model) in new (string, object)[] {
                ("Directory", new[] { UniSphere.Services.CampusDirectory.FromBuilding(campusBuilding) }),
                ("Building", new BuildingDetailsViewModel { Building = campusBuilding }),
                ("FindRoom", new UniSphere.Services.RoomFinderResult { Building = campusBuilding, RoomNumber = 105 }),
                ("Location", new RoomDetailsViewModel { Room = fixtureRoom }) })
            {
                var html = await Render("Student", "Campus", action, model);
                Check(html.Contains("Google Maps directions") == positioned && html.Contains("Open in Google Maps") == positioned, action + " coordinate-dependent actions: " + positioned);
                Check(html.Contains("Navigate on Campus"), action + " always offers internal navigation");
                Check(html.Contains("Navigate on Campus") && html.Contains("destination=building-1"), action + " retains internal map destination");
                if (positioned) Check(html.Contains("destination=32.0592%2C36.1565") && html.Contains("query=32.0592%2C36.1565") && html.Contains("rel=\"noopener noreferrer\""), action + " encoded building coordinates and secure external links");
            }
        }
        await app.StopAsync();
        await File.WriteAllLinesAsync(System.IO.Path.Combine(output, "manifest.txt"), renderedFiles.Distinct());
        Console.WriteLine($"All {checks} Razor UI checks passed. Artifacts: {output}");
    }
}
