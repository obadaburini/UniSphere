using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.Services.Email;

// All identities, keys, tokens and the SQL database here are disposable test fixtures.
// This exercises the actual OIDC middleware, but is NOT evidence of a live Microsoft login.
var database = "UniSphereMicrosoftChecks_" + Guid.NewGuid().ToString("N");
var connection = @"Server=(localdb)\MSSQLLocalDB;Database=" + database + ";Trusted_Connection=True;TrustServerCertificate=True";
var tenant = Guid.NewGuid().ToString();
var registrationTenant = Guid.NewGuid().ToString();
var clientId = Guid.NewGuid().ToString();
var issuer = $"https://login.microsoftonline.com/{tenant}/v2.0";
using var rsa = RSA.Create(2048);
var key = new RsaSecurityKey(rsa) { KeyId = "disposable-fixture-key" };
var provider = new TokenEndpoint(key, issuer, clientId, tenant);
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ApplicationName = typeof(UniSphere.Controllers.AccountController).Assembly.GetName().Name,
    ContentRootPath = Path.GetFullPath("UniSphere"), EnvironmentName = "Development"
});
builder.Configuration.Sources.Clear(); // Never load user secrets or a team database.
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Authentication:Microsoft:Enabled"] = "true",
    ["Authentication:Microsoft:RegistrationTenantId"] = registrationTenant,
    ["Authentication:Microsoft:UniversityTenantId"] = tenant,
    ["Authentication:Microsoft:ClientId"] = clientId, ["Authentication:Microsoft:ClientSecret"] = "FAKE-TEST-SECRET"
});
var preview = args.Contains("--preview");
if (preview) builder.WebHost.UseUrls("http://127.0.0.1:5199");
else builder.WebHost.UseTestServer();
builder.Logging.ClearProviders();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connection));
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o => { o.User.RequireUniqueEmail = true; o.Password.RequireNonAlphanumeric = false; })
    .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders().AddSignInManager<StudentSignInManager>();
builder.Services.AddUniversityMicrosoft(builder.Configuration);
builder.Services.Configure<OpenIdConnectOptions>(MicrosoftUniversityAuthentication.Scheme, o =>
{
    var metadata = new OpenIdConnectConfiguration
    {
        Issuer = "https://login.microsoftonline.com/{tenantid}/v2.0",
        AuthorizationEndpoint = "https://fixture.invalid/authorize", TokenEndpoint = "https://fixture.invalid/token"
    };
    metadata.SigningKeys.Add(key);
    o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
    o.Backchannel = new HttpClient(provider);
    var failure = o.Events.OnRemoteFailure;
    o.Events.OnRemoteFailure = context =>
    {
        Console.WriteLine("Fixture OIDC rejection: " + context.Failure?.GetType().Name);
        return failure(context);
    };
});
builder.Services.AddUniSphereLocalization();
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<StudentEmailCooldown>();
builder.Services.AddScoped<StudentAuthEmailService>();
builder.Services.AddSingleton<IEmailSender, NoEmail>();
builder.Services.ConfigureApplicationCookie(o => o.Events.OnValidatePrincipal = StudentAuthentication.ValidateCookieAsync);
await using var app = builder.Build();
app.UseStaticFiles();
app.UseRouting();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/fixture/who", (HttpContext c) => c.User.Identity?.IsAuthenticated == true
    ? Results.Text(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!) : Results.Unauthorized());
await using var scope = app.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + name);
    checks++; Console.WriteLine("PASS: " + name);
}
try
{
    await db.Database.MigrateAsync(); // Only the GUID-named LocalDB fixture above.
    foreach (var role in new[] { "Student", "Admin" }) await roles.CreateAsync(new IdentityRole(role));
    await app.StartAsync();
    if (preview)
    {
        app.Services.GetRequiredService<MicrosoftUniversityOptions>().Enabled = args.Contains("--configured");
        Console.WriteLine("Disposable login preview: http://127.0.0.1:5199/Account/Login");
        using var lifetime = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await app.WaitForShutdownAsync(lifetime.Token);
        return;
    }
    var http = app.GetTestClient();
    http.BaseAddress = new Uri("https://localhost");
    var cookies = new CookieContainer();
    async Task<HttpResponseMessage> Send(string url, Dictionary<string, string>? form = null)
    {
        var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, url);
        var cookieHeader = cookies.GetCookieHeader(new Uri(http.BaseAddress, url));
        if (cookieHeader.Length > 0) request.Headers.Add("Cookie", cookieHeader);
        if (form != null) request.Content = new FormUrlEncodedContent(form);
        var response = await http.SendAsync(request);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
            foreach (var value in values) cookies.SetCookies(http.BaseAddress, value);
        return response;
    }
    async Task<string> AntiForgery()
    {
        var response = await Send("/Account/Login");
        var html = await response.Content.ReadAsStringAsync();
        Check(response.IsSuccessStatusCode && html.Contains("MicrosoftLogin"), "Existing login page renders alongside Microsoft preview");
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }
    async Task<HttpResponseMessage> Login(string? nonceOverride = null, bool corruptState = false, string? returnUrl = null,
        string? remoteError = null)
    {
        cookies = new CookieContainer();
        var antiforgery = await AntiForgery();
        var challenge = await Send("/Account/MicrosoftLogin", new()
        {
            ["__RequestVerificationToken"] = antiforgery, ["returnUrl"] = returnUrl ?? "/fixture/who"
        });
        Check(challenge.StatusCode == HttpStatusCode.Redirect, "Microsoft challenge issued by server");
        Check(scope.ServiceProvider.GetRequiredService<MicrosoftUniversityOptions>().RegistrationTenantId != tenant
            && scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<OpenIdConnectOptions>>()
                .Get(MicrosoftUniversityAuthentication.Scheme).Authority == "https://login.microsoftonline.com/organizations/v2.0",
            "Multitenant registration uses organizations while the university tenant remains separate");
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        Check(query["response_type"] == "code" && query.ContainsKey("code_challenge"), "Authorization code flow uses PKCE");
        Check(query["scope"].ToString().Split(' ').Order().SequenceEqual(new[] { "email", "openid", "profile" }), "Only OIDC scopes requested");
        provider.Nonce = nonceOverride ?? query["nonce"].ToString();
        var callbackValues = new Dictionary<string, string> { ["state"] = corruptState ? "corrupted" : query["state"].ToString() };
        if (remoteError == null) callbackValues["code"] = "fixture-code";
        else
        {
            callbackValues["error"] = "access_denied";
            callbackValues["error_description"] = remoteError + ": Fixture-only Microsoft response";
        }
        var callbackQuery = await new FormUrlEncodedContent(callbackValues).ReadAsStringAsync();
        var response = await Send("/signin-microsoft?" + callbackQuery);
        if (response.Headers.Location?.OriginalString.Contains("MicrosoftCallback") == true)
            return await Send(response.Headers.Location.OriginalString);
        return response;
    }
    var first = await Login();
    Check(first.Headers.Location?.OriginalString == "/fixture/who", "First validated callback signs in and preserves local return URL");
    var user = await db.Users.SingleAsync();
    Check(user.PasswordHash == null && user.StudentId == null && user.EmailConfirmed, "New Microsoft user has no local password or inferred student ID");
    Check((await users.GetRolesAsync(user)).SequenceEqual(new[] { "Student" }), "Only Student role assigned");
    Check(await db.UserLogins.CountAsync() == 1 && (await db.UserLogins.SingleAsync()).ProviderKey == tenant + ":" + provider.ObjectId, "Identity stores stable tenant/object key");
    var who = await Send("/fixture/who");
    Check(await who.Content.ReadAsStringAsync() == user.Id, "Application cookie authenticates the new Identity user");
    await Login();
    Check(await db.Users.CountAsync() == 1 && await db.UserLogins.CountAsync() == 1, "Repeated Microsoft login reuses one account");
    who = await Send("/fixture/who");
    Check(await who.Content.ReadAsStringAsync() == user.Id, "Repeated login authenticates the same stable user ID");
    provider.Email = "renamed@zu.edu.jo";
    await Login();
    Check(await db.Users.CountAsync() == 1, "Changed email does not duplicate a stable Microsoft identity");
    var mail = scope.ServiceProvider.GetRequiredService<StudentAuthEmailService>();
    Check(!await mail.SendResetAsync(user) && await mail.FindStudentAsync(user.Email!) == null, "Microsoft-only user cannot acquire a local password through recovery");
    provider.Email = "fixture@zu.edu.jo";
    async Task Reject(string label)
    {
        var count = await db.Users.CountAsync();
        var response = await Login();
        Check(response.Headers.Location?.OriginalString is "/Account/MicrosoftLoginFailed" or "/Account/Login", label);
        Check((await Send("/fixture/who")).StatusCode == HttpStatusCode.Unauthorized && await db.Users.CountAsync() == count, label + ": no session or new user");
    }
    foreach (var email in new[] { "person@gmail.com", "person@edu.zu.jo", "person@sub.zu.edu.jo", "person@zu.edu.jo.evil.invalid", "Name <person@zu.edu.jo>", "" })
    {
        provider.Email = email; await Reject("Reject non-exact university email: " + email);
    }
    provider.Email = "fixture@zu.edu.jo";
    provider.AccountType = "1"; await Reject("Guest account rejected"); provider.AccountType = "0";
    provider.AccountType = ""; await Reject("Missing member claim fails closed"); provider.AccountType = "0";
    provider.Tenant = Guid.NewGuid().ToString(); await Reject("Wrong tenant rejected"); provider.Tenant = tenant;
    provider.Tenant = registrationTenant;
    provider.Issuer = $"https://login.microsoftonline.com/{registrationTenant}/v2.0";
    await Reject("App registration tenant cannot sign in even with university email");
    provider.Tenant = "9188040d-6c67-4c5b-b112-36a304b66dad";
    provider.Issuer = $"https://login.microsoftonline.com/{provider.Tenant}/v2.0";
    await Reject("Personal Microsoft account tenant rejected");
    provider.Tenant = tenant; provider.Issuer = issuer;
    provider.Audience = Guid.NewGuid().ToString(); await Reject("Wrong audience rejected by OIDC"); provider.Audience = clientId;
    provider.Issuer = "https://evil.invalid"; await Reject("Wrong issuer rejected by OIDC"); provider.Issuer = issuer;
    provider.Expired = true; await Reject("Expired signed ID token rejected by OIDC"); provider.Expired = false;
    provider.BadSignature = true; await Reject("Invalid signature rejected by OIDC"); provider.BadSignature = false;
    var nonceFailure = await Login(nonceOverride: "wrong-nonce");
    Check(nonceFailure.Headers.Location?.OriginalString == "/Account/MicrosoftLoginFailed", "Wrong nonce rejected by OIDC");
    var stateFailure = await Login(corruptState: true);
    Check(stateFailure.Headers.Location?.OriginalString == "/Account/MicrosoftLoginFailed", "Invalid state rejected by OIDC");
    foreach (var code in new[] { "AADSTS90094", "AADSTS65001", "AADSTS50105" })
    {
        var consentFailure = await Login(remoteError: code);
        Check(consentFailure.Headers.Location?.OriginalString == "/Account/MicrosoftConsentRequired", "Microsoft " + code + " routes to university-admin guidance");
        var notice = await Send(consentFailure.Headers.Location!.OriginalString);
        Check(notice.Headers.Location?.OriginalString == "/Account/Login"
            && (await (await Send(notice.Headers.Location.OriginalString)).Content.ReadAsStringAsync()).Contains("university administrator"),
            "Consent guidance appears on the login page without exposing provider details");
    }
    var ordinaryFailure = await Login(remoteError: "AADSTS70000");
    Check(ordinaryFailure.Headers.Location?.OriginalString == "/Account/MicrosoftLoginFailed", "Unrelated provider error keeps generic message");
    cookies = new CookieContainer();
    var direct = await Send("/Account/MicrosoftCallback");
    Check(direct.Headers.Location?.OriginalString == "/Account/Login", "Direct callback without protected external cookie denied");
    var csrf = await Send("/Account/MicrosoftLogin", new());
    Check(csrf.StatusCode == HttpStatusCode.BadRequest, "Login challenge requires antiforgery token");
    var local = new ApplicationUser { UserName = "local@zu.edu.jo", Email = "local@zu.edu.jo", StudentId = "202301183", FullName = "Local fixture", EmailConfirmed = true };
    Check((await users.CreateAsync(local, "FixturePass123!")).Succeeded, "Local password account fixture created");
    await users.AddToRoleAsync(local, "Student");
    provider.Email = local.Email;
    provider.ObjectId = Guid.NewGuid().ToString();
    await Reject("Email collision with local account is not linked");
    Check(await db.UserLogins.CountAsync() == 1 && await users.HasPasswordAsync(local), "Collision preserves local credentials and login records");
    provider.Email = "another@zu.edu.jo"; provider.ObjectId = Guid.NewGuid().ToString();
    var redirect = await Login(returnUrl: "https://evil.invalid");
    Check(redirect.Headers.Location?.OriginalString == "/", "External return URL cannot redirect off-site");
    await users.AddToRoleAsync(user, "Admin");
    provider.Email = "fixture@zu.edu.jo";
    provider.ObjectId = (await db.UserLogins.SingleAsync(x => x.UserId == user.Id)).ProviderKey.Split(':')[1];
    await Reject("Privileged account blocked from experimental Microsoft entry");
    await users.RemoveFromRoleAsync(user, "Admin");
    await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddHours(1));
    await Reject("Microsoft login respects Identity lockout");
    cookies = new CookieContainer();
    var oldLogin = await Send("/Account/Login", new()
    {
        ["__RequestVerificationToken"] = await AntiForgery(), ["Identifier"] = local.StudentId!, ["Password"] = "FixturePass123!", ["returnUrl"] = "/fixture/who"
    });
    Check(oldLogin.Headers.Location?.OriginalString == "/fixture/who" && await (await Send("/fixture/who")).Content.ReadAsStringAsync() == local.Id,
        "Existing password login still works through the actual HTTP controller");
    var raceOid = Guid.NewGuid().ToString();
    var racePrincipal = new ClaimsPrincipal(new ClaimsIdentity(new[]
    {
        new Claim("tid", tenant), new Claim("oid", raceOid), new Claim("iss", issuer),
        new Claim("acct", "0"), new Claim("email", "race@zu.edu.jo")
    }, "validated-fixture"));
    async Task<string?> ConcurrentProvision()
    {
        await using var raceScope = app.Services.CreateAsyncScope();
        try { return (await raceScope.ServiceProvider.GetRequiredService<MicrosoftUniversityAccounts>().ResolveAsync(racePrincipal, tenant + ":" + raceOid))?.Id; }
        catch (DbUpdateException) { return null; }
        catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number == 1205) { return null; }
        catch (InvalidOperationException e) when (e.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 }) { return null; }
    }
    var concurrent = await Task.WhenAll(ConcurrentProvision(), ConcurrentProvision());
    Check(concurrent.Any(x => x != null) && await db.Users.CountAsync(x => x.Email == "race@zu.edu.jo") == 1
        && await db.UserLogins.CountAsync(x => x.ProviderKey == tenant + ":" + raceOid) == 1,
        "Concurrent first logins create exactly one user and stable provider login");
    Check(await ConcurrentProvision() == concurrent.First(x => x != null), "Retry after concurrent first login resolves the winning account");
    await users.SetLockoutEndDateAsync(user, null);
    await users.SetTwoFactorEnabledAsync(user, true);
    await users.SetPhoneNumberAsync(user, "+962700000000");
    await users.ChangePhoneNumberAsync(user, user.PhoneNumber!, await users.GenerateChangePhoneNumberTokenAsync(user, user.PhoneNumber!));
    await Reject("Microsoft login cannot bypass existing two-factor authentication");
    var liveSettings = app.Services.GetRequiredService<MicrosoftUniversityOptions>();
    liveSettings.Enabled = false;
    var disabled = await Send("/Account/MicrosoftLogin", new() { ["__RequestVerificationToken"] = await AntiForgery() });
    Check(disabled.Headers.Location?.OriginalString == "/Account/Login", "Disabled Microsoft configuration preserves normal login without issuing a challenge");
    Check(!new MicrosoftUniversityOptions { Enabled = true }.IsReady, "Missing registration tenant, university tenant, application ID and secret fail closed");
    Console.WriteLine($"All {checks} isolated checks passed. Provider tokens are simulated; live Microsoft sign-in remains unverified.");
}
finally
{
    await app.StopAsync();
    await db.Database.EnsureDeletedAsync();
}

sealed class NoEmail : IEmailSender
{
    public Task<bool> SendAsync(string recipient, string subject, string htmlBody, string plainTextBody, CancellationToken token = default)
        => throw new InvalidOperationException("No email should be sent by the Microsoft fixture.");
}

sealed class TokenEndpoint(SecurityKey key, string issuer, string audience, string tenant) : HttpMessageHandler
{
    public string Nonce = "", Email = "fixture@zu.edu.jo", AccountType = "0", ObjectId = Guid.NewGuid().ToString();
    public string Tenant = tenant, Audience = audience, Issuer = issuer;
    public bool Expired, BadSignature;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri?.AbsoluteUri != "https://fixture.invalid/token") throw new InvalidOperationException("Unexpected fixture network request");
        var claims = new List<Claim> { new("sub", "fixture-subject"), new("oid", ObjectId), new("tid", Tenant), new("name", "Fixture member"), new("nonce", Nonce), new("roles", "Admin"),
            new("iat", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64) };
        if (Email != "") claims.Add(new("email", Email));
        if (AccountType != "") claims.Add(new("acct", AccountType));
        using var otherRsa = RSA.Create(2048);
        var signingKey = BadSignature ? new RsaSecurityKey(otherRsa) { KeyId = key.KeyId } : key;
        var jwt = new JwtSecurityToken(Issuer, Audience, claims,
            DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddMinutes(Expired ? -60 : 10), new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { access_token = "fixture-only", token_type = "Bearer", expires_in = 600, id_token = new JwtSecurityTokenHandler().WriteToken(jwt) }), System.Text.Encoding.UTF8, "application/json")
        });
    }
}
