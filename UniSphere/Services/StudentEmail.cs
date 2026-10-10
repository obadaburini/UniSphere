using System.Text.RegularExpressions;
namespace UniSphere.Services;
public static class StudentEmail
{
    public const string Pattern = @"[0-9]+@(?:zu\.edu\.jo|edu\.zu\.jo)";
    public static string? FromStudentId(string? id) => id is { Length: > 0 and <= 64 } && Regex.IsMatch(id, @"\A[0-9]+\z") ? id + "@edu.zu.jo" : null;
    public const string Error = "Use your numeric student number followed by @zu.edu.jo.";
    public static string Normalize(string? email) => (email ?? "").Trim().ToLowerInvariant();
    public static string? Number(string? email)
    {
        var normalized = Normalize(email);
        return normalized.Length <= 254 && Regex.IsMatch(normalized, @"\A" + Pattern + @"\z")
            ? normalized[..normalized.IndexOf('@')] : null;
    }
}
