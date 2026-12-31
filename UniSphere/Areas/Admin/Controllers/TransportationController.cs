using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = RoleNames.TransportationAccess), AutoValidateAntiforgeryToken]
public class TransportationController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? section, int? routeId = null, int? busId = null)
    {
        ViewBag.RouteId = routeId;
        ViewBag.BusId = busId;
        ViewBag.Section = section ?? "routes";
        return View(new TransportSchedule(
            await db.Buses.OrderBy(x => x.Number).ToListAsync(),
            await db.BusRoutes.AsSplitQuery().Include(r => r.Stops.OrderBy(s => s.Sequence)).Include(r => r.BusAssignments).ThenInclude(a => a.Bus)
                .Include(r => r.Departures.OrderBy(d => d.DepartureTime)).OrderBy(x => x.English).ToListAsync(),
            await db.BusTrips.OrderBy(x => x.Departure).ToListAsync()));
    }

    [HttpGet]
    public async Task<IActionResult> Issues(bool resolved = false, int page = 1)
    {
        if (page is < 1 or > 1000000) return BadRequest();
        ViewBag.Resolved = resolved;
        ViewBag.PageNumber = page;
        var issues = await db.BusIssues.AsNoTracking().Include(i => i.Route)
            .Where(i => i.ResolvedAt.HasValue == resolved)
            .OrderByDescending(i => i.Id).Skip((page - 1) * 20).Take(21).ToListAsync();
        return View(issues);
    }

    [HttpPost]
    public async Task<IActionResult> ReviewIssue(int id)
    {
        if (!ModelState.IsValid || id < 1) return BadRequest();
        await db.BusIssues.Where(i => i.Id == id && i.ResolvedAt == null && i.ReviewStartedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(i => i.ReviewStartedAt, DateTimeOffset.UtcNow));
        return RedirectToAction(nameof(Issues));
    }

    [HttpPost]
    public async Task<IActionResult> ResolveIssue(int id)
    {
        if (!ModelState.IsValid || id < 1) return BadRequest();
        await db.BusIssues.Where(i => i.Id == id && i.ResolvedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(i => i.ResolvedAt, DateTimeOffset.UtcNow));
        return RedirectToAction(nameof(Issues));
    }

    public async Task<IActionResult> EditRoute(int id)
    {
        var route = await db.BusRoutes.AsSplitQuery().Include(r => r.Stops.OrderBy(s => s.Sequence))
            .Include(r => r.BusAssignments).ThenInclude(a => a.Bus)
            .Include(r => r.Departures.OrderBy(d => d.DepartureTime)).SingleOrDefaultAsync(r => r.Id == id);
        if (route == null) return NotFound();
        ViewBag.Buses = await db.Buses.AsNoTracking().OrderBy(b => b.Number).ToListAsync();
        return View(route);
    }

    [HttpPost]
    public async Task<IActionResult> CreateRoute([Bind("Arabic,English,PickupAr,PickupEn,Latitude,Longitude,Area")] BusRoute input)
    {
        input.Arabic = input.Arabic?.Trim() ?? "";
        input.English = input.English?.Trim() ?? "";
        input.PickupAr = input.PickupAr?.Trim() ?? "";
        input.PickupEn = input.PickupEn?.Trim() ?? "";
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(input.Arabic) || string.IsNullOrWhiteSpace(input.English) ||
            string.IsNullOrWhiteSpace(input.PickupAr) || string.IsNullOrWhiteSpace(input.PickupEn) ||
            !IsValidCoordinates(input.Latitude, input.Longitude, rejectOrigin: true))
            return Invalid("routes", 0, "PrimaryPickupRequired");
        input.Id = 0;
        db.BusRoutes.Add(input);
        await db.SaveChangesAsync();
        return Finish(true, "routes", input.Id);
    }

    [HttpPost]
    public async Task<IActionResult> SaveRouteInfo([Bind("Id,Arabic,English,PickupAr,PickupEn,Latitude,Longitude,Area,ServiceStatus,IsActive")] BusRoute input)
    {
        if (!ModelState.IsValid || input.Id <= 0 || string.IsNullOrWhiteSpace(input.Arabic) ||
            string.IsNullOrWhiteSpace(input.English) || string.IsNullOrWhiteSpace(input.PickupAr) ||
            string.IsNullOrWhiteSpace(input.PickupEn) ||
            !IsValidCoordinates(input.Latitude, input.Longitude, rejectOrigin: true))
            return Invalid("routes", input.Id, "PrimaryPickupRequired");
        var route = await db.BusRoutes.FindAsync(input.Id);
        if (route == null) return NotFound();
        route.Arabic = input.Arabic.Trim(); route.English = input.English.Trim();
        route.PickupAr = input.PickupAr.Trim(); route.PickupEn = input.PickupEn.Trim();
        route.Latitude = input.Latitude; route.Longitude = input.Longitude;
        route.Area = input.Area;
        route.IsActive = input.IsActive;
        route.ServiceStatus = input.ServiceStatus;
        await db.SaveChangesAsync();
        return Finish(true, "routes", route.Id);
    }

    [HttpPost]
    public async Task<IActionResult> SavePickupPoint(BusStop input)
    {
        if (!ModelState.IsValid || input.BusRouteId <= 0 || input.Sequence is < 1 or > 999 || string.IsNullOrWhiteSpace(input.Arabic) ||
            string.IsNullOrWhiteSpace(input.English) ||
            !IsValidCoordinates(input.Latitude, input.Longitude, rejectOrigin: true) ||
            await db.BusStops.AnyAsync(s => s.BusRouteId == input.BusRouteId && s.Sequence == input.Sequence && s.Id != input.Id) ||
            !await db.BusRoutes.AnyAsync(r => r.Id == input.BusRouteId))
            return Invalid("routes", input.BusRouteId);
        input.Arabic = input.Arabic.Trim();
        input.English = input.English.Trim();
        if (input.Id == 0)
        {
            db.BusStops.Add(input);
        }
        else
        {
            var existing = await db.BusStops.SingleOrDefaultAsync(s => s.Id == input.Id && s.BusRouteId == input.BusRouteId);
            if (existing == null) return NotFound();
            existing.Arabic = input.Arabic.Trim(); existing.English = input.English.Trim();
            existing.Latitude = input.Latitude; existing.Longitude = input.Longitude;
            existing.Sequence = input.Sequence;
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex)) { return Invalid("routes", input.BusRouteId); }
        return Finish(true, "routes", input.BusRouteId);
    }

    [HttpPost]
    public async Task<IActionResult> ReorderStops(int routeId, int[] stopIds)
    {
        if (!ModelState.IsValid || routeId < 1 || stopIds is not { Length: > 0 and <= 999 } ||
            stopIds.Distinct().Count() != stopIds.Length) return BadRequest();

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var stops = await db.BusStops.Where(s => s.BusRouteId == routeId).ToDictionaryAsync(s => s.Id);
        if (stops.Count != stopIds.Length || !stopIds.All(stops.ContainsKey)) return BadRequest();

        // Vacate the unique (route, sequence) slots before assigning the new order.
        foreach (var stop in stops.Values) stop.Sequence = -stop.Id;
        await db.SaveChangesAsync();
        for (var i = 0; i < stopIds.Length; i++) stops[stopIds[i]].Sequence = i + 1;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Finish(true, "stops", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> DeletePickupPoint(int id)
    {
        var stop = await db.BusStops.FindAsync(id);
        if (stop == null) return NotFound();
        var routeId = stop.BusRouteId;
        db.BusStops.Remove(stop);
        await db.SaveChangesAsync();
        return Finish(true, "routes", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> AddBusToRoute(int routeId, string busNumber)
    {
        busNumber = busNumber?.Trim() ?? "";
        var bus = await db.Buses.SingleOrDefaultAsync(b => b.Number == busNumber);
        if (routeId <= 0 || bus == null || !await db.BusRoutes.AnyAsync(r => r.Id == routeId))
            return Invalid("routes", routeId);
        var existing = await db.BusRouteAssignments.SingleOrDefaultAsync(a => a.BusRouteId == routeId && a.BusId == bus.Id);
        if (existing != null)
        {
            if (existing.IsManual) return Invalid("routes", routeId, "DuplicateBusAssignment");
            existing.IsManual = true;
        }
        else db.BusRouteAssignments.Add(new BusRouteAssignment { BusRouteId = routeId, BusId = bus.Id, IsManual = true });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex)) { return Invalid("routes", routeId, "DuplicateBusAssignment"); }
        return Finish(true, "routes", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> RemoveBusFromRoute(int id)
    {
        var assignment = await db.BusRouteAssignments.FindAsync(id);
        if (assignment == null) return NotFound();
        var routeId = assignment.BusRouteId;
        db.BusRouteAssignments.Remove(assignment);
        await db.SaveChangesAsync();
        return Finish(true, "routes", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> SaveOperatingDays(int routeId, [Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] RouteOperatingDays operatingDays)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(operatingDays)) return Invalid("routes", routeId);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var route = await db.BusRoutes.FindAsync(routeId);
        if (route == null) return NotFound();
        if (route.OperatingDays != operatingDays && await db.BusTrips.AnyAsync(t =>
            t.BusRouteId == routeId && t.Status != TripStatus.Cancelled && db.BusTrips.Any(other =>
                other.BusRouteId != routeId && other.BusId == t.BusId && other.Status != TripStatus.Cancelled &&
                other.BusRoute!.OperatingDays == operatingDays && other.Departure < t.Arrival && t.Departure < other.Arrival)))
            return Invalid("routes", routeId, "Overlap");
        route.OperatingDays = operatingDays;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Finish(true, "routes", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> SaveDeparture(RouteDeparture input)
    {
        if (!ModelState.IsValid || input.BusRouteId <= 0 || input.DepartureTime.Ticks % TimeSpan.TicksPerMinute != 0 ||
            input.TargetLectureTime.Ticks % TimeSpan.TicksPerMinute != 0 || !await db.BusRoutes.AnyAsync(r => r.Id == input.BusRouteId))
            return Invalid("routes", input.BusRouteId);
        if (input.Id == 0) db.RouteDepartures.Add(input);
        else
        {
            var existing = await db.RouteDepartures.SingleOrDefaultAsync(d => d.Id == input.Id && d.BusRouteId == input.BusRouteId);
            if (existing == null) return NotFound();
            existing.DepartureTime = input.DepartureTime; existing.TargetLectureTime = input.TargetLectureTime;
        }
        await db.SaveChangesAsync();
        return Finish(true, "routes", input.BusRouteId);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteDeparture(int id)
    {
        var departure = await db.RouteDepartures.FindAsync(id);
        if (departure == null) return NotFound();
        var routeId = departure.BusRouteId;
        db.RouteDepartures.Remove(departure);
        await db.SaveChangesAsync();
        return Finish(true, "routes", routeId);
    }

    [HttpPost]
    public async Task<IActionResult> SaveBus([Bind("Id,Number,Capacity,Status,DemoLatitude,DemoLongitude")] Bus input, int? routeId = null, bool locationConfirmed = false)
    {
        input.Number = input.Number?.Trim() ?? "";
        if (!ModelState.IsValid || input.Id < 0 || input.Number.Length == 0 || !Enum.IsDefined(input.Status) ||
            input.DemoLatitude.HasValue != input.DemoLongitude.HasValue ||
            (input.DemoLatitude is double lat && !IsValidCoordinates(lat, input.DemoLongitude!.Value, rejectOrigin: true)) ||
            (routeId.HasValue && !await db.BusRoutes.AnyAsync(r => r.Id == routeId.Value)) ||
            await db.Buses.AnyAsync(b => b.Number == input.Number && b.Id != input.Id))
            return Invalid("fleet", 0);
        var bus = input.Id == 0 ? input : await db.Buses.FindAsync(input.Id);
        if (bus is null) return NotFound();
        var changed = input.Id == 0 || bus.DemoLatitude != input.DemoLatitude || bus.DemoLongitude != input.DemoLongitude;
        input.LocationUpdatedAt = input.DemoLatitude == null ? null :
            changed || locationConfirmed ? DateTimeOffset.UtcNow : bus.LocationUpdatedAt;
        if (input.Id == 0) db.Buses.Add(bus);
        else db.Entry(bus).CurrentValues.SetValues(input);
        if (routeId is int selectedRoute)
        {
            var assignment = await db.BusRouteAssignments.SingleOrDefaultAsync(a => a.BusId == bus.Id && a.BusRouteId == selectedRoute);
            if (assignment is null)
                bus.RouteAssignments.Add(new BusRouteAssignment { Bus = bus, BusRouteId = selectedRoute, IsManual = true });
            else assignment.IsManual = true;
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex)) { return Invalid("fleet", 0); }
        return Finish(true, "fleet", busId: bus.Id);
    }

    [HttpPost]
    public Task<IActionResult> SaveRoute([Bind("Id,Arabic,English,PickupAr,PickupEn,Latitude,Longitude,Area,ServiceStatus,IsActive")] BusRoute input) =>
        input.Id == 0 ? CreateRoute(input) : SaveRouteInfo(input);

    [HttpPost]
    public Task<IActionResult> SaveStop(BusStop input) => SavePickupPoint(input);

    [HttpPost]
    public async Task<IActionResult> SaveTrip([Bind("Id,BusId,BusRouteId,Departure,Arrival,Status,Direction")] BusTrip input)
    {
        if (!ModelState.IsValid || input.Id < 0 || input.Departure >= input.Arrival ||
            !Enum.IsDefined(input.Direction) || !Enum.IsDefined(input.Status) ||
            input.Departure.Ticks % TimeSpan.TicksPerMinute != 0 ||
            input.Arrival.Ticks % TimeSpan.TicksPerMinute != 0 ||
            !await db.Buses.AnyAsync(x => x.Id == input.BusId) ||
            !await db.BusRoutes.AnyAsync(x => x.Id == input.BusRouteId))
            return Invalid("trips", input.BusRouteId);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (input.Status != TripStatus.Cancelled && await db.BusTrips.AnyAsync(t =>
            t.Id != input.Id && t.BusId == input.BusId && t.Status != TripStatus.Cancelled &&
            t.BusRoute!.OperatingDays == db.BusRoutes.Where(r => r.Id == input.BusRouteId).Select(r => r.OperatingDays).First() &&
            t.Departure < input.Arrival && input.Departure < t.Arrival))
            return Invalid("trips", input.BusRouteId, "Overlap");
        var previous = input.Id == 0 ? null : await db.BusTrips.AsNoTracking()
            .Where(t => t.Id == input.Id).Select(t => new { t.BusId, t.BusRouteId }).SingleOrDefaultAsync();
        if (input.Id != 0 && previous == null) return NotFound();
        var currentAssignment = await db.BusRouteAssignments.SingleOrDefaultAsync(a => a.BusId == input.BusId && a.BusRouteId == input.BusRouteId);
        if (currentAssignment == null)
            db.BusRouteAssignments.Add(new BusRouteAssignment { BusId = input.BusId, BusRouteId = input.BusRouteId, IsManual = false });
        if (previous != null && (previous.BusId != input.BusId || previous.BusRouteId != input.BusRouteId))
        {
            var priorAssignment = await db.BusRouteAssignments.SingleOrDefaultAsync(a => a.BusId == previous.BusId && a.BusRouteId == previous.BusRouteId);
            if (priorAssignment is { IsManual: false } && !await db.BusTrips.AnyAsync(t => t.Id != input.Id && t.BusId == previous.BusId && t.BusRouteId == previous.BusRouteId))
                db.BusRouteAssignments.Remove(priorAssignment);
        }
        try
        {
            if (input.Id == 0) db.BusTrips.Add(input);
            else db.Entry((await db.BusTrips.FindAsync(input.Id))!).CurrentValues.SetValues(input);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return Finish(true, "trips", input.BusRouteId);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex)) { return Invalid("trips", 0, "DuplicateBusAssignment"); }
    }

    private IActionResult Invalid(string section, int routeId) => Finish(false, section, routeId);
    private IActionResult Invalid(string section, int routeId, string error) => Finish(false, section, routeId, error);

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        for (var cause = exception.InnerException; cause != null; cause = cause.InnerException)
            if (cause is Microsoft.Data.SqlClient.SqlException sql && sql.Number is 2601 or 2627)
                return true;
        return false;
    }

    private static bool IsValidCoordinates(double latitude, double longitude, bool rejectOrigin) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
        (!rejectOrigin || latitude != 0 || longitude != 0);

    private IActionResult Finish(bool saved, string? section = null, int routeId = 0, string? error = null, int? busId = null)
    {
        if (RouteData.Values["action"] as string == nameof(SaveStop)) section = "stops";
        TempData["TransportSaved"] = saved;
        if (error == null) TempData.Remove("TransportError");
        else TempData["TransportError"] = error;
        if (section is "stops" or "trips" or "fleet")
            return RedirectToAction(nameof(Index), new { section, routeId, busId });
        return routeId > 0 ? RedirectToAction(nameof(EditRoute), new { id = routeId }) : RedirectToAction(nameof(Index));
    }

}
