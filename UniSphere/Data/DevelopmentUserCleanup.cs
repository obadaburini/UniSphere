using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using UniSphere.Models;
namespace UniSphere.Data;

// Explicit development command only; never delete users during application startup.
public static class DevelopmentUserCleanup
{
    public static async Task RunAsync(IServiceProvider services, string? expectedDigest)
    {
        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("User cleanup is development-only.");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var admin = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == DbInitializer.AdminEmail.ToUpperInvariant());
        if (admin == null || !admin.EmailConfirmed || !await db.UserRoles.AnyAsync(x => x.UserId == admin.Id && db.Roles.Any(r => r.Id == x.RoleId && r.Name == "SuperAdmin")))
            throw new InvalidOperationException("Seed and verify the primary administrator before cleanup.");
        // Validate live FK tables and columns, rather than relying solely on the EF model.
        var references = await db.Database.SqlQueryRaw<string>("""
            SELECT OBJECT_SCHEMA_NAME(f.parent_object_id) + '.' + OBJECT_NAME(f.parent_object_id) + '.' + c.name AS [Value]
            FROM sys.foreign_keys f JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
            JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
            WHERE f.referenced_object_id = OBJECT_ID(N'dbo.AspNetUsers')
            """).ToListAsync();
        string[] known = ["dbo.AspNetUserClaims.UserId", "dbo.AspNetUserLogins.UserId", "dbo.AspNetUserTokens.UserId", "dbo.AspNetUserRoles.UserId", "dbo.LostAndFoundItems.UserId", "dbo.DriverProfiles.ApplicationUserId"];
        if (references.Any(x => !known.Contains(x))) throw new InvalidOperationException("Unreviewed user foreign key; cleanup stopped.");
        var users = await db.Users.Where(x => x.Id != admin.Id).OrderBy(x => x.Id).ToListAsync();
        var ids = users.Select(x => x.Id).ToArray();
        var reports = await db.LostAndFoundItems.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var drivers = await db.DriverProfiles.Where(x => ids.Contains(x.ApplicationUserId)).ToListAsync();
        var driverIds = drivers.Select(x => x.Id).ToArray();
        var trips = await db.Trips.Where(x => driverIds.Contains(x.DriverProfileId)).ToListAsync();
        var claims = await db.UserClaims.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var logins = await db.UserLogins.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var tokens = await db.UserTokens.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var roles = await db.UserRoles.Where(x => ids.Contains(x.UserId)).ToListAsync();
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("|", ids) + $"|{reports.Count}|{drivers.Count}|{trips.Count}|{claims.Count}|{logins.Count}|{tokens.Count}|{roles.Count}")));
        Console.WriteLine($"Candidates: {users.Count}; reports: {reports.Count}; driver profiles: {drivers.Count}; driver trips: {trips.Count}; claims: {claims.Count}; logins: {logins.Count}; tokens: {tokens.Count}; memberships: {roles.Count}.");
        foreach (var user in users) Console.WriteLine($"Remove: {user.Email ?? user.UserName ?? user.Id}");
        Console.WriteLine("Reviewed foreign keys: " + string.Join(", ", references));
        Console.WriteLine("Cleanup review digest: " + digest);
        if (expectedDigest == null) return;
        if (!string.Equals(expectedDigest, digest, StringComparison.Ordinal)) throw new InvalidOperationException("Impact changed; rerun report.");
        db.Trips.RemoveRange(trips);
        db.LostAndFoundItems.RemoveRange(reports);
        await db.SaveChangesAsync();
        db.DriverProfiles.RemoveRange(drivers);
        db.UserClaims.RemoveRange(claims); db.UserLogins.RemoveRange(logins);
        db.UserTokens.RemoveRange(tokens); db.UserRoles.RemoveRange(roles);
        await db.SaveChangesAsync();
        db.Users.RemoveRange(users);
        await db.SaveChangesAsync();
        if (await db.Users.CountAsync() != 1) throw new InvalidOperationException("Cleanup postcondition failed.");
        await transaction.CommitAsync();
        Console.WriteLine($"Cleanup committed. Only {DbInitializer.AdminEmail} remains. Schema, buildings, routes and security-office definitions preserved.");
    }
}