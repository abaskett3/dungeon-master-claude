using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// An in-world date of the Harptos calendar (<see cref="RecordDates.Months"/>), read from the first date in a text: a day
/// and a month, and the year when one follows within three words (<c>the 3rd of Eleint, 1492 DR, dusk</c>). Used to tell
/// a change of day (spec 050 FR-003) and a date that has passed (FR-005); a text with no such date gives none, and is
/// then compared by neither rule.
/// </summary>
/// <param name="Year">The year, or null when the text gives none.</param>
/// <param name="Month">The month, 1 to 12.</param>
/// <param name="Day">The day of the month.</param>
internal readonly partial record struct InWorldDate(int? Year, int Month, int Day)
{
    /// <summary>A day then its month: <c>3rd of Eleint</c>, <c>3rd Eleint</c>, with an optional year after.</summary>
    [GeneratedRegex(@"(?<![\w.])(?<day>\d{1,2})(?:st|nd|rd|th),?\s+(?:of\s+)?(?<month>Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\b(?<rest>.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex DayMonth();

    /// <summary>A month then its day: <c>Eleint 3rd</c>, with an optional year after.</summary>
    [GeneratedRegex(@"\b(?<month>Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\s+(?:the\s+)?(?<day>\d{1,2})(?:st|nd|rd|th)\b(?<rest>.*)$", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex MonthDay();

    /// <summary>A year within three words of the start: three or four digits.</summary>
    [GeneratedRegex(@"^(?:[,\s]+[\p{L}'’]+){0,3}?[,\s]+(?<year>\d{3,4})\b", RegexOptions.CultureInvariant)]
    private static partial Regex YearAfter();

    /// <summary>The first date in a text, or null when it holds none.</summary>
    /// <param name="text">The text.</param>
    public static InWorldDate? Of(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var a = DayMonth().Match(text);
        var b = MonthDay().Match(text);
        var m = a.Success && (!b.Success || a.Index <= b.Index) ? a : b;
        if (!m.Success || !int.TryParse(m.Groups["day"].Value, out int day))
            return null;
        int month = RecordDates.Months.ToList().IndexOf(m.Groups["month"].Value) + 1;
        int? year = YearAfter().Match(m.Groups["rest"].Value) is { Success: true } y && int.TryParse(y.Groups["year"].Value, out int n) ? n : null;
        return new InWorldDate(year, month, day);
    }

    /// <summary>Whether this date is before another; null when one has a year and the other none.</summary>
    /// <param name="other">The other date.</param>
    public bool? IsBefore(InWorldDate other)
    {
        if (Year.HasValue != other.Year.HasValue)
            return null;
        return (Year ?? 0, Month, Day).CompareTo((other.Year ?? 0, other.Month, other.Day)) < 0;
    }
}
