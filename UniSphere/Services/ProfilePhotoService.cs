using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services.LostAndFound;

namespace UniSphere.Services;

public sealed class ProfilePhotoService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    ILostAndFoundImageStorage images)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public async Task<IdentityResult> SaveAsync(string userId, string fullName, IFormFile? photo, bool remove, CancellationToken ct)
    {
        string? uploaded = null;
        if (photo != null)
        {
            if (remove) throw new InvalidDataException("Choose a new photo or remove the current photo, not both.");
            var ext = Path.GetExtension(photo.FileName).ToLowerInvariant();
            var mime = ext switch { ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null };
            if (photo.Length is <= 0 or > MaxBytes || mime == null
                || !string.Equals(photo.ContentType?.Split(';')[0].Trim(), mime, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a JPG, PNG, or WebP image up to 5 MB.");
            var validated = await images.ValidateAsync(photo, ct);
            // Decode/re-encode using the existing restricted decoder; no original bytes or metadata are stored.
            using var input = new MemoryStream(validated.Bytes);
            using var image = await Image.LoadAsync(UploadImageSafety.Options(true), input, ct);
            image.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Crop, Size = new Size(512, 512) }));
            using var output = new MemoryStream();
            await image.SaveAsJpegAsync(output, new JpegEncoder { Quality = 88 }, ct);
            // Existing storage creates a durable cleanup reservation before external upload.
            uploaded = await images.SaveAsync(new(output.ToArray(), ".jpg", "image/jpeg"), true, ct);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        ImageCleanupJob? reservation = null;
        if (uploaded != null)
        {
            reservation = await db.ImageCleanupJobs.FromSqlInterpolated($"SELECT * FROM [ImageCleanupJobs] WITH (UPDLOCK, HOLDLOCK) WHERE [ImagePath] = {uploaded}").SingleOrDefaultAsync(ct);
            if (reservation == null || reservation.DeletionClaimed || !reservation.UploadCompleted)
                throw new IOException("The photo upload expired. Please choose the photo again.");
        }
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}").SingleAsync(ct);
        await db.Entry(user).ReloadAsync(ct);
        var previous = user.ProfileImagePath;
        user.FullName = fullName.Trim();
        if (uploaded != null || remove) user.ProfileImagePath = remove ? null : uploaded;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return result; // Transaction rolls back; upload reservation remains for safe retry cleanup.
        if (reservation != null) db.Remove(reservation);
        if (previous != null && previous != user.ProfileImagePath) ImageCleanup.Enqueue(db, previous);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
}
