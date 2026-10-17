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
    IEmailSender sender, IStringLocalizer<SharedResource> text, ILogger<StudentAuthEmailService> logger)
{
    private readonly PasswordHasher<EmailOtpChallenge> hasher = new();
    public Task<bool> SendConfirmationAsync(ApplicationUser user, CancellationToken token = default) => IssueAsync(user, EmailOtpPurpose.EmailVerification, token);
    public Task<bool> SendResetAsync(ApplicationUser user, CancellationToken token = default) => IssueAsync(user, EmailOtpPurpose.PasswordReset, token);

    private async Task<bool> IssueAsync(ApplicationUser user, EmailOtpPurpose purpose, CancellationToken token)
    {
        if (!Eligible(user, purpose) || !await StudentAuthentication.RequiresConfirmationAsync(users, user)) return false;
        try
        {
            // The unique key and serializable range locks serialize resends across instances.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            await db.Users.FromSqlInterpolated($"SELECT * FROM [AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {user.Id}").SingleAsync(token);
            var now = DateTimeOffset.UtcNow;
            var challenge = await db.EmailOtpChallenges.SingleOrDefaultAsync(x => x.UserId == user.Id && x.Purpose == purpose, token);
            if (challenge != null && challenge.CreatedAtUtc > now.AddMinutes(-1)) return false;
            if (challenge == null)
            {
                challenge = new EmailOtpChallenge { UserId = user.Id, Purpose = purpose };
                db.EmailOtpChallenges.Add(challenge);
            }
            string code;
            do { code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture); }
            while (challenge.CodeHash.Length > 0 && hasher.VerifyHashedPassword(challenge, challenge.CodeHash, BoundCode(user, purpose, code)) != PasswordVerificationResult.Failed);
            challenge.CreatedAtUtc = now;
            challenge.ExpiresAtUtc = now.AddMinutes(10);
            challenge.UsedAtUtc = null;
            challenge.FailedAttemptCount = 0;
            challenge.ResetGrantHash = null;
            challenge.ResetGrantExpiresAtUtc = null;
            challenge.CodeHash = hasher.HashPassword(challenge, BoundCode(user, purpose, code));
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            var reset = purpose == EmailOtpPurpose.PasswordReset;
            var subject = text[reset ? "Your UniSphere password reset code" : "Your UniSphere verification code"].Value;
            var instruction = text[reset ? "Enter this code in UniSphere to reset your password." : "Enter this code in UniSphere to verify your email."].Value;
            var expiration = text["This code expires in 10 minutes."].Value;
            var ignore = text["If you did not request this code, ignore this email."].Value;
            string E(string value) => HtmlEncoder.Default.Encode(value);
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var direction = CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr";
            var html = $"<!doctype html><html lang=\"{language}\" dir=\"{direction}\"><body style=\"font-family:Arial,sans-serif;background:#f4f7fc;padding:24px;color:#10264a\"><main style=\"max-width:560px;margin:auto;background:white;padding:32px;border-radius:16px\"><h1>UniSphere</h1><h2>{E(subject)}</h2><p>{E(instruction)}</p><p dir=\"ltr\" style=\"font-size:36px;font-weight:bold;letter-spacing:8px\">{code}</p><p>{E(expiration)}</p><p>{E(ignore)}</p></main></body></html>";
            return await sender.SendAsync(user.Email!, subject, html, $"UniSphere\n{subject}\n{instruction}\n{code}\n{expiration}\n{ignore}", token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Email code delivery failed ({FailureType}).", exception.GetType().Name);
            return false;
        }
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
        challenge.ResetGrantHash = null;
        challenge.ResetGrantExpiresAtUtc = null;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return result;
    }

    private async Task<EmailOtpChallenge?> ValidateAsync(ApplicationUser user, EmailOtpPurpose purpose, string code, CancellationToken token)
    {
        var challenge = await db.EmailOtpChallenges.SingleOrDefaultAsync(x => x.UserId == user.Id && x.Purpose == purpose, token);
        if (challenge == null || challenge.UsedAtUtc != null || challenge.ExpiresAtUtc <= DateTimeOffset.UtcNow || challenge.FailedAttemptCount >= 5) return null;
        if (code.Length != 6 || code.Any(c => c is < '0' or > '9') || hasher.VerifyHashedPassword(challenge, challenge.CodeHash, BoundCode(user, purpose, code)) == PasswordVerificationResult.Failed)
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
        return user != null && await StudentAuthentication.RequiresConfirmationAsync(users, user) ? user : null;
    }
    private static bool Eligible(ApplicationUser user, EmailOtpPurpose purpose) =>
        !string.IsNullOrWhiteSpace(user.Email) && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(user.Email) &&
        (purpose != EmailOtpPurpose.EmailVerification || !user.EmailConfirmed);
    private static string BoundCode(ApplicationUser user, EmailOtpPurpose purpose, string code) => $"{user.Id}:{user.Email}:{user.SecurityStamp}:{purpose}:{code}";
    private static string GrantHash(ApplicationUser user, string grant) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{user.Id}:{user.SecurityStamp}:{grant}")));
    private static IdentityResult InvalidCode() => IdentityResult.Failed(new IdentityError { Code = "InvalidCode", Description = "Invalid or expired code. Request a new code." });
}
