namespace UniSphere.Models;

public enum OtpDeliveryState { LegacyAccepted, Pending, Accepted, Failed }

public enum EmailOtpPurpose { EmailVerification, PasswordReset }

// One durable challenge per account/purpose. Reissuing replaces and invalidates it.
public sealed class EmailOtpChallenge
{
    public long Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
    public EmailOtpPurpose Purpose { get; set; }
    public OtpDeliveryState DeliveryState { get; set; }
    public string CodeHash { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }
    public int FailedAttemptCount { get; set; }
    public string? ResetGrantHash { get; set; }
    public DateTimeOffset? ResetGrantExpiresAtUtc { get; set; }
    public byte[] Version { get; set; } = [];
}
