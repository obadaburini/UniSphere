using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using UniSphere.Data;
using UniSphere.Services;

internal static class MissingEntranceSchemaChecks
{
    // Called only on the suite's disposable LocalDB, inside its rollback transaction.
    public static async Task RunAsync(ApplicationDbContext db, HttpClient client, Action<bool, string> check)
    {
        await db.Database.CurrentTransaction!.CreateSavepointAsync("BeforeMissingEntranceSections");
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE [CampusEntranceSections]");
        try
        {
            check(!await CampusEntranceSchema.SectionsAvailableAsync(db), "Pre-migration schema detected without querying missing relation");
            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "CampusAdmin");
            var buildings = await CampusDirectory.WithStructure(db.Buildings.AsNoTracking()).Where(b => b.IsActive && (b.ReferenceKey == null || !b.ReferenceKey.StartsWith(CampusBuildingNormalizer.ArchivePrefix))).ToListAsync();
            foreach (var building in buildings)
            {
                var response = await client.GetAsync("/Admin/Campus/BuildingDetails/" + building.Id);
                var html = await response.Content.ReadAsStringAsync();
                check(response.StatusCode == HttpStatusCode.OK && html.Contains(CampusEntranceSchema.AdminMessage), "Every building's Admin details opens before migration: " + building.Code);
                check(System.Text.RegularExpressions.Regex.IsMatch(html, "<fieldset[^>]*entrance-sections-help[^>]*disabled"), "Section controls disabled before migration: " + building.Code);
            }
            var farouq = buildings.Single(b => b.Code == "أ");
            var routeUrl = "/CampusRouting/Route?destination=building-" + farouq.Id + "&latitude=-63&longitude=-80";
            var general = await client.GetAsync(routeUrl);
            check(general.StatusCode == HttpStatusCode.OK, "General-building walking route remains available without sections table");
            foreach (var code in new[] { "أ", "ب" })
            {
                var response = await client.GetAsync(routeUrl + "&roomNumber=" + Uri.EscapeDataString(code + "205"));
                var data = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                check(response.StatusCode == HttpStatusCode.BadRequest && data.GetProperty("message").GetString() == CampusEntranceSchema.RoutingMessage,
                    "Explicit wing returns safe localized-capable error instead of wrong route or SQL exception: " + code);
            }
            var entrance = await db.CampusEntrances.AsNoTracking().FirstAsync(e => e.BuildingId == farouq.Id);
            var saveUrl = "/Admin/Campus/SaveEntrance?buildingId=" + farouq.Id;
            var fields = new Dictionary<string, string> { ["Id"] = entrance.Id.ToString(), ["Name"] = "Metadata without migration", ["CampusNodeId"] = entrance.CampusNodeId.ToString(), ["IsActive"] = "true" };
            check((await client.PostAsync(saveUrl, new FormUrlEncodedContent(fields))).StatusCode == HttpStatusCode.Redirect,
                "Existing entrance metadata can be edited before migration");
            check(await db.CampusEntrances.AsNoTracking().AnyAsync(e => e.Id == entrance.Id && e.Name == "Metadata without migration"), "Pre-migration metadata edit persists without touching section relation");
            fields["SectionCodes"] = "أ"; fields["Name"] = "Must not persist";
            check((await client.PostAsync(saveUrl, new FormUrlEncodedContent(fields))).StatusCode == HttpStatusCode.Redirect &&
                !await db.CampusEntrances.AsNoTracking().AnyAsync(e => e.Id == entrance.Id && e.Name == "Must not persist"),
                "Forged section save is rejected without changing entrance metadata before migration");
            var before = buildings.Select(b => (b.Id, b.Code, b.ReferenceKey)).ToArray();
            await CampusBuildingNormalizer.NormalizeAsync(db, buildings);
            check(before.SequenceEqual(buildings.Select(b => (b.Id, b.Code, b.ReferenceKey))), "Startup defers canonical merges until wing ownership can be persisted");
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Database.CurrentTransaction!.RollbackToSavepointAsync("BeforeMissingEntranceSections");
        }
        check(await CampusEntranceSchema.SectionsAvailableAsync(db), "Schema readiness refreshes after table becomes available, without stale cache");
        var restored = await client.GetAsync("/Admin/Campus/BuildingDetails/" + (await db.Buildings.SingleAsync(b => b.Code == "أ")).Id);
        check(restored.StatusCode == HttpStatusCode.OK && !System.Text.RegularExpressions.Regex.IsMatch(await restored.Content.ReadAsStringAsync(), "<fieldset[^>]*entrance-sections-help[^>]*disabled"), "Normal section editor re-enables after schema is restored");
    }
}
