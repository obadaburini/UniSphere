using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Models;
namespace UniSphere.Data;

// Explicit command only. Never invoked by normal application startup.
public static class StudentAccountCleanup
{
    private const string ArchiveId = "unisphere-deleted-student-history";
    public static async Task RunAsync(IServiceProvider services, string? expectedDigest)
    {
        if (expectedDigest != null)
            throw new InvalidOperationException("Cleanup is read-only. Account deletion is disabled while the configured database is unavailable.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var protectedEmail = config["AdminSeed:Email"]?.Trim().ToUpperInvariant();
        var candidates = await db.Users.Where(u => u.Id != ArchiveId && (protectedEmail == null || u.NormalizedEmail != protectedEmail)
            && !db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name != RoleNames.Student)))
            .OrderBy(u => u.Id).ToListAsync();
        var ids = candidates.Select(x => x.Id).ToArray();
        var admins = await db.Users.CountAsync(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId
            && (r.Name == RoleNames.Admin || r.Name == RoleNames.SuperAdmin || r.Name == RoleNames.CampusAdmin || r.Name == RoleNames.LostFoundAdmin))));
        var reports = await db.LostAndFoundItems.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var drivers = await db.DriverProfiles.Where(x => ids.Contains(x.ApplicationUserId)).ToListAsync();
        var claims = await db.UserClaims.CountAsync(x => ids.Contains(x.UserId));
        var logins = await db.UserLogins.CountAsync(x => ids.Contains(x.UserId));
        var tokens = await db.UserTokens.CountAsync(x => ids.Contains(x.UserId));
        var memberships = await db.UserRoles.CountAsync(x => ids.Contains(x.UserId));
        // Inspect actual database FKs, including tables not represented by the EF model.
        var references = await db.Database.SqlQueryRaw<string>("""
            SELECT OBJECT_NAME(parent_object_id) AS [Value] FROM sys.foreign_keys
            WHERE referenced_object_id = OBJECT_ID(N'dbo.AspNetUsers')
            """).ToListAsync();
        string[] known = ["AspNetUserClaims", "AspNetUserLogins", "AspNetUserTokens", "AspNetUserRoles", "LostAndFoundItems", "DriverProfiles"];
        if (references.Any(x => !known.Contains(x))) throw new InvalidOperationException("Cleanup stopped: an unreviewed user foreign key exists.");
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", ids)
            + $"|{reports.Count}|{drivers.Count}|{claims}|{logins}|{tokens}|{memberships}")));
        Console.WriteLine($"Student/ordinary accounts: {ids.Length}; Admin accounts: {admins}; Found reports: {reports.Count}; University cards: {reports.Count(x => x.IsUniversityCard)}; Driver profiles: {drivers.Count}; Claims: {claims}; Logins: {logins}; Tokens: {tokens}; Memberships: {memberships}.");
        Console.WriteLine("Read-only impact report. No accounts or data are changed. Historical reports under the disabled anonymous account are preserved.");
        Console.WriteLine($"Cleanup review digest: {digest}");
        if (expectedDigest == null) return;
        if (!string.Equals(expectedDigest, digest, StringComparison.Ordinal)) throw new InvalidOperationException("Cleanup impact changed. Run the report again.");
        if (drivers.Count > 0) throw new InvalidOperationException("Cleanup stopped: candidate accounts have driver history requiring individual review.");
        if (reports.Count > 0)
        {
            if (!await db.Users.AnyAsync(x => x.Id == ArchiveId))
                db.Users.Add(new ApplicationUser { Id = ArchiveId, UserName = ArchiveId, NormalizedUserName = ArchiveId.ToUpperInvariant(),
                    FullName = "Deleted student", LockoutEnabled = true, LockoutEnd = DateTimeOffset.MaxValue, SecurityStamp = Guid.NewGuid().ToString() });
            foreach (var report in reports) { report.UserId = ArchiveId; report.StudentUniversityNumber = ""; }
            await db.SaveChangesAsync();
        }
        db.Users.RemoveRange(candidates);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Cleanup completed: {ids.Length} accounts deleted; {reports.Count} historical reports preserved.");
    }
}
