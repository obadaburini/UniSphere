using System.Data.Common;
using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.Campus;
using UniSphere.Models.LostAndFound;
using UniSphere.Services;
using UniSphere.Services.LostAndFound;
using UniSphere.ViewModels.LostAndFound;

internal sealed class QueryMetrics : DbCommandInterceptor
{
    public int Count;
    public List<double> CommandMilliseconds { get; } = [];
    public void Reset() { Count = 0; CommandMilliseconds.Clear(); }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
        InterceptionResult<DbDataReader> result, CancellationToken token = default)
    { Count++; return ValueTask.FromResult(result); }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData data,
        DbDataReader result, CancellationToken token = default)
    { CommandMilliseconds.Add(data.Duration.TotalMilliseconds); return ValueTask.FromResult(result); }
}

internal static class AuditDataChecks
{
    public static async Task RunAsync(ApplicationDbContext db, ILostAndFoundImageStorage storage, IUniversityCardReader reader,
        QueryMetrics metrics, byte[] png, IServiceProvider provider, Action<bool, string> check)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var office = new SecurityOffice { Name = "Audit fixture" };
        db.Add(office); await db.SaveChangesAsync();
        var date = DateTime.UtcNow;
        for (var i = 0; i < 1000; i++) db.Add(new LostAndFoundItem { UserId = i % 2 == 0 ? "reporter" : "other",
            StudentUniversityNumber = "202301183", SecurityOfficeId = office.Id, FoundLocation = "Fixture", CreatedAt = date,
            ImagePath = "", IsUniversityCard = i % 3 == 0, CardOwnerUniversityNumber = i % 3 == 0 ? "202212345" : null });
        await db.SaveChangesAsync();
        var workflow = new LostAndFoundWorkflow(db, storage, reader);
        var controller = new UniSphere.Controllers.LostAndFoundController(db, workflow, storage)
        { ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "reporter")], "Fixture")) } } };
        var baselineQuery = UniSphere.Controllers.LostAndFoundController.StudentProjection(db.LostAndFoundItems.AsNoTracking()
            .Where(x => x.Status == LostAndFoundStatus.Available).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id), "reporter");
        var session = await db.Database.SqlQueryRaw<int>("SELECT CAST(@@SPID AS int) AS Value").SingleAsync();
        await using var waits = await SqlWaitSampler.StartAsync(db.Database.GetConnectionString()!, session);
        metrics.Reset(); var watch = Stopwatch.StartNew();
        var before = await baselineQuery.ToListAsync(); var beforeMs = watch.Elapsed.TotalMilliseconds; var beforeQueries = metrics.Count;
        var beforeCommandMs = metrics.CommandMilliseconds.Sum();
        metrics.Reset(); watch.Restart();
        var first = (List<LostAndFoundSummary>)((ViewResult)await controller.Index(default)).Model!;
        var afterMs = watch.Elapsed.TotalMilliseconds; var afterQueries = metrics.Count;
        var afterCommandMs = metrics.CommandMilliseconds.Sum();
        Console.WriteLine($"DIAG lists: baseline commandMs={beforeCommandMs:F2} totalMs={beforeMs:F2}; page commandMs={afterCommandMs:F2} totalMs={afterMs:F2}");
        for (var repeat = 0; repeat < 3; repeat++)
        {
            metrics.Reset(); watch.Restart();
            await baselineQuery.ToListAsync(); var fullTotal = watch.Elapsed.TotalMilliseconds; var fullCommand = metrics.CommandMilliseconds.Sum();
            metrics.Reset(); watch.Restart();
            await controller.Index(default);
            Console.WriteLine($"DIAG warm {repeat + 1}: baseline commandMs={fullCommand:F2} totalMs={fullTotal:F2}; page commandMs={metrics.CommandMilliseconds.Sum():F2} totalMs={watch.Elapsed.TotalMilliseconds:F2}");
        }
        await waits.StopAsync();
        Console.WriteLine("DIAG SQL waits: " + string.Join(", ", waits.Counts.OrderByDescending(x => x.Value).Select(x => x.Key + "=" + x.Value)));
        var second = (List<LostAndFoundSummary>)((ViewResult)await controller.Index(default, page: 2)).Model!;
        check(first.Count == 24 && first.Select(x => x.Id).SequenceEqual(before.Take(24).Select(x => x.Id)) &&
            !first.Select(x => x.Id).Intersect(second.Select(x => x.Id)).Any(), "SQL pagination is stable across identical timestamps with no duplicate rows");
        var mine = (List<LostAndFoundSummary>)((ViewResult)await controller.Index(default, "mine")).Model!;
        check(mine.All(x => x.IsOwner) && mine.Count == 24, "Pagination preserves ownership filter and private student projection");
        var admin = new UniSphere.Areas.Admin.Controllers.LostAndFoundController(db, workflow, storage);
        var oldest = (List<LostAndFoundItem>)((ViewResult)await admin.Index(null, default, sort: "oldest")).Model!;
        check(oldest.Count == 24 && oldest.Select(x => x.Id).SequenceEqual(before.OrderBy(x => x.Id).Take(24).Select(x => x.Id)), "Admin SQL pagination preserves oldest sort and stable ID tie break");
        Console.WriteLine($"METRIC lists: before queries={beforeQueries} rows={before.Count} bytes={JsonSerializer.SerializeToUtf8Bytes(before).Length} elapsedMs={beforeMs:F2}; after queries={afterQueries} rows={first.Count} bytes={JsonSerializer.SerializeToUtf8Bytes(first).Length} elapsedMs={afterMs:F2}");

        var oldCulture = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            foreach (var culture in new[] { "en", "ar" })
            {
                System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(culture);
                var text = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<UniSphere.SharedResource>>(provider);
                admin.ControllerContext = new() { HttpContext = new DefaultHttpContext { RequestServices = provider } };
                admin.ModelState.Clear();
                await admin.AddOffice(new() { Name = office.Name }, default);
                check(admin.ModelState.Values.SelectMany(x => x.Errors).Any(x => x.ErrorMessage == text["The office could not be added. Check whether that name already exists."].Value),
                    culture + " duplicate office error is localized at ModelState creation");
                admin.ModelState.Clear();
                await admin.DeleteOffice(office.Id, default);
                check(admin.ModelState.Values.SelectMany(x => x.Errors).Any(x => x.ErrorMessage == text["This security office cannot be deleted because it is currently used by Lost and Found items."].Value),
                    culture + " referenced office error is localized");
                var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
                var routes = new UniSphere.Controllers.CampusRoutingController(
                    new CampusRoutingService(db, configuration),
                    new SecurityOfficeNavigation(db, configuration),
                    text)
                { ControllerContext = new() { HttpContext = new DefaultHttpContext { RequestServices = provider } } };
                var noLocation = (BadRequestObjectResult)await routes.Route(null, null, null, null, default);
                check(JsonSerializer.Serialize(noLocation.Value).Contains(JsonSerializer.Serialize(text["Click Set My Location before calculating a campus walking route."].Value).Trim('"')),
                    culture + " missing location response is localized");
                var invalid = (BadRequestObjectResult)await routes.Route("invalid", 0, 0, null, default);
                check(JsonSerializer.Serialize(invalid.Value).Contains(JsonSerializer.Serialize(text["Choose Campus Walking Route from an existing building or faculty."].Value).Trim('"')),
                    culture + " invalid route destination is localized");
            }
        }
        finally { System.Globalization.CultureInfo.CurrentUICulture = oldCulture; }

        var building = new Building { Name = "Audit building", Code = "AUDIT-X" };
        building.Aliases.Add(new() { Name = "CustomOnlyAlias", IsActive = true });
        building.Aliases.Add(new() { Name = "InactiveOnlyAlias", IsActive = false });
        building.Aliases.Add(new() { Name = "اسم بديل فقط", IsActive = true });
        db.Add(building); await db.SaveChangesAsync();
        var directory = new CampusDirectory(db);
        foreach (var alias in new[] { "CustomOnlyAlias", "اسم بديل فقط", "InactiveOnlyAlias" })
        {
            var suggestions = await directory.SearchAsync(alias, null, 1, 10, default);
            var page = await directory.SearchAsync(alias, null, 1, 24, default);
            check(suggestions.Select(x => x.BuildingId).SequenceEqual(page.Select(x => x.BuildingId)) &&
                suggestions.Any(x => x.BuildingId == building.Id) == (alias != "InactiveOnlyAlias"), "Physical directory/suggestions agree on active custom alias: " + (alias == "InactiveOnlyAlias" ? "inactive" : "active"));
        }
        var primary = new Building { Name = "Primary wing", Code = "أ" };
        var wing = new Building { Name = "Secondary wing", Code = "ب" };
        wing.Aliases.Add(new() { Name = "WingOnlyAlias", IsActive = true });
        db.AddRange(primary, wing); await db.SaveChangesAsync();
        var grouped = await directory.SearchAsync("WingOnlyAlias", null, 1, 1, default);
        check(grouped.Count == 1 && grouped[0].BuildingId == primary.Id && grouped[0].Code.Contains("أ") && grouped[0].Code.Contains("ب"),
            "Alias-only pagination retains the entire physical building and both wing codes");
        for (var i = 0; i < 100; i++)
        {
            var entry = new Building { Name = "Catalog fixture " + i.ToString("D3"), Code = "AUD-CATALOG-" + i };
            for (var j = 0; j < 5; j++) entry.Contents.Add(new() { Name = "Fixture content " + j });
            db.Add(entry);
        }
        await db.SaveChangesAsync();
        metrics.Count = 0; watch.Restart();
        var wholeDirectory = await directory.PhysicalAsync(default);
        var oldDirectoryMs = watch.Elapsed.TotalMilliseconds; var oldDirectoryQueries = metrics.Count;
        metrics.Count = 0; watch.Restart();
        var directoryPage = await directory.SearchAsync(null, null, 1, 24, default);
        var newDirectoryMs = watch.Elapsed.TotalMilliseconds; var newDirectoryQueries = metrics.Count;
        check(directoryPage.Count == 24 && directoryPage.Select(x => x.BuildingId).SequenceEqual(wholeDirectory.Take(24).Select(x => x.BuildingId)),
            "Reduced directory hydration preserves complete, ordered physical groups");
        Console.WriteLine($"METRIC directory: before queries={oldDirectoryQueries} rows={wholeDirectory.Count} bytes={JsonSerializer.SerializeToUtf8Bytes(wholeDirectory).Length} elapsedMs={oldDirectoryMs:F2}; after queries={newDirectoryQueries} rows={directoryPage.Count} bytes={JsonSerializer.SerializeToUtf8Bytes(directoryPage).Length} elapsedMs={newDirectoryMs:F2}");
        metrics.Count = 0; watch.Restart();
        var detail = await directory.PhysicalDestinationAsync(primary.Id, default);
        check(detail?.BuildingId == primary.Id && detail.Code.Contains("ب"), "Targeted destination load retains the full physical group");
        Console.WriteLine($"METRIC destination: before queries={oldDirectoryQueries} rows={wholeDirectory.Count} elapsedMs={oldDirectoryMs:F2}; after queries={metrics.Count} rows={(detail == null ? 0 : 1)} bytes={JsonSerializer.SerializeToUtf8Bytes(detail).Length} elapsedMs={watch.Elapsed.TotalMilliseconds:F2}");
        var clock = new DraftClock();
#pragma warning disable CS0618
        using var cache = new MemoryCache(new MemoryCacheOptions { Clock = clock, SizeLimit = 50 * 1024 * 1024 });
#pragma warning restore CS0618
        var draftWorkflow = new LostAndFoundWorkflow(db, storage, reader, new(cache));
        var form = new LostAndFoundForm { IsUniversityCard = true, SecurityOfficeId = office.Id, FoundLocation = "Fixture",
            Image = new FormFile(new MemoryStream(png), 0, png.Length, "Image", "fixture.png") { Headers = new HeaderDictionary(), ContentType = "image/png" } };
        var item = new LostAndFoundItem { UserId = "reporter" };
        // Avoid the duplicate-card fixture above while staging the OCR draft.
        await db.LostAndFoundItems.Where(x => x.IsUniversityCard).ExecuteDeleteAsync();
        check(await draftWorkflow.SaveAsync(form, item, true, default) == LostAndFoundWorkflow.ReviewRequired, "OCR draft stages before permanent upload");
        check(draftWorkflow.GetReviewForm(form.ReviewToken!, "other", 0) == null && draftWorkflow.GetReviewForm(form.ReviewToken!, "reporter", 1) == null,
            "Review draft is bound to its user and item");
        using var restartedCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 50 * 1024 * 1024 });
        check(new LostAndFoundWorkflow(db, storage, reader, new(restartedCache)).GetReviewForm(form.ReviewToken!, "reporter", 0) == null,
            "Process restart loses drafts and requires a new upload");
        clock.UtcNow = clock.UtcNow.AddMinutes(21);
        check(draftWorkflow.GetReviewForm(form.ReviewToken!, "reporter", 0) == null, "Review draft expires after twenty minutes");
        await transaction.RollbackAsync(); db.ChangeTracker.Clear();
    }
#pragma warning disable CS0618
    private sealed class DraftClock : Microsoft.Extensions.Internal.ISystemClock { public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow; }
#pragma warning restore CS0618
}
