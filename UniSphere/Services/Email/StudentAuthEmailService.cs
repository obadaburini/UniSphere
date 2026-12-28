using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UniSphere.Data;
using UniSphere.Models;

namespace UniSphere.Services.Email;

public sealed class StudentAuthEmailService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IEmailSender sender, IStringLocalizer<SharedResource> text, ILogger<StudentAuthEmailService> logger,
    IEmailOtpGenerator? generator = null)
{
    private readonly PasswordHasher<EmailOtpChallenge> hasher = new();
    public Task<bool> SendConfirmationAsync(ApplicationUser user, CancellationToken token = default) => IssueAsync(user, EmailOtpPurpose.EmailVerification, token);
    public Task<bool> SendResetAsync(ApplicationUser user, CancellationToken token = default) => IssueAsync(user, EmailOtpPurpose.PasswordReset, token);

    private async Task<bool> IssueAsync(ApplicationUser user, EmailOtpPurpose purpose, CancellationToken token)
    {
        if (!Eligible(user, purpose)) return Skip(purpose, "email-ineligible");
        if (!await users.HasPasswordAsync(user)) return Skip(purpose, "no-local-password");
        if (!await StudentAuthentication.RequiresConfirmationAsync(users, user)) return Skip(purpose, "account-type-ineligible");
        try
        {
            // The unique key and serializable range locks serialize resends across instances.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            await db.Users.FromSqlInterpolated($"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {user.Id}").SingleAsync(token);
            await db.Entry(user).ReloadAsync(token);
            if (!Eligible(user, purpose)) return Skip(purpose, "email-ineligible");
            var now = DateTimeOffset.UtcNow;
            var challenge = await db.EmailOtpChallenges.SingleOrDefaultAsync(x => x.UserId == user.Id && x.Purpose == purpose, token);
            if (challenge != null && challenge.CreatedAtUtc > now.AddMinutes(-1)) return Skip(purpose, "issuance-cooldown");
            if (challenge == null)
            {
                challenge = new EmailOtpChallenge { UserId = user.Id, Purpose = purpose };
                db.EmailOtpChallenges.Add(challenge);
            }
            string code;
            do { code = (generator ?? new EmailOtpGenerator()).Generate(); }
            while (challenge.CodeHash.Length > 0 && Matches(challenge, user, purpose, code));
            if (code.Length != 6 || code.Any(c => c is < '0' or > '9')) throw new InvalidOperationException("Invalid OTP generator output.");
            challenge.DeliveryState = OtpDeliveryState.Pending;
            challenge.CreatedAtUtc = now;
            challenge.ExpiresAtUtc = now.AddMinutes(10);
            challenge.UsedAtUtc = null;
            challenge.FailedAttemptCount = 0;
            challenge.ResetGrantHash = null;
            challenge.ResetGrantExpiresAtUtc = null;
            challenge.CodeHash = hasher.HashPassword(challenge, BoundCode(user, purpose, code));
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            var issuedHash = challenge.CodeHash;
            var reset = purpose == EmailOtpPurpose.PasswordReset;
            var subject = reset ? "UniSphere Password Reset Code" : "UniSphere Verification Code";
            var instruction = text[reset ? "Your password reset code is:" : "Your verification code is:"].Value;
            var expiration = text["This code expires in 10 minutes."].Value;
            var ignore = text["If you did not request this code, you can ignore this email."].Value;
            string E(string value) => HtmlEncoder.Default.Encode(value);
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var direction = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
            var html = $"<!doctype html><html lang=\"{language}\" dir=\"{direction}\"><head><meta charset=\"utf-8\"></head><body><p>UniSphere</p><p>{E(instruction)}</p><p dir=\"ltr\">{code}</p><p>{E(expiration)}</p><p>{E(ignore)}</p></body></html>";
            bool accepted;
            try { accepted = await sender.SendAsync(user.Email!, subject, html, $"UniSphere\n\n{instruction}\n\n{code}\n\n{expiration}\n\n{ignore}", token); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A canceled or ambiguous send is never treated as provider acceptance.
                logger.LogWarning("Email code transport did not confirm acceptance ({FailureType}).", ex.GetType().Name);
                accepted = false;
            }
            // Completion is conditional on this exact issuance, never the mutable tracked row.
            await db.EmailOtpChallenges.Where(x => x.Id == challenge.Id && x.CodeHash == issuedHash
                && x.DeliveryState == OtpDeliveryState.Pending).ExecuteUpdateAsync(
                updates => updates.SetProperty(x => x.DeliveryState, accepted ? OtpDeliveryState.Accepted : OtpDeliveryState.Failed), CancellationToken.None);
            await db.Entry(challenge).ReloadAsync(CancellationToken.None);
            logger.LogInformation("Email code delivery result ({Purpose}, Accepted={Accepted}).", purpose, accepted);
            return accepted;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Email code delivery failed ({FailureType}).", exception.GetType().Name);
            return false;
        }
    }

    private bool Skip(EmailOtpPurpose purpose, string reason)
    {
        logger.LogInformation("Email code issuance skipped ({Purpose}, Reason={Reason}).", purpose, reason);
        return false;
    }

    public async Task<bool> VerifyEmailAsync(string email, string code, CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var user = await FindStudentAsync(email);
        if (user == null || user.EmailConfirmed) return false;
        var challenge = await ValidateAsync(user, EmailOtpPurpose.EmailVerification, code, token);
        if (challenge == null) { await transaction.CommitAsync(token); return false; }
        var result = await users.ConfirmEmailAsync(user, await users.GenerateEmailConfirmationTokenAsync(user));
        if (!result.Succeeded) return false;
        challenge.UsedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }

    public async Task<string?> VerifyResetCodeAsync(string email, string code, CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var user = await FindStudentAsync(email);
        if (user == null) return null;
        var challenge = await ValidateAsync(user, EmailOtpPurpose.PasswordReset, code, token);
        if (challenge == null) { await transaction.CommitAsync(token); return null; }
        var grant = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        challenge.UsedAtUtc = DateTimeOffset.UtcNow;
        challenge.ResetGrantHash = GrantHash(user, grant);
        challenge.ResetGrantExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(10);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return grant;
    }

    public async Task<IdentityResult> ResetPasswordAsync(string email, string grant, string password, CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var user = await FindStudentAsync(email);
        if (user == null || grant.Length != 64) return InvalidCode();
        var challenge = await db.EmailOtpChallenges.SingleOrDefaultAsync(x => x.UserId == user.Id && x.Purpose == EmailOtpPurpose.PasswordReset, token);
        if (challenge?.ResetGrantHash == null || challenge.UsedAtUtc == null || challenge.ResetGrantExpiresAtUtc == null || challenge.ResetGrantExpiresAtUtc <= DateTimeOffset.UtcNow ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(challenge.ResetGrantHash), Encoding.UTF8.GetBytes(GrantHash(user, grant)))) return InvalidCode();
        var result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password);
        if (!result.Succeeded) return result;
        var cleared = await users.ResetAccessFailedCountAsync(user);
        if (!cleared.Succeeded) return cleared;
        var unlocked = await users.SetLockoutEndDateAsync(user, null);
        if (!unlocked.Succeeded) return unlocked;
        challenge.ResetGrantHash = null;
        challenge.ResetGrantExpiresAtUtc = null;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return result;
    }

    private async Task<EmailOtpChallenge?> ValidateAsync(ApplicationUser user, EmailOtpPurpose purpose, string code, CancellationToken token)
    {
        var challenge = await db.EmailOtpChallenges.SingleOrDefaultAsync(x => x.UserId == user.Id && x.Purpose == purpose, token);
        if (challenge == null || challenge.DeliveryState is OtpDeliveryState.Pending or OtpDeliveryState.Failed || challenge.UsedAtUtc != null || challenge.ExpiresAtUtc <= DateTimeOffset.UtcNow || challenge.FailedAttemptCount >= 5) return null;
        if (code.Length != 6 || code.Any(c => c is < '0' or > '9') || !Matches(challenge, user, purpose, code))
        {
            challenge.FailedAttemptCount++;
            if (challenge.FailedAttemptCount >= 5) challenge.UsedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(token);
            return null;
        }
        return challenge;
    }
    public async Task<ApplicationUser?> FindStudentAsync(string email)
    {
        var normalized = users.NormalizeEmail(email.Trim());
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [NormalizedEmail] = {normalized}").SingleOrDefaultAsync();
        if (user != null) await db.Entry(user).ReloadAsync();
        return user != null && await users.HasPasswordAsync(user) && await StudentAuthentication.RequiresConfirmationAsync(users, user) ? user : null;
    }
    private static bool Eligible(ApplicationUser user, EmailOtpPurpose purpose) =>
        !string.IsNullOrWhiteSpace(user.Email) && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(user.Email) &&
        (purpose != EmailOtpPurpose.EmailVerification || !user.EmailConfirmed);
    // Mailbox proof is independent of password/security-stamp changes. Password recovery
    // must not silently invalidate a pending email-verification code.
    private static string BoundCode(ApplicationUser user, EmailOtpPurpose purpose, string code) =>
        $"v2:{user.Id}:{user.Email?.Trim().ToUpperInvariant()}:{(purpose == EmailOtpPurpose.PasswordReset ? user.SecurityStamp : "")}:{purpose}:{code}";
    private bool Matches(EmailOtpChallenge challenge, ApplicationUser user, EmailOtpPurpose purpose, string code) =>
        hasher.VerifyHashedPassword(challenge, challenge.CodeHash, BoundCode(user, purpose, code)) != PasswordVerificationResult.Failed ||
        // Allow already-issued v1 challenges to finish their ten-minute lifetime after deployment.
        hasher.VerifyHashedPassword(challenge, challenge.CodeHash, $"{user.Id}:{user.Email}:{user.SecurityStamp}:{purpose}:{code}") != PasswordVerificationResult.Failed;
    private static string GrantHash(ApplicationUser user, string grant) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{user.Id}:{user.SecurityStamp}:{grant}")));
    private static IdentityResult InvalidCode() => IdentityResult.Failed(new IdentityError { Code = "InvalidCode", Description = "Invalid or expired code. Request a new code." });
}
