namespace UniSphere.Constants;

public static class RoleNames
{
    public const string Student = "Student";
    public const string Driver = "Driver";
    public const string Admin = "Admin"; // Retained legacy role; grants no administrative access.
    public const string SuperAdmin = "SuperAdmin";
    public const string CampusAdmin = "CampusAdmin";
    public const string LostFoundAdmin = "LostFoundAdmin";
    public const string CampusAccess = SuperAdmin + "," + CampusAdmin;
    public const string LostFoundAccess = SuperAdmin + "," + LostFoundAdmin;
    public static bool CanCampus(System.Security.Claims.ClaimsPrincipal user) => user.IsInRole(SuperAdmin) || user.IsInRole(CampusAdmin);
    public static bool CanLostFound(System.Security.Claims.ClaimsPrincipal user) => user.IsInRole(SuperAdmin) || user.IsInRole(LostFoundAdmin);
    public static bool IsAdmin(System.Security.Claims.ClaimsPrincipal user) => CanCampus(user) || CanLostFound(user);
}
