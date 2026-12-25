using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SoTF.Editor.Data.Helpers;

public static partial class Formatter
{
    static Formatter()
    {
        Debug.Assert(SelfTestPasses());
    }

    private const string DisplayDateTimeFormat = "dd-MM-yyyy HH:mm";
    private const string DisplayDateTimeSecondsFormat = "dd-MM-yyyy HH:mm:ss";

    public const char NoBreakSpace = '\u00A0';

    public static bool Matches(string text, string? filter)
    {
        return string.IsNullOrWhiteSpace(filter)
            || text.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static (string Place, string Name) ReadableId(string id)
    {
        var parts = id.Split('.').Select(part => WordBreak().Replace(part, " ")).ToArray();
        return parts.Length > 1 ? (parts[0], string.Join(" · ", parts[1..])) : ("", parts[0]);
    }

    public static string ReadableName(string id)
    {
        var (place, name) = ReadableId(id);
        return JoinParts(place, name);
    }

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=[0-9])")]
    private static partial Regex WordBreak();

    private static bool SelfTestPasses()
    {
        return ReadableId("CaveA.BoardsA") == ("Cave A", "Boards A")
            && ReadableId("BunkerEntertainment.AmmoCase.AAD")
                == ("Bunker Entertainment", "Ammo Case · AAD")
            && ReadableId("LightningPOI.12") == ("Lightning POI", "12")
            && ReadableId("RaftTacticalFound") == ("", "Raft Tactical Found")
            && Matches("Fire Axe", "axe ")
            && Normalize(" R\u00FCstung ") == "Rustung";
    }

    public static string FormatDateTime(DateTime value)
    {
        return value.ToString(DisplayDateTimeFormat, CultureInfo.InvariantCulture);
    }

    public static string FormatDateTimeWithSeconds(DateTime value)
    {
        return value.ToString(DisplayDateTimeSecondsFormat, CultureInfo.InvariantCulture);
    }

    public static string FormatPosition(float x, float? y, float z)
    {
        return JoinParts(
            $"X{NoBreakSpace}{x:F2}",
            y is { } height ? $"Y{NoBreakSpace}{height:F2}" : null,
            $"Z{NoBreakSpace}{z:F2}"
        );
    }

    public static string FormatSize(long bytes)
    {
        return $"{bytes / 1048576.0:0.0} MB";
    }

    public static string FormatDistance(float metres)
    {
        return $"{metres:N0} m";
    }

    public static string JoinParts(params string?[] parts)
    {
        return string.Join(" · ", parts.Where(part => part is { Length: > 0 } and not "-"));
    }

    public static string Normalize(string text)
    {
        return string.Concat(
            text.Trim()
                .Normalize(NormalizationForm.FormD)
                .Where(character =>
                    CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark
                )
        );
    }
}
