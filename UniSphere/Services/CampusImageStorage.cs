namespace UniSphere.Services;

public interface ICampusImageStorage
{
    Task<string> SaveAsync(IFormFile file, CancellationToken cancellationToken = default);
    void DeleteNewUpload(string path);
}

public class CampusImageStorage(IWebHostEnvironment environment) : ICampusImageStorage
{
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
        const string category = "buildings";
        var filename = Guid.NewGuid().ToString("N") + extension;
        var directory = Path.Combine(environment.WebRootPath, "uploads", "campus", category);
        Directory.CreateDirectory(directory);
        var fullPath = Path.Combine(directory, filename);
        try
        {
            await using var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            await output.WriteAsync(bytes, cancellationToken);
        }
        catch { if (File.Exists(fullPath)) File.Delete(fullPath); throw; }
        return $"/uploads/campus/{category}/{filename}";
    }

    public void DeleteNewUpload(string path)
    {
        // Only generated upload names inside the owned building directory can be removed.
        var parts = path.Split('/');
        if (parts.Length != 5 || parts[1] != "uploads" || parts[2] != "campus" || parts[3] != "buildings") return;
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(parts[4]), "N", out _) || !Extensions.Contains(Path.GetExtension(parts[4]))) return;
        var fullPath = Path.Combine(environment.WebRootPath, "uploads", "campus", parts[3], parts[4]);
        if (File.Exists(fullPath)) File.Delete(fullPath);
    }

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
