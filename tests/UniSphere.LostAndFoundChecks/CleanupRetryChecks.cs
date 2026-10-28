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

        var usedKey = await storage.SaveAsync(new(png, ".png", "image/png"), false, default);
        var office = new SecurityOffice { Name = "Cleanup fixture" }; db.Add(office); await db.SaveChangesAsync();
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
    }
    private sealed class UnusedReader : IUniversityCardReader
    {
        public Task<UniversityCardReadResult> ReadAsync(byte[] image, string contentType, CancellationToken token) => throw new Exception("OCR should not run for ordinary items");
    }
}
