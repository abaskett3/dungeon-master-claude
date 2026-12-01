using System.Text.RegularExpressions;

namespace Dmc.PersonRecords;

/// <summary>
/// The full-date rule (spec 036 FR-005, data-model.md § Full dates): a date in a record's text holds its year, and is a
/// day of the Harptos calendar (spec 037 FR-007: no 31st, no day number on a festival day). A date is
/// an ordinal day next to a month of the Harptos calendar: <c>the 14th of Eleasis</c>, <c>14th Eleasis</c>,
/// <c>Eleasis 14th</c>, or a range that ends in one (<c>the 8th to the 10th of Flamerule</c>); it needs a year after it
/// (<c>the 14th of Eleasis, 1493 DR</c>). Any other ordinal is not a date (<c>5th level</c>, <c>the 58th informant</c>,
/// and a day alone, <c>ready on the 14th</c>: the player's ruling on the code review of PR 304, ASSUMED).
/// </summary>
internal static partial class RecordDates
{
    /// <summary>The twelve months of the Harptos calendar, the calendar of every campaign (the player's ruling, 2026-11-28).</summary>
    public static IReadOnlyList<string> Months => Calendar.Harptos.Months;

    /// <summary>A festival day right after a day: <c>the 2nd of Midsummer</c>, which is no date (spec 037 FR-007).</summary>
    [GeneratedRegex(@"^,?\s+(?:of\s+)?(?:" + Calendar.Harptos.FestivalNames + @")\b", RegexOptions.CultureInvariant)]
    private static partial Regex FestivalAfter();

    /// <summary>An ordinal day: one or two digits and <c>st</c>, <c>nd</c>, <c>rd</c> or <c>th</c>, as a whole word.</summary>
    [GeneratedRegex(@"(?<![\w.])(?<day>\d{1,2}(?:st|nd|rd|th))\b", RegexOptions.CultureInvariant)]
    private static partial Regex Ordinal();

    /// <summary>A Harptos month right after a day, with an optional comma and <c>of</c>: <c>the 14th of Eleasis</c>, <c>14th Eleasis</c>.</summary>
    [GeneratedRegex(@"^,?\s+(?:of\s+)?(?:Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MonthAfter();

    /// <summary>A Harptos month right before a day: <c>Eleasis 14th</c>.</summary>
    [GeneratedRegex(@"\b(?:Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal)\s+(?:the\s+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex MonthBefore();

    /// <summary>
    /// The joint of a range of days, after the first: up to two lower-case words (<c>the 14th night to the 18th</c>, T034),
    /// then <c>to</c>, <c>and</c>, <c>or</c>, <c>through</c> or a dash, and an optional <c>the</c>.
    /// </summary>
    [GeneratedRegex(@"^(?:\s+\p{Ll}+){0,2}?\s*(?:to|and|or|through|-|–|—)\s*(?:the\s+)?(?=\d{1,2}(?:st|nd|rd|th)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex RangeJoint();

    /// <summary>A quotation: straight or curly double quotation marks and what they hold.</summary>
    [GeneratedRegex("\"[^\"]*\"|“[^”]*”", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();

    /// <summary>A year within three words after a date: a number of three or four digits.</summary>
    [GeneratedRegex(@"^(?:[,\s]+[\p{L}'’]+){0,3}?[,\s]+\d{3,4}\b", RegexOptions.CultureInvariant)]
    private static partial Regex YearAfter();

    /// <summary>What is wrong with the dates in a text, or null when every date has its year: the first date with none.</summary>
    /// <param name="text">The text of a value, entry, limit or <c>when</c> note.</param>
    public static string? Error(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        // Words in quotation marks are as someone said or wrote them (a plaque, a line of speech, T043): never checked.
        text = Quoted().Replace(text, q => new string(' ', q.Length));
        // A range shares its month and year: walk each run of joined days to its last, and look at the words around it.
        var days = Ordinal().Matches(text);
        for (int i = 0; i < days.Count; i++)
        {
            var first = days[i];
            var last = first;
            while (i + 1 < days.Count && RangeJoint().Match(text[(last.Index + last.Length)..]) is { Success: true } joint
                   && last.Index + last.Length + joint.Length == days[i + 1].Index)
                last = days[++i];
            string after = text[(last.Index + last.Length)..];
            if (FestivalAfter().Match(after) is { Success: true } festival)
                return $"\"{Quote(first, last, text)}{festival.Value}\" is not a Harptos date: a festival day has no day number (write \"Midsummer, 1493 DR\")";
            bool nextToMonth = MonthAfter().IsMatch(after) || MonthBefore().IsMatch(text[..first.Index]);
            if (nextToMonth && Enumerable.Range(0, days.Count).Where(k => days[k].Index >= first.Index && days[k].Index <= last.Index).Any(k => !IsDay(days[k])))
                return $"\"{Quote(first, last, text)}\" is not a Harptos date: every month has thirty days";
            if (MonthAfter().Match(after) is { Success: true } month)
            {
                // A range with a month at both ends ("the 5th of Flamerule to the 9th of Eleasis, 1493 DR") takes its year at its end.
                string rest = after[month.Length..];
                if (!YearAfter().IsMatch(rest) && !RangeJoint().IsMatch(rest))
                    return $"\"{Quote(first, last, text)}{month.Value}\" has no year: write the full in-world date with its year (<year> DR)";
            }
            else if (MonthBefore().Match(text[..first.Index]) is { Success: true } before)
            {
                if (!YearAfter().IsMatch(after) && !RangeJoint().IsMatch(after))
                    return $"\"{before.Value}{text[first.Index..(last.Index + last.Length)]}\" has no year: write the full in-world date with its year (<year> DR)";
            }
        }
        return null;
    }

    /// <summary><c>the</c> right before a day: <c>on the 14th</c>.</summary>
    [GeneratedRegex(@"\bthe\s+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex TheBefore();

    /// <summary>
    /// The warning for a text, or null: the first <c>the</c> and ordinal with no month next to it (<c>ready on the
    /// 14th</c>), which may be a day with no month. Not a refusal: the ordinal may not be a date at all (the player's
    /// ruling, T052). Words in quotation marks are not looked at, nor a run of ordinals none of which is from 1 to 30,
    /// as no day of a month is (<c>the 58th informant</c>, spec 047).
    /// </summary>
    /// <param name="text">The text of a value, entry, limit or <c>when</c> note.</param>
    public static string? Warning(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        text = Quoted().Replace(text, q => new string(' ', q.Length));
        var days = Ordinal().Matches(text);
        for (int i = 0; i < days.Count; i++)
        {
            int start = i;
            var first = days[i];
            var last = first;
            while (i + 1 < days.Count && RangeJoint().Match(text[(last.Index + last.Length)..]) is { Success: true } joint
                   && last.Index + last.Length + joint.Length == days[i + 1].Index)
                last = days[++i];
            string before = text[..first.Index];
            // A month of the Harptos calendar has thirty days, so an ordinal above 30 is not a day ("the 58th informant",
            // #303): a run with no day in it is no date.
            if (!Enumerable.Range(start, i - start + 1).Any(k => IsDay(days[k])))
                continue;
            if (MonthAfter().IsMatch(text[(last.Index + last.Length)..]) || MonthBefore().IsMatch(before) || !TheBefore().IsMatch(before))
                continue;
            string day = last.Groups["day"].Value;
            return $"\"{Quote(first, last, text)}\" has no month: if it is a date, write its month and year (the {day} of <month>, <year> DR)";
        }
        return null;
    }

    /// <summary>Whether an ordinal can be a day of a month: 1 to 30, as each Harptos month has thirty days.</summary>
    /// <param name="ordinal">The ordinal's match.</param>
    static bool IsDay(Match ordinal) =>
        int.TryParse(ordinal.Groups["day"].Value[..^2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int day) && day is >= 1 and <= 30;

    /// <summary>The words of a date as the text has them, from its first day to its last, with <c>the</c> before it when there is one.</summary>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last day.</param>
    /// <param name="text">The text.</param>
    static string Quote(Match first, Match last, string text)
    {
        int start = first.Index >= 4 && text.AsSpan(first.Index - 4, 4).Equals("the ", StringComparison.OrdinalIgnoreCase) ? first.Index - 4 : first.Index;
        return text[start..(last.Index + last.Length)];
    }
}
