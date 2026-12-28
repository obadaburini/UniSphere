using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

namespace UniSphere.Services.LostAndFound;

public sealed record CardReviewDraftCache(IMemoryCache Cache);

public sealed class LostAndFoundWorkflow(ApplicationDbContext db, ILostAndFoundImageStorage storage, IUniversityCardReader reader,
    CardReviewDraftCache? reviewCache = null, ILogger<LostAndFoundWorkflow>? logger = null)
{
    public const string ReviewRequired = "Review the extracted card owner information and confirm.";
    public const string DuplicateCard = "This university ID card has already been reported. Your upload was not saved.";

    private Task<bool> CardExistsAsync(string universityNumber, int excludingItemId, CancellationToken token) =>
        db.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.IsUniversityCard && x.Id != excludingItemId
            && x.CardOwnerUniversityNumber == universityNumber, token);
    private sealed record Draft(string UserId, int ItemId, ValidatedLostAndFoundImage Image, LostAndFoundForm Form);
    private static readonly MemoryCache Drafts = new(new MemoryCacheOptions { SizeLimit = 50 * 1024 * 1024 });
    private readonly IMemoryCache drafts = reviewCache?.Cache ?? Drafts;

    public LostAndFoundForm? GetReviewForm(string reviewToken, string userId, int itemId)
    {
        if (!drafts.TryGetValue(reviewToken, out Draft? draft) || draft == null
            || draft.UserId != userId || draft.ItemId != itemId) return null;
        return CopyReviewForm(draft.Form);
    }

    // Keep only form values, never a request-owned IFormFile, in the temporary draft.
    private static LostAndFoundForm CopyReviewForm(LostAndFoundForm form) => new()
    {
        Id = form.Id, IsUniversityCard = true, ReviewReady = true, ReviewToken = form.ReviewToken,
        Description = form.Description, FoundLocation = form.FoundLocation, SecurityOfficeId = form.SecurityOfficeId,
        RowVersion = form.RowVersion?.ToArray(), CardOwnerName = form.CardOwnerName,
        CardOwnerUniversityNumber = form.CardOwnerUniversityNumber, CardOwnerMajor = form.CardOwnerMajor,
        CardOwnerFaculty = form.CardOwnerFaculty
    };
    public async Task<string?> SaveAsync(LostAndFoundForm form, LostAndFoundItem item, bool creating, CancellationToken token)
    {
        var uploader = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.UserId, token);
        var reporter = UniSphere.Services.StudentEmail.StudentNumber(uploader);
        if (reporter == null) return UniSphere.Services.StudentEmail.Error;
        form.StudentUniversityNumber = reporter;
        var validation = new List<ValidationResult>();
        if (!Validator.TryValidateObject(form, new ValidationContext(form), validation, true))
            return validation[0].ErrorMessage;
        var changingOffice = creating || item.SecurityOfficeId != form.SecurityOfficeId;
        if (changingOffice && !await db.SecurityOffices.AnyAsync(x => x.Id == form.SecurityOfficeId && x.IsActive, token))
            return "Select a valid active security office.";
        if ((creating || item.IsUniversityCard != form.IsUniversityCard) && form.Image == null && string.IsNullOrEmpty(form.ReviewToken))
            return "Upload a new image when creating a report or changing whether it is a university card.";
        if (!creating && (form.RowVersion == null || !form.RowVersion.SequenceEqual(item.RowVersion)))
            return "This report has changed. Reload it before editing.";

        ValidatedLostAndFoundImage? image = null;
        if (form.Image != null)
        {
            try { image = await storage.ValidateAsync(form.Image, token); }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            { return ex is InvalidDataException ? ex.Message : "The image could not be read. Please upload it again."; }
        }
        if (form.IsUniversityCard != true && !string.IsNullOrEmpty(form.ReviewToken))
            return "Upload a new image when creating a report or changing whether it is a university card.";
        UniversityCardReadResult? owner = null;
        if (form.IsUniversityCard == true)
        {
            if (image != null)
            {
                UniversityCardReadResult extracted;
                try { extracted = await reader.ReadAsync(image.Bytes, image.ContentType, token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex) when (ex is not OutOfMemoryException) { return UniversityCardReadResult.Unreadable; }
                if (!extracted.Success) return extracted.FailureReason ?? UniversityCardReadResult.Unreadable;
                if (extracted.IsValid && await CardExistsAsync(extracted.UniversityNumber!, item.Id, token)) return DuplicateCard;
                form.CardOwnerName = extracted.StudentName;
                form.CardOwnerUniversityNumber = extracted.UniversityNumber;
                form.CardOwnerMajor = extracted.Major;
                form.CardOwnerFaculty = extracted.Faculty;
                form.ReviewToken = Guid.NewGuid().ToString("N");
                drafts.Set(form.ReviewToken, new Draft(item.UserId, item.Id, image, CopyReviewForm(form)),
                    new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(20)).SetSize(image.Bytes.Length));
                form.ReviewReady = true;
                form.ConfirmOwner = false;
                return ReviewRequired;
            }
            if (!string.IsNullOrEmpty(form.ReviewToken))
            {
                if (!drafts.TryGetValue(form.ReviewToken, out Draft? draft) || draft == null
                    || draft.UserId != item.UserId || draft.ItemId != item.Id)
                    return "The card review expired. Upload the image again.";
                image = draft.Image;
            }
            else if (creating || !item.IsUniversityCard) return "The card review expired. Upload the image again.";
            form.ReviewReady = true;
            if (!form.ConfirmOwner) return ReviewRequired;
            owner = new(true, form.CardOwnerName?.Trim(), form.CardOwnerUniversityNumber?.Trim(),
                form.CardOwnerMajor?.Trim(), form.CardOwnerFaculty?.Trim());
            if (!owner.IsValid) return "Check the card owner name, 9-digit student number, and major.";
            if (owner.UniversityNumber == reporter)
                return "The university number on the uploaded card cannot be the same as your university number.";
        }

        var oldPath = item.ImagePath;
        string? newPath = null;
        try
        {
            // Serialize confirmed writes for the same card across users and application instances.
            // No schema change is needed; all card writes use this transaction-owned SQL Server lock.
            await using var transaction = db.Database.CurrentTransaction == null
                ? await db.Database.BeginTransactionAsync(token) : null;
            if (changingOffice)
            {
                // Hold the office's read lock until the report commits, so a concurrent deactivation
                // cannot make a newly selected assignment inactive between validation and saving.
                var office = await db.SecurityOffices.FromSqlInterpolated($"SELECT * FROM [SecurityOffices] WITH (HOLDLOCK) WHERE [Id] = {form.SecurityOfficeId}")
                    .AsNoTracking().SingleOrDefaultAsync(token);
                if (office?.IsActive != true) return "Select a valid active security office.";
            }
            if (owner != null)
            {
                var resource = "UniSphere.LostAndFound.Card:" + owner.UniversityNumber;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    DECLARE @result int;
                    EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                    IF @result < 0 THROW 51003, 'Could not acquire university card report lock.', 1;
                    """, token);
                if (await CardExistsAsync(owner.UniversityNumber!, item.Id, token)) return DuplicateCard;
            }
            if (image != null) newPath = await storage.SaveAsync(image, form.IsUniversityCard!.Value, token);
            if (newPath != null)
            {
                // The worker locks the same reservation before deleting. If it won the race,
                // abort instead of associating a key that may already have been deleted.
                var reservation = await db.ImageCleanupJobs.FromSqlInterpolated($"SELECT * FROM [ImageCleanupJobs] WITH (UPDLOCK, HOLDLOCK) WHERE [ImagePath] = {newPath}").SingleOrDefaultAsync(token);
                if (reservation == null || reservation.DeletionClaimed || !reservation.UploadCompleted)
                    throw new IOException("Upload reservation is no longer available for association.");
                db.Remove(reservation);
                ImageCleanup.Enqueue(db, oldPath);
            }
            item.ImagePath = newPath ?? oldPath;
            item.Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim();
            item.FoundLocation = form.FoundLocation.Trim();
            item.SecurityOfficeId = form.SecurityOfficeId;
            item.StudentUniversityNumber = reporter;
            item.IsUniversityCard = form.IsUniversityCard!.Value;
            item.CardOwnerName = owner?.StudentName;
            item.CardOwnerUniversityNumber = owner?.UniversityNumber;
            item.CardOwnerMajor = owner?.Major;
            item.CardOwnerFaculty = owner?.Faculty;
            if (creating)
            {
                item.Status = LostAndFoundStatus.Available;
                item.CreatedAt = DateTime.UtcNow;
                db.LostAndFoundItems.Add(item);
            }
            else
            {
                item.UpdatedAt = DateTime.UtcNow;
                db.Entry(item).Property(x => x.RowVersion).OriginalValue = form.RowVersion!;
            }
            await db.SaveChangesAsync(token);
            if (transaction != null) await transaction.CommitAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            logger?.LogInformation("Lost and Found report save canceled; uploaded-image cleanup remains durable.");
            await AbandonUploadAsync(item, newPath);
            throw;
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException or IOException or UnauthorizedAccessException)
        {
            logger?.LogWarning("Lost and Found report save failed ({FailureType}); image cleanup remains durable.", ex.GetType().Name);
            await AbandonUploadAsync(item, newPath);
            return "The report could not be saved. It may have changed; reload the page and try again.";
        }
        if (form.ReviewToken != null) drafts.Remove(form.ReviewToken);
        await DrainCleanupAsync();
        return null;
    }

    private async Task AbandonUploadAsync(LostAndFoundItem item, string? newPath)
    {
        db.ChangeTracker.Clear();
        if (newPath != null)
        {
            try
            {
                await db.ImageCleanupJobs.Where(x => x.ImagePath == newPath).ExecuteUpdateAsync(
                    update => update.SetProperty(x => x.NotBeforeUtc, DateTimeOffset.UtcNow), CancellationToken.None);
                await DrainCleanupAsync();
            }
            catch (Exception ex) when (ex is DbUpdateException or SqlException)
            {
                logger?.LogWarning("Uploaded-image cleanup remains queued ({FailureType}).", ex.GetType().Name);
            }
        }
        db.Entry(item).State = EntityState.Detached;
    }

    private async Task DrainCleanupAsync()
    {
        // Durable intent is already committed; an unavailable worker/database cannot undo a saved report.
        try { if (db.Database.CurrentTransaction == null) await new ImageCleanup(db, storage).DrainAsync(CancellationToken.None); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { logger?.LogWarning("Deferred image cleanup remains queued ({FailureType}).", ex.GetType().Name); }
    }

    public async Task<bool> DeleteAsync(LostAndFoundItem item, CancellationToken token)
    {
        db.LostAndFoundItems.Remove(item);
        ImageCleanup.Enqueue(db, item.ImagePath);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException) { db.Entry(item).State = EntityState.Detached; return false; }
        await DrainCleanupAsync();
        return true;
    }
}
