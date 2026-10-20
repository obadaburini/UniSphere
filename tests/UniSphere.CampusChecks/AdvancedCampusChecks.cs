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
    public static readonly byte[] Png = CreatePng();
    private static byte[] CreatePng()
    {
        using var image = new SixLabors.ImageSharp.Image<SixLabors.ImageSharp.PixelFormats.Rgba32>(2, 2);
        using var output = new MemoryStream();
        image.Save(output, new SixLabors.ImageSharp.Formats.Png.PngEncoder());
        return output.ToArray();
    }
    private static IFormFile File(byte[] bytes, string name) => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "ImageUpload", name);
    public static async Task RunFileChecksAsync(UploadTestContext storage, Action<bool, string> check)
    {
        var first = await storage.SaveAsync(File(Png, "../../outside.PNG"));
        var second = await storage.SaveAsync(File(Png, "../../outside.PNG"));
        check(first.StartsWith("/uploads/campus/buildings/") && second.StartsWith("/uploads/campus/buildings/") && first != second, "Uploads use owned directories and unique names");
        check(!first.Contains("outside") && !first.Contains(".."), "Original upload filename is not trusted");
        check(System.IO.File.ReadAllBytes(storage.FullPath(first)).SequenceEqual(Png), "Uploaded PNG bytes saved successfully");
        foreach (var (bytes, name) in new[] { (Png, "script.svg"), ("<script>alert(1)</script>"u8.ToArray(), "fake.png"), (Array.Empty<byte>(), "empty.jpg"), (new byte[CampusImageStorage.MaxBytes + 1], "large.png") })
        {
            var rejected = false;
            try { await storage.SaveAsync(File(bytes, name)); } catch (CampusImageException) { rejected = true; }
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
    }

    public static async Task RunDatabaseChecksAsync(ApplicationDbContext db, UploadTestContext storage, Action<bool, string> check)
    {
        var code = "MAP-" + Guid.NewGuid().ToString("N")[..8];
        var building = new Building { Name = "IT Building " + code, Code = code, ImagePath = "/legacy/building.png" };
        db.Buildings.Add(building); await db.SaveChangesAsync();
        // Redirect helpers need MVC services for successful controller save actions.
        using var mvc = new ServiceCollection().AddLogging().AddControllersWithViews().Services.BuildServiceProvider();
        var admin = new UniSphere.Areas.Admin.Controllers.CampusController(db, storage)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = mvc }, RouteData = new Microsoft.AspNetCore.Routing.RouteData(), ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor() }
        };
        await admin.EditBuilding(building.Id, new BuildingFormViewModel { Id = building.Id, Code = code, Name = building.Name });
        check(building.ImagePath == "/legacy/building.png", "Building edit without upload preserves existing image");
        await admin.EditBuilding(building.Id, new BuildingFormViewModel { Id = building.Id, Code = code, Name = building.Name, ImageUpload = File(Png, "new.png") });
        check(building.ImagePath!.StartsWith("/uploads/campus/buildings/") && System.IO.File.Exists(storage.FullPath(building.ImagePath)), "Building upload persists generated path");
    }
}

internal sealed class UploadTestContext : ICampusImageStorage, IDisposable
{
    private readonly List<string> paths = new();
    private readonly string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "unisphere-image-checks", Guid.NewGuid().ToString("N"));
    private readonly CampusImageStorage storage;
    public UploadTestContext() { storage = new CampusImageStorage(new TestEnvironment { WebRootPath = root }); }
    public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    { var path = await storage.SaveAsync(file, cancellationToken); paths.Add(path); return path; }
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
