using System.Text.RegularExpressions;

namespace UniSphere.Services.LostAndFound;

public record ValidatedLostAndFoundImage(byte[] Bytes, string Extension, string ContentType);

public interface ILostAndFoundImageStorage
{
    Task<ValidatedLostAndFoundImage> ValidateAsync(IFormFile file, CancellationToken token);
    Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token);
    Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token);
    void Delete(string path);
}

public sealed class LostAndFoundImageStorage(IWebHostEnvironment environment, ILogger<LostAndFoundImageStorage> logger)
    : ILostAndFoundImageStorage
{
    public const int MaxBytes = 5 * 1024 * 1024;
    private const string PublicPrefix = "/uploads/lost-and-found/";
    private const string PrivatePrefix = "private/";
    public async Task<ValidatedLostAndFoundImage> ValidateAsync(IFormFile file, CancellationToken token)
    {
        if (file.Length is <= 0 or > MaxBytes) throw new InvalidDataException("Upload an image no larger than 5 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension == ".jpeg") extension = ".jpg";
        if (extension is not (".jpg" or ".png" or ".webp")) throw new InvalidDataException("Upload a JPG, PNG, or WebP image.");
        using var input = file.OpenReadStream();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer, token)) != 0)
        {
            if (memory.Length + read > MaxBytes) throw new InvalidDataException("Upload an image no larger than 5 MB.");
            await memory.WriteAsync(buffer.AsMemory(0, read), token);
        }
        var bytes = memory.ToArray();
        var valid = extension switch
        {
            ".jpg" => bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff && bytes[^2] == 0xff && bytes[^1] == 0xd9,
            ".png" => bytes.Length >= 24 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8),
            ".webp" => bytes.Length >= 16 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        if (!valid) throw new InvalidDataException("The file contents do not match a supported image type.");
        return new(bytes, extension, extension == ".jpg" ? "image/jpeg" : "image/" + extension[1..]);
    }

    public async Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token)
    {
        var key = (isPrivate ? PrivatePrefix : PublicPrefix) + Guid.NewGuid().ToString("N") + image.Extension;
        var path = Resolve(key) ?? throw new InvalidDataException("Invalid image storage key.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try { await File.WriteAllBytesAsync(path, image.Bytes, token); }
        catch { Delete(key); throw; }
        return key;
    }

    public async Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token)
    {
        if (!path.StartsWith(PrivatePrefix, StringComparison.Ordinal)) return null;
        var resolved = Resolve(path);
        try { return resolved != null && File.Exists(resolved) ? await File.ReadAllBytesAsync(resolved, token) : null; }
        catch (IOException) { return null; }
    }

    public void Delete(string path)
    {
        var resolved = Resolve(path);
        if (resolved == null) return;
        try { File.Delete(resolved); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { logger.LogWarning("Lost and Found image cleanup failed; inspect storage permissions."); }
    }

    private string? Resolve(string key)
    {
        var isPrivate = key.StartsWith(PrivatePrefix, StringComparison.Ordinal);
        var prefix = isPrivate ? PrivatePrefix : PublicPrefix;
        if (!key.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var name = key[prefix.Length..];
        if (!Regex.IsMatch(name, @"\A[a-f0-9]{32}\.(jpg|png|webp)\z")) return null;
        var root = isPrivate ? Path.Combine(environment.ContentRootPath, "App_Data", "LostAndFound")
            : Path.Combine(environment.WebRootPath, "uploads", "lost-and-found");
        var path = Path.GetFullPath(Path.Combine(root, name));
        // Refuse links/junctions so configured upload folders cannot redirect reads or cleanup.
        for (var current = path; current != null; current = Path.GetDirectoryName(current))
            if ((File.Exists(current) || Directory.Exists(current))
                && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return null;
        return path;
    }
}
