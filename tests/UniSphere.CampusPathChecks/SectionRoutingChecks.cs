using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Services;
using System.Net;
using System.Net.Http.Json;
using UniSphere.ViewModels.Campus;

internal static class SectionRoutingChecks
{
    public static async Task HttpAsync(ApplicationDbContext db, HttpClient client, Building farouq, Building khwarizmi, Action<bool, string> check)
    {
        // The HTTP suite supplies isolated records; canonicalization must retain explicit wing input.
        var buildings = await CampusDirectory.WithStructure(db.Buildings).ToListAsync();
        var legacyWing = buildings.Single(b => b.Code == "ب");
        var legacyNode = new CampusNode { Latitude = -65, Longitude = -80 };
        var legacyEntrance = new CampusEntrance { Building = legacyWing, CampusNode = legacyNode, Name = "Legacy B ownership" };
        db.CampusEntrances.Add(legacyEntrance); await db.SaveChangesAsync();
        await CampusBuildingNormalizer.NormalizeAsync(db, buildings);
        check(legacyEntrance.BuildingId == farouq.Id && legacyEntrance.Sections.Single().Code == "ب",
            "Canonical merge preserves proven legacy entrance wing ownership");
        foreach (var (building, first, second, latitude) in new[] { (farouq, "أ", "ب", -63d), (khwarizmi, "د", "هـ", -64d) })
        {
            var start = new CampusNode { Latitude = latitude, Longitude = -80 };
            var end = new CampusNode { Latitude = latitude + .0001, Longitude = -80 };
            db.CampusNodes.AddRange(start, end); await db.SaveChangesAsync();
            db.CampusEdges.Add(new() { StartNodeId = start.Id, EndNodeId = end.Id, DistanceMeters = 30 });
            var a = new CampusEntrance { BuildingId = building.Id, CampusNode = start, Sections = [new() { Code = CampusDirectory.NormalizeCode(first) }] };
            var b = new CampusEntrance { BuildingId = building.Id, CampusNode = end, Sections = [new() { Code = CampusDirectory.NormalizeCode(second) }] };
            db.CampusEntrances.AddRange(a, b); await db.SaveChangesAsync();
            var origin = "&latitude=" + latitude.ToString(System.Globalization.CultureInfo.InvariantCulture) + "&longitude=-80";
            var url = "/CampusRouting/Route?destination=building-" + building.Id + origin;
            if (building.Id == farouq.Id)
            {
                var legacyResult = await client.GetFromJsonAsync<CampusRouteDto>("/CampusRouting/Route?destination=building-" + legacyWing.Id + origin + "&roomNumber=" + Uri.EscapeDataString("ب205"));
                check(legacyResult?.CanonicalBuildingId == farouq.Id && legacyResult.RequestedSectionCode == "ب" && legacyResult.DestinationEntranceId == b.Id,
                    "Archived wing destination normalizes building ID without losing requested section");
            }
            foreach (var (code, target) in new[] { (first, a), (second, b) })
            {
                var result = await client.GetFromJsonAsync<CampusRouteDto>(url + "&roomNumber=" + Uri.EscapeDataString(code + "٢٠٥"));
                check(result?.DestinationEntranceId == target.Id && result.CanonicalBuildingId == building.Id && result.RequestedSectionCode == CampusDirectory.NormalizeCode(code) && result.RoomNumber == 205,
                    "HTTP room input reaches routing and selects " + code + " on canonical building");
                check(result!.Steps.Sum(s => s.DistanceMeters) == result.TotalDistanceMeters, "HTTP voice steps match requested section " + code);
            }
            var wrong = first == "أ" ? "د205" : "أ205";
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
            var invalid = await client.GetAsync(url + "&roomNumber=" + Uri.EscapeDataString(wrong));
            var error = await invalid.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            check(invalid.StatusCode == HttpStatusCode.BadRequest && error.GetProperty("message").GetString() == "رمز الجناح لا يتبع المبنى المحدد.", "HTTP invalid building/section returns Arabic validation");
            client.DefaultRequestHeaders.AcceptLanguage.Clear();
            var empty = await client.GetFromJsonAsync<CampusRouteDto>(url);
            check(empty != null && empty.RequestedSectionCode == null && empty.DestinationEntranceId == a.Id, "HTTP empty optional input preserves general entrance choice");
            var combined = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/Campus/RoomGuidance?roomNumber=" + Uri.EscapeDataString(second + "٣١٥"));
            check(combined.GetProperty("floor").GetInt32() == 3, "HTTP combined room input preserves floor derivation");
            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "CampusAdmin");
            var adminUrl = "/Admin/Campus/SaveEntrance?buildingId=" + building.Id;
            async Task<HttpResponseMessage> Save(params string[] codes) => await client.PostAsync(adminUrl, new FormUrlEncodedContent(
                new[] { new KeyValuePair<string,string>("Id", a.Id.ToString()), new("CampusNodeId", start.Id.ToString()), new("IsActive", "true") }
                .Concat(codes.Select(c => new KeyValuePair<string,string>("SectionCodes", c)))));
            check((await Save(first, second)).StatusCode == HttpStatusCode.Redirect, "Admin HTTP saves shared-section entrance");
            db.ChangeTracker.Clear();
            check((await db.CampusEntrances.AsNoTracking().Include(e => e.Sections).SingleAsync(e => e.Id == a.Id)).Sections.Count == 2, "Admin section assignments persist");
            await Save(first == "أ" ? "د" : "أ"); db.ChangeTracker.Clear();
            check((await db.CampusEntrances.AsNoTracking().Include(e => e.Sections).SingleAsync(e => e.Id == a.Id)).Sections.Count == 2, "Admin rejects foreign section without changing mappings");
            await Save(); db.ChangeTracker.Clear();
            check((await db.CampusEntrances.AsNoTracking().Include(e => e.Sections).SingleAsync(e => e.Id == a.Id)).Sections.Count == 0, "Admin can explicitly clear all section assignments");
            client.DefaultRequestHeaders.Remove("X-Test-Role"); client.DefaultRequestHeaders.Add("X-Test-Role", "Student");
        }
    }

    public static async Task RunAsync(ApplicationDbContext db, Action<bool, string> check)
    {
        foreach (var (first, second, reference, latitude) in new[] { ("أ", "ب", "zarqa-farouq", -60d), ("د", "هـ", "zarqa-khwarizmi", -61d) })
        {
            var building = new Building { Code = first, Name = reference, ReferenceKey = reference, AdditionalCodes = new List<BuildingCode> { new() { Value = second } } };
            var start = new CampusNode { Latitude = latitude, Longitude = -80 };
            var firstNode = new CampusNode { Latitude = latitude + .00001, Longitude = -80 };
            var near = new CampusNode { Latitude = latitude + .00002, Longitude = -80 };
            var far = new CampusNode { Latitude = latitude + .00004, Longitude = -80 };
            db.Buildings.Add(building); db.CampusNodes.AddRange(start, firstNode, near, far); await db.SaveChangesAsync();
            CampusEdge Edge(CampusNode end, double distance) => new() { StartNodeId = start.Id, EndNodeId = end.Id, DistanceMeters = distance };
            var farEdge = Edge(far, 55);
            db.CampusEdges.AddRange(Edge(firstNode, 10), Edge(near, 90), farEdge);
            CampusEntrance Entrance(CampusNode node, string? code) => new() { Building = building, CampusNode = node, Sections = code == null ? [] : [new() { Code = CampusDirectory.NormalizeCode(code) }] };
            var a = Entrance(firstNode, first); var bNear = Entrance(near, second); var bFar = Entrance(far, second); var unverified = Entrance(start, null);
            db.CampusEntrances.AddRange(a, bNear, bFar, unverified); await db.SaveChangesAsync();
            var service = new CampusRoutingService(db, new ConfigurationBuilder().Build());
            var key = "building-" + building.Id;
            var toA = await service.RouteAsync(key, near.Id, roomNumber:first + "105");
            check(toA.DestinationEntranceId == a.Id && toA.RequestedSectionCode == CampusDirectory.NormalizeCode(first) && toA.RoomNumber == 105 && toA.CanonicalBuildingId == building.Id,
                reference + ": first wing excludes nearer opposite and unverified entrances, preserves identity");
            var toB = await service.RouteAsync(key, start.Id, roomNumber:second + "٢٠٥");
            check(toB.DestinationEntranceId == bFar.Id && Math.Abs(toB.TotalDistanceMeters - 55) < .001 && toB.RoomNumber == 205,
                reference + ": second wing excludes closer first entrance and chooses 55m over nearer 90m entrance");
            check(toB.Steps.Count > 0 && Math.Abs(toB.Steps.Sum(s => s.DistanceMeters) - 55) < .001 && toB.Points.Last().Id == bFar.CampusNodeId,
                reference + ": voice guidance uses the selected wing's exact route");
            var moved = await service.RouteFromLocationAsync(key, firstNode.Latitude, firstNode.Longitude, roomNumber:second);
            check(moved.RequestedSectionCode == CampusDirectory.NormalizeCode(second) && moved.DestinationEntranceId == bFar.Id,
                reference + ": location recalculation preserves requested wing even at opposite entrance");
            foreach (var empty in new string?[] { null, "", "   " })
            {
                var general = await service.RouteAsync(key, start.Id, roomNumber:empty);
                check(general.RequestedSectionCode == null && general.DestinationEntranceId == unverified.Id, reference + ": empty input preserves general routing");
            }
            async Task Reject(string room, string expected)
            {
                var message = "";
                try { await service.RouteAsync(key, start.Id, roomNumber:room); } catch (ArgumentException e) { message = e.Message; }
                check(message == expected, reference + ": reject " + room + " with clear validation");
            }
            await Reject(first == "أ" ? "د205" : "أ205", NavigatorRoomInput.WrongBuildingMessage);
            await Reject("205", NavigatorRoomInput.MissingSectionMessage);
            await Reject("ب500", NavigatorRoomInput.InvalidMessage);
            farEdge.IsStairs = true; await db.SaveChangesAsync();
            var stairs = await service.RouteAsync(key, start.Id, roomNumber:second);
            check(stairs.DestinationEntranceId == bFar.Id && stairs.StepFreeRoute?.DestinationEntranceId == bNear.Id && stairs.StepFreeRoute.RequestedSectionCode == stairs.RequestedSectionCode,
                reference + ": both fastest and step-free routes remain within requested wing");
            bNear.IsActive = false; bFar.IsActive = false; await db.SaveChangesAsync();
            await Reject(second, NavigatorRoomInput.NoEntranceMessage);
            bNear.IsActive = true; bFar.IsActive = true; farEdge.IsStairs = false; await db.SaveChangesAsync();
            // One entrance can explicitly serve multiple sections.
            a.Sections.Add(new() { Code = CampusDirectory.NormalizeCode(second) }); await db.SaveChangesAsync();
            check((await service.RouteAsync(key, start.Id, roomNumber:second)).DestinationEntranceId == a.Id, reference + ": shared entrance serves each assigned code");
        }
        var single = new Building { Code = "SINGLE-" + Guid.NewGuid().ToString("N")[..8], Name = "Single section", Latitude = -62, Longitude = -80 };
        db.Buildings.Add(single); var node = new CampusNode { Latitude = -62, Longitude = -80 }; db.CampusNodes.Add(node); await db.SaveChangesAsync();
        var route = await new CampusRoutingService(db, new ConfigurationBuilder().Build()).RouteAsync("building-" + single.Id, node.Id, roomNumber:"٣١٥");
        check(route.DestinationNodeId == node.Id && route.RoomNumber == 315 && route.RequestedSectionCode == null, "Single-section numeric floor input retains existing coordinate fallback");
        foreach (var (value, code, number) in new (string, string?, int?)[] { (" أ٢٠٥ ", "أ", 205), ("أَ٢٠٥", "أ", 205), ("ا-105", "أ", 105), (" Hـ ۳۱۵ ", "ه", 315), ("٢٠٥ ب", "ب", 205), ("هـ", "ه", null), ("", null, null), ("499", null, 499) })
            check(NavigatorRoomInput.TryParse(value, out var parsed) && parsed.SectionCode == code && parsed.RoomNumber == number, "Room parser: " + value);
        foreach (var value in new[] { "أ/ب205", "أ ب205", "أ--1", "-1", "500", "أ1000", "1.5", "1e2", "أ205ب", new string('أ', 65) })
            check(!NavigatorRoomInput.TryParse(value, out _), "Ambiguous or invalid input rejected: " + value);
        foreach (var number in new[] { 0, 99, 100, 199, 200, 299, 300, 399, 400, 499 })
            check(NavigatorRoomInput.TryParse("أ" + number, out var input) && new NavigatorRoomNumber(input.RoomNumber!.Value).FloorIndex == number / 100, "Combined room preserves floor boundary " + number);
    }
}
