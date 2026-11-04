using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using UniSphere.ViewModels.Campus;
using AdminController = UniSphere.Areas.Admin.Controllers.CampusController;

internal static class AdminCampusChecks
{
    private static bool Valid(object model) => Validator.TryValidateObject(model, new ValidationContext(model), [], true);

    public static void Validation(Action<bool, string> check)
    {
        foreach (var category in CampusCategories.All)
        {
            check(Valid(new Building { Name = "Building", Code = "TEST", Category = category }), "Entity category: " + category);
            foreach (var id in new[] { 0, 42 })
                check(Valid(new BuildingFormViewModel { Id = id, Name = "Building", Code = "TEST", Category = category }), (id == 0 ? "Create" : "Edit") + " category: " + category);
        }
        foreach (var category in new[] { "", "Bank", "library", "Unsupported", "مكتبة" })
            check(!Valid(new BuildingFormViewModel { Name = "Building", Code = "TEST", Category = category }), "Reject unsupported stored category: " + category);
        foreach (var place in CampusPlaceSeeds.All)
        {
            check(CampusCategories.IsSupported(place.Category), "Supported seed category: " + place.Key);
            var b = new Building { Name = place.Key, Code = place.Key.ToUpperInvariant(), ReferenceKey = place.Key, Category = "Other", Latitude = place.Latitude, Longitude = place.Longitude };
            var code = b.Code;
            AdminCampusPresentation.NormalizeKnownRecord(b);
            check(b.Name == place.ArabicName && b.Category == place.Category && b.Code == code && b.Latitude == place.Latitude && b.Longitude == place.Longitude, "Legacy cleanup preserves identifier and coordinates: " + place.Key);
            AdminCampusPresentation.NormalizeKnownRecord(b);
            check(b.Name == place.ArabicName && b.Code == code, "Cleanup idempotent: " + place.Key);
            if (place.Category is "Services" or "Religious")
            {
                b.Category = "Student Services";
                AdminCampusPresentation.NormalizeKnownRecord(b);
                check(b.Category == place.Category, "Legacy service category matches reference: " + place.Key);
            }
            foreach (var term in new[] { place.ArabicName, place.EnglishName, place.Key, place.Category, place.PlusCode })
                if (term != null) check(AdminCampusPresentation.SearchText(b).Contains(term, StringComparison.OrdinalIgnoreCase), "Admin search includes " + term);
        }
        foreach (var reference in CampusDirectory.References) check(CampusCategories.IsSupported(reference.Category), "Supported reference category: " + reference.Key);
        var custom = new Building { Name = "Custom name", Code = "custom-stable", Category = "Services", Latitude = 32, Longitude = 36 };
        AdminCampusPresentation.NormalizeKnownRecord(custom);
        check(custom.Name == "Custom name" && custom.Code == "custom-stable" && custom.Category == "Services", "Custom names and stable identifiers preserved");
    }

    public static async Task Database(ApplicationDbContext db, ICampusImageStorage images, Action<bool, string> check)
    {
        foreach (var category in CampusCategories.All)
        {
            var model = new BuildingFormViewModel { Name = "Category regression", Code = "CAT-" + Guid.NewGuid().ToString("N")[..12], Category = category };
            var controller = new AdminController(db, images);
            check(Valid(model) && await controller.CreateBuilding(model) is RedirectToActionResult, "Create saves category: " + category);
            var b = await db.Buildings.SingleAsync(b => b.Code == model.Code);
            var edit = (BuildingFormViewModel)((ViewResult)await controller.EditBuilding(b.Id)).Model!;
            check(Valid(edit) && edit.Category == category && await controller.EditBuilding(b.Id, edit) is RedirectToActionResult, "Edit saves category: " + category);
        }
        var lower = new Building { Name = "Stable identifier", Code = "stable-" + Guid.NewGuid().ToString("N")[..8], Category = "Library" };
        db.Add(lower); await db.SaveChangesAsync();
        var originalCode = lower.Code;
        var admin = new AdminController(db, images);
        var form = (BuildingFormViewModel)((ViewResult)await admin.EditBuilding(lower.Id)).Model!;
        check(await admin.EditBuilding(lower.Id, form) is RedirectToActionResult && lower.Code == originalCode, "Metadata edit preserves lowercase stable code");
    }

    public static async Task AuditAsync(bool repair)
    {
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("UniSphere"))
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", true)
            .AddUserSecrets<ApplicationDbContext>(true).AddEnvironmentVariables().Build();
        var connection = Environment.GetEnvironmentVariable("UNISPHERE_CHECK_CONNECTION") ?? config.GetConnectionString("DefaultConnection");
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        var records = await CampusDirectory.WithStructure(db.Buildings).OrderBy(b => b.Id).ToListAsync();
        foreach (var b in records)
        {
            var name = b.Name; var category = b.Category;
            AdminCampusPresentation.NormalizeKnownRecord(b);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { b.Id, BeforeName = name, b.Name, b.Code, BeforeCategory = category, b.Category, b.ReferenceKey, b.Latitude, b.Longitude, b.IsActive, Supported = CampusCategories.IsSupported(b.Category), Changed = name != b.Name || category != b.Category }));
            using var images = new UploadTestContext();
            var admin = new AdminController(db, images);
            if (await admin.BuildingDetails(b.Id) is not ViewResult || await admin.EditBuilding(b.Id) is not ViewResult edit || !Valid(edit.Model!))
                throw new InvalidOperationException("Existing record cannot open Details/Edit with valid data: " + b.Id);
        }
        if (repair) await db.SaveChangesAsync();
        Console.WriteLine($"Reviewed {records.Count} current records; repair={repair}.");
    }
}
