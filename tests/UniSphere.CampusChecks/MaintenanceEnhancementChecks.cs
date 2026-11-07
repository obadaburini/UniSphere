using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using UniSphere.Data;
using UniSphere.Models.Campus;
using UniSphere.Models.Maintenance;
using UniSphere.Services;
using UniSphere.Services.Storage;

internal static class MaintenanceEnhancementChecks
{
    public static async Task InspectSchemaAsync(bool applyAuthorizedMaintenanceMigration = false)
    {
        // Inspection is read-only by default. Explicit repair mode never runs the app/initializer.
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory != null && !File.Exists(Path.Combine(directory.FullName,"UniSphere.sln"))) directory=directory.Parent;
        if (directory == null) throw new InvalidOperationException("Run from the repository.");
        var environment=Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var configuration=new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .SetBasePath(Path.Combine(directory.FullName,"UniSphere")).AddJsonFile("appsettings.json",true)
            .AddJsonFile("appsettings."+environment+".json",true);
        if(environment=="Development") configuration.AddUserSecrets(typeof(ApplicationDbContext).Assembly,true);
        var settings=configuration.AddEnvironmentVariables().Build();
        try
        {
            var connection=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(settings.GetConnectionString("DefaultConnection")) { ConnectTimeout=5 };
            var host=connection.DataSource.Split('\\')[0];
            Console.WriteLine("Configured database target is local: "+(host is "." or "localhost" or "(localdb)" || host.Equals(Environment.MachineName,StringComparison.OrdinalIgnoreCase)));
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await using var sql=new Microsoft.Data.SqlClient.SqlConnection(connection.ConnectionString);
            await sql.OpenAsync(timeout.Token);
            await using var command=sql.CreateCommand();command.CommandTimeout=5;
            command.CommandText="IF OBJECT_ID(N'__EFMigrationsHistory', N'U') IS NULL SELECT -1 ELSE SELECT COUNT(*) FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261029044640_AddMaintenanceReportsMvp'";
            var result=Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token));
            command.CommandText="SELECT CASE WHEN UPPER(CONVERT(nvarchar(128), SERVERPROPERTY(N'MachineName'))) = UPPER(@machine) THEN 1 ELSE 0 END";
            command.Parameters.AddWithValue("@machine",Environment.MachineName);
            Console.WriteLine("SQL instance runs on this computer: "+(Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token))==1));
            command.Parameters.Clear();
            command.CommandText="SELECT COUNT(*) FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261029051605_EnhanceMaintenanceReports'";
            Console.WriteLine("Maintenance enhancement migration applied: "+(Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token))==1));
            command.CommandText="SELECT CASE WHEN COL_LENGTH(N'MaintenanceReports',N'Section') IS NOT NULL THEN 1 ELSE 0 END";
            Console.WriteLine("Maintenance location columns exist: "+(Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token))==1));
            command.CommandText="SELECT CASE WHEN OBJECT_ID(N'MaintenanceNotifications',N'U') IS NOT NULL THEN 1 ELSE 0 END";
            Console.WriteLine("Maintenance notifications table exists: "+(Convert.ToInt32(await command.ExecuteScalarAsync(timeout.Token))==1));
            Console.WriteLine("Configured "+environment+" database: Maintenance MVP migration applied = "+(result==1?"YES":result==0?"NO":"NOT VERIFIED (history missing)"));
            foreach (var probe in new[] { ("Maintenance list location projection", "SELECT TOP (0) [Section], [Floor], [LocationType] FROM [MaintenanceReports]"), ("Notification count query", "SELECT COUNT(*) FROM [MaintenanceNotifications] WHERE 1=0") })
            {
                command.CommandText=probe.Item2;
                try { await command.ExecuteScalarAsync(timeout.Token); Console.WriteLine(probe.Item1+": PASS"); }
                catch(Microsoft.Data.SqlClient.SqlException error) { Console.WriteLine(probe.Item1+": FAIL (SQL "+error.Number+")"); }
            }
            if(applyAuthorizedMaintenanceMigration)
            {
                if(result!=1) throw new InvalidOperationException("Repair requires the existing MVP schema; no database is created.");
                await using var context=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString, options=>options.CommandTimeout(120)).Options);
                const string target="20261029051605_EnhanceMaintenanceReports";
                var pending=(await context.Database.GetPendingMigrationsAsync()).ToArray();
                if(pending.Any(x=>x!=target)) throw new InvalidOperationException("Unrelated migrations are pending; maintenance-only repair refuses to apply them.");
                var reportsBefore=await context.MaintenanceReports.Select(x=>x.Id).CountAsync();
                var usersBefore=await context.Users.Select(x=>x.Id).CountAsync();
                if(pending.Length>0)
                {
                    Console.WriteLine("Applying only authorized migration "+target+"; no application startup or seeding.");
                    await context.Database.MigrateAsync();
                }
                Console.WriteLine("Maintenance migration applied: "+(await context.Database.GetAppliedMigrationsAsync()).Contains(target));
                Console.WriteLine("Existing report count preserved: "+(reportsBefore==await context.MaintenanceReports.CountAsync()));
                Console.WriteLine("Existing user count preserved: "+(usersBefore==await context.Users.CountAsync()));
                await context.MaintenanceReports.AsNoTracking().Select(x=>new{x.Id,x.Section,x.Floor,x.LocationType}).Take(1).ToListAsync();
                await context.MaintenanceNotifications.AsNoTracking().CountAsync();
                Console.WriteLine("Post-migration Maintenance and Notifications schema queries: PASS");
            }
        }
        catch(Microsoft.Data.SqlClient.SqlException exception) { Console.WriteLine("Migration status NOT VERIFIED. SQL error numbers: "+string.Join(",",exception.Errors.Cast<Microsoft.Data.SqlClient.SqlError>().Select(x=>x.Number))+". "+(applyAuthorizedMaintenanceMigration?"Inspect migration status before retrying.":"No database changes made.")); if(applyAuthorizedMaintenanceMigration) Environment.ExitCode=1; }
        catch(Exception exception) { Console.WriteLine("Migration operation could not be verified ("+exception.GetType().Name+"). "+(applyAuthorizedMaintenanceMigration?"Inspect migration status before retrying.":"No database changes made.")); if(applyAuthorizedMaintenanceMigration) Environment.ExitCode=1; }
    }
    public static async Task VerifyMigrationUpgradeAsync(ApplicationDbContext db, Action<bool,string> check)
    {
        // This method is invoked ONLY after the guarded disposable database was created.
        var migration=new UniSphere.Data.Migrations.EnhanceMaintenanceReports();
        check(!migration.UpOperations.Any(x=>x is Microsoft.EntityFrameworkCore.Migrations.Operations.DropTableOperation or Microsoft.EntityFrameworkCore.Migrations.Operations.DropColumnOperation or Microsoft.EntityFrameworkCore.Migrations.Operations.DropIndexOperation),"Enhancement upgrade preserves all prior tables/columns/indexes");
        var user=new UniSphere.Models.ApplicationUser {Id="migration-preservation-fixture",UserName="migration-preservation-fixture",FullName="Migration fixture"};
        var building=new Building{Name="Migration fixture",Code="UPGRADE-FIXTURE"};
        db.Users.Add(user);db.Buildings.Add(building);await db.SaveChangesAsync();
        var report=new MaintenanceReport{ReporterUserId=user.Id,BuildingId=building.Id,Category=MaintenanceCategory.Plumbing,RoomNumber="Old room",Description="Existing MVP report",CreatedAtUtc=DateTime.UtcNow};
        db.MaintenanceReports.Add(report);await db.SaveChangesAsync();var reportId=report.Id;var version=report.RowVersion.ToArray();db.ChangeTracker.Clear();
        var generator=db.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>();
        var model=db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        foreach(var command in generator.Generate(migration.DownOperations,model))await db.Database.ExecuteSqlRawAsync(command.CommandText);
        try {await db.MaintenanceReports.Select(x=>x.Section).Take(1).ToListAsync();check(false,"Missing location columns must reproduce failure");}
        catch(Microsoft.Data.SqlClient.SqlException error){check(error.Number==207,"Reproduced admin Maintenance failure SQL 207 before enhancement migration");}
        try {await db.MaintenanceNotifications.CountAsync();check(false,"Missing notifications table must reproduce failure");}
        catch(Microsoft.Data.SqlClient.SqlException error){check(error.Number==208,"Reproduced Notifications failure SQL 208 before enhancement migration");}
        foreach(var command in generator.Generate(migration.UpOperations,model))await db.Database.ExecuteSqlRawAsync(command.CommandText);
        var preserved=await db.MaintenanceReports.SingleAsync(x=>x.Id==reportId);
        check(preserved.Description=="Existing MVP report" && preserved.RoomNumber=="Old room" && preserved.Section==null && preserved.RowVersion.SequenceEqual(version),"Migration repairs location schema and preserves existing MVP report/version");
        check(await db.MaintenanceNotifications.CountAsync()==0,"Migration restores notification queries without fabricated notifications");
        db.MaintenanceReports.Remove(preserved);await db.SaveChangesAsync();
        db.Users.Remove(await db.Users.SingleAsync(x=>x.Id==user.Id));db.Buildings.Remove(await db.Buildings.SingleAsync(x=>x.Id==building.Id));await db.SaveChangesAsync();db.ChangeTracker.Clear();
    }
    public static async Task RunAsync(ApplicationDbContext db, IServiceProvider services, HttpClient user, HttpClient other,
        HttpClient admin, HttpClient super, HttpClient lost, HttpClient anonymous, MaintenanceMemoryBlobs blobs, Action<bool,string> check)
    {
        foreach (var pair in new[] { ("campus-manager","CampusAdmin"), ("super-manager","SuperAdmin"), ("lost-manager","LostFoundAdmin"), ("legacy-manager","Admin") })
        {
            var role = new IdentityRole(pair.Item2) { NormalizedName = pair.Item2.ToUpperInvariant() }; db.Roles.Add(role); await db.SaveChangesAsync();
            db.UserRoles.Add(new IdentityUserRole<string> { UserId=pair.Item1, RoleId=role.Id });
        }
        // A user with both qualifying roles must still receive only one new-report event.
        var campusRole = await db.Roles.SingleAsync(x=>x.Name=="CampusAdmin");
        db.UserRoles.Add(new IdentityUserRole<string>{UserId="super-manager",RoleId=campusRole.Id});
        var building = new Building { Name="Enhanced fixture building", Code="WING1", AdditionalCodes=new List<BuildingCode>{new(){Value="WING2"}} };
        db.Buildings.Add(building);await db.SaveChangesAsync();db.ChangeTracker.Clear();
        async Task<string> Html(HttpClient client,string route) { using var response=await client.GetAsync(route);response.EnsureSuccessStatusCode();return await response.Content.ReadAsStringAsync(); }
        string Input(string html,string field) => WebUtility.HtmlDecode(Regex.Match(html,"name=\""+Regex.Escape(field)+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        Dictionary<string,string> Fields() => new() { ["SubmissionId"]=Guid.NewGuid().ToString(), ["BuildingId"]=building.Id.ToString(), ["Section"]="WING1", ["Floor"]="Second floor", ["RoomNumber"]="204", ["LocationType"]="1", ["Category"]="1", ["Description"]="Private fixture description", ["ConfirmSimilar"]="true" };
        async Task<HttpResponseMessage> Post(HttpClient client,string route,Dictionary<string,string> fields,string formRoute,bool csrf=true,(byte[] Bytes,string Name,string Mime)[]? files=null)
        {
            if(csrf) fields["__RequestVerificationToken"]=Input(await Html(client,formRoute),"__RequestVerificationToken");
            using var content=new MultipartFormDataContent();
            foreach(var field in fields) content.Add(new StringContent(field.Value),field.Key);
            foreach(var file in files ?? []) { var part=new ByteArrayContent(file.Bytes);part.Headers.ContentType=new(file.Mime);content.Add(part,"Photos",file.Name); }
            return await client.PostAsync(route,content);
        }
        using var image=new Image<Rgba32>(4,4);using var imageStream=new MemoryStream();await image.SaveAsPngAsync(imageStream);var png=imageStream.ToArray();
        var fields=Fields();
        using(var created=await Post(user,"/Maintenance/Create",fields,"/Maintenance/Create",files:[(png,"issue.png","image/png")]))
            check(created.StatusCode==HttpStatusCode.Redirect,"Valid maintenance image and exact location accepted");
        db.ChangeTracker.Clear();var report=await db.MaintenanceReports.SingleAsync(x=>x.SubmissionId==Guid.Parse(fields["SubmissionId"]));var id=report.Id;
        check(report.Section=="WING1" && report.Floor=="Second floor" && report.RoomNumber=="204" && report.LocationType==MaintenanceLocationType.Classroom,"Exact section/floor/room/type saved");
        var photo=await db.MaintenanceReportPhotos.SingleAsync(x=>x.ReportId==id);
        check(photo.StorageKey.StartsWith("maintenance/") && photo.StorageKey.EndsWith(".jpg") && !photo.StorageKey.Contains("issue"),"Storage key is generated and image normalized to JPEG");
        check(blobs.Files[photo.StorageKey][0]==255 && blobs.Files[photo.StorageKey][1]==216,"Normalized stored content is JPEG");
        var notifications=await db.MaintenanceNotifications.Where(x=>x.ReportId==id).ToListAsync();
        check(notifications.Count==2 && notifications.Select(x=>x.RecipientUserId).Order().SequenceEqual(new[]{"campus-manager","super-manager"}),"New report notifies only qualifying Admins once per user");
        using(var repeated=await Post(user,"/Maintenance/Create",fields,"/Maintenance/Create",files:[(png,"issue.png","image/png")]))
            check(repeated.StatusCode==HttpStatusCode.Redirect && await db.MaintenanceReports.CountAsync(x=>x.SubmissionId==report.SubmissionId)==1 && await db.MaintenanceNotifications.CountAsync(x=>x.ReportId==id)==2,"Submission retry creates neither duplicate report nor notifications");
        user.DefaultRequestHeaders.Add("X-UniSphere-Maintenance-Report", "1");
        var enhancedFields=Fields();enhancedFields["RoomNumber"]="999";
        using(var created=await Post(user,"/Maintenance/Create",enhancedFields,"/Maintenance/Create")) {
            var result=JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement;
            check(created.StatusCode==HttpStatusCode.OK && result.GetProperty("saved").GetBoolean() && result.GetProperty("created").GetBoolean()
                && await db.MaintenanceReports.AnyAsync(x=>x.Id==result.GetProperty("id").GetInt32()),"Enhanced success responds only after the maintenance report is persisted");
        }
        using(var repeated=await Post(user,"/Maintenance/Create",enhancedFields,"/Maintenance/Create")) {
            var result=JsonDocument.Parse(await repeated.Content.ReadAsStringAsync()).RootElement;
            check(result.GetProperty("saved").GetBoolean() && !result.GetProperty("created").GetBoolean()
                && await db.MaintenanceReports.CountAsync(x=>x.SubmissionId==Guid.Parse(enhancedFields["SubmissionId"]))==1,"Enhanced retry navigates without another success animation or duplicate report");
        }
        var invalidEnhanced=Fields();invalidEnhanced["Description"]="";
        using(var rejected=await Post(user,"/Maintenance/Create",invalidEnhanced,"/Maintenance/Create")) {
            var result=JsonDocument.Parse(await rejected.Content.ReadAsStringAsync()).RootElement;
            check(!result.GetProperty("saved").GetBoolean() && result.GetProperty("errors").EnumerateObject().Any()
                && !await db.MaintenanceReports.AnyAsync(x=>x.SubmissionId==Guid.Parse(invalidEnhanced["SubmissionId"])),"Enhanced validation failure never reports success or saves data");
        }
        user.DefaultRequestHeaders.Remove("X-UniSphere-Maintenance-Report");
        foreach(var client in new[]{user,admin,super}) { using var response=await client.GetAsync("/Maintenance/Photo/"+photo.Id);check(response.StatusCode==HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType=="image/jpeg" && response.Headers.CacheControl?.NoStore==true && response.Headers.Contains("X-Content-Type-Options"),"Owner/authorized Admin protected image response"); }
        foreach(var client in new[]{other,lost}) { using var denied=await client.GetAsync("/Maintenance/Photo/"+photo.Id);check(denied.StatusCode==HttpStatusCode.NotFound,"Cross-user/unrelated role photo access denied"); }
        using(var denied=await anonymous.GetAsync("/Maintenance/Photo/"+photo.Id))check(denied.StatusCode==HttpStatusCode.Unauthorized,"Anonymous photo access denied");
        using(var scope=services.CreateScope()) {await scope.ServiceProvider.GetRequiredService<MaintenancePhotoStorage>().CompensateAsync(photo.Id);check(blobs.Files.ContainsKey(photo.StorageKey),"Compensation never deletes a referenced photo");}
        var options=await Html(user,"/Maintenance/LocationOptions?buildingId="+building.Id);
        check(options.Contains("WING1") && options.Contains("WING2"),"Dependent sections come from actual directory fixture codes");
        check((await Html(user,"/Maintenance/Create?buildingId="+building.Id)).Contains("value=\"WING1\""),"Building preselection renders its real section choices");
        var beforeReports=await db.MaintenanceReports.CountAsync();var beforeBlobs=blobs.Files.Count;var beforeNotifications=await db.MaintenanceNotifications.CountAsync();
        foreach(var invalid in new[]{("Section","WING9"),("Floor",new string('f',61)),("LocationType","99")})
        {
            var invalidFields=Fields();invalidFields[invalid.Item1]=invalid.Item2;
            using var rejected=await Post(user,"/Maintenance/Create",invalidFields,"/Maintenance/Create");
            check(rejected.StatusCode==HttpStatusCode.OK && await db.MaintenanceReports.CountAsync()==beforeReports,"Invalid detailed location rejected: "+invalid.Item1);
        }
        foreach(var file in new[]{(png,"issue.txt","image/png"),(png,"issue.png","image/jpeg"),(new byte[100],"issue.png","image/png"),(png[..16],"issue.png","image/png"),(new byte[5*1024*1024+1],"issue.png","image/png")})
        {
            using var rejected=await Post(user,"/Maintenance/Create",Fields(),"/Maintenance/Create",files:[file]);
            check(rejected.StatusCode==HttpStatusCode.OK && await db.MaintenanceReports.CountAsync()==beforeReports && blobs.Files.Count==beforeBlobs,"Invalid image extension/MIME/content/size rejected before storage");
        }
        using(var rejected=await Post(user,"/Maintenance/Create",Fields(),"/Maintenance/Create",files:Enumerable.Repeat((png,"issue.png","image/png"),4).ToArray()))
            check(rejected.StatusCode==HttpStatusCode.OK && blobs.Files.Count==beforeBlobs,"More than three photos rejected");
        check(await db.MaintenanceNotifications.CountAsync()==beforeNotifications,"Rejected submissions generate no notifications");
        using(var ghost=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=user.BaseAddress})
        {
            ghost.DefaultRequestHeaders.Add("X-Maintenance-User","nonexistent-fixture-user");
            ghost.DefaultRequestHeaders.Add("X-Maintenance-Role","Student");
            ghost.DefaultRequestHeaders.Add("X-UniSphere-Maintenance-Report","1");
            using var rejected=await Post(ghost,"/Maintenance/Create",Fields(),"/Maintenance/Create",files:[(png,"issue.png","image/png")]);
            var payload=JsonDocument.Parse(await rejected.Content.ReadAsStringAsync()).RootElement;
            check(rejected.StatusCode==HttpStatusCode.OK && !payload.GetProperty("saved").GetBoolean() && payload.GetProperty("errors").EnumerateObject().Any()
                && blobs.Files.Count==beforeBlobs && await db.MaintenanceReports.CountAsync()==beforeReports && await db.MaintenanceNotifications.CountAsync()==beforeNotifications,"Database failure returns an error, compensates uploaded files, and rolls back notifications");
        }
        blobs.FailUploadNumber=blobs.Uploads+2;
        using(var rejected=await Post(user,"/Maintenance/Create",Fields(),"/Maintenance/Create",files:[(png,"one.png","image/png"),(png,"two.png","image/png")]))
            check(rejected.StatusCode==HttpStatusCode.OK && blobs.Files.Count==beforeBlobs && await db.MaintenanceReports.CountAsync()==beforeReports,"Partial multi-image storage failure cleans all newly uploaded bytes");
        blobs.FailUploadNumber=null;
        var similarUrl=$"/Maintenance/Similar?BuildingId={building.Id}&Section=wing1&Floor=Second%20%20floor&RoomNumber=204&LocationType=1&Category=1";
        var similar=await Html(other,similarUrl);
        check(JsonDocument.Parse(similar).RootElement.GetProperty("hasSimilar").GetBoolean(),"Normalized exact unresolved location detected across reporters");
        check(JsonDocument.Parse(similar).RootElement.EnumerateObject().Count()==1 && !similar.Contains("Private") && !similar.Contains("user-a"),"Duplicate endpoint exposes only a generic boolean");
        check(!JsonDocument.Parse(await Html(other,similarUrl.Replace("RoomNumber=204","RoomNumber=205"))).RootElement.GetProperty("hasSimilar").GetBoolean(),"Different room is not a false duplicate");
        check(!JsonDocument.Parse(await Html(other,$"/Maintenance/Similar?BuildingId={building.Id}&Category=1")).RootElement.GetProperty("hasSimilar").GetBoolean(),"Building/category alone is not a duplicate");
        var warningFields=Fields();warningFields["ConfirmSimilar"]="false";
        using(var warning=await Post(other,"/Maintenance/Create",warningFields,"/Maintenance/Create"))
            check(warning.StatusCode==HttpStatusCode.OK && await db.MaintenanceReports.CountAsync()==beforeReports,"Server repeats duplicate check without trusting JavaScript");
        warningFields["ConfirmSimilar"]="true";
        using(var allowed=await Post(other,"/Maintenance/Create",warningFields,"/Maintenance/Create"))
            check(allowed.StatusCode==HttpStatusCode.Redirect,"Legitimate similar report can be submitted after acknowledgement");
        var details="/Admin/Maintenance/Details/"+id;
        async Task<Dictionary<string,string>> Status(string status) => new(){{"Status",status},{"RowVersion",Input(await Html(admin,details),"RowVersion")}};
        var statusFields=await Status("2");var initialHistory=await db.MaintenanceStatusHistory.CountAsync(x=>x.ReportId==id);
        using(var changed=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+id,statusFields,details))check(changed.StatusCode==HttpStatusCode.Redirect,"Enhanced status update succeeds");
        db.ChangeTracker.Clear();report=await db.MaintenanceReports.SingleAsync(x=>x.Id==id);
        check(report.ResolvedAtUtc.HasValue && await db.MaintenanceStatusHistory.CountAsync(x=>x.ReportId==id)==initialHistory+1,"Actual status change records history and resolution");
        check(await db.MaintenanceNotifications.CountAsync(x=>x.ReportId==id && x.RecipientUserId=="user-a" && x.Kind==MaintenanceNotificationKind.StatusChanged)==1,"Actual status change notifies owner");
        var historyCount=await db.MaintenanceStatusHistory.CountAsync();var notificationCount=await db.MaintenanceNotifications.CountAsync();var resolved=report.ResolvedAtUtc;
        using(var unchanged=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+id,await Status("2"),details))check(unchanged.StatusCode==HttpStatusCode.Redirect,"Unchanged status accepted");
        db.ChangeTracker.Clear();check(await db.MaintenanceStatusHistory.CountAsync()==historyCount && await db.MaintenanceNotifications.CountAsync()==notificationCount && (await db.MaintenanceReports.SingleAsync(x=>x.Id==id)).ResolvedAtUtc==resolved,"Unchanged status creates neither history nor notifications and preserves resolution");
        using(var stale=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+id,statusFields,details))check(stale.StatusCode==HttpStatusCode.Conflict && await db.MaintenanceStatusHistory.CountAsync()==historyCount && await db.MaintenanceNotifications.CountAsync()==notificationCount,"Stale status transaction creates no activity or notification");
        // Resolve the second matching report to verify all resolved matches are excluded.
        var secondId=await db.MaintenanceReports.Where(x=>x.SubmissionId==Guid.Parse(warningFields["SubmissionId"])).Select(x=>x.Id).SingleAsync();
        var secondDetails="/Admin/Maintenance/Details/"+secondId;
        using(var updated=await Post(admin,"/Admin/Maintenance/UpdateStatus/"+secondId,new(){{"Status","2"},{"RowVersion",Input(await Html(admin,secondDetails),"RowVersion")}},secondDetails))updated.EnsureSuccessOrRedirect();
        check(!JsonDocument.Parse(await Html(other,similarUrl)).RootElement.GetProperty("hasSimilar").GetBoolean(),"Resolved reports excluded from duplicate detection");
        async Task<Dictionary<string,string>> Note(string content,bool isPublic) => new(){{"Note.RequestId",Guid.NewGuid().ToString()},{"Note.Content",content},{"Note.IsPublic",isPublic.ToString()},{"Note.RowVersion",Input(await Html(admin,details),"RowVersion")}};
        var noteFields=await Note("Public fixture <script>alert(1)</script>",true);
        using(var denied=await Post(admin,"/Admin/Maintenance/AddNote/"+id,noteFields,details,false))check(denied.StatusCode==HttpStatusCode.BadRequest,"Notes require antiforgery");
        foreach(var client in new[]{user,other,lost}) {using var denied=await client.PostAsync("/Admin/Maintenance/AddNote/"+id,new FormUrlEncodedContent(noteFields));check(denied.StatusCode==HttpStatusCode.Forbidden,"Unauthorized note creation denied");}
        using(var saved=await Post(admin,"/Admin/Maintenance/AddNote/"+id,noteFields,details))check(saved.StatusCode==HttpStatusCode.Redirect,"Public admin note saved");
        check(await db.MaintenanceNotifications.CountAsync(x=>x.ReportId==id && x.Kind==MaintenanceNotificationKind.PublicNote)==1,"Public note notifies owner");
        using(var repeated=await Post(admin,"/Admin/Maintenance/AddNote/"+id,noteFields,details))check(repeated.StatusCode==HttpStatusCode.Redirect && await db.MaintenanceReportNotes.CountAsync(x=>x.ReportId==id)==1 && await db.MaintenanceNotifications.CountAsync(x=>x.ReportId==id && x.Kind==MaintenanceNotificationKind.PublicNote)==1,"Note retry is idempotent");
        var publicHtml=await Html(user,"/Maintenance/Details/"+id);
        check(publicHtml.Contains("Public fixture") && !publicHtml.Contains("<script>alert") && publicHtml.Contains("&lt;script&gt;"),"Owner sees safely encoded public notes");
        var beforeInternal=await db.MaintenanceNotifications.CountAsync();
        var internalFields=await Note("INTERNAL-PRIVATE-FIXTURE",false);
        using(var saved=await Post(admin,"/Admin/Maintenance/AddNote/"+id,internalFields,details))check(saved.StatusCode==HttpStatusCode.Redirect,"Internal note saved");
        check(!(await Html(user,"/Maintenance/Details/"+id)).Contains("INTERNAL-PRIVATE-FIXTURE") && (await Html(admin,details)).Contains("INTERNAL-PRIVATE-FIXTURE"),"Internal note visible only to authorized Admins");
        check(await db.MaintenanceNotifications.CountAsync()==beforeInternal,"Internal note does not create a reporter notification");
        using(var stale=await Post(admin,"/Admin/Maintenance/AddNote/"+id,new(){{"Note.RequestId",Guid.NewGuid().ToString()},{"Note.Content","STALE-NOTE"},{"Note.IsPublic","true"},{"Note.RowVersion",internalFields["Note.RowVersion"]}},details))
            check(stale.StatusCode==HttpStatusCode.Conflict && !await db.MaintenanceReportNotes.AnyAsync(x=>x.Content=="STALE-NOTE") && await db.MaintenanceNotifications.CountAsync()==beforeInternal,"Stale note transaction rolls back note and notification");
        foreach(var invalid in new[]{"",new string('n',2001)}) { using var rejected=await Post(admin,"/Admin/Maintenance/AddNote/"+id,await Note(invalid,true),details);check(rejected.StatusCode==HttpStatusCode.OK && await db.MaintenanceReportNotes.CountAsync(x=>x.ReportId==id)==2,"Empty/oversized note rejected"); }
        var ownerNotification=await db.MaintenanceNotifications.FirstAsync(x=>x.ReportId==id && x.RecipientUserId=="user-a");
        using(var denied=await Post(other,"/MaintenanceNotifications/Read/"+ownerNotification.Id,new(),"/MaintenanceNotifications"))check(denied.StatusCode==HttpStatusCode.NotFound,"Cross-user mark notification read denied");
        using(var denied=await user.PostAsync("/MaintenanceNotifications/Read/"+ownerNotification.Id,new FormUrlEncodedContent(new Dictionary<string,string>())))check(denied.StatusCode==HttpStatusCode.BadRequest,"Notification read requires antiforgery");
        using(var read=await Post(user,"/MaintenanceNotifications/Read/"+ownerNotification.Id,new(){{"returnUrl","https://evil.invalid"}},"/MaintenanceNotifications"))
            check(read.StatusCode==HttpStatusCode.Redirect && read.Headers.Location?.OriginalString=="/Maintenance/Details/"+id,"Notification read uses a server-generated local report route");
        db.ChangeTracker.Clear();check((await db.MaintenanceNotifications.SingleAsync(x=>x.Id==ownerNotification.Id)).ReadAtUtc.HasValue,"Own notification marked read");
        using(var revoked=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=user.BaseAddress})
        {
            revoked.DefaultRequestHeaders.Add("X-Maintenance-User","campus-manager");revoked.DefaultRequestHeaders.Add("X-Maintenance-Role","LostFoundAdmin");
            var adminNotification=await db.MaintenanceNotifications.FirstAsync(x=>x.ReportId==id && x.RecipientUserId=="campus-manager");
            using var denied=await Post(revoked,"/MaintenanceNotifications/Read/"+adminNotification.Id,new(),"/MaintenanceNotifications");
            check(denied.StatusCode==HttpStatusCode.NotFound && JsonDocument.Parse(await Html(revoked,"/MaintenanceNotifications/Count")).RootElement.GetProperty("count").GetInt32()==0,"Revoked maintenance permission hides prior Admin notifications");
        }
        foreach(var culture in new[]{"en","ar"})
        {
            user.DefaultRequestHeaders.AcceptLanguage.Clear();user.DefaultRequestHeaders.AcceptLanguage.ParseAdd(culture);
            foreach(var route in new[]{"/Maintenance/Create","/Maintenance/Details/"+id,"/MaintenanceNotifications"})
            {
                var html=await Html(user,route);check(html.Contains("dir=\""+(culture=="ar"?"rtl":"ltr")+"\""),"Enhanced page localized direction "+culture+route);
                if(route.Contains("Details"))check(html.Contains("WING1") && html.Contains("Second floor") && !html.Contains("INTERNAL-PRIVATE-FIXTURE"),"Localized details preserve precise location and note privacy");
            }
        }
        check((await Html(user,"/Maintenance/Create")).Contains("multipart/form-data") && (await Html(user,"/Maintenance/Create")).Contains("maintenance-previews"),"Real Razor renders multipart upload and preview controls");
        using(var scope=services.CreateScope())
        {
            var storage=scope.ServiceProvider.GetRequiredService<MaintenancePhotoStorage>();
            using var jpegStream=new MemoryStream();await image.SaveAsJpegAsync(jpegStream);
            using var webpStream=new MemoryStream();await image.SaveAsWebpAsync(webpStream);
            foreach(var fixture in new[]{(jpegStream.ToArray(),"camera.jpeg","image/jpeg"),(webpStream.ToArray(),"camera.webp","image/webp")})
            {
                using var stream=new MemoryStream(fixture.Item1);var formFile=new FormFile(stream,0,stream.Length,"Photos",fixture.Item2){Headers=new HeaderDictionary(),ContentType=fixture.Item3};
                check((await storage.ValidateAsync(formFile,CancellationToken.None)).Length>0,"Existing decoder accepts and normalizes "+fixture.Item3);
            }
            var staged=await storage.UploadAsync(png,CancellationToken.None);
            blobs.FailDeletes=true;await storage.CompensateAsync(staged.Id);
            check(await db.MaintenanceReportPhotos.AsNoTracking().AnyAsync(x=>x.Id==staged.Id && x.ReportId==null && x.CleanupClaimed) && blobs.Files.ContainsKey(staged.StorageKey),"Failed deletion retains durable compensation metadata");
            // A stale attachment must lose to the cleanup claim.
            db.Attach(staged);staged.ReportId=id;
            try { await db.SaveChangesAsync();check(false,"Stale photo attachment rejected"); }
            catch(DbUpdateConcurrencyException) {db.ChangeTracker.Clear();check(true,"Photo RowVersion prevents binding a cleanup-claimed upload");}
            blobs.FailDeletes=false;await storage.CleanupAsync(CancellationToken.None);
            check(!blobs.Files.ContainsKey(staged.StorageKey) && !await db.MaintenanceReportPhotos.AnyAsync(x=>x.Id==staged.Id),"Cleanup retry removes unreferenced bytes and reservation");
            check(blobs.Files.ContainsKey(photo.StorageKey),"Cleanup worker preserves report-referenced image");
        }
        var unreadBefore=JsonDocument.Parse(await Html(user,"/MaintenanceNotifications/Count")).RootElement.GetProperty("count").GetInt32();
        check(unreadBefore==await db.MaintenanceNotifications.CountAsync(x=>x.RecipientUserId=="user-a" && x.Kind!=MaintenanceNotificationKind.NewReport && x.ReadAtUtc==null),"Unread badge count is scoped to current recipient");
        check(await db.MaintenanceStatusHistory.CountAsync(x=>x.ReportId==id)==1,"Notes do not fabricate status history");
    }
    private static void EnsureSuccessOrRedirect(this HttpResponseMessage response) { if(response.StatusCode!=HttpStatusCode.Redirect)response.EnsureSuccessStatusCode(); }
}

internal sealed class MaintenanceMemoryBlobs : IBlobStorageService
{
    public ConcurrentDictionary<string,byte[]> Files { get; } = new();
    public int Uploads { get; private set; }
    public int? FailUploadNumber { get; set; }
    public bool FailDeletes { get; set; }
    public Task UploadAsync(string name,byte[] bytes,string contentType,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();Uploads++;if(!Files.TryAdd(name,bytes))throw new IOException("Fixture key collision");
        if(FailUploadNumber==Uploads)throw new IOException("Fixture partial upload failure");return Task.CompletedTask;
    }
    public Task<byte[]?> ReadAsync(string name,CancellationToken ct)=>Task.FromResult(Files.TryGetValue(name,out var bytes)?bytes:null);
    public Task<StoredImage?> OpenReadAsync(string name,string? etag,CancellationToken ct)=>Task.FromResult<StoredImage?>(Files.TryGetValue(name,out var bytes)?new StoredImage(new MemoryStream(bytes,false),null):null);
    public Task DeleteAsync(string name,CancellationToken ct){if(FailDeletes)throw new IOException("Fixture delete failure");Files.TryRemove(name,out _);return Task.CompletedTask;}
}
