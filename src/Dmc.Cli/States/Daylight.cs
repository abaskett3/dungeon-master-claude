using System.Text.RegularExpressions;

namespace Dmc.States;

/// <summary>
/// Clock times in the in-world date and time (spec 050 FR-013, research R15): DMC interprets the words ("after lunch",
/// "at first light") and writes a clock time with them; <c>dmc</c> reads only the clock time. And the month's sunrise
/// and sunset, one row a Harptos month, so DMC reads dawn and dusk the same way each time. The table is anchored on the
/// long campaign's own Flamerule (sunrise about 5 AM, sunset about 9:15 PM) and spread over the year for a northern
/// latitude, the noon at about 1:05 PM; the other months are estimates, checked against the campaign's times in T037.
/// </summary>
internal static partial class Daylight
{
    /// <summary>A clock time: <c>5:15 AM</c>, <c>7 pm</c>, <c>5.15 a.m.</c>, or a 24-hour <c>17:05</c>.</summary>
    [GeneratedRegex(@"(?<![\w:.])(?:(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?\s*(?<ap>[ap])\.?\s?m\b\.?|(?<h24>[01]?\d|2[0-3]):(?<m24>[0-5]\d)(?![\w:]))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Clock();

    /// <summary>Sunrise and sunset in minutes after midnight, by month (Hammer first).</summary>
    static readonly (int Rise, int Set)[] Table =
    [
        (8 * 60 + 50, 17 * 60 + 20), (8 * 60 + 10, 18 * 60), (7 * 60 + 15, 18 * 60 + 55), (6 * 60 + 20, 19 * 60 + 50),
        (5 * 60 + 30, 20 * 60 + 40), (4 * 60 + 50, 21 * 60 + 20), (5 * 60, 21 * 60 + 15), (5 * 60 + 40, 20 * 60 + 30),
        (6 * 60 + 35, 19 * 60 + 35), (7 * 60 + 30, 18 * 60 + 40), (8 * 60 + 25, 17 * 60 + 45), (9 * 60, 17 * 60 + 10),
    ];

    /// <summary>The clock times in a text, in minutes after midnight, in order.</summary>
    /// <param name="text">The text.</param>
    public static List<int> Times(string? text)
    {
        var times = new List<int>();
        if (string.IsNullOrEmpty(text))
            return times;
        foreach (Match m in Clock().Matches(text))
        {
            if (m.Groups["h24"].Success)
            {
                times.Add(int.Parse(m.Groups["h24"].Value) * 60 + int.Parse(m.Groups["m24"].Value));
                continue;
            }
            int h = int.Parse(m.Groups["h"].Value), minutes = m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value) : 0;
            if (h is < 1 or > 12 || minutes > 59)
                continue;
            bool pm = char.ToLowerInvariant(m.Groups["ap"].Value[0]) == 'p';
            times.Add(h % 12 * 60 + (pm ? 12 * 60 : 0) + minutes);
        }
        return times;
    }

    /// <summary>The one clock time of a text, or null when it has none.</summary>
    /// <param name="text">The text.</param>
    public static int? Time(string? text) => Times(text) is { Count: > 0 } times ? times[0] : null;

    /// <summary>A time in minutes after midnight as <c>5:15 AM</c>.</summary>
    /// <param name="minutes">The minutes after midnight.</param>
    public static string Show(int minutes)
    {
        int h = minutes / 60 % 24, m = minutes % 60;
        return $"{(h % 12 == 0 ? 12 : h % 12)}:{m:00} {(h < 12 ? "AM" : "PM")}";
    }

    /// <summary>The month's sunrise and sunset as a phrase (<c>in Flamerule, sunrise about 5:00 AM, sunset about 9:15 PM</c>; a festival day takes the month before it, <see cref="InWorldDate.Month"/>), or null when the text holds no date.</summary>
    /// <param name="date">A text with an in-world date.</param>
    public static string? Reference(string? date)
    {
        if (InWorldDate.Of(date) is not { } day)
            return null;
        var (rise, set) = Table[day.Month - 1];
        return $"in {PersonRecords.RecordDates.Months[day.Month - 1]}, sunrise about {Show(rise)}, sunset about {Show(set)}";
    }
}
