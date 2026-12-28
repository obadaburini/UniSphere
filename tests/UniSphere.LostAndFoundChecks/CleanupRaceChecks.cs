using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.Services.Storage;
using UniSphere.ViewModels.LostAndFound;

internal static class CleanupRaceChecks
{
    public static async Task RunAsync(ApplicationDbContext seed, ILostAndFoundImageStorage storage, FixtureBlobStorage blobs,
        byte[] png, Action<bool, string> check)
    {
        var office = new SecurityOffice { Name = "Race fixture" }; seed.Add(office); await seed.SaveChangesAsync();
        var connection = seed.Database.GetConnectionString();
        ApplicationDbContext Context(IInterceptor? interceptor = null)
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection);
            if (interceptor != null) options.AddInterceptors(interceptor);
            return new(options.Options);
        }
        LostAndFoundForm Form() => new() { IsUniversityCard = false, SecurityOfficeId = office.Id, FoundLocation = "Synthetic race fixture",
            Image = new FormFile(new MemoryStream(png), 0, png.Length, "Image", "fixture.png") { Headers = new HeaderDictionary(), ContentType = "image/png" } };
        async Task Due(string key)
        {
            await using var context = Context();
            await context.ImageCleanupJobs.Where(x => x.ImagePath == key).ExecuteUpdateAsync(u => u.SetProperty(x => x.NotBeforeUtc, DateTimeOffset.UtcNow));
        }
        async Task DrainAll()
        {
            await using var context = Context();
            await context.ImageCleanupJobs.ExecuteUpdateAsync(u => u.SetProperty(x => x.NotBeforeUtc, DateTimeOffset.UtcNow));
            await new ImageCleanup(context, storage).DrainAsync();
        }

        // Upload has returned, but the report has not yet acquired its reservation.
        // Delete succeeds externally; SQL persistence of that deletion then fails.
        await using (var writer = Context())
        {
            var gate = new ReturnGate(storage);
            var item = new LostAndFoundItem { UserId = "reporter" };
            var saving = new LostAndFoundWorkflow(writer, gate, new UnusedReader()).SaveAsync(Form(), item, true, default);
            try
            {
                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                await Due(gate.Key!);
                await using (var cleaner = Context(new FailDeletedJob(gate.Key!)))
                {
                    try { await new ImageCleanup(cleaner, storage).DrainAsync(); throw new Exception("Failure injection did not run"); }
                    catch (DbUpdateException) { }
                }
            }
            finally { gate.Release.TrySetResult(); }
            var error = await saving.WaitAsync(TimeSpan.FromSeconds(15));
            check(await blobs.ReadAsync(gate.Key!, default) == null, "Fault injection deleted the target blob before SQL completion failed");
            check(error != null && !await seed.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.ImagePath == gate.Key),
                "Delete followed by SQL failure cannot leave a bindable reservation or a report referencing a missing image");
            await DrainAll();
            check(await blobs.ReadAsync(gate.Key!, default) == null && !await seed.ImageCleanupJobs.AnyAsync(x => x.ImagePath == gate.Key),
                "Durably claimed deletion can be retried after SQL completion failure");
        }

        // A stale tracked retry time must not override the persisted backoff.
        var deferredKey = await storage.SaveAsync(new(png, ".png", "image/png"), false, default);
        await Due(deferredKey);
        await using (var staleWorker = Context())
        {
            await staleWorker.ImageCleanupJobs.SingleAsync(x => x.ImagePath == deferredKey);
            await using (var newer = Context())
                await newer.ImageCleanupJobs.Where(x => x.ImagePath == deferredKey).ExecuteUpdateAsync(u => u.SetProperty(x => x.NotBeforeUtc, DateTimeOffset.UtcNow.AddHours(1)));
            await new ImageCleanup(staleWorker, storage).DrainAsync();
            check(await blobs.ReadAsync(deferredKey, default) != null, "Worker respects authoritative persisted retry time rather than tracked state");
        }
        await DrainAll();

        // If committing a claim fails, external deletion must not have started.
        await using (var writer = Context())
        {
            var gate = new ReturnGate(storage);
            var item = new LostAndFoundItem { UserId = "reporter" };
            var saving = new LostAndFoundWorkflow(writer, gate, new UnusedReader()).SaveAsync(Form(), item, true, default);
            try
            {
                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15)); await Due(gate.Key!);
                await using var cleaner = Context(new FailClaim(gate.Key!));
                try { await new ImageCleanup(cleaner, storage).DrainAsync(); throw new Exception("Claim failure injection did not run"); }
                catch (DbUpdateException) { }
                check(await blobs.ReadAsync(gate.Key!, default) != null && await seed.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == gate.Key && !x.DeletionClaimed),
                    "Failed claim persistence prevents external deletion and leaves association safe");
            }
            finally { gate.Release.TrySetResult(); }
            check(await saving.WaitAsync(TimeSpan.FromSeconds(15)) == null && await blobs.ReadAsync(item.ImagePath, default) != null,
                "Writer can safely associate after a rolled-back claim");
            await new LostAndFoundWorkflow(writer, storage, new UnusedReader()).DeleteAsync(item, default);
        }

        // A worker wins the reservation race normally; association must fail closed.
        await using (var writer = Context())
        {
            var gate = new ReturnGate(storage);
            var saving = new LostAndFoundWorkflow(writer, gate, new UnusedReader()).SaveAsync(Form(), new() { UserId = "reporter" }, true, default);
            try
            {
                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                await Due(gate.Key!); await DrainAll();
            }
            finally { gate.Release.TrySetResult(); }
            check(await saving.WaitAsync(TimeSpan.FromSeconds(15)) != null && !await seed.LostAndFoundItems.AnyAsync(x => x.ImagePath == gate.Key),
                "Cleanup winning before association rejects the report write");
        }

        // Upload completes after a delete of a still-missing blob. Its durable claim
        // must survive that first delete and capture the late upload for a retry.
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? lateKey = null;
        blobs.BeforeUpload = async key => { lateKey = key; entered.TrySetResult(); await release.Task; };
        await using (var writer = Context())
        {
            var saving = new LostAndFoundWorkflow(writer, storage, new UnusedReader()).SaveAsync(Form(), new() { UserId = "reporter" }, true, default);
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                check(await seed.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == lateKey && !x.UploadCompleted),
                    "In-flight upload is durably distinguishable from a completed upload");
                await Due(lateKey!); await DrainAll();
                check(await seed.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.ImagePath == lateKey && x.DeletionClaimed),
                    "Deletion of a missing in-flight blob retains its irreversible claim");
            }
            finally { release.TrySetResult(); blobs.BeforeUpload = null; }
            check(await saving.WaitAsync(TimeSpan.FromSeconds(15)) != null && !await seed.LostAndFoundItems.AnyAsync(x => x.ImagePath == lateKey),
                "Upload completing after cleanup cannot associate the claimed image");
            check(await blobs.ReadAsync(lateKey!, default) != null, "Fixture reproduces late blob creation after the first delete");
            await DrainAll();
            check(await blobs.ReadAsync(lateKey!, default) == null && !await seed.ImageCleanupJobs.AnyAsync(x => x.ImagePath == lateKey),
                "A later cleanup pass removes late bytes and completes its durable claim");
        }

        // Association wins: pause after locking the reservation, before report SQL.
        var associationGate = new SaveGate();
        await using (var writer = Context(associationGate))
        {
            var item = new LostAndFoundItem { UserId = "reporter" };
            var saving = new LostAndFoundWorkflow(writer, storage, new UnusedReader()).SaveAsync(Form(), item, true, default);
            await associationGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            var key = item.ImagePath;
            Task cleaning;
            // Its row is already locked; use an earlier due time set by the fixture
            // inside the writer transaction, and let the worker block on that lock.
            var observed = new LockObserved();
            await using var cleaner = Context(observed);
            cleaning = new ImageCleanup(cleaner, storage).DrainAsync();
            try
            {
                // The due-ID scan may block before the lock query, so observe either.
                await observed.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
                check(!cleaning.IsCompleted, "Cleanup waits while association owns the reservation transaction");
            }
            finally { associationGate.Release.TrySetResult(); }
            check(await saving.WaitAsync(TimeSpan.FromSeconds(15)) == null, "Association that won the lock commits successfully");
            await cleaning.WaitAsync(TimeSpan.FromSeconds(15));
            check(await seed.LostAndFoundItems.AsNoTracking().AnyAsync(x => x.Id == item.Id) && await blobs.ReadAsync(key, default) != null,
                "Cleanup cannot delete the successfully associated image");
            await new LostAndFoundWorkflow(writer, storage, new UnusedReader()).DeleteAsync(item, default);
        }
    }

    private sealed class FailDeletedJob(string key) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
            => data.Context!.ChangeTracker.Entries<ImageCleanupJob>().Any(x => x.State == EntityState.Deleted && x.Entity.ImagePath == key)
                ? throw new DbUpdateException("Synthetic cleanup completion failure") : ValueTask.FromResult(result);
    }
    private sealed class FailClaim(string key) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
            => data.Context!.ChangeTracker.Entries<ImageCleanupJob>().Any(x => x.State == EntityState.Modified && x.Entity.ImagePath == key && x.Entity.DeletionClaimed)
                ? throw new DbUpdateException("Synthetic claim persistence failure") : ValueTask.FromResult(result);
    }
    private sealed class SaveGate : SaveChangesInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<LostAndFoundItem>().Any(x => x.State == EntityState.Added))
            {
                // Use this save's own connection/transaction, without overlapping EF
                // operations on the writer context from a second asynchronous flow.
                using var command = data.Context.Database.GetDbConnection().CreateCommand();
                command.Transaction = Microsoft.EntityFrameworkCore.Storage.DbContextTransactionExtensions.GetDbTransaction(data.Context.Database.CurrentTransaction!);
                command.CommandText = "UPDATE ImageCleanupJobs SET NotBeforeUtc = SYSDATETIMEOFFSET() WHERE ImagePath = @key";
                var parameter = command.CreateParameter(); parameter.ParameterName = "@key";
                parameter.Value = data.Context.ChangeTracker.Entries<LostAndFoundItem>().Single(x => x.State == EntityState.Added).Entity.ImagePath;
                command.Parameters.Add(parameter);
                await command.ExecuteNonQueryAsync(token);
                Entered.TrySetResult(); await Release.Task.WaitAsync(token);
            }
            return result;
        }
    }
    private sealed class LockObserved : DbCommandInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command,
            CommandEventData data, InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken token = default)
        { if (command.CommandText.Contains("ImageCleanupJobs")) Entered.TrySetResult(); return ValueTask.FromResult(result); }
    }
    private sealed class ReturnGate(ILostAndFoundImageStorage inner) : ILostAndFoundImageStorage
    {
        public string? Key;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<string> SaveAsync(ValidatedLostAndFoundImage image, bool privateImage, CancellationToken token)
        { Key = await inner.SaveAsync(image, privateImage, token); Entered.TrySetResult(); await Release.Task.WaitAsync(token); return Key; }
        public Task<ValidatedLostAndFoundImage> ValidateAsync(IFormFile file, CancellationToken token) => inner.ValidateAsync(file, token);
        public Task DeleteAsync(string key) => inner.DeleteAsync(key);
        public Task<bool> TryDeleteAsync(string key) => inner.TryDeleteAsync(key);
        public Task<byte[]?> ReadAsync(string key, CancellationToken token) => inner.ReadAsync(key, token);
        public Task<byte[]?> ReadPrivateAsync(string key, CancellationToken token) => inner.ReadPrivateAsync(key, token);
        public Task<StoredImage?> OpenReadAsync(string key, bool privateOnly, string? etag, CancellationToken token) => inner.OpenReadAsync(key, privateOnly, etag, token);
    }
    private sealed class UnusedReader : IUniversityCardReader
    {
        public Task<UniversityCardReadResult> ReadAsync(byte[] image, string type, CancellationToken token) => throw new Exception("OCR is not part of cleanup fixtures");
    }
}
