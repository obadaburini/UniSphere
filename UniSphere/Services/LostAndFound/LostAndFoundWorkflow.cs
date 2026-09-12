using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

namespace UniSphere.Services.LostAndFound;

public sealed class LostAndFoundWorkflow(ApplicationDbContext db, ILostAndFoundImageStorage storage, IUniversityCardReader reader)
{
    public async Task<string?> SaveAsync(LostAndFoundForm form, LostAndFoundItem item, bool creating, CancellationToken token)
    {
        var validation = new List<ValidationResult>();
        if (!Validator.TryValidateObject(form, new ValidationContext(form), validation, true))
            return validation[0].ErrorMessage;
        if (!await db.SecurityOffices.AnyAsync(x => x.Id == form.SecurityOfficeId, token)) return "Select a valid security office.";
        if ((creating || item.IsUniversityCard != form.IsUniversityCard) && form.Image == null)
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
        var reporter = creating ? form.StudentUniversityNumber : item.StudentUniversityNumber;
        UniversityCardReadResult? owner = null;
        if (form.IsUniversityCard == true)
        {
            if (image != null)
            {
                try { owner = await reader.ReadAsync(image.Bytes, image.ContentType, token); }
                catch (Exception ex) when (ex is not OutOfMemoryException) { return UniversityCardReadResult.Unreadable; }
            }
            else owner = new(true, item.CardOwnerName, item.CardOwnerUniversityNumber, item.CardOwnerMajor, item.CardOwnerFaculty);
            if (!owner.IsValid) return UniversityCardReadResult.Unreadable;
            if (owner.UniversityNumber == reporter)
                return "The university number on the uploaded card cannot be the same as your university number.";
        }

        var oldPath = item.ImagePath;
        string? newPath = null;
        try
        {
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
        }
        catch (Exception ex) when (ex is DbUpdateException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            if (newPath != null) storage.Delete(newPath);
            db.Entry(item).State = EntityState.Detached;
            return "The report could not be saved. It may have changed; reload the page and try again.";
        }
        if (newPath != null && oldPath.Length > 0) storage.Delete(oldPath);
        return null;
    }

    public async Task<bool> DeleteAsync(LostAndFoundItem item, CancellationToken token)
    {
        db.LostAndFoundItems.Remove(item);
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException) { db.Entry(item).State = EntityState.Detached; return false; }
        storage.Delete(item.ImagePath);
        return true;
    }
}
