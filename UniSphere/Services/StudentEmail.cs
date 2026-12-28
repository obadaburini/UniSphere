using System.Text.RegularExpressions;
namespace UniSphere.Services;
public static class StudentEmail
{
    // Legacy parsing remains for existing records, not account registration or delivery.
    public static string? StudentNumber(UniSphere.Models.ApplicationUser? user) =>
        user?.StudentId is { Length: > 0 and <= 64 } id && Regex.IsMatch(id, @"\A[0-9]+\z") ? id : Number(user?.Email);
    public const string Pattern = @"[0-9]+@(?:zu\.edu\.jo|edu\.zu\.jo)";
    public const string Error = "A valid Student ID is required for this account.";
    public static string Normalize(string? email) => (email ?? "").Trim().ToLowerInvariant();
    public static string? Number(string? email)
    {
        var normalized = Normalize(email);
        return normalized.Length <= 254 && Regex.IsMatch(normalized, @"\A" + Pattern + @"\z")
            ? normalized[..normalized.IndexOf('@')] : null;
    }
}
