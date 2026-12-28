using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models.LostAndFound;
using UniSphere.Services.LostAndFound;
using UniSphere.ViewModels.Campus;

namespace UniSphere.Services;

public sealed record OfficeNavigationDestination(int OfficeId, string Key, string Name, double Latitude, double Longitude,
    string? RoomCode, string? Faculty, CampusWalkingTarget? WalkingTarget)
{
    public bool IsSecurityOffice => true;
    public string Code => RoomCode ?? "";
    public string IconClass => "bi-shield-check";
    public string AccessMessage => WalkingTarget?.AccessMessage ?? SecurityOfficeNavigation.NoAccessMessage;
}

// Resolved through a visible report, never through untrusted target coordinates or the global directory.
public sealed class SecurityOfficeNavigation(ApplicationDbContext db, IConfiguration configuration)
{
    public const string Prefix = "office-report-";
    public const string NoAccessMessage = "No verified walking access is configured for this office. Its exact location is shown; no route has been drawn.";
    public static bool TryReportId(string? key, out int id)
    {
        id = 0;
        return key?.StartsWith(Prefix, StringComparison.Ordinal) == true && int.TryParse(key[Prefix.Length..], out id) && id > 0;
    }

    public async Task<OfficeNavigationDestination?> ResolveAsync(int reportId, ClaimsPrincipal user, CancellationToken ct)
    {
        if (user.Identity?.IsAuthenticated != true) return null;
        var admin = RoleNames.CanLostFound(user);
        if (!admin && !user.IsInRole(RoleNames.Student)) return null;
        var report = await db.LostAndFoundItems.AsNoTracking()
            .Where(x => x.Id == reportId && (admin || x.Status == LostAndFoundStatus.Available))
            .Select(x => new { x.SecurityOffice }).SingleOrDefaultAsync(ct);
        var office = report?.SecurityOffice;
        if (office == null || !SecurityOfficePresentation.HasLocation(office.Latitude, office.Longitude)) return null;
        var key = Prefix + reportId;
        var target = await ResolveWalkingAccessAsync(office, key, ct);
        return new(office.Id, key, office.Name, office.Latitude!.Value, office.Longitude!.Value, office.RoomCode, office.Faculty, target);
    }

    // Server/test-only resolution of existing office data; no endpoint accepts an office object.
    public async Task<CampusWalkingTarget?> ResolveWalkingAccessAsync(SecurityOffice office, string key, CancellationToken ct)
    {
        if (!SecurityOfficePresentation.HasLocation(office.Latitude, office.Longitude)) return null;
        CampusWalkingTarget? target = null;
        var access = configuration.GetSection("SecurityOfficeNavigation:AccessPoints:" + office.Id);
        // Bind the reviewed access point to this office position. Editing an office later requires re-verification.
        if (access.GetValue<double?>("OfficeLatitude") is double savedLat && access.GetValue<double?>("OfficeLongitude") is double savedLng &&
            CampusPathService.DistanceMeters(savedLat, savedLng, office.Latitude!.Value, office.Longitude!.Value) <= .25)
        {
            if (access.GetValue<int?>("EntranceId") is int entranceId)
            {
                var entrance = await db.CampusEntrances.AsNoTracking().Include(x => x.Building).ThenInclude(x => x.AdditionalCodes)
                    .SingleOrDefaultAsync(x => x.Id == entranceId && x.IsActive && x.Building.IsActive && x.CampusNode.IsActive, ct);
                if (entrance != null)
                    target = new(key, office.Name, [entrance.CampusNodeId], entrance.Id, null, null,
                        "The route ends at the verified building entrance. Follow the office room signs inside; indoor navigation is not mapped.");
            }
            else if (access.GetValue<int?>("NodeId") is int nodeId && access.GetValue<bool>("VerifiedOutdoorAccess"))
            {
                var node = await db.CampusNodes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == nodeId && x.IsActive, ct);
                if (node != null && CampusPathService.DistanceMeters(node.Latitude, node.Longitude, office.Latitude!.Value, office.Longitude!.Value) <= 30)
                    target = new(key, office.Name, [node.Id], null, office.Latitude, office.Longitude,
                        "The final outdoor access to this office has been verified. Follow the walking route to the office marker.");
            }
        }
        // Exact coincidence is safe; never infer a cross-building connector from nearest distance.
        if (target == null)
        {
            var nodes = await db.CampusNodes.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
            var node = nodes.FirstOrDefault(x => CampusPathService.DistanceMeters(x.Latitude, x.Longitude, office.Latitude!.Value, office.Longitude!.Value) <= .25);
            if (node != null) target = new(key, office.Name, [node.Id], null, null, null, "Follow the walking route to the office marker.");
        }
        return target;
    }
}
