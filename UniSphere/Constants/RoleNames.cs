namespace UniSphere.Constants;

public static class RoleNames
{
    public const string Student = "Student";
    public const string Admin = "Admin"; // Retained legacy role; grants no administrative access.
    public const string SuperAdmin = "SuperAdmin";
    public const string CampusAdmin = "CampusAdmin";
    public const string LostFoundAdmin = "LostFoundAdmin";
    public const string MaintenanceAdmin = "MaintenanceAdmin";
    public const string TransportationAdmin = "TransportationAdmin";
    public const string TransportationAccess = SuperAdmin + "," + TransportationAdmin;
    public static bool CanTransport(System.Security.Claims.ClaimsPrincipal user) => user.IsInRole(SuperAdmin) || user.IsInRole(TransportationAdmin);
    public const string CampusAccess = SuperAdmin + "," + CampusAdmin;
    public const string LostFoundAccess = SuperAdmin + "," + LostFoundAdmin;
    public const string MaintenanceAccess = CampusAccess + "," + MaintenanceAdmin;
    public static bool CanCampus(System.Security.Claims.ClaimsPrincipal user) => user.IsInRole(SuperAdmin) || user.IsInRole(CampusAdmin);
    public static bool CanLostFound(System.Security.Claims.ClaimsPrincipal user) => user.IsInRole(SuperAdmin) || user.IsInRole(LostFoundAdmin);
    public static bool CanMaintenance(System.Security.Claims.ClaimsPrincipal user) => CanCampus(user) || user.IsInRole(MaintenanceAdmin);
    public static bool IsAdmin(System.Security.Claims.ClaimsPrincipal user) => CanCampus(user) || CanLostFound(user) || CanMaintenance(user) || CanTransport(user);
}
