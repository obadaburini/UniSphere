using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;

internal static class CleanupRetryChecks
{
    public static async Task RunAsync(ApplicationDbContext db, ILostAndFoundImageStorage storage, FixtureBlobStorage blobs,
        byte[] png, Action<bool, string> check)
    {
        var key = await storage.SaveAsync(new(png, ".png", "image/png"), false, default);
        check(await db.ImageCleanupJobs.AnyAsync(x => x.ImagePath == key), "Upload cleanup reservation is durable before report association");
        await db.ImageCleanupJobs.Where(x => x.ImagePath == key).ExecuteUpdateAsync(x => x.SetProperty(j => j.NotBeforeUtc, DateTimeOffset.UtcNow));
        blobs.FailDelete = true;
        await new ImageCleanup(db, storage).DrainAsync();
        check(await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == key && x.Attempts == 1) && await blobs.ReadAsync(key, default) != null,
            "Storage failure retains durable cleanup intent and retry count");
        blobs.FailDelete = false;
        await db.ImageCleanupJobs.Where(x => x.ImagePath == key).ExecuteUpdateAsync(x => x.SetProperty(j => j.NotBeforeUtc, DateTimeOffset.UtcNow));
        await using (var restarted = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.Database.GetConnectionString()).Options))
            await new ImageCleanup(restarted, storage).DrainAsync();
        check(!await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == key) && await blobs.ReadAsync(key, default) == null,
            "Cleanup retry succeeds after process/context restart");
        check(await storage.TryDeleteAsync(key), "Repeated deletion of a missing image is idempotent");

        using (var canceledUpload = new CancellationTokenSource())
        {
            blobs.BeforeUpload = _ => { canceledUpload.Cancel(); return Task.CompletedTask; };
            try
            {
                await storage.SaveAsync(new(png, ".png", "image/png"), false, canceledUpload.Token);
                check(false, "Canceled image upload must propagate cancellation");
            }
            catch (OperationCanceledException) when (canceledUpload.IsCancellationRequested) { }
            finally { blobs.BeforeUpload = null; }
        }
        var canceledReservation = await db.ImageCleanupJobs.AsNoTracking().OrderByDescending(x => x.Id).FirstAsync();
        check(!canceledReservation.UploadCompleted && canceledReservation.NotBeforeUtc <= DateTimeOffset.UtcNow,
            "Canceled upload keeps a durable, immediately eligible cleanup reservation");
        await new ImageCleanup(db, storage).DrainAsync();
        check(await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.Id == canceledReservation.Id && x.DeletionClaimed),
            "Canceled in-flight upload retains an irreversible cleanup claim for retry");

        var usedKey = await storage.SaveAsync(new(png, ".png", "image/png"), false, default);
        var office = new SecurityOffice
        {
            Name = "Cleanup fixture", IsActive = true, Latitude = 32.060526, Longitude = 36.156108
        };
        db.Add(office); await db.SaveChangesAsync();
        var item = new LostAndFoundItem { UserId = "reporter", SecurityOfficeId = office.Id, StudentUniversityNumber = "202301183",
            ImagePath = usedKey, FoundLocation = "Fixture", CreatedAt = DateTime.UtcNow };
        db.Add(item); await db.SaveChangesAsync();
        await db.ImageCleanupJobs.Where(x => x.ImagePath == usedKey).ExecuteUpdateAsync(x => x.SetProperty(j => j.NotBeforeUtc, DateTimeOffset.UtcNow));
        await new ImageCleanup(db, storage).DrainAsync();
        check(await blobs.ReadAsync(usedKey, default) != null, "Cleanup never deletes an image referenced by a report");
        blobs.FailDelete = true;
        var workflow = new LostAndFoundWorkflow(db, storage, new UnusedReader());
        var form = new UniSphere.ViewModels.LostAndFound.LostAndFoundForm { IsUniversityCard = false, FoundLocation = "Changed", SecurityOfficeId = office.Id,
            RowVersion = item.RowVersion, Image = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream(png), 0, png.Length, "Image", "fixture.png")
            { Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(), ContentType = "image/png" } };
        check(await workflow.SaveAsync(form, item, false, default) == null && item.ImagePath != usedKey,
            "Image replacement commits while unavailable storage cleanup remains queued");
        check(await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == usedKey), "Image replacement queues the old key transactionally");
        check(await workflow.DeleteAsync(item, default) && await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == item.ImagePath),
            "Report deletion and durable cleanup intent commit together despite storage failure");
        blobs.FailDelete = false;
        db.ChangeTracker.Clear();
        await db.ImageCleanupJobs.ExecuteUpdateAsync(x => x.SetProperty(j => j.NotBeforeUtc, DateTimeOffset.UtcNow));
        await using (var restarted = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.Database.GetConnectionString()).Options))
            await new ImageCleanup(restarted, storage).DrainAsync();
        check(blobs.Count == 0 && !await db.ImageCleanupJobs.AnyAsync(x => x.UploadCompleted), "Restarted worker drains completed replacement and deletion jobs");
        check(!await db.ImageCleanupJobs.AnyAsync(x => !x.DeletionClaimed), "Uncertain uploads retain only irreversible cleanup claims");

        using var canceledReport = new CancellationTokenSource();
        var canceledStorage = new CancelAfterUploadStorage(storage, canceledReport);
        var canceledWorkflow = new LostAndFoundWorkflow(db, canceledStorage, new UnusedReader());
        var canceledItem = new LostAndFoundItem { UserId = "reporter" };
        var canceledForm = new UniSphere.ViewModels.LostAndFound.LostAndFoundForm
        {
            IsUniversityCard = false, FoundLocation = "Canceled upload", SecurityOfficeId = office.Id,
            Image = new Microsoft.AspNetCore.Http.FormFile(new MemoryStream(png), 0, png.Length, "Image", "fixture.png")
            { Headers = new Microsoft.AspNetCore.Http.HeaderDictionary(), ContentType = "image/png" }
        };
        try
        {
            await canceledWorkflow.SaveAsync(canceledForm, canceledItem, true, canceledReport.Token);
            check(false, "Canceled report save must propagate cancellation");
        }
        catch (OperationCanceledException) when (canceledReport.IsCancellationRequested) { }
        check(!await db.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.UserId == "reporter" && x.FoundLocation == "Canceled upload")
              && blobs.Count == 0
              && !await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == canceledStorage.Key),
            "Cancellation after upload propagates and drains the durable unassociated-image cleanup");
    }
    private sealed class UnusedReader : IUniversityCardReader
    {
        public Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken token) => throw new Exception("OCR should not run for ordinary items");
    }

    private sealed class CancelAfterUploadStorage(ILostAndFoundImageStorage inner, CancellationTokenSource cancellation) : ILostAndFoundImageStorage
    {
        public string? Key { get; private set; }
        public Task<ValidatedLostAndFoundImage> ValidateAsync(Microsoft.AspNetCore.Http.IFormFile file, CancellationToken token) =>
            inner.ValidateAsync(file, token);
        public async Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool isPrivate, CancellationToken token)
        {
            var key = await inner.SaveAsync(image, isPrivate, token);
            Key = key;
            cancellation.Cancel();
            return key;
        }
        public Task<byte[]?> ReadPrivateAsync(string path, CancellationToken token) => inner.ReadPrivateAsync(path, token);
        public Task<byte[]?> ReadAsync(string path, CancellationToken token) => inner.ReadAsync(path, token);
        public Task<UniSphere.Services.Storage.StoredImage?> OpenReadAsync(string path, bool privateOnly, string? etag, CancellationToken token) =>
            inner.OpenReadAsync(path, privateOnly, etag, token);
        public Task DeleteAsync(string path) => inner.DeleteAsync(path);
        public Task<bool> TryDeleteAsync(string path) => inner.TryDeleteAsync(path);
    }
}
