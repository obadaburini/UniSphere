using System.Data;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Services.LostAndFound;

public sealed class ImageCleanup(ApplicationDbContext db, ILostAndFoundImageStorage storage)
{
    public static void Enqueue(ApplicationDbContext db, string path)
    {
        if (!string.IsNullOrWhiteSpace(path)) db.Add(new ImageCleanupJob { ImagePath = path });
    }

    public async Task DrainAsync(CancellationToken token = default)
    {
        // Bounded batches; retries survive process restarts. Serialize each job and the
        // reference check with report writes. Never delete a currently referenced key.
        var ids = await db.ImageCleanupJobs.AsNoTracking().Where(x => x.NotBeforeUtc <= DateTimeOffset.UtcNow)
            .OrderBy(x => x.Id).Select(x => x.Id).Take(25).ToListAsync(token);
        foreach (var id in ids)
        {
            string path;
            bool uploadWasComplete;
            // Claim is irreversible and committed BEFORE any external deletion.
            // Association locks this same row and rejects claimed keys.
            await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token))
            {
                var job = await LockAsync(id, token);
                if (job == null || job.NotBeforeUtc > DateTimeOffset.UtcNow) continue;
                if (await db.LostAndFoundItems.AnyAsync(x => x.ImagePath == job.ImagePath, token)
                    || await db.Users.AnyAsync(x => x.ProfileImagePath == job.ImagePath, token))
                {
                    db.Remove(job);
                    await db.SaveChangesAsync(token);
                    await transaction.CommitAsync(token);
                    continue;
                }
                path = job.ImagePath;
                uploadWasComplete = job.UploadCompleted;
                job.DeletionClaimed = true;
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            }
            var deleted = await storage.TryDeleteAsync(path);
            await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token))
            {
                var job = await LockAsync(id, token);
                if (job == null) continue;
                if (deleted && uploadWasComplete) db.Remove(job);
                else
                {
                    // An unfinished upload may create bytes AFTER this delete. Retain
                    // the claim until a delete starts after completion was observed.
                    job.Attempts++;
                    job.NotBeforeUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Min(60L, (long)job.Attempts * 2));
                }
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            }
        }
    }

    private async Task<ImageCleanupJob?> LockAsync(long id, CancellationToken token)
    {
        // A request may have tracked an earlier retry time. Read authoritative state
        // under the lock, including when another worker just deferred this job.
        var tracked = db.ImageCleanupJobs.Local.FirstOrDefault(x => x.Id == id);
        if (tracked != null) db.Entry(tracked).State = EntityState.Detached;
        return await db.ImageCleanupJobs.FromSqlInterpolated($"SELECT * FROM [ImageCleanupJobs] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(token);
    }
}

public sealed class ImageCleanupWorker(IServiceScopeFactory scopes, ILogger<ImageCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ImageCleanup>().DrainAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Image cleanup batch failed ({FailureType}).", ex.GetType().Name); }
            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) break; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
