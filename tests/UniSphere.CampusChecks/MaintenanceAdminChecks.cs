using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UniSphere.Constants;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Models.Maintenance;
using UniSphere.Services;

// Called only inside the guarded disposable MaintenanceChecks database/HTTP fixture.
internal static class MaintenanceAdminChecks
{
    public static async Task RunAsync(ApplicationDbContext db, IServiceProvider services, HttpClient super, Action<bool, string> check)
    {
        using var scope = services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        check((await roles.CreateAsync(new IdentityRole(RoleNames.MaintenanceAdmin))).Succeeded, "Fixture maintenance-only role created");
        async Task<string> Html(HttpClient client, string route)
        {
            using var response = await client.GetAsync(route);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }
        string Input(string markup, string field) => WebUtility.HtmlDecode(Regex.Match(markup, "name=\"" + Regex.Escape(field) + "\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        async Task<HttpResponseMessage> Post(HttpClient client, string route, Dictionary<string, string> fields, string form)
        {
            fields["__RequestVerificationToken"] = Input(await Html(client, form), "__RequestVerificationToken");
            return await client.PostAsync(route, new FormUrlEncodedContent(fields));
        }
        var form = await Html(super, "/Admin/Users/Create");
        check(form.Contains("value=\"MaintenanceAdmin\""), "Superadmin create form offers maintenance-only responsibility");
        const string email = "maintenance-only@example.test";
        using (var created = await Post(super, "/Admin/Users/Create", new()
        {
            ["FullName"] = "Maintenance only fixture", ["Email"] = email,
            ["Password"] = "Fixture-Admin123!", ["Responsibility"] = RoleNames.MaintenanceAdmin
        }, "/Admin/Users/Create"))
            check(created.StatusCode == HttpStatusCode.Redirect, "Superadmin creates maintenance-only account through real MVC form");
        var account = (await users.FindByEmailAsync(email))!;
        check(account != null && (await users.GetRolesAsync(account)).SequenceEqual(new[] { RoleNames.MaintenanceAdmin }), "Created account receives exactly the maintenance role");
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(account!);
        check(RoleNames.CanMaintenance(principal) && RoleNames.IsAdmin(principal) && !RoleNames.CanCampus(principal) && !RoleNames.CanLostFound(principal), "Identity principal grants maintenance while denying campus and lost-and-found administration");
        check(!await StudentAuthentication.RequiresConfirmationAsync(users, account!), "Maintenance account uses existing administrator sign-in confirmation rules");
        using var manager = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = super.BaseAddress };
        manager.DefaultRequestHeaders.Add("X-Maintenance-User", account!.Id);
        manager.DefaultRequestHeaders.Add("X-Maintenance-Role", RoleNames.MaintenanceAdmin);
        var page = await Html(manager, "/Admin/Maintenance");
        check(page.Contains("href=\"/Admin/Maintenance\"") && !page.Contains("href=\"/Admin/Campus\"") && !page.Contains("href=\"/Admin/Users/Create\"") && !page.Contains("href=\"/Admin/LostAndFound\""), "Maintenance navigation exposes its workspace without unrelated admin links");
        foreach (var route in new[] { "/Admin/Users", "/Admin/Users/Create", "/Admin/Dashboard", "/Admin/Campus", "/Admin/CampusDirectory", "/Admin/LostAndFound", "/Admin/LostAndFound/Setup" })
        {
            using var denied = await manager.GetAsync(route);
            check(denied.StatusCode == HttpStatusCode.Forbidden, "Maintenance-only denied direct access to " + route);
        }
        using (var denied = await manager.PostAsync("/Admin/Users/Create", new FormUrlEncodedContent(new Dictionary<string, string>())))
            check(denied.StatusCode == HttpStatusCode.Forbidden, "Maintenance-only cannot create administrator accounts");
        var report = await db.MaintenanceReports.OrderBy(x => x.Id).FirstAsync();
        var details = "/Admin/Maintenance/Details/" + report.Id;
        var markup = await Html(manager, details);
        var newStatus = report.Status == MaintenanceStatus.Resolved ? MaintenanceStatus.Pending : MaintenanceStatus.Resolved;
        using (var updated = await Post(manager, "/Admin/Maintenance/UpdateStatus/" + report.Id, new()
        {
            ["Status"] = ((int)newStatus).ToString(), ["RowVersion"] = Input(markup, "RowVersion")
        }, details)) check(updated.StatusCode == HttpStatusCode.Redirect, "Maintenance-only administrator can update report status");
        db.ChangeTracker.Clear();
        check(await db.MaintenanceStatusHistory.AnyAsync(x => x.ReportId == report.Id && x.ChangedByUserId == account.Id && x.NewStatus == newStatus), "Maintenance-only status change records its actor");
        markup = await Html(manager, details);
        using (var noted = await Post(manager, "/Admin/Maintenance/AddNote/" + report.Id, new()
        {
            ["Note.Content"] = "Maintenance-only internal note", ["Note.IsPublic"] = "false",
            ["Note.RequestId"] = Guid.NewGuid().ToString(), ["Note.RowVersion"] = Input(markup, "RowVersion")
        }, details)) check(noted.StatusCode == HttpStatusCode.Redirect, "Maintenance-only administrator can add report notes");
        db.ChangeTracker.Clear();
        check(await db.MaintenanceReportNotes.AnyAsync(x => x.AuthorUserId == account.Id && x.Content == "Maintenance-only internal note"), "Maintenance-only report note persisted");
        var photo = await db.MaintenanceReportPhotos.FirstAsync(x => x.ReportId != null && x.UploadCompleted && !x.CleanupClaimed);
        using (var response = await manager.GetAsync("/Maintenance/Photo/" + photo.Id))
            check(response.StatusCode == HttpStatusCode.OK, "Maintenance-only administrator can view another reporter's maintenance photo");
        report = await db.MaintenanceReports.FirstAsync(x => x.Id == report.Id);
        await MaintenanceNotifications.AddForAdminsAsync(db, report, default);
        await db.SaveChangesAsync();
        var notification = await db.MaintenanceNotifications.SingleAsync(x => x.ReportId == report.Id && x.RecipientUserId == account.Id && x.Kind == MaintenanceNotificationKind.NewReport);
        check(JsonDocument.Parse(await Html(manager, "/MaintenanceNotifications/Count")).RootElement.GetProperty("count").GetInt32() == 1, "Maintenance-only administrator receives and sees new-report notification");
        using (var read = await Post(manager, "/MaintenanceNotifications/Read/" + notification.Id, new(), "/MaintenanceNotifications"))
            check(read.StatusCode == HttpStatusCode.Redirect && read.Headers.Location!.OriginalString == details, "Maintenance-only notification opens administrative report details");
        var listing = await Html(super, "/Admin/Users");
        check(listing.Contains(email) && Regex.IsMatch(listing, "<option value=\"MaintenanceAdmin\" selected(?:=\"selected\")?>"), "Superadmin listing includes maintenance account and selected responsibility");
        var oldStamp = account.SecurityStamp;
        using (var switched = await Post(super, "/Admin/Users/Update", new() { ["id"] = account.Id, ["responsibility"] = RoleNames.CampusAdmin, ["active"] = "true" }, "/Admin/Users"))
            check(switched.StatusCode == HttpStatusCode.Redirect, "Maintenance account can switch to campus responsibility (HTTP " + (int)switched.StatusCode + ")");
        // Refresh tracked Identity instances after the HTTP request updated their rows.
        var identityDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        identityDb.ChangeTracker.Clear();
        account = (await users.FindByEmailAsync(email))!;
        check((await users.GetRolesAsync(account)).SequenceEqual(new[] { RoleNames.CampusAdmin }) && account.SecurityStamp != oldStamp, "Responsibility switch removes previous role and rotates security stamp");
        using (var switched = await Post(super, "/Admin/Users/Update", new() { ["id"] = account.Id, ["responsibility"] = RoleNames.MaintenanceAdmin, ["active"] = "true" }, "/Admin/Users"))
            check(switched.StatusCode == HttpStatusCode.Redirect, "Existing campus administrator can switch to maintenance-only");
        identityDb.ChangeTracker.Clear(); account = (await users.FindByEmailAsync(email))!;
        check((await users.GetRolesAsync(account)).SequenceEqual(new[] { RoleNames.MaintenanceAdmin }), "Switching to maintenance-only removes campus privileges");
        using (var rejected = await Post(super, "/Admin/Users/Update", new() { ["id"] = account.Id, ["responsibility"] = RoleNames.SuperAdmin, ["active"] = "true" }, "/Admin/Users"))
            check(rejected.StatusCode == HttpStatusCode.BadRequest, "Responsibility form rejects superadmin privilege escalation");
    }
}
