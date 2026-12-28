using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models;
using SixLabors.ImageSharp;
using Azure;
using Azure.Identity;
using UniSphere.Services.Storage;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace UniSphere.Services.LostAndFound;

public record ValidatedLostAndFoundImage(byte[] Bytes, string Extension, string ContentType);

public interface ILostAndFoundImageStorage
{
    Task<ValidatedLostAndFoundImage> ValidateAsync(IFormFile file, CancellationToken token);
    Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token);
    Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token);
    Task<byte[]?> ReadAsync(string path, CancellationToken token);
    Task<StoredImage?> OpenReadAsync(string path, bool privateOnly, string? ifNoneMatch, CancellationToken token);
    Task DeleteAsync(string path);
    Task<bool> TryDeleteAsync(string path);
}

public sealed class LostAndFoundImageStorage(IWebHostEnvironment environment, ILogger<LostAndFoundImageStorage> logger, IBlobStorageService blobs, DbContextOptions<ApplicationDbContext>? databaseOptions = null)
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
        if (extension is not (".jpg" or ".png" or ".webp" or ".heic" or ".heif")) throw new InvalidDataException("Upload a JPG, PNG, WebP, HEIC, or HEIF photo.");
        var declared = file.ContentType?.Split(';')[0].Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(declared) && declared is not ("application/octet-stream" or "image/jpeg" or "image/jpg" or "image/png" or "image/webp" or "image/heic" or "image/heif" or "image/heic-sequence" or "image/heif-sequence"))
            throw new InvalidDataException("Upload a JPG, PNG, WebP, HEIC, or HEIF photo.");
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
        // Some phone pickers convert HEIC to JPEG while keeping the original filename.
        // Inspect encoded contents, then emit a consistent JPEG rather than trusting that name.
        if (bytes.Length >= 16 && bytes.AsSpan(4, 4).SequenceEqual("ftyp"u8)
            && new[] { "heic", "heix", "hevc", "hevx", "mif1", "msf1" }.Any(brand => System.Text.Encoding.ASCII.GetString(bytes, 8, Math.Min(bytes.Length - 8, 48)).Contains(brand, StringComparison.Ordinal)))
            throw new InvalidDataException("This HEIC/HEIF photo cannot be decoded here. Export it as JPEG or PNG, or use Take Photo.");
        var info = await UploadImageSafety.IdentifyAsync(bytes, token);
        try
        {
            using var source = new MemoryStream(bytes);
            // EXIF is required by AutoOrient. 3.x has no ICC-only skip option;
            // never access the lazy IccProfile.Entries parser.
            var options = UploadImageSafety.Options(skipMetadata: false,
                targetSize: info.Width > 2400 || info.Height > 2400 ? new Size(2400, 2400) : null);
            using var decoded = await Image.LoadAsync(options, source, token);
            decoded.Metadata.IccProfile = null; // Discard before transforms or JPEG encoding.
            decoded.Mutate(image => image.AutoOrient().BackgroundColor(Color.White));
            if (decoded.Width > 2400 || decoded.Height > 2400)
                decoded.Mutate(image => image.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(2400, 2400) }));
            decoded.Metadata.ExifProfile = null; decoded.Metadata.XmpProfile = null;
            decoded.Metadata.IptcProfile = null;
            using var normalized = new MemoryStream();
            await decoded.SaveAsJpegAsync(normalized, new JpegEncoder { Quality = 92 }, token);
            if (normalized.Length > MaxBytes) throw new InvalidDataException("Upload an image no larger than 5 MB.");
            return new(normalized.ToArray(), ".jpg", "image/jpeg");
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException or ArgumentException or InvalidDataException)
        {
            throw new InvalidDataException("This photo could not be decoded. Export a new JPEG or PNG and try again.");
        }
    }

    public async Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token)
    {
        var key = (isPrivate ? "blob/private/" : "blob/items/") + Guid.NewGuid().ToString("N") + image.Extension;
        long? reservationId = null;
        if (databaseOptions != null)
        {
            // Persist compensation before the external write; independent of the report transaction.
            await using var reservations = new ApplicationDbContext(databaseOptions);
            var reservation = new ImageCleanupJob { ImagePath = key, UploadCompleted = false, NotBeforeUtc = DateTimeOffset.UtcNow.AddHours(1) };
            reservations.Add(reservation);
            await reservations.SaveChangesAsync(token);
            reservationId = reservation.Id;
        }
        try { await blobs.UploadAsync(key, image.Bytes, image.ContentType, token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            logger.LogInformation("Lost and Found image upload canceled; cleanup reservation retained.");
            await DeleteAsync(key);
            await CompleteUploadAsync(reservationId, failed: true);
            throw;
        }
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException or IOException or OperationCanceledException)
        {
            logger.LogError(ex, "Lost and Found image upload failed for blob {BlobName}.", key);
            await DeleteAsync(key);
            await CompleteUploadAsync(reservationId, failed: true);
            throw new IOException("Lost and Found image upload failed.", ex);
        }
        if (!await CompleteUploadAsync(reservationId, failed: false))
            throw new IOException("The image was claimed for cleanup before upload completed. Please retry.");
        return key;
    }

    private async Task<bool> CompleteUploadAsync(long? id, bool failed)
    {
        if (databaseOptions == null || id == null) return true;
        await using var context = new ApplicationDbContext(databaseOptions);
        if (failed)
        {
            // An HTTP/transport error does not prove the remote write stopped. Keep
            // the unfinished tombstone for retry/review, including after a restart.
            await context.ImageCleanupJobs.Where(x => x.Id == id).ExecuteUpdateAsync(u => u
                .SetProperty(x => x.NotBeforeUtc, DateTimeOffset.UtcNow), CancellationToken.None);
            return false;
        }
        // A claimed in-flight upload retains its tombstone. Completion never makes
        // that key bindable again, and a later cleanup pass deletes any late bytes.
        await context.ImageCleanupJobs.Where(x => x.Id == id).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.UploadCompleted, true)
            .SetProperty(x => x.NotBeforeUtc, x => x.DeletionClaimed ? DateTimeOffset.UtcNow : DateTimeOffset.UtcNow.AddHours(1)), CancellationToken.None);
        return await context.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.Id == id && !x.DeletionClaimed);
    }

    public Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token) =>
        path.StartsWith(PrivatePrefix, StringComparison.Ordinal) || path.StartsWith("blob/private/", StringComparison.Ordinal)
            ? ReadAsync(path, token) : Task.FromResult<byte[]?>(null);

    public async Task<byte[]?> ReadAsync(string path, CancellationToken token)
    {
        if (IsBlobKey(path)) return await blobs.ReadAsync(path, token);
        try
        {
            var resolved = Resolve(path);
            return resolved != null && File.Exists(resolved) ? await File.ReadAllBytesAsync(resolved, token) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public async Task<StoredImage?> OpenReadAsync(string path, bool privateOnly, string? ifNoneMatch, CancellationToken token)
    {
        if (privateOnly && !path.StartsWith(PrivatePrefix, StringComparison.Ordinal)
            && !path.StartsWith("blob/private/", StringComparison.Ordinal)) return null;
        if (IsBlobKey(path)) return await blobs.OpenReadAsync(path, ifNoneMatch, token);
        try
        {
            var resolved = Resolve(path);
            // Legacy files have no blob version validator; stream them with no-store.
            return resolved == null ? null : new StoredImage(new FileStream(resolved, FileMode.Open,
                FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public async Task DeleteAsync(string path) => _ = await TryDeleteAsync(path);

    public async Task<bool> TryDeleteAsync(string path)
    {
        try
        {
            if (IsBlobKey(path)) await blobs.DeleteAsync(path, CancellationToken.None);
            else
            {
                var resolved = Resolve(path);
                if (resolved != null) File.Delete(resolved);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or RequestFailedException or AuthenticationFailedException or OperationCanceledException)
        { logger.LogWarning("Lost and Found image cleanup failed ({FailureType}).", ex.GetType().Name); return false; }
    }

    private static bool IsBlobKey(string key) =>
        Regex.IsMatch(key, @"\Ablob/(private|items)/[a-f0-9]{32}\.(jpg|png|webp)\z");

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
