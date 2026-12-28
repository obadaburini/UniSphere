namespace UniSphere.Models;

// Public project credits supplied by the team, independent of account records.
public static class ProjectTeam
{
    public const string Supervisor = "Dr Reem Aldebes";
    public static IReadOnlyList<ProjectTeamMember> Members { get; } =
    [
        new("محمد نعيم محمد الشريف", "202301183"),
        new("عباده عمر عبدالعزيز بوريني", "202301895"),
        new("عبيده عامر سليم عرقاوي", "202302566"),
        new("محمد مسعود اسماعيل أبو طوق", "202302161"),
        new("محمد صالح عبدالهادي الحنيطي", "202302891")
    ];
}

public sealed record ProjectTeamMember(string Name, string StudentId);
