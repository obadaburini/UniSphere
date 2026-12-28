using System.Text.RegularExpressions;

namespace UniSphere.Services.LostAndFound;

// Admin presentation only: never add this value to student projections or stored data.
public static class UniversityCardContact
{
    public static string? Email(string? studentNumber) => studentNumber != null
        && Regex.IsMatch(studentNumber, @"\A[0-9]{9}\z") ? studentNumber + "@zu.edu.jo" : null;

    public static string? TeamsUrl(string? studentNumber, string? message = null) => Email(studentNumber) is string email
        ? "https://teams.microsoft.com/l/chat/0/0?users=" + Uri.EscapeDataString(email)
            + (string.IsNullOrWhiteSpace(message) ? "" : "&message=" + Uri.EscapeDataString(message)) : null;
}
