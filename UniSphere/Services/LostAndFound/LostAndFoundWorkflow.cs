using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

namespace UniSphere.Services.LostAndFound;

public sealed class LostAndFoundWorkflow(ApplicationDbContext db, ILostAndFoundImageStorage storage, IUniversityCardReader reader)
{
    public const string ReviewRequired = "Review the extracted card owner information and confirm.";
    public const string DuplicateCard = "This university ID card has already been reported. Your upload was not saved.";

    private Task<bool> CardExistsAsync(string universityNumber, int excludingItemId, CancellationToken token) =>
        db.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.IsUniversityCard && x.Id != excludingItemId
            && x.CardOwnerUniversityNumber == universityNumber, token);
    private sealed record Draft(string UserId, int ItemId, ValidatedLostAndFoundImage Image, LostAndFoundForm Form);
    private static readonly MemoryCache Drafts = new(new MemoryCacheOptions { SizeLimit = 50 * 1024 * 1024 });

    public LostAndFoundForm? GetReviewForm(string reviewToken, string userId, int itemId)
    {
        if (!Drafts.TryGetValue(reviewToken, out Draft? draft) || draft == null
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
        if (!await db.SecurityOffices.AnyAsync(x => x.Id == form.SecurityOfficeId, token)) return "Select a valid security office.";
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
                catch (Exception ex) when (ex is not OutOfMemoryException) { return UniversityCardReadResult.Unreadable; }
                if (!extracted.Success) return extracted.FailureReason ?? UniversityCardReadResult.Unreadable;
                if (extracted.IsValid && await CardExistsAsync(extracted.UniversityNumber!, item.Id, token)) return DuplicateCard;
                form.CardOwnerName = extracted.StudentName;
                form.CardOwnerUniversityNumber = extracted.UniversityNumber;
                form.CardOwnerMajor = extracted.Major;
                form.CardOwnerFaculty = extracted.Faculty;
                form.ReviewToken = Guid.NewGuid().ToString("N");
                Drafts.Set(form.ReviewToken, new Draft(item.UserId, item.Id, image, CopyReviewForm(form)),
                    new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(20)).SetSize(image.Bytes.Length));
                form.ReviewReady = true;
                form.ConfirmOwner = false;
                return ReviewRequired;
            }
            if (!string.IsNullOrEmpty(form.ReviewToken))
            {
                if (!Drafts.TryGetValue(form.ReviewToken, out Draft? draft) || draft == null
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
            await using var transaction = owner != null && db.Database.CurrentTransaction == null
                ? await db.Database.BeginTransactionAsync(token) : null;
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
        catch (Exception ex) when (ex is DbUpdateException or SqlException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            if (newPath != null) await storage.DeleteAsync(newPath);
            db.Entry(item).State = EntityState.Detached;
            return "The report could not be saved. It may have changed; reload the page and try again.";
        }
        if (form.ReviewToken != null) Drafts.Remove(form.ReviewToken);
        if (newPath != null && oldPath.Length > 0) await storage.DeleteAsync(oldPath);
        return null;
    }

    public async Task<bool> DeleteAsync(LostAndFoundItem item, CancellationToken token)
    {
        db.LostAndFoundItems.Remove(item);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException) { db.Entry(item).State = EntityState.Detached; return false; }
        await storage.DeleteAsync(item.ImagePath);
        return true;
    }
}
