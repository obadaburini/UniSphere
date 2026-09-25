using System.Globalization;

namespace UniSphere.Services;

// Numbering guidance only: no claim that a classroom exists and no database lookup.
public readonly record struct NavigatorRoomNumber(int Value)
{
    public int FloorIndex => Value / 100;

    public static bool TryParse(string? value, out int number)
    {
        var text = string.Concat((value ?? "").Trim().Select(c =>
            c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') :
            c is >= '۰' and <= '۹' ? (char)('0' + c - '۰') : c));
        number = 0;
        return text.Length is > 0 and <= 4 && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number);
    }
}
