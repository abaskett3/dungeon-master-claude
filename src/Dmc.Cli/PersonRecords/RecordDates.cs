using System.Text.RegularExpressions;

namespace Dmc.PersonRecords;

/// <summary>
/// The full-date rule (spec 036 FR-005, data-model.md § Full dates): a date in a record's text holds its year, and is a
/// day of the campaign's calendar (spec 037 FR-007, spec 056: no day past its own month's last, no day number on a named day).
/// A date is an ordinal day next to a month of that calendar: <c>the 14th of Eleasis</c>, <c>14th Eleasis</c>,
/// <c>Eleasis 14th</c>, or a range that ends in one (<c>the 8th to the 10th of Flamerule</c>); it needs a year after it
/// (<c>the 14th of Eleasis, 1493 DR</c>). Any other ordinal is not a date (<c>5th level</c>, <c>the 58th informant</c>,
/// and a day alone, <c>ready on the 14th</c>: the player's ruling on the code review of PR 304, ASSUMED).
/// </summary>
internal static partial class RecordDates
{
    /// <summary>The regular expressions of one calendar's names, built once for it.</summary>
    /// <param name="FestivalAfter">A named day right after a day: <c>the 2nd of Midsummer</c>, which is no date (spec 037 FR-007).</param>
    /// <param name="MonthAfter">A month right after a day, with an optional comma and <c>of</c>: <c>the 14th of Eleasis</c>, <c>14th Eleasis</c>.</param>
    /// <param name="MonthBefore">A month right before a day: <c>Eleasis 14th</c>.</param>
    /// <param name="YearAfter">A year within three words after a date: three or four digits, or up to four with the era.</param>
    sealed record Names(Regex FestivalAfter, Regex MonthAfter, Regex MonthBefore, Regex YearAfter);

    /// <summary>The names of each calendar met so far.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Calendar.CalendarSystem, Names> _names = [];

    /// <summary>The regular expressions of a calendar's names.</summary>
    /// <param name="calendar">The calendar.</param>
    static Names NamesOf(Calendar.CalendarSystem calendar) => _names.GetValue(calendar, c => new Names(
        new Regex(@"^,?\s+(?:of\s+)?(?:" + (c.NamedDays.Count > 0 ? c.NamedDayNames : "(?!)") + @")\b", RegexOptions.CultureInvariant),
        new Regex(@"^,?\s+(?:of\s+)?(?:" + c.MonthNames + @")\b", RegexOptions.CultureInvariant),
        new Regex(@"\b(?:" + c.MonthNames + @")\s+(?:the\s+)?$", RegexOptions.CultureInvariant),
        new Regex(@"^(?:[,\s]+[\p{L}'’]+){0,3}?[,\s]+(?:\d{3,4}\b|\d{1,4}\s*" + c.EraPattern + @")", RegexOptions.CultureInvariant)));

    /// <summary>An ordinal day: one or two digits and <c>st</c>, <c>nd</c>, <c>rd</c> or <c>th</c>, as a whole word.</summary>
    [GeneratedRegex(@"(?<![\w.])(?<day>\d{1,2}(?:st|nd|rd|th))\b", RegexOptions.CultureInvariant)]
    private static partial Regex Ordinal();

    /// <summary>
    /// The joint of a range of days, after the first: up to two lower-case words (<c>the 14th night to the 18th</c>, T034),
    /// then <c>to</c>, <c>and</c>, <c>or</c>, <c>through</c> or a dash, and an optional <c>the</c>.
    /// </summary>
    [GeneratedRegex(@"^(?:\s+\p{Ll}+){0,2}?\s*(?:to|and|or|through|-|–|—)\s*(?:the\s+)?(?=\d{1,2}(?:st|nd|rd|th)\b)", RegexOptions.CultureInvariant)]
    private static partial Regex RangeJoint();

    /// <summary>A quotation: straight or curly double quotation marks and what they hold.</summary>
    [GeneratedRegex("\"[^\"]*\"|“[^”]*”", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();

    /// <summary>What is wrong with the dates in a text, or null when every date has its year: the first date with none.</summary>
    /// <param name="text">The text of a value, entry, limit or <c>when</c> note.</param>
    /// <param name="calendar">The campaign's calendar; the default when none is given.</param>
    public static string? Error(string? text, Calendar.CalendarSystem? calendar = null)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var c = calendar ?? Calendar.CalendarSystem.Default;
        var (festivalAfter, monthAfter, monthBefore, yearAfter) = NamesOf(c);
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
            if (festivalAfter.Match(after) is { Success: true } festival)
                return $"\"{Quote(first, last, text)}{festival.Value}\" is not a {c.Name} date: a festival day has no day number (write \"{Bare(festival.Value)}{YearOf(after[festival.Length..], c)}\")";
            // The month next to the days, after them or before them, and how many days it has.
            string? monthName = monthAfter.Match(after) is { Success: true } next ? Bare(next.Value)
                : monthBefore.Match(text[..first.Index]) is { Success: true } prior ? Regex.Replace(prior.Value, @"\s+(?:the\s+)?$", "") : null;
            int length = monthName is null ? 0 : c.DaysOfMonth(c.MonthIndex(monthName));
            if (length > 0 && Enumerable.Range(0, days.Count).Where(k => days[k].Index >= first.Index && days[k].Index <= last.Index).Any(k => !IsDay(days[k], length)))
                return $"\"{Quote(first, last, text)}\" is not a {c.Name} date: " + (c.EvenMonths
                    ? $"every month has {Calendar.CalendarSystem.Words(c.LongestMonth)} days"
                    : $"{c.Months[c.MonthIndex(monthName!) - 1]} has {Calendar.CalendarSystem.Words(length)} days");
            if (monthAfter.Match(after) is { Success: true } month)
            {
                // A range with a month at both ends ("the 5th of Flamerule to the 9th of Eleasis, 1493 DR") takes its year at its end.
                string rest = after[month.Length..];
                if (!yearAfter.IsMatch(rest) && !RangeJoint().IsMatch(rest))
                    return $"\"{Quote(first, last, text)}{month.Value}\" has no year: write the full in-world date with its year (<year> {c.Era})";
            }
            else if (monthBefore.Match(text[..first.Index]) is { Success: true } before)
            {
                if (!yearAfter.IsMatch(after) && !RangeJoint().IsMatch(after))
                    return $"\"{before.Value}{text[first.Index..(last.Index + last.Length)]}\" has no year: write the full in-world date with its year (<year> {c.Era})";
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
    /// <param name="calendar">The campaign's calendar; the default when none is given.</param>
    public static string? Warning(string? text, Calendar.CalendarSystem? calendar = null)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        var c = calendar ?? Calendar.CalendarSystem.Default;
        var names = NamesOf(c);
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
            // No month of the calendar is longer than its longest, so a larger ordinal is not a day ("the 58th informant",
            // #303): a run with no day in it is no date.
            if (!Enumerable.Range(start, i - start + 1).Any(k => IsDay(days[k], c.LongestMonth)))
                continue;
            if (names.MonthAfter.IsMatch(text[(last.Index + last.Length)..]) || names.MonthBefore.IsMatch(before) || !TheBefore().IsMatch(before))
                continue;
            string day = last.Groups["day"].Value;
            return $"\"{Quote(first, last, text)}\" has no month: if it is a date, write its month and year (the {day} of <month>, <year> {c.Era})";
        }
        return null;
    }

    /// <summary>Whether an ordinal can be a day of a month that has a number of days: from 1 to that number.</summary>
    /// <param name="ordinal">The ordinal's match.</param>
    /// <param name="days">The month's days: its own, or the calendar's longest month for any month.</param>
    static bool IsDay(Match ordinal, int days) =>
        int.TryParse(ordinal.Groups["day"].Value[..^2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int day) && day >= 1 && day <= days;

    /// <summary>A named day's words without the comma, <c>of</c> and spaces before them: <c>, of Midsummer</c> → <c>Midsummer</c>.</summary>
    /// <param name="matched">The words as matched after a day.</param>
    static string Bare(string matched) => Regex.Replace(matched, @"^,?\s+(?:of\s+)?", "");

    /// <summary>The year written after a named day, as <c>, 1493 DR</c>, or <c>, &lt;year&gt; DR</c> when none is.</summary>
    /// <param name="rest">The text after the named day.</param>
    /// <param name="calendar">The calendar.</param>
    static string YearOf(string rest, Calendar.CalendarSystem calendar)
    {
        var m = Regex.Match(rest, @"^,?\s+(\d{1,4})\b", RegexOptions.CultureInvariant);
        return $", {(m.Success ? m.Groups[1].Value : "<year>")} {calendar.Era}";
    }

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
