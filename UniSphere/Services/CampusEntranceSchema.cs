using Microsoft.EntityFrameworkCore;
using UniSphere.Data;

namespace UniSphere.Services;

// Read the actual schema, including databases created without EF migration history.
// Do not cache: applying the migration should enable sections without an application restart.
public static class CampusEntranceSchema
{
    public const string AdminMessage = "Entrance section assignments are unavailable until the database update is applied. Existing entrances can still be viewed and edited.";
    public const string RoutingMessage = "Section-specific navigation is temporarily unavailable. Please contact Campus administration.";

    public static async Task<bool> SectionsAvailableAsync(ApplicationDbContext db, CancellationToken ct = default) =>
        await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID(N'CampusEntranceSections', N'U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync(ct) == 1;
}
