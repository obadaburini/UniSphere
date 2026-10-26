using System.Text.RegularExpressions;
using UniSphere.Models.Campus;

namespace UniSphere.Services;

// Preserve the requested wing separately from the canonical building and floor number.
public sealed record NavigatorRoomInput(string? SectionCode, int? RoomNumber)
{
    public static string NormalizeSectionCode(string? value) => CampusDirectory.NormalizeCode(string.Concat((value ?? "").Normalize()
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)));
    public const string InvalidMessage = "Enter a section code, a room number from 0 to 499, or both (e.g. أ205).";
    public const string WrongBuildingMessage = "This section code does not belong to the selected building.";
    public const string MissingSectionMessage = "Include the section code with the room number for this building (e.g. أ205).";
    public const string NoEntranceMessage = "No verified entrance is configured for this section. Please contact Campus administration.";

    public static bool TryParse(string? value, out NavigatorRoomInput input)
    {
        input = new(null, null);
        if (string.IsNullOrWhiteSpace(value)) return true;
        if (value.Length > 64) return false;
        var text = value.Normalize().Replace("ـ", "").Trim();
        if (NavigatorRoomNumber.TryParse(text, out var number)) { input = new(null, number); return true; }
        var match = Regex.Match(text, @"^(?:(?<code>[\p{L}\p{M}]{1,30})(?:\s*-?\s*(?<number>[0-9٠-٩۰-۹]{1,3}))?|(?<number>[0-9٠-٩۰-۹]{1,3})\s*-?\s*(?<code>[\p{L}\p{M}]{1,30}))$", RegexOptions.CultureInvariant);
        if (!match.Success) return false;
        int? room = null;
        if (match.Groups["number"].Success)
        {
            if (!NavigatorRoomNumber.TryParse(match.Groups["number"].Value, out number)) return false;
            room = number;
        }
        input = new(NormalizeSectionCode(match.Groups["code"].Value), room);
        return true;
    }

    public static string[] CodesFor(Building building) => building.DisplayCodes
        .Where(c => !string.IsNullOrWhiteSpace(c)).Select(NormalizeSectionCode).Distinct().ToArray();

    public void ValidateFor(Building building)
    {
        var codes = CodesFor(building);
        if (SectionCode != null && !codes.Contains(SectionCode)) throw new ArgumentException(WrongBuildingMessage);
        if (SectionCode == null && RoomNumber.HasValue && codes.Length > 1) throw new ArgumentException(MissingSectionMessage);
    }

    public bool Allows(CampusEntrance entrance, Building building) => entrance.IsActive &&
        (SectionCode == null || entrance.Sections.Any(s => NormalizeSectionCode(s.Code) == SectionCode)
            || entrance.Sections.Count == 0 && CodesFor(building).Length == 1);
}
