using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.Services.Email;
using UniSphere.ViewModels.Account;

internal static class EmailAuthChecks
{
    public static async Task RunAsync(bool local = false, bool skipMigrations = false)
    {
        if (!local || skipMigrations) throw new InvalidOperationException("Use --email-auth-local: checks require a fresh disposable database with the complete migration chain.");
        var count = 0;
        void Check(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); Console.WriteLine("PASS: " + name); count++; }
        var connection = @"Server=(localdb)\MSSQLLocalDB;Database=UniSphereOtpChecks_" + Guid.NewGuid().ToString("N") + ";Trusted_Connection=True;TrustServerCertificate=True";
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        if (skipMigrations)
        {
            if (!await db.Database.CanConnectAsync() ||
                await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('AspNetUsers', 'AspNetRoles', 'EmailOtpChallenges')").SingleAsync() != 3)
                throw new InvalidOperationException("The existing OTP test database is unavailable or lacks required OTP tables.");
        }
        else await db.Database.MigrateAsync(); // Unique disposable database; validates the complete migration chain.
        var collection = new ServiceCollection().AddLogging().AddUniSphereLocalization();
        collection.AddControllersWithViews(); collection.AddSingleton(db);
        collection.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        collection.AddIdentity<ApplicationUser, IdentityRole>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 6; o.Password.RequireNonAlphanumeric = false; o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromHours(1); o.Lockout.AllowedForNewUsers = true; })
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders().AddSignInManager<StudentSignInManager>()
            .AddTokenProvider<StudentResetTokenProvider>("StudentPasswordReset");
        collection.Configure<IdentityOptions>(o => o.Tokens.PasswordResetTokenProvider = "StudentPasswordReset");
        using var services = collection.BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Student", "Admin", "SuperAdmin", "CampusAdmin", "LostFoundAdmin" })
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));
        var signIn = services.GetRequiredService<SignInManager<ApplicationUser>>();
        var sender = new RecordingEmailSender();
        var mail = StudentAuthTestSupport.Email(users, services, sender);
        using var cooldown = new StudentEmailCooldown();
        AccountController Controller() => new(users, signIn, mail, cooldown) {
            ControllerContext = new() { HttpContext = http, RouteData = new Microsoft.AspNetCore.Routing.RouteData(), ActionDescriptor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor() },
            TempData = new TempDataDictionary(http, services.GetRequiredService<ITempDataProvider>()) };
        bool Error(AccountController c, string value) => c.ModelState.Values.SelectMany(v => v.Errors).Any(e => e.ErrorMessage == value);
        string Code() => Regex.Match(sender.Messages[^1].Plain, @"(?m)^\d{6}$").Value;
        var id = "91" + DateTime.UtcNow.Ticks;
        var address = "otp-" + id + "@example.invalid";
        const string password = "InitialPass123!", changed = "ChangedPass456!";
        var fixtureIds = new List<string>();
        async Task<EmailOtpChallenge> Challenge(EmailOtpPurpose purpose) => await db.EmailOtpChallenges.SingleAsync(x => x.UserId == fixtureIds[0] && x.Purpose == purpose);
        async Task Age(EmailOtpPurpose purpose) { var challenge = await Challenge(purpose); challenge.CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2); await db.SaveChangesAsync(); }
        try
        {
            var registration = Controller();
            Check(await registration.Register(new() { StudentId = id, Email = address, FullName = "OTP fixture", Password = password, ConfirmPassword = password }) is RedirectToActionResult { ActionName: "VerifyEmail" }, "Registration redirects to OTP verification");
            var student = (await users.FindByEmailAsync(address))!; fixtureIds.Add(student.Id);
            Check(student.StudentId == id && student.Email == address && student.UserName == address && student.NormalizedEmail == users.NormalizeEmail(address), "Independent numeric StudentId and entered Identity email stored without generated suffix");
            Check(!student.EmailConfirmed && (await users.GetRolesAsync(student)).SequenceEqual(new[] { "Student" }) && !http.Response.Headers.ContainsKey("Set-Cookie"), "Registration creates signed-out unverified Student only");
            Check(sender.Messages.Count == 1 && sender.Messages[0].Recipient == address, "IEmailSender receives the stored email");
            Check(sender.Messages[0].Subject == "UniSphere Verification Code" && !sender.Messages[0].Plain.Contains("http") && !sender.Messages[0].Html.Contains("href="), "Verification email uses a simple subject and no links");
            var first = Code(); var challenge = await Challenge(EmailOtpPurpose.EmailVerification);
            Check(Regex.IsMatch(first, @"\A[0-9]{6}\z") && challenge.CodeHash != first && challenge.CodeHash.Length > 60, "CSPRNG code has six digits and is stored only as a salted password hash");
            Check(challenge.ExpiresAtUtc - challenge.CreatedAtUtc == TimeSpan.FromMinutes(10), "OTP expires after ten minutes");
            Check(!sender.Messages[0].Html.Contains("href=") && !sender.Messages[0].Plain.Contains("http") && !sender.Messages[0].Plain.Contains("trycloudflare") && !sender.Messages[0].Plain.Contains("localhost"), "No public callback URL or PublicBaseUrl is required");
            var duplicateId = Controller();
            Check(await duplicateId.Register(new() { StudentId = id, Email = "other-" + address, FullName = "Duplicate", Password = password, ConfirmPassword = password }) is ViewResult && Error(duplicateId, "An account already exists for this Student ID, but it has not been verified yet."), "Duplicate StudentId with different email is blocked");
            var wrongDuplicate = Controller();
            Check(await wrongDuplicate.Register(new() { StudentId = id, Email = "different-" + address, FullName = "Duplicate", Password = "Wrong123!", ConfirmPassword = "Wrong123!" }) is ViewResult && Error(wrongDuplicate, "A student account with this Student ID already exists.") && wrongDuplicate.ViewData["VerificationIdentifier"] == null, "Duplicate registration does not reveal verification state for a wrong password");
            var duplicateEmail = Controller();
            Check(await duplicateEmail.Register(new() { StudentId = id + "1", Email = address.ToUpperInvariant(), FullName = "Duplicate", Password = password, ConfirmPassword = password }) is ViewResult && Error(duplicateEmail, "An account with this email already exists."), "Duplicate email blocked using Identity normalization");
            Check((string?)duplicateEmail.ViewData["VerificationIdentifier"] == address, "Existing unverified email with correct password offers activation for the existing account");
            var badId = Controller();
            Check(await badId.Register(new() { StudentId = "abc", Email = address, FullName = "Invalid", Password = password, ConfirmPassword = password }) is ViewResult && !badId.ModelState.IsValid, "Nonnumeric StudentId is rejected");
            var blocked = Controller();
            Check(await blocked.Login(new() { Identifier = id, Password = password }, "/") is ViewResult && Error(blocked, "Your account has not been verified yet.") && (string?)blocked.ViewData["VerificationIdentifier"] == id, "Correct-password unverified Student gets code recovery by StudentId");
            var wrong = Controller();
            Check(await wrong.Login(new() { Identifier = id, Password = "Wrong123!" }, "/") is ViewResult && Error(wrong, "Invalid login attempt.") && wrong.ViewData["VerificationIdentifier"] == null, "Wrong password reveals no verification state");
            var pendingFailures = await users.GetAccessFailedCountAsync(student);
            Check(await Controller().Login(new() { Identifier = id, Password = password }, "/") is ViewResult && await users.GetAccessFailedCountAsync(student) == pendingFailures, "Correct password on unverified Student does not increment failures");
            var missing = Controller();
            Check(await missing.Login(new() { Identifier = "000000000000", Password = password }, "/") is ViewResult && Error(missing, "Invalid login attempt."), "Unknown identifier gets the same generic login message");
            await users.SetLockoutEndDateAsync(student, DateTimeOffset.UtcNow.AddMinutes(2));
            var locked = Controller();
            Check(await locked.Login(new() { Identifier = address, Password = password }, "/") is ViewResult && Error(locked, "Your account has been temporarily locked for 1 hour because of repeated failed login attempts. You can use Forgot Password if needed."), "Locked account remains denied without verification disclosure");
            await users.SetLockoutEndDateAsync(student, null);
            Check(!await mail.VerifyEmailAsync(address, first == "000000" ? "111111" : "000000"), "Wrong verification code rejected");
            challenge = await Challenge(EmailOtpPurpose.EmailVerification);
            Check(challenge.FailedAttemptCount == 1, "Failed OTP attempt persisted");
            challenge.ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
            Check(!await mail.VerifyEmailAsync(address, first), "Expired verification code rejected");
            await Age(EmailOtpPurpose.EmailVerification); await mail.SendConfirmationAsync(student); var second = Code();
            Check((await Challenge(EmailOtpPurpose.EmailVerification)).FailedAttemptCount == 0 && sender.Messages.Count == 2, "Resend replaces old challenge and resets attempt count");
            Check(!await mail.VerifyEmailAsync(address, first), "Previous verification code invalidated on resend");
            var wrongCode = second == "000000" ? "111111" : "000000";
            for (var i = (await Challenge(EmailOtpPurpose.EmailVerification)).FailedAttemptCount; i < 5; i++) await mail.VerifyEmailAsync(address, wrongCode);
            Check(!await mail.VerifyEmailAsync(address, second) && (await Challenge(EmailOtpPurpose.EmailVerification)).UsedAtUtc != null, "Five wrong attempts invalidate even the correct code");
            await Age(EmailOtpPurpose.EmailVerification);
            var sends = sender.Messages.Count;
            Check(await Controller().ResendVerification(new StudentEmailViewModel { Identifier = id }) is RedirectToActionResult { ActionName: "VerifyEmail" } && sender.Messages.Count == sends + 1, "Resend by StudentId reuses email service");
            await Controller().ResendVerification(new StudentEmailViewModel { Identifier = address });
            Check(sender.Messages.Count == sends + 1, "Cooldown cannot be bypassed by switching from StudentId to email");
            var valid = Code();
            Check(await Controller().VerifyEmail(new() { Identifier = id, Code = valid }) is RedirectToActionResult { ActionName: "Index", ControllerName: "Home" } && student.EmailConfirmed && http.Response.Headers.ContainsKey("Set-Cookie"), "Correct OTP confirms email once, signs Student in and opens Home");
            Check(!await mail.VerifyEmailAsync(address, valid), "Used verification code cannot be replayed");
            Check(await Controller().Login(new() { Identifier = id, Password = password }, "/") is LocalRedirectResult && await Controller().Login(new() { Identifier = address.ToUpperInvariant(), Password = password }, "/") is LocalRedirectResult, "Verified Student signs in by StudentId or normalized email");
            Check(await users.GetAccessFailedCountAsync(student) == 0, "Successful login resets previous failed access count");
            var badPassword = "DefinitelyWrong123!";
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                var login = Controller();
                var expected = attempt switch {
                    3 => "Incorrect password. You have 2 attempts remaining before your account is temporarily locked.",
                    4 => "Incorrect password. You have 1 attempt remaining before your account is temporarily locked.",
                    5 => "Your account has been temporarily locked for 1 hour because of repeated failed login attempts. You can use Forgot Password if needed.",
                    _ => "Invalid login attempt." };
                Check(await login.Login(new() { Identifier = id, Password = badPassword }, "/") is ViewResult && Error(login, expected), "Student failed password attempt " + attempt + " shows expected message");
            }
            var lockoutEnd = await users.GetLockoutEndDateAsync(student);
            Check(lockoutEnd != null && lockoutEnd.Value - DateTimeOffset.UtcNow > TimeSpan.FromMinutes(59) && lockoutEnd.Value - DateTimeOffset.UtcNow <= TimeSpan.FromHours(1), "Fifth failure locks student for one hour");
            var duringLockout = Controller();
            Check(await duringLockout.Login(new() { Identifier = id, Password = password }, "/") is ViewResult && Error(duringLockout, "Your account has been temporarily locked for 1 hour because of repeated failed login attempts. You can use Forgot Password if needed."), "Correct password is denied during lockout");
            await users.SetLockoutEndDateAsync(student, DateTimeOffset.UtcNow.AddSeconds(-1));
            Check(await Controller().Login(new() { Identifier = id, Password = password }, "/") is LocalRedirectResult && await users.GetAccessFailedCountAsync(student) == 0, "Correct password succeeds after lockout and resets failures");
            var verifiedDuplicate = Controller();
            Check(await verifiedDuplicate.Register(new() { StudentId = id, Email = address, FullName = "Duplicate", Password = password, ConfirmPassword = password }) is ViewResult && Error(verifiedDuplicate, "A student account with this Student ID already exists."), "Verified duplicate keeps standard message");
            // Independent request window; database cooldown remains enforced across service instances.
            using var recoveryCooldown = new StudentEmailCooldown();
            AccountController Recovery() => new(users, signIn, mail, recoveryCooldown) { ControllerContext = Controller().ControllerContext, TempData = Controller().TempData };
            var recovery = Recovery();
            Check(await recovery.ForgotPassword(new() { Identifier = id }) is RedirectToActionResult { ActionName: "VerifyResetCode" } && sender.Messages[^1].Recipient == address, "StudentId recovery sends reset OTP to stored email");
            var reset = Code();
            var localizedId = new string(id.Select(c => (char)('\u0660' + c - '0')).ToArray());
            var persianId = new string(id.Select(c => (char)('\u06f0' + c - '0')).ToArray());
            var resetSendCount = sender.Messages.Count;
            Check(await recovery.ForgotPassword(new() { Identifier = localizedId }) is RedirectToActionResult { ActionName: "VerifyResetCode" } &&
                sender.Messages.Count == resetSendCount, "Arabic-digit student ID shares the same reset cooldown");
            Check(await recovery.ForgotPassword(new() { Identifier = address.ToUpperInvariant() }) is RedirectToActionResult { ActionName: "VerifyResetCode" } &&
                sender.Messages.Count == resetSendCount, "Email case cannot bypass the student reset cooldown");
            foreach (var mobileId in new[] { localizedId, persianId })
            {
                await Age(EmailOtpPurpose.PasswordReset);
                using var mobileCooldown = new StudentEmailCooldown();
                var mobileRecovery = new AccountController(users, signIn, mail, mobileCooldown) { ControllerContext = Controller().ControllerContext, TempData = Controller().TempData };
                Check(await mobileRecovery.ForgotPassword(new() { Identifier = " " + mobileId + " " }) is RedirectToActionResult { ActionName: "VerifyResetCode" } &&
                    sender.Messages.Count == ++resetSendCount && sender.Messages[^1].Recipient == address,
                    "Mobile-localized student ID sends to the same stored email");
                reset = Code();
            }
            Check(sender.Messages[^1].Subject == "UniSphere Password Reset Code" && !sender.Messages[^1].Plain.Contains("http") && !sender.Messages[^1].Html.Contains("href="), "Reset email contains the OTP without links");
            var unknown = Recovery();
            Check(await unknown.ForgotPassword(new() { Identifier = "unknown@example.invalid" }) is RedirectToActionResult { ActionName: "VerifyResetCode" }, "Unknown account has same neutral recovery redirect");
            Check(await mail.VerifyResetCodeAsync(address, reset == "000000" ? "111111" : "000000") == null, "Wrong reset OTP rejected");
            var resetChallenge = await Challenge(EmailOtpPurpose.PasswordReset);
            resetChallenge.ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
            Check(await mail.VerifyResetCodeAsync(address, reset) == null, "Expired reset OTP rejected");
            await Age(EmailOtpPurpose.PasswordReset); await mail.SendResetAsync(student); var reset2 = Code();
            Check(await mail.VerifyResetCodeAsync(address, reset) == null, "Resend invalidates previous reset code");
            var grant = await mail.VerifyResetCodeAsync(address, reset2);
            Check(grant is { Length: 64 } && await mail.VerifyResetCodeAsync(address, reset2) == null, "Reset OTP consumed once for a high-entropy reset grant");
            Check((await Challenge(EmailOtpPurpose.PasswordReset)).ResetGrantHash != grant, "Reset grant stored hashed");
            Check(!(await mail.ResetPasswordAsync(address, new string('0',64), changed)).Succeeded, "Forged reset grant rejected");
            Check(!(await mail.ResetPasswordAsync(address, grant!, "weak")).Succeeded && await users.CheckPasswordAsync(student, password), "Identity password validators preserved");
            await users.AccessFailedAsync(student);
            await users.SetLockoutEndDateAsync(student, DateTimeOffset.UtcNow.AddMinutes(2));
            Check((await mail.ResetPasswordAsync(address, grant!, changed)).Succeeded && !await users.CheckPasswordAsync(student, password) && await users.CheckPasswordAsync(student, changed), "Identity reset changes password safely");
            Check(await users.GetAccessFailedCountAsync(student) == 0 && !await users.IsLockedOutAsync(student), "Password reset clears failed attempts and student lockout");
            Check(!(await mail.ResetPasswordAsync(address, grant!, "Another123!")).Succeeded, "Reset grant cannot be reused");
            await Age(EmailOtpPurpose.PasswordReset);
            using var emailRecoveryCooldown = new StudentEmailCooldown();
            var emailRecovery = new AccountController(users, signIn, mail, emailRecoveryCooldown) { ControllerContext = Controller().ControllerContext, TempData = Controller().TempData };
            Check(await emailRecovery.ForgotPassword(new() { Identifier = " " + address.ToUpperInvariant() + " " }) is RedirectToActionResult { ActionName: "VerifyResetCode" } && sender.Messages[^1].Recipient == address, "Trimmed mixed-case email recovery uses the stored address");
            var culture = CultureInfo.CurrentUICulture;
            try {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
                await Age(EmailOtpPurpose.PasswordReset); await mail.SendResetAsync(student);
                Check(sender.Messages[^1].Subject == "UniSphere Password Reset Code" && sender.Messages[^1].Html.Contains("dir=\"rtl\"") && sender.Messages[^1].Plain.Any(c => c >= '\u0600' && c <= '\u06ff') && !sender.Messages[^1].Html.Contains("href="), "Arabic OTP body is localized RTL with no callback links");
            } finally { CultureInfo.CurrentUICulture = culture; }
            foreach (var role in new[] { "Admin", "SuperAdmin", "CampusAdmin", "LostFoundAdmin" }) {
                var staff = new ApplicationUser { UserName = role == "Admin" ? "admin@zu.edu.jo" : role.ToLowerInvariant() + "-" + id + "@example.invalid", Email = role == "Admin" ? "admin@zu.edu.jo" : role.ToLowerInvariant() + "-" + id + "@example.invalid", FullName = "OTP staff fixture" };
                Check((await users.CreateAsync(staff, password)).Succeeded, role + " fixture created"); fixtureIds.Add(staff.Id); await users.AddToRoleAsync(staff, role);
                Check(await Controller().Login(new() { Identifier = staff.Email!, Password = password }, "/") is LocalRedirectResult && staff.StudentId == null && await signIn.CanSignInAsync(staff), role + " login is exempt from Student OTP and StudentId");
                await users.SetLockoutEnabledAsync(staff, false); // Legacy staff row.
                for (var attempt = 1; attempt <= 5; attempt++)
                {
                    await Controller().Login(new() { Identifier = staff.Email!, Password = "Wrong123!" }, "/");
                    Check(attempt == 5 ? await users.IsLockedOutAsync(staff) : await users.GetAccessFailedCountAsync(staff) == attempt,
                        role + " failed password counted once at attempt " + attempt);
                }
                Check(await Controller().Login(new() { Identifier = staff.Email!, Password = password }, "/") is ViewResult,
                    role + " correct password is denied during lockout");
                await users.SetLockoutEndDateAsync(staff, null);
                await users.ResetAccessFailedCountAsync(staff);
                await users.AddToRoleAsync(staff, "Student");
                Check(await signIn.CanSignInAsync(staff) && !await mail.SendConfirmationAsync(staff), role + " mixed-role compatibility preserved");
            }
            Check(StudentEmail.StudentNumber(student) == id, "Lost and Found uses separate StudentId for real-email students");
            // Verify persisted challenges using a new context/provider, as after an application restart.
            await Age(EmailOtpPurpose.PasswordReset); await mail.SendResetAsync(student); var durableCode = Code(); string? durableGrant = null;
            await using (var restartedDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options)) {
                var restartedServices = new ServiceCollection().AddLogging().AddUniSphereLocalization();
                restartedServices.AddSingleton(restartedDb);
                restartedServices.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
                restartedServices.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
                using var restartedProvider = restartedServices.BuildServiceProvider();
                var restartedMail = StudentAuthTestSupport.Email(restartedProvider.GetRequiredService<UserManager<ApplicationUser>>(), restartedProvider, sender);
                durableGrant = await restartedMail.VerifyResetCodeAsync(address, durableCode);
                Check(durableGrant != null, "Hashed OTP survives service/context restart without a public URL");
            }
            db.ChangeTracker.Clear(); student = (await users.FindByEmailAsync(address))!;
            var expiredGrant = await Challenge(EmailOtpPurpose.PasswordReset);
            expiredGrant.ResetGrantExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
            Check(!(await mail.ResetPasswordAsync(address, durableGrant!, changed)).Succeeded, "Expired reset grant rejected");
            await Age(EmailOtpPurpose.PasswordReset); await mail.SendResetAsync(student); var protectedReset = Code();
            for (var i = 0; i < 5; i++) await mail.VerifyResetCodeAsync(address, protectedReset == "000000" ? "111111" : "000000");
            Check(await mail.VerifyResetCodeAsync(address, protectedReset) == null, "Reset OTP invalidated after five wrong attempts");
            // Exercise controller transition from OTP to protected server-carried reset grant.
            await Age(EmailOtpPurpose.PasswordReset); await mail.SendResetAsync(student);
            var otpController = Controller();
            Check(await otpController.VerifyResetCode(new() { Identifier = id, Code = Code() }) is RedirectToActionResult { ActionName: "ResetPassword" } && otpController.TempData["ResetGrant"] is string, "Verified reset OTP yields protected TempData grant without URL tokens");
            var resetForm = (ResetPasswordViewModel)((ViewResult)otpController.ResetPassword()).Model!;
            resetForm.Password = "FinalPassword789!"; resetForm.ConfirmPassword = resetForm.Password;
            Check(await Controller().ResetPassword(resetForm) is RedirectToActionResult { ActionName: "PasswordResetComplete" }, "Reset controller uses the consumed OTP grant and Identity safely");
            var auth = services.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
            var policyProvider = services.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider>();
            var factory = services.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
            var admin = (await users.FindByEmailAsync("admin@zu.edu.jo"))!;
            await users.AddToRoleAsync(admin, "SuperAdmin");
            foreach (var controllerType in typeof(AccountController).Assembly.GetTypes().Where(t => typeof(Controller).IsAssignableFrom(t))) {
                foreach (var method in controllerType.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)) {
                    var attributes = controllerType.GetCustomAttributes(true).OfType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Concat(method.GetCustomAttributes(true).OfType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()).ToArray();
                    if (!attributes.Any(a => a.Roles?.Contains("Admin", StringComparison.Ordinal) == true) || attributes.Any(a => a.Roles?.Contains("Student", StringComparison.Ordinal) == true)) continue;
                    var policy = (await Microsoft.AspNetCore.Authorization.AuthorizationPolicy.CombineAsync(policyProvider, attributes))!;
                    Check((await auth.AuthorizeAsync(await factory.CreateAsync(admin), null, policy.Requirements)).Succeeded && !(await auth.AuthorizeAsync(await factory.CreateAsync(student), null, policy.Requirements)).Succeeded, "Admin/SuperAdmin allowed and Student denied: " + controllerType.Name + "." + method.Name);
                }
            }
            var unverifiedRecovery = new ApplicationUser { UserName = "pending-" + id + "@example.invalid", Email = "pending-" + id + "@example.invalid", FullName = "Pending recovery fixture", StudentId = id + "2" };
            Check((await users.CreateAsync(unverifiedRecovery, password)).Succeeded, "Unverified recovery fixture created"); fixtureIds.Add(unverifiedRecovery.Id); await users.AddToRoleAsync(unverifiedRecovery, "Student");
            Check(await mail.SendResetAsync(unverifiedRecovery), "Existing unverified Student can recover password using stored email");
            var pendingGrant = await mail.VerifyResetCodeAsync(unverifiedRecovery.Email, Code());
            Check(pendingGrant != null && (await mail.ResetPasswordAsync(unverifiedRecovery.Email, pendingGrant!, changed)).Succeeded && !unverifiedRecovery.EmailConfirmed && !await signIn.CanSignInAsync(unverifiedRecovery), "Password recovery does not implicitly confirm or authenticate an unverified Student");
            await EmailChangeChecks.RunAsync(Controller, users, db, http, Check);
            var failedAddress = "failed-" + id + "@example.invalid";
            sender.Succeed = false;
            var failedRegistration = Controller();
            Check(await failedRegistration.Register(new() { StudentId = id + "3", Email = failedAddress, FullName = "Delivery fixture", Password = password, ConfirmPassword = password }) is RedirectToActionResult { ActionName: "VerifyEmail" }, "Registration preserves OTP recovery when sending fails");
            fixtureIds.Add((await users.FindByEmailAsync(failedAddress))!.Id);
            failedRegistration.VerifyEmail();
            Check(failedRegistration.ViewData["VerificationDeliveryFailed"] == null, "Registration OTP page does not disclose transport state");
            sender.Succeed = true;
            var twoFactorStudent = new ApplicationUser { UserName = "twofactor-" + id + "@example.invalid", Email = "twofactor-" + id + "@example.invalid", FullName = "Two factor fixture", StudentId = id + "4" };
            await users.CreateAsync(twoFactorStudent, password); fixtureIds.Add(twoFactorStudent.Id); await users.AddToRoleAsync(twoFactorStudent, "Student");
            await users.SetTwoFactorEnabledAsync(twoFactorStudent, true);
            await mail.SendConfirmationAsync(twoFactorStudent);
            http.Response.Headers.Remove("Set-Cookie");
            Check(await Controller().VerifyEmail(new() { Identifier = twoFactorStudent.Email, Code = Code() }) is RedirectToActionResult { ActionName: "Login" } && !http.Response.Headers.ContainsKey("Set-Cookie"), "OTP auto-login does not bypass existing two-factor settings");
            foreach (var method in typeof(AccountController).GetMethods().Where(m => m.GetCustomAttributes(typeof(HttpPostAttribute), true).Any()))
                Check(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).Any(), method.Name + " preserves antiforgery");
            foreach (var action in new[] { "Register", "ResendVerification", "ForgotPassword", "VerifyEmail", "VerifyResetCode", "ResetPassword" })
                Check(typeof(AccountController).GetMethods().Single(m => m.Name == action && m.GetCustomAttributes(typeof(HttpPostAttribute),true).Any()).GetCustomAttributes(typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute),true).Any(), action + " preserves rate limiting");
            await AuditAuthChecks.RunAsync(db, services, Controller, Check);
            await OtpRegressionChecks.RunAsync(db, services, Check);
            // Real disposable-database OTP verification with the enhanced response contract.
            var animatedAddress = "animated-" + address;
            var animatedUser = new ApplicationUser { UserName = animatedAddress, Email = animatedAddress, StudentId = "8" + id, FullName = "Animated OTP fixture", LockoutEnabled = true };
            Check((await users.CreateAsync(animatedUser, password)).Succeeded && (await users.AddToRoleAsync(animatedUser, "Student")).Succeeded, "Enhanced OTP fixture created");
            await mail.SendConfirmationAsync(animatedUser);
            var animatedCode = Code();
            http.Request.Headers["X-UniSphere-Otp"] = "1";
            try
            {
                var animated = Controller(); animated.Url = new OtpFixtureUrlHelper(animated.ControllerContext);
                var accepted = await animated.VerifyEmail(new() { Identifier = animatedUser.StudentId!, Code = animatedCode });
                var acceptedJson = System.Text.Json.JsonSerializer.Serialize((accepted as JsonResult)?.Value);
                Check(accepted is JsonResult && acceptedJson.Contains("\"verified\":true") && acceptedJson.Contains("/Home/Index") && animatedUser.EmailConfirmed, "Enhanced success is returned only after real email OTP verification");
                var replay = await Controller().VerifyEmail(new() { Identifier = animatedUser.StudentId!, Code = animatedCode });
                Check(replay is JsonResult && System.Text.Json.JsonSerializer.Serialize(((JsonResult)replay).Value).Contains("\"verified\":false"), "Consumed OTP returns enhanced failure, never success");
                await mail.SendResetAsync(animatedUser);
                var resetController = Controller(); resetController.Url = new OtpFixtureUrlHelper(resetController.ControllerContext);
                var resetAccepted = await resetController.VerifyResetCode(new() { Identifier = animatedUser.StudentId!, Code = Code() });
                var resetJson = System.Text.Json.JsonSerializer.Serialize((resetAccepted as JsonResult)?.Value);
                Check(resetAccepted is JsonResult && resetJson.Contains("\"verified\":true") && resetJson.Contains("/Account/ResetPassword"), "Enhanced reset success follows real reset OTP verification");
                Check(resetController.TempData.Peek("ResetGrant") is string && !resetJson.Contains("ResetGrant") && resetController.TempData.Peek("ResetIdentifier") as string == animatedUser.StudentId, "Reset grant stays in TempData until navigation and is absent from JSON");
                var invalid = Controller(); invalid.ModelState.AddModelError("Code", "Enter the 6-digit code.");
                Check(await invalid.VerifyResetCode(new()) is JsonResult invalidJson && System.Text.Json.JsonSerializer.Serialize(invalidJson.Value).Contains("\"verified\":false"), "Enhanced model validation returns original errors without success");
            }
            finally { http.Request.Headers.Remove("X-UniSphere-Otp"); }
            await CheckSenderAsync(Check);
            Console.WriteLine($"All {count} OTP/email/auth checks passed. No real email sent. Disposable test database removed on exit.");
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Database.EnsureDeletedAsync();
        }
    }
    public static async Task CheckMigrationAsync()
    {
        var database = "UniSphereOtpMigrationChecks_" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True").Options);
        var migrator = Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db);
        await migrator.MigrateAsync("20261008113542_MakeCampusEntranceNameOptional");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO AspNetRoles (Id,Name,NormalizedName) VALUES ('student-role','Student','STUDENT'),('admin-role','Admin','ADMIN');
            INSERT INTO AspNetUsers (Id,UserName,NormalizedUserName,Email,NormalizedEmail,FullName,EmailConfirmed,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount)
            VALUES ('legacy-single','7654321@zu.edu.jo','7654321@ZU.EDU.JO','7654321@zu.edu.jo','7654321@ZU.EDU.JO','Legacy fixture',0,0,0,0,0),
                   ('legacy-collision1','7654322@zu.edu.jo','7654322@ZU.EDU.JO','7654322@zu.edu.jo','7654322@ZU.EDU.JO','Collision fixture',0,0,0,0,0),
                   ('legacy-collision2','7654322@edu.zu.jo','7654322@EDU.ZU.JO','7654322@edu.zu.jo','7654322@EDU.ZU.JO','Collision fixture',0,0,0,0,0),
                   ('main-admin','admin@zu.edu.jo','ADMIN@ZU.EDU.JO','admin@zu.edu.jo','ADMIN@ZU.EDU.JO','Admin fixture',1,0,0,0,0),
                   ('numeric-staff','7654323@zu.edu.jo','7654323@ZU.EDU.JO','7654323@zu.edu.jo','7654323@ZU.EDU.JO','Staff fixture',0,0,0,0,0),
                   ('real-email','person@example.com','PERSON@EXAMPLE.COM','person@example.com','PERSON@EXAMPLE.COM','Real email fixture',0,0,0,0,0);
            INSERT INTO AspNetUserRoles (UserId,RoleId) VALUES ('legacy-single','student-role'),('legacy-collision1','student-role'),('legacy-collision2','student-role'),('main-admin','admin-role'),('numeric-staff','admin-role'),('real-email','student-role');
            """);
        await migrator.MigrateAsync();
        var all = await db.Users.ToListAsync();
        void Check(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); Console.WriteLine("PASS: " + name); }
        Check(all.Single(x => x.Id == "legacy-single").StudentId == "7654321", "Migration safely extracts unique legacy StudentId");
        Check(all.Where(x => x.Id.StartsWith("legacy-collision")).All(x => x.StudentId == null), "Ambiguous legacy IDs left intact for review");
        Check(all.Single(x => x.Id == "main-admin").StudentId == null && all.Single(x => x.Id == "main-admin").Email == "admin@zu.edu.jo", "Main Admin account remains unchanged");
        Check(all.Single(x => x.Id == "numeric-staff").StudentId == null && all.Single(x => x.Id == "real-email").Email == "person@example.com", "Staff and real email identities preserved");
        Check(all.Count == 6 && !await db.EmailOtpChallenges.AnyAsync(), "Migration deletes no users and creates the empty challenge table");
        Check(!(await db.Database.GetPendingMigrationsAsync()).Any(), "All migrations applied successfully in isolated database");
        Console.WriteLine("Six migration checks passed. Retained isolated fixture database: " + database);
    }
    public static async Task CheckSenderAsync(Action<bool, string> check)
    {
        var logs = new SafeLogger<SmtpEmailSender>();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["Email:Provider"] = "GmailSmtp", ["Email:FromAddress"] = "unisphere.project1@gmail.com",
            ["Email:FromName"] = "UniSphere", ["Smtp:Host"] = "smtp.gmail.com", ["Smtp:Port"] = "465",
            ["Smtp:Username"] = "unisphere.project1@gmail.com", ["Smtp:Password"] = "FAKE_TEST_PASSWORD",
            ["Smtp:EnableSsl"] = "true" }).Build();
        var services = new ServiceCollection().AddLogging();
        services.Configure<EmailOptions>(config.GetSection("Email"));
        services.Configure<SmtpOptions>(config.GetSection("Smtp"));
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        check(scope.ServiceProvider.GetRequiredService<IEmailSender>() is SmtpEmailSender, "Configured email provider resolves SMTP implementation");
        check(!typeof(IEmailSender).Assembly.GetTypes().Any(t => t.Name.Contains("SendGrid")), "No legacy provider implementation remains active");
        var email = provider.GetRequiredService<IOptions<EmailOptions>>();
        var smtp = provider.GetRequiredService<IOptions<SmtpOptions>>();
        var sender = new InterceptedSmtpSender(email, smtp, logs);
        check(await sender.SendAsync("123@zu.edu.jo", "\u062a\u062d\u0642\u0642", "<p>\u0645\u0631\u062d\u0628\u0627</p>", "\u0645\u0631\u062d\u0628\u0627"), "GmailSmtp provider configuration recognized");
        check(sender.ValidMessage, "SMTP preserves sender, canonical recipient, UTF-8 subject and both MIME alternatives");
        sender.Throw = true;
        check(!await sender.SendAsync("123@zu.edu.jo", "Test", "SensitiveTestValue", "SensitiveTestValue"), "SMTP exception returns safe failure");
        sender.Throw = false;
        async Task Invalid(string name, Action change, Action restore)
        {
            var calls = sender.Calls; change();
            check(!await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test") && sender.Calls == calls, name);
            restore();
        }
        await Invalid("Missing password fails before transport", () => smtp.Value.Password = "", () => smtp.Value.Password = "FAKE_TEST_PASSWORD");
        await Invalid("Missing host fails before transport", () => smtp.Value.Host = "", () => smtp.Value.Host = "smtp.gmail.com");
        await Invalid("Missing username fails before transport", () => smtp.Value.Username = "", () => smtp.Value.Username = "unisphere.project1@gmail.com");
        await Invalid("Invalid port fails before transport", () => smtp.Value.Port = 0, () => smtp.Value.Port = 465);
        await Invalid("Disabled TLS fails before transport", () => smtp.Value.EnableSsl = false, () => smtp.Value.EnableSsl = true);
        await Invalid("Invalid FromAddress fails before transport", () => email.Value.FromAddress = "invalid", () => email.Value.FromAddress = "unisphere.project1@gmail.com");
        await Invalid("Display-name FromAddress rejected", () => email.Value.FromAddress = "Name <from@example.invalid>", () => email.Value.FromAddress = "unisphere.project1@gmail.com");
        await Invalid("Unsupported provider fails before transport", () => email.Value.Provider = "unsupported", () => email.Value.Provider = "GmailSmtp");
        check(!await sender.SendAsync("invalid recipient", "Test", "Test", "Test"), "Invalid recipient fails safely");
        sender.WaitForCancellation = true;
        sender.OverrideTimeout = TimeSpan.FromMilliseconds(25);
        check(!await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test") &&
            logs.Messages.Any(m => m.Contains("InternalTimeout") && m.Contains("Phase=ConnectAndTls") && m.Contains("ElapsedMs=")),
            "SMTP internal timeout is identified with elapsed time");
        sender.OverrideTimeout = TimeSpan.FromSeconds(15);
        using (var request = new CancellationTokenSource())
        {
            request.CancelAfter(TimeSpan.FromMilliseconds(25));
            try
            {
                await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test", request.Token);
                throw new InvalidOperationException("Request cancellation was swallowed.");
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        }
        check(logs.Messages.Any(m => m.Contains("RequestAborted") && m.Contains("ElapsedMs=")),
            "Request cancellation is propagated and identified with elapsed time");
        check(logs.Messages.Any(m => m.Contains("not configured")) && !logs.Messages.Any(m => m.Contains("FAKE_TEST_PASSWORD") || m.Contains("SensitiveTestValue") || m.Contains("123@")), "Logs exclude passwords, bodies, tokens and recipients");
    }
    private sealed class InterceptedSmtpSender(IOptions<EmailOptions> email, IOptions<SmtpOptions> smtp, ILogger<SmtpEmailSender> logger)
        : SmtpEmailSender(email, smtp, logger)
    {
        public int Calls;
        public bool Throw, ValidMessage, WaitForCancellation;
        public TimeSpan OverrideTimeout = TimeSpan.FromSeconds(15);
        protected override TimeSpan SendTimeout => OverrideTimeout;
        protected override async Task SendMessageAsync(MimeKit.MimeMessage message, SmtpOptions options, CancellationToken token, Action<string> setPhase)
        {
            Calls++;
            if (Throw) throw new System.Net.Mail.SmtpException("SensitiveTestValue FAKE_TEST_PASSWORD 123@zu.edu.jo");
            if (WaitForCancellation) { setPhase("ConnectAndTls"); await Task.Delay(Timeout.InfiniteTimeSpan, token); return; }
            var from = message.From.Mailboxes.Single();
            var to = message.To.Mailboxes.Single();
            ValidMessage = options.Host == "smtp.gmail.com" && options.Port == 465 && options.EnableSsl &&
                from.Address == "unisphere.project1@gmail.com" && from.Name == "UniSphere" &&
                to.Address == "123@zu.edu.jo" && message.Subject == "\u062a\u062d\u0642\u0642" &&
                message.TextBody == "\u0645\u0631\u062d\u0628\u0627" && message.HtmlBody == "<p>\u0645\u0631\u062d\u0628\u0627</p>";
        }
    }
    private sealed class SafeLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, error));
    }
}

internal sealed class OtpFixtureUrlHelper(Microsoft.AspNetCore.Mvc.ActionContext context) : Microsoft.AspNetCore.Mvc.IUrlHelper
{
    public Microsoft.AspNetCore.Mvc.ActionContext ActionContext => context;
    public string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext value) => "/" + value.Controller + "/" + value.Action;
    public string? Content(string? path) => path;
    public bool IsLocalUrl(string? url) => url?.StartsWith('/') == true && !url.StartsWith("//");
    public string? Link(string? name, object? values) => null;
    public string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext value) => null;
}