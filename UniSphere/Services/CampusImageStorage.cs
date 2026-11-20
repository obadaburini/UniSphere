using Azure;
using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Services.Storage;

namespace UniSphere.Services;

public interface ICampusImageStorage
{
    Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);
    void DeleteNewUpload(string path);
    Task DeleteNewUploadAsync(string path)
    {
        DeleteNewUpload(path);
        return Task.CompletedTask;
    }

    Task DeleteUnreferencedImageAsync(ApplicationDbContext db, string? path) => Task.CompletedTask;
}

public class CampusImageStorage : ICampusImageStorage
{
    private readonly IWebHostEnvironment environment;
    private readonly IBlobStorageService? blobs;
    private readonly ILogger<CampusImageStorage>? logger;

    public CampusImageStorage(IWebHostEnvironment environment) => this.environment = environment;

    internal CampusImageStorage(IWebHostEnvironment environment, IBlobStorageService? blobs, ILogger<CampusImageStorage> logger)
        : this(environment)
    {
        this.blobs = blobs;
        this.logger = logger;
    }

    private const string PublicPrefix = "/uploads/campus/buildings/";
    private const string BlobPrefix = "campus/buildings/";
    public const int MaxBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

    public async Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Extensions.Contains(extension)) throw new CampusImageException("Choose a JPG, PNG, or WebP image.");
        if (file.Length <= 0 || file.Length > MaxBytes) throw new CampusImageException("Choose an image between 1 byte and 5 MB.");
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes) throw new CampusImageException("The image must be 5 MB or smaller.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        var bytes = buffer.ToArray();
        if (!MatchesSignature(bytes, extension)) throw new CampusImageException("The file content does not match a supported image format.");
        try { await UploadImageSafety.IdentifyAsync(bytes, cancellationToken); }
        catch (InvalidDataException error) { throw new CampusImageException(error.Message); }
        var filename = Guid.NewGuid().ToString("N") + extension;
        if (blobs != null)
        {
            try
            {
                await blobs.UploadAsync(BlobPrefix + filename, bytes, ContentType(extension), cancellationToken);
                return PublicPrefix + filename;
            }
            catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException or IOException)
            {
                logger?.LogWarning("Campus image upload failed ({FailureType}).", exception.GetType().Name);
                await DeleteNewUploadAsync(PublicPrefix + filename);
                throw new CampusImageException("The image could not be saved. Please try again.");
            }
            catch (OperationCanceledException)
            {
                await DeleteNewUploadAsync(PublicPrefix + filename);
                throw;
            }
        }

        var directory = Path.Combine(environment.WebRootPath, "uploads", "campus", "buildings");
        Directory.CreateDirectory(directory);
        var fullPath = Path.Combine(directory, filename);
        try
        {
            await using var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            await output.WriteAsync(bytes, cancellationToken);
        }
        catch { if (File.Exists(fullPath)) File.Delete(fullPath); throw; }
        return PublicPrefix + filename;
    }

    public void DeleteNewUpload(string path)
    {
        // Only generated upload names inside the owned building directory can be removed.
        if (!path.StartsWith(PublicPrefix, StringComparison.Ordinal) || !IsImageName(path[PublicPrefix.Length..])) return;
        var fullPath = Path.Combine(environment.WebRootPath, "uploads", "campus", "buildings", path[PublicPrefix.Length..]);
        if (File.Exists(fullPath)) File.Delete(fullPath);
    }

    public async Task DeleteNewUploadAsync(string path)
    {
        if (blobs == null)
        {
            DeleteNewUpload(path);
            return;
        }
        if (!path.StartsWith(PublicPrefix, StringComparison.Ordinal) || !IsImageName(path[PublicPrefix.Length..])) return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await blobs.DeleteAsync(BlobPrefix + path[PublicPrefix.Length..], timeout.Token);
        }
        catch (Exception exception) when (exception is RequestFailedException or AuthenticationFailedException or IOException or OperationCanceledException)
        {
            logger?.LogWarning("Campus image cleanup failed ({FailureType}).", exception.GetType().Name);
        }
    }

    public async Task DeleteUnreferencedImageAsync(ApplicationDbContext db, string? path)
    {
        if (blobs is not SupabaseStorageService || path == null ||
            !path.StartsWith(PublicPrefix, StringComparison.Ordinal) || !IsImageName(path[PublicPrefix.Length..])) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            if (!await db.Buildings.AnyAsync(building => building.ImagePath == path, timeout.Token))
                await DeleteNewUploadAsync(path);
        }
        catch (Exception exception) when (exception is System.Data.Common.DbException or OperationCanceledException)
        {
            logger?.LogWarning("Campus image reference check failed ({FailureType}).", exception.GetType().Name);
        }
    }

    internal static async Task<IResult> ReadBlobAsync(string filename, IConfiguration configuration,
        IBlobStorageService blobs, CancellationToken cancellationToken)
    {
        if (!IsImageName(filename) ||
            !configuration.GetValue("CampusImages:UseBlobStorage", configuration.GetValue<bool>("RENDER")))
            return Results.NotFound();
        var image = await blobs.OpenReadAsync(BlobPrefix + filename, null, cancellationToken);
        return image?.Content is { } content
            ? Results.File(content, ContentType(Path.GetExtension(filename)))
            : Results.NotFound();
    }

    private static bool IsImageName(string filename) =>
        filename == Path.GetFileName(filename) &&
        Guid.TryParseExact(Path.GetFileNameWithoutExtension(filename), "N", out _) &&
        Extensions.Contains(Path.GetExtension(filename));

    private static string ContentType(string extension) => extension switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg"
    };

    public static bool MatchesSignature(byte[] bytes, string extension)
    {
        if (bytes.Length < 12) return false;
        return extension.ToLowerInvariant() switch
        {
            ".png" => bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
            ".webp" => bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
    }
}

public class CampusImageException(string message) : Exception(message);
