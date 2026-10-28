using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using UniSphere;
using UniSphere.Controllers;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;
using UniSphere.Services.Email;

internal static class OtpRegressionChecks
{
    public static async Task RunAsync(ApplicationDbContext db, IServiceProvider services, Action<bool, string> check)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var signIn = services.GetRequiredService<SignInManager<ApplicationUser>>();
        var http = services.GetRequiredService<IHttpContextAccessor>().HttpContext!;
        var user = new ApplicationUser { UserName = Guid.NewGuid().ToString("N") + "@example.invalid", FullName = "Isolation fixture", StudentId = "8" + DateTime.UtcNow.Ticks };
        user.Email = user.UserName;
        const string oldPassword = "BeforePass123!", newPassword = "AfterPass456!";
        check((await users.CreateAsync(user, oldPassword)).Succeeded, "Purpose isolation fixture created");
        await users.AddToRoleAsync(user, "Student");
        var sender = new ProbeSender();
        var generator = new SequenceGenerator();
        var mail = new StudentAuthEmailService(db, users, sender, services.GetRequiredService<IStringLocalizer<SharedResource>>(), NullLogger<StudentAuthEmailService>.Instance, generator);
        async Task<EmailOtpChallenge> Challenge(EmailOtpPurpose p) => await db.EmailOtpChallenges.SingleAsync(x => x.UserId == user.Id && x.Purpose == p);
        async Task Age(EmailOtpPurpose p) { (await Challenge(p)).CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2); await db.SaveChangesAsync(); }
        using var cooldown = new StudentEmailCooldown();
        AccountController Controller() => new(users, signIn, mail, cooldown) {
            ControllerContext = new() { HttpContext = http }, TempData = new TempDataDictionary(http, services.GetRequiredService<ITempDataProvider>()) };
        try
        {
            sender.BeforeSend = async () => {
                await using var other = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.Database.GetConnectionString()).Options);
                check(await other.EmailOtpChallenges.AnyAsync(c => c.UserId == user.Id && c.CodeHash != "012345"), "Challenge committed and readable on another connection before sending email");
            };
            generator.Next = "012345";
            check(await mail.SendConfirmationAsync(user), "Leading-zero verification code delivered as string");
            sender.BeforeSend = null;
            var verification = generator.Next;
            check(sender.Plain.Contains("\n012345\n"), "Email template preserves all six characters including leading zero");
            var vHash = (await Challenge(EmailOtpPurpose.EmailVerification)).CodeHash;
            generator.Next = "098765";
            check(await mail.SendResetAsync(user), "Password reset can be issued with a pending verification challenge");
            var reset = generator.Next;
            check(await mail.VerifyResetCodeAsync(user.Email!, verification) == null, "EmailVerification code cannot authorize password reset");
            check(!await mail.VerifyEmailAsync(user.Email!, reset), "PasswordReset code cannot confirm email");
            var rHash = (await Challenge(EmailOtpPurpose.PasswordReset)).CodeHash;
            await Age(EmailOtpPurpose.EmailVerification); generator.Next = "023456";
            check(await mail.SendConfirmationAsync(user), "Verification resend issues a new code");
            verification = generator.Next;
            check((await Challenge(EmailOtpPurpose.PasswordReset)).CodeHash == rHash && (await Challenge(EmailOtpPurpose.PasswordReset)).UsedAtUtc == null, "Verification resend preserves PasswordReset challenge");
            vHash = (await Challenge(EmailOtpPurpose.EmailVerification)).CodeHash;
            await Age(EmailOtpPurpose.PasswordReset); generator.Next = "034567";
            check(await mail.SendResetAsync(user), "Reset resend issues a new code"); reset = generator.Next;
            check((await Challenge(EmailOtpPurpose.EmailVerification)).CodeHash == vHash && (await Challenge(EmailOtpPurpose.EmailVerification)).UsedAtUtc == null, "Reset resend preserves EmailVerification challenge");
            check(!await mail.VerifyEmailAsync(user.Email!, "012345") && await mail.VerifyResetCodeAsync(user.Email!, "098765") == null, "Both previous purpose-specific codes are invalidated");
            check(await db.EmailOtpChallenges.CountAsync(c => c.UserId == user.Id) == 2, "Exactly one durable challenge per account and purpose");
            var stamp = user.SecurityStamp;
            var legacyHash = new PasswordHasher<EmailOtpChallenge>().HashPassword(await Challenge(EmailOtpPurpose.EmailVerification), $"{user.Id}:{user.Email}:{stamp}:{EmailOtpPurpose.EmailVerification}:{verification}");
            var grant = await mail.VerifyResetCodeAsync(user.Email!, reset);
            check(grant != null && (await mail.ResetPasswordAsync(user.Email!, grant!, newPassword)).Succeeded && user.SecurityStamp != stamp, "Leading-zero reset OTP changes password through Identity and rotates security stamp");
            check(!user.EmailConfirmed && !await signIn.CanSignInAsync(user), "Password reset retains unverified login restriction");
            check(new PasswordHasher<EmailOtpChallenge>().VerifyHashedPassword(await Challenge(EmailOtpPurpose.EmailVerification), legacyHash, $"{user.Id}:{user.Email}:{user.SecurityStamp}:{EmailOtpPurpose.EmailVerification}:{verification}") == PasswordVerificationResult.Failed, "Reproduction: original security-stamp binding rejects an unchanged verification code after password reset");
            check(await mail.VerifyEmailAsync(user.Email!, verification), "Pending verification code still succeeds after password reset changes security stamp");
            check(await Controller().Login(new() { Identifier = user.Email!, Password = newPassword }, "/") is LocalRedirectResult, "Normal login succeeds with the new password");
            check(await Controller().Login(new() { Identifier = user.Email!, Password = oldPassword }, "/") is ViewResult, "Normal login rejects the old password");

            // Exercise the original shared-cooldown bug through actual controller actions.
            user.EmailConfirmed = false; await users.UpdateAsync(user);
            await Age(EmailOtpPurpose.EmailVerification); await Age(EmailOtpPurpose.PasswordReset);
            generator.Next = "045678";
            var before = sender.Count;
            await Controller().ResendVerification(new UniSphere.ViewModels.Account.StudentEmailViewModel { Identifier = user.StudentId! });
            generator.Next = "056789";
            await Controller().ForgotPassword(new() { Identifier = user.Email! });
            check(sender.Count == before + 2, "Verification and ForgotPassword have independent cooldowns on the same account");

            await Age(EmailOtpPurpose.EmailVerification); await Age(EmailOtpPurpose.PasswordReset);
            using var failureCooldown = new StudentEmailCooldown();
            AccountController Failure() => new(users, signIn, mail, failureCooldown) { ControllerContext = Controller().ControllerContext, TempData = Controller().TempData };
            sender.Succeed = false; generator.Next = "067890";
            var failedVerify = Failure(); await failedVerify.ResendVerification(new UniSphere.ViewModels.Account.StudentEmailViewModel { Identifier = user.Email! }); failedVerify.VerifyEmail();
            check(failedVerify.ViewData["VerificationDeliveryFailed"] == null && !user.EmailConfirmed, "Resend SMTP failure remains private and account remains unverified");
            var failedReset = Failure(); await failedReset.ForgotPassword(new() { Identifier = user.Email! }); failedReset.VerifyResetCode();
            check(failedReset.ViewData["ResetDeliveryFailed"] == null, "ForgotPassword SMTP failure does not expose delivery state");
            sender.Throw = true;
            await Age(EmailOtpPurpose.PasswordReset); generator.Next = "078901";
            check(!await mail.SendResetAsync(user), "Thrown email transport failure propagates as safe unsuccessful delivery");
            sender.Throw = false; sender.Succeed = true;

            var failedDelivery = await Challenge(EmailOtpPurpose.PasswordReset);
            check(failedDelivery.DeliveryState == OtpDeliveryState.Failed &&
                await mail.VerifyResetCodeAsync(user.Email!, generator.Next) == null,
                "Failure after saving records durable failure and cannot authorize password reset");
            check(!await mail.SendResetAsync(user), "Failed delivery still enforces persisted resend cooldown");
            await Age(EmailOtpPurpose.PasswordReset);
            generator.Next = "123456";
            check(await mail.SendResetAsync(user) && (await Challenge(EmailOtpPurpose.PasswordReset)).DeliveryState == OtpDeliveryState.Accepted,
                "Explicit retry replaces a failed challenge and records provider acceptance");

            // Suspend an old transport while a different context issues a newer challenge.
            await Age(EmailOtpPurpose.PasswordReset);
            generator.Next = "234567";
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            sender.BeforeSend = async () => { entered.TrySetResult(); await release.Task; };
            sender.Succeed = false;
            var delayed = mail.SendResetAsync(user);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                await using var newerDb = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(db.Database.GetConnectionString()).Options);
                var setup = new ServiceCollection().AddLogging().AddUniSphereLocalization();
                setup.AddSingleton(newerDb).AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
                setup.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
                using var provider = setup.BuildServiceProvider();
                var newerUsers = provider.GetRequiredService<UserManager<ApplicationUser>>();
                var newerUser = (await newerUsers.FindByIdAsync(user.Id))!;
                var pending = await newerDb.EmailOtpChallenges.SingleAsync(x => x.UserId == user.Id && x.Purpose == EmailOtpPurpose.PasswordReset);
                check(pending.DeliveryState == OtpDeliveryState.Pending, "Restarted context sees an in-flight issuance as pending");
                pending.CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-2); await newerDb.SaveChangesAsync();
                var newerMail = StudentAuthTestSupport.Email(newerUsers, provider, new RecordingEmailSender());
                check(await newerMail.SendResetAsync(newerUser), "A newer request can replace an abandoned pending issuance after cooldown");
                var newerHash = pending.CodeHash;
                release.TrySetResult(); await delayed;
                await newerDb.Entry(pending).ReloadAsync();
                check(pending.DeliveryState == OtpDeliveryState.Accepted && pending.CodeHash == newerHash,
                    "Late failed send cannot invalidate a newer accepted challenge");
            }
            finally { release.TrySetResult(); sender.BeforeSend = null; sender.Succeed = true; }

            // Different DbContexts represent requests in different processes; SQL locks must serialize them.
            await Age(EmailOtpPurpose.EmailVerification); generator.Next = "089012";
            await mail.SendConfirmationAsync(user);
            var connection = db.Database.GetConnectionString();
            async Task<bool> ConcurrentVerify(string code)
            {
                await using var other = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
                var setup = new ServiceCollection().AddLogging().AddUniSphereLocalization();
                setup.AddSingleton(other).AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
                setup.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
                using var provider = setup.BuildServiceProvider();
                return await StudentAuthTestSupport.Email(provider.GetRequiredService<UserManager<ApplicationUser>>(), provider).VerifyEmailAsync(user.Email!, code);
            }
            var concurrent = await Task.WhenAll(ConcurrentVerify(generator.Next), ConcurrentVerify(generator.Next));
            check(concurrent.Count(ok => ok) == 1, "Concurrent verification requests consume a code exactly once across separate contexts");
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Users.Where(x => x.Id == user.Id).ExecuteDeleteAsync();
        }
    }
    private sealed class SequenceGenerator : IEmailOtpGenerator { public string Next = "012345"; public string Generate() => Next; }
    private sealed class ProbeSender : IEmailSender
    {
        public string Plain = "";
        public int Count;
        public bool Succeed = true, Throw;
        public Func<Task>? BeforeSend;
        public async Task<bool> SendAsync(string recipient, string subject, string html, string plainText, CancellationToken cancellationToken = default)
        {
            if (BeforeSend != null) await BeforeSend();
            Count++; Plain = plainText;
            if (Throw) throw new IOException("Synthetic failure");
            return Succeed;
        }
    }
}
