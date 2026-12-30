using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using UniSphere.Data;
using UniSphere.Models.Maintenance;
using UniSphere.Services.Storage;

namespace UniSphere.Services;

public sealed class MaintenancePhotoStorage(IBlobStorageService blobs, DbContextOptions<ApplicationDbContext> options,
    ILogger<MaintenancePhotoStorage> logger)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public async Task<byte[]> ValidateAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 or > MaxBytes) throw new InvalidDataException("Choose a JPG, PNG, or WebP image up to 5 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var mime = extension switch { ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null };
        if (mime == null || !string.Equals(file.ContentType?.Split(';')[0].Trim(), mime, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a JPG, PNG, or WebP image up to 5 MB.");
        using var source = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, ct)) != 0)
        {
            if (buffer.Length + read > MaxBytes) throw new InvalidDataException("Choose a JPG, PNG, or WebP image up to 5 MB.");
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
        }
        var bytes = buffer.ToArray();
        if (!CampusImageStorage.MatchesSignature(bytes, extension)) throw new InvalidDataException("The file content does not match a supported image format.");
        var info = await UploadImageSafety.IdentifyAsync(bytes, ct);
        try
        {
            using var input = new MemoryStream(bytes);
            using var image = await Image.LoadAsync(UploadImageSafety.Options(false,
                info.Width > 2400 || info.Height > 2400 ? new Size(2400, 2400) : null), input, ct);
            image.Metadata.IccProfile = null;
            image.Mutate(x => x.AutoOrient().BackgroundColor(Color.White));
            if (image.Width > 2400 || image.Height > 2400)
                image.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(2400, 2400) }));
            image.Metadata.ExifProfile = null; image.Metadata.XmpProfile = null; image.Metadata.IptcProfile = null;
            using var output = new MemoryStream();
            await image.SaveAsJpegAsync(output, new JpegEncoder { Quality = 88 }, ct);
            if (output.Length > MaxBytes) throw new InvalidDataException(UploadImageSafety.Unsupported);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException or ArgumentException)
        { throw new InvalidDataException(UploadImageSafety.InvalidImage); }
    }

    public async Task<MaintenanceReportPhoto> UploadAsync(byte[] bytes, CancellationToken ct)
    {
        await using var db = new ApplicationDbContext(options);
        var photo = new MaintenanceReportPhoto { StorageKey = "maintenance/" + Guid.NewGuid().ToString("N") + ".jpg", SizeBytes = bytes.Length, CreatedAtUtc = DateTime.UtcNow };
        db.Add(photo);
        await db.SaveChangesAsync(ct); // Durable reservation BEFORE external I/O.
        try
        {
            await blobs.UploadAsync(photo.StorageKey, bytes, "image/jpeg", ct);
            await db.MaintenanceReportPhotos.Where(x => x.Id == photo.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.UploadCompleted, true), CancellationToken.None);
            await db.Entry(photo).ReloadAsync(CancellationToken.None);
            if (photo.CleanupClaimed) throw new IOException("Upload expired.");
            db.Entry(photo).State = EntityState.Detached;
            return photo;
        }
        catch
        {
            // An unfinished reservation remains for retry after ambiguous transport failures.
            await CompensateAsync(photo.Id);
            throw;
        }
    }

    public async Task CompensateAsync(int id)
    {
        try
        {
            await using var db = new ApplicationDbContext(options);
            var claimed = await db.MaintenanceReportPhotos.Where(x => x.Id == id && x.ReportId == null)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CleanupClaimed, true), CancellationToken.None);
            if (claimed == 0) return; // Never delete a referenced image, including uncertain DB commits.
            var photo = await db.MaintenanceReportPhotos.SingleAsync(x => x.Id == id);
            await blobs.DeleteAsync(photo.StorageKey, CancellationToken.None);
            if (photo.UploadCompleted)
                await db.MaintenanceReportPhotos.Where(x => x.Id == id && x.ReportId == null && x.CleanupClaimed).ExecuteDeleteAsync();
        }
        catch (Exception ex)
        { logger.LogWarning("Maintenance photo compensation deferred ({FailureType}).", ex.GetType().Name); }
    }

    public async Task CleanupAsync(CancellationToken ct)
    {
        await using var db = new ApplicationDbContext(options);
        var cutoff = DateTime.UtcNow.AddHours(-1);
        var ids = await db.MaintenanceReportPhotos.AsNoTracking().Where(x => x.ReportId == null && (x.CleanupClaimed || x.CreatedAtUtc < cutoff))
            .OrderBy(x => x.Id).Select(x => x.Id).Take(25).ToListAsync(ct);
        foreach (var id in ids) { ct.ThrowIfCancellationRequested(); await CompensateAsync(id); }
    }
}

public sealed class MaintenancePhotoCleanupWorker(IServiceScopeFactory scopes, ILogger<MaintenancePhotoCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<MaintenancePhotoStorage>().CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Maintenance photo cleanup deferred ({FailureType}).", ex.GetType().Name); }
            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) break; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
