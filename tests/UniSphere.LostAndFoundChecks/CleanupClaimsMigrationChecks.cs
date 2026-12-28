using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UniSphere.Data;

internal static class CleanupClaimsMigrationChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var connection = new SqlConnectionStringBuilder { DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "UniSphereCleanupMigrationChecks_" + Guid.NewGuid().ToString("N"), IntegratedSecurity = true, TrustServerCertificate = true };
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options);
        try
        {
            var migrator = db.GetService<IMigrator>();
            const string previous = "20261028171315_AddImageCleanupOutbox";
            await migrator.MigrateAsync(previous);
            await db.Database.ExecuteSqlRawAsync("INSERT INTO ImageCleanupJobs (ImagePath, NotBeforeUtc, Attempts) VALUES ('blob/items/00000000000000000000000000000001.png', '2030-01-01', 3)");
            await migrator.MigrateAsync();
            var job = await db.ImageCleanupJobs.AsNoTracking().SingleAsync();
            check(!job.UploadCompleted && !job.DeletionClaimed && job.Attempts == 3 && job.NotBeforeUtc.Year == 2030,
                "Claims migration preserves old jobs without assuming legacy uploads completed");
            var id = job.Id;
            await migrator.MigrateAsync(previous);
            await migrator.MigrateAsync();
            check(await db.ImageCleanupJobs.AsNoTracking().AnyAsync(x => x.Id == id && x.Attempts == 3 && !x.UploadCompleted && !x.DeletionClaimed),
                "Claims migration Down/Up preserves original job data on an isolated database");
            check(!db.Database.HasPendingModelChanges(), "Claims migration snapshot matches the runtime model");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
