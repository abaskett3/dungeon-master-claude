using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Dmc.Calendar;

/// <summary>
/// A day of the Harptos calendar (spec 037 FR-001): a year in DR and the day of that year, from 1 (the 1st of Hammer)
/// to 365, or 366 in a year with Shieldmeet. Two dates compare by year, then day.
/// </summary>
/// <param name="Year">The year, in DR.</param>
/// <param name="DayOfYear">The day of the year, from 1.</param>
internal readonly record struct HarptosDate(int Year, int DayOfYear) : IComparable<HarptosDate>
{
    /// <inheritdoc />
    public int CompareTo(HarptosDate other) => (Year, DayOfYear).CompareTo((other.Year, other.DayOfYear));

    /// <summary>Whether one date is before another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator <(HarptosDate a, HarptosDate b) => a.CompareTo(b) < 0;

    /// <summary>Whether one date is after another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator >(HarptosDate a, HarptosDate b) => a.CompareTo(b) > 0;

    /// <summary>Whether one date is on or before another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator <=(HarptosDate a, HarptosDate b) => a.CompareTo(b) <= 0;

    /// <summary>Whether one date is on or after another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator >=(HarptosDate a, HarptosDate b) => a.CompareTo(b) >= 0;

    /// <summary>The date a number of days later (earlier when negative), across years.</summary>
    /// <param name="days">The days to add.</param>
    public HarptosDate AddDays(int days) => Harptos.FromAbsolute(Harptos.Absolute(this) + days);

    /// <summary>The date as the kit writes it: <c>the 12th of Eleint, 1493 DR</c>, or <c>Midsummer, 1493 DR</c>.</summary>
    public override string ToString() => Harptos.Text(this);
}

/// <summary>
/// The Harptos calendar (spec 037 FR-001, <c>kit/calendar.md</c>): twelve months of 30 days and five festival days that
/// belong to no month (Midwinter after the 30th of Hammer, Greengrass after Tarsakh, Midsummer after Flamerule,
/// Highharvestide after Eleint, the Feast of the Moon after Uktar), with Shieldmeet after Midsummer in a year divisible
/// by four; years in DR; seven-day weeks, Monday to Sunday, that run through festival days and Shieldmeet (the player's
/// ruling, 2026-11-28). It holds the arithmetic only: the campaign's weekday reference is in <c>calendar.json</c>
/// (<see cref="CalendarFile"/>).
/// </summary>
internal static partial class Harptos
{
    /// <summary>The twelve months, in order.</summary>
    public static readonly IReadOnlyList<string> Months =
        ["Hammer", "Alturiak", "Ches", "Tarsakh", "Mirtul", "Kythorn", "Flamerule", "Eleasis", "Eleint", "Marpenoth", "Uktar", "Nightal"];

    /// <summary>The festival days, in the year's order, each with the month it follows (1 to 12); Shieldmeet follows Midsummer.</summary>
    public static readonly IReadOnlyList<(string Name, int After)> Festivals =
        [("Midwinter", 1), ("Greengrass", 4), ("Midsummer", 7), ("Shieldmeet", 7), ("Highharvestide", 9), ("the Feast of the Moon", 11)];

    /// <summary>The days of the week, Monday first.</summary>
    public static readonly IReadOnlyList<string> Weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    /// <summary>Whether a year has Shieldmeet: one divisible by four.</summary>
    /// <param name="year">The year, in DR.</param>
    public static bool IsLeap(int year) => year % 4 == 0;

    /// <summary>The days of a year: 365, or 366 with Shieldmeet.</summary>
    /// <param name="year">The year, in DR.</param>
    public static int DaysIn(int year) => IsLeap(year) ? 366 : 365;

    /// <summary>One slot of a year: a month of 30 days, or a festival day.</summary>
    /// <param name="Month">The month, 1 to 12, or 0 for a festival.</param>
    /// <param name="Festival">The festival's name, or null for a month.</param>
    /// <param name="First">The slot's first day of the year.</param>
    /// <param name="Length">30 for a month, 1 for a festival.</param>
    private readonly record struct Slot(int Month, string? Festival, int First, int Length);

    /// <summary>The slots of a year in order.</summary>
    /// <param name="leap">Whether the year has Shieldmeet.</param>
    private static List<Slot> Slots(bool leap)
    {
        var slots = new List<Slot>();
        int day = 1;
        for (int month = 1; month <= 12; month++)
        {
            slots.Add(new Slot(month, null, day, 30));
            day += 30;
            foreach (var (name, after) in Festivals)
                if (after == month && (name != "Shieldmeet" || leap))
                {
                    slots.Add(new Slot(0, name, day, 1));
                    day++;
                }
        }
        return slots;
    }

    /// <summary>The slots of a common year.</summary>
    private static readonly List<Slot> Common = Slots(false);

    /// <summary>The slots of a year with Shieldmeet.</summary>
    private static readonly List<Slot> Leap = Slots(true);

    /// <summary>The date of a day of a month, or null when there is no such day (a day outside 1 to 30, a month outside 1 to 12).</summary>
    /// <param name="year">The year, in DR.</param>
    /// <param name="month">The month, 1 to 12.</param>
    /// <param name="day">The day, 1 to 30.</param>
    public static HarptosDate? FromMonth(int year, int month, int day)
    {
        if (month is < 1 or > 12 || day is < 1 or > 30)
            return null;
        var slot = (IsLeap(year) ? Leap : Common).First(s => s.Month == month);
        return new HarptosDate(year, slot.First + day - 1);
    }

    /// <summary>The date of a festival day, or null when the name is none or the year has no Shieldmeet.</summary>
    /// <param name="year">The year, in DR.</param>
    /// <param name="festival">The festival's name, with or without <c>the</c>, in any case.</param>
    public static HarptosDate? FromFestival(int year, string festival)
    {
        string name = FestivalName(festival) ?? "";
        foreach (var slot in IsLeap(year) ? Leap : Common)
            if (slot.Festival == name)
                return new HarptosDate(year, slot.First);
        return null;
    }

    /// <summary>A festival's name as the calendar writes it, or null when the text names none.</summary>
    /// <param name="text">A festival's name, with or without <c>the</c>, in any case.</param>
    public static string? FestivalName(string text)
    {
        string t = text.Trim();
        if (t.StartsWith("the ", StringComparison.OrdinalIgnoreCase))
            t = t[4..];
        foreach (var (name, _) in Festivals)
        {
            string bare = name.StartsWith("the ", StringComparison.Ordinal) ? name[4..] : name;
            if (string.Equals(bare, t, StringComparison.OrdinalIgnoreCase))
                return name;
        }
        return null;
    }

    /// <summary>A date's month and day, or its festival.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The month (0 on a festival), the day of the month (0 on a festival), and the festival's name or null.</returns>
    public static (int Month, int Day, string? Festival) Parts(HarptosDate date)
    {
        foreach (var slot in IsLeap(date.Year) ? Leap : Common)
            if (date.DayOfYear >= slot.First && date.DayOfYear < slot.First + slot.Length)
                return slot.Festival is null ? (slot.Month, date.DayOfYear - slot.First + 1, null) : (0, 0, slot.Festival);
        throw new ArgumentOutOfRangeException(nameof(date), date.DayOfYear, "no such day of the year");
    }

    /// <summary>A date as the kit writes it, with no weekday: <c>the 12th of Eleint, 1493 DR</c>, or <c>Midsummer, 1493 DR</c>.</summary>
    /// <param name="date">The date.</param>
    public static string Text(HarptosDate date)
    {
        var (month, day, festival) = Parts(date);
        string year = date.Year.ToString(CultureInfo.InvariantCulture);
        return festival is null ? $"the {Ordinal(day)} of {Months[month - 1]}, {year} DR" : $"{festival}, {year} DR";
    }

    /// <summary>A date with its weekday: <c>Wednesday the 12th of Eleint, 1493 DR</c>, or <c>Monday, Highharvestide, 1493 DR</c>.</summary>
    /// <param name="date">The date.</param>
    /// <param name="reference">The campaign's weekday reference.</param>
    public static string FullText(HarptosDate date, WeekdayReference reference)
    {
        string weekday = Weekday(date, reference);
        string text = Text(date);
        return text.StartsWith("the ", StringComparison.Ordinal) ? $"{weekday} {text}" : $"{weekday}, {text}";
    }

    /// <summary>A day number as an ordinal: <c>1st</c>, <c>2nd</c>, <c>3rd</c>, <c>11th</c>, <c>22nd</c>.</summary>
    /// <param name="n">The number.</param>
    public static string Ordinal(int n)
    {
        string suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + suffix;
    }

    /// <summary>The days from the 1st of Hammer, 0 DR, to a date: a count to subtract one date from another.</summary>
    /// <param name="date">The date.</param>
    public static long Absolute(HarptosDate date)
    {
        long y = date.Year;
        // Years 0 to y-1 hold one Shieldmeet for each multiple of four among them; floor division keeps it right below 0.
        long leaps = y > 0 ? (y + 3) / 4 : y / 4;
        return 365 * y + leaps + date.DayOfYear - 1;
    }

    /// <summary>The date of a day count from the 1st of Hammer, 0 DR (<see cref="Absolute"/>).</summary>
    /// <param name="absolute">The day count.</param>
    public static HarptosDate FromAbsolute(long absolute)
    {
        int year = (int)Math.Floor(absolute / 365.25);
        while (Absolute(new HarptosDate(year, 1)) > absolute)
            year--;
        while (Absolute(new HarptosDate(year + 1, 1)) <= absolute)
            year++;
        return new HarptosDate(year, (int)(absolute - Absolute(new HarptosDate(year, 1))) + 1);
    }

    /// <summary>The days from one date to another: positive when <paramref name="to"/> is later.</summary>
    /// <param name="from">The first date.</param>
    /// <param name="to">The second date.</param>
    public static long DaysBetween(HarptosDate from, HarptosDate to) => Absolute(to) - Absolute(from);

    /// <summary>A date's weekday, counted from the campaign's reference; the weeks run through festival days.</summary>
    /// <param name="date">The date.</param>
    /// <param name="reference">The campaign's weekday reference.</param>
    public static string Weekday(HarptosDate date, WeekdayReference reference)
    {
        long offset = DaysBetween(reference.Date, date) % 7;
        int index = (int)((reference.Weekday + offset + 7) % 7);
        return Weekdays[index];
    }

    /// <summary>The index of a weekday's name, Monday 0, or -1 when the text is none.</summary>
    /// <param name="name">The name, in any case.</param>
    public static int WeekdayIndex(string name)
    {
        for (int i = 0; i < Weekdays.Count; i++)
            if (string.Equals(Weekdays[i], name.Trim(), StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>
    /// The end of a range's first part right before a date (<c>the 8th to </c>, <c>the 5th of Flamerule – </c>): the
    /// date is the range's end, and gets no weekday of its own (code review of PR 330).
    /// </summary>
    [GeneratedRegex(@"(?:\d{1,2}(?:st|nd|rd|th)|\b(?:" + MonthNames + "|" + FestivalNames + @"))(?:,?\s+\d{3,4}(?:\s*DR)?)?\s*(?:\bto|\bthrough|\band|\bor|-|–|—)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex RangeBefore();

    /// <summary>The month names, as a regular expression's alternation.</summary>
    private const string MonthNames = "Hammer|Alturiak|Ches|Tarsakh|Mirtul|Kythorn|Flamerule|Eleasis|Eleint|Marpenoth|Uktar|Nightal";

    /// <summary>The festival names, as a regular expression's alternation.</summary>
    internal const string FestivalNames = "Midwinter|Greengrass|Midsummer|Shieldmeet|Highharvestide|(?:the\\s+)?Feast\\s+of\\s+the\\s+Moon";

    /// <summary>The weekday names, as a regular expression's alternation.</summary>
    private const string WeekdayNames = "Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday";

    /// <summary>
    /// A date's year after it (code review of PR 330): a number with <c>DR</c> right after the date or up to three words
    /// on (<c>, 1493 DR</c>, <c>, dusk, 1492 DR</c>), or four digits right after it and before punctuation or the end
    /// (<c> 1492, at dusk</c>). A bare count is no year (<c>the 3rd of Ches, 120 orcs</c>).
    /// </summary>
    internal const string YearForm = @"(?:[,\s]+[\p{L}'’]+){0,3}?,?\s+(?<y>\d{3,4})\s*DR\b|,?\s+(?<y>\d{4})(?=\s*(?:$|[,.;:)\]]))";

    /// <summary>
    /// A date in a text: an optional weekday, then a day and its month (<c>the 12th of Eleint</c>, <c>12th Eleint</c>),
    /// a month and its day (<c>Eleint 12th</c>), or a festival day; then an optional year (<c>, 1493 DR</c>,
    /// <c> 1493</c>).
    /// </summary>
    [GeneratedRegex(
        @"(?<weekday>\b(?:" + WeekdayNames + @"),?\s+)?" +
        @"(?:(?<the>\bthe\s+)?(?<day>(?<![\w.])\d{1,2})(?:st|nd|rd|th),?\s+(?:of\s+)?(?<month>" + MonthNames + @")\b" +
        @"|\b(?<month2>" + MonthNames + @")\s+(?:the\s+)?(?<day2>\d{1,2})(?:st|nd|rd|th)\b" +
        @"|\b(?<festival>" + FestivalNames + @")\b)" +
        @"(?<year>" + YearForm + ")?",
        RegexOptions.CultureInvariant)]
    private static partial Regex DateInText();

    /// <summary>One date found in a text.</summary>
    /// <param name="Index">Where its words start, weekday included.</param>
    /// <param name="Length">How long its words are.</param>
    /// <param name="Date">The date when the text gives a year, else null.</param>
    /// <param name="Month">The month, 1 to 12, or 0 for a festival.</param>
    /// <param name="Day">The day of the month, or 0 for a festival.</param>
    /// <param name="Festival">The festival's name, or null.</param>
    /// <param name="HasWeekday">Whether a weekday is written before it.</param>
    /// <param name="DateStart">Where the date's words start after any weekday.</param>
    /// <param name="HasYear">Whether a year follows it, whether or not the day exists in that year.</param>
    internal readonly record struct Found(int Index, int Length, HarptosDate? Date, int Month, int Day, string? Festival, bool HasWeekday, int DateStart, bool HasYear = false);

    /// <summary>
    /// The dates in a text, in order. A day outside 1 to 30 is found but has no date. A festival name with no year is
    /// found too (a holiday's name, not a date, to the year rule).
    /// </summary>
    /// <param name="text">The text.</param>
    public static List<Found> Find(string? text)
    {
        var found = new List<Found>();
        if (string.IsNullOrEmpty(text))
            return found;
        foreach (Match m in DateInText().Matches(text))
        {
            int? year = m.Groups["y"].Success && int.TryParse(m.Groups["y"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int y) ? y : null;
            int month = 0, day = 0;
            string? festival = null;
            HarptosDate? date = null;
            if (m.Groups["festival"].Success)
            {
                festival = FestivalName(Regex.Replace(m.Groups["festival"].Value, @"\s+", " "));
                if (year is { } fy && festival is not null)
                    date = FromFestival(fy, festival);
            }
            else
            {
                month = MonthIndex(m.Groups["month"].Success ? m.Groups["month"].Value : m.Groups["month2"].Value);
                day = int.Parse(m.Groups["day"].Success ? m.Groups["day"].Value : m.Groups["day2"].Value, CultureInfo.InvariantCulture);
                if (year is { } my)
                    date = FromMonth(my, month, day);
            }
            bool weekday = m.Groups["weekday"].Success;
            int start = weekday ? m.Groups["weekday"].Index + m.Groups["weekday"].Length : m.Index;
            found.Add(new Found(m.Index, m.Length, date, month, day, festival, weekday, start, year is not null));
        }
        return found;
    }

    /// <summary>The first date in a text that has a year, or null.</summary>
    /// <param name="text">The text.</param>
    public static HarptosDate? First(string? text) => Find(text).Select(f => f.Date).FirstOrDefault(d => d is not null);

    /// <summary>A month's number from its name, 1 to 12, or 0.</summary>
    /// <param name="name">The name.</param>
    public static int MonthIndex(string name)
    {
        for (int i = 0; i < Months.Count; i++)
            if (string.Equals(Months[i], name, StringComparison.Ordinal))
                return i + 1;
        return 0;
    }

    /// <summary>
    /// A text with each of its dates written full (spec 037 FR-010): a date with its year gains its weekday, counted from
    /// the campaign's reference (<c>the 30th of Eleint, 1493 DR</c> → <c>Sunday the 30th of Eleint, 1493 DR</c>). A date
    /// that already carries a weekday, or has no year, is left as written: <c>dmc</c> returns what it can compute and
    /// decides nothing. With no reference the text is returned as it is.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="reference">The campaign's weekday reference, or null.</param>
    public static string Full(string text, WeekdayReference? reference)
    {
        if (reference is not { } r || string.IsNullOrEmpty(text))
            return text;
        var dates = Find(text);
        if (dates.Count == 0)
            return text;
        var sb = new StringBuilder(text.Length + 16 * dates.Count);
        int at = 0;
        foreach (var f in dates)
        {
            if (f.HasWeekday || f.Date is not { } date || RangeBefore().IsMatch(text.AsSpan(0, f.DateStart)))
                continue;
            sb.Append(text, at, f.DateStart - at);
            string weekday = Weekday(date, r);
            sb.Append(weekday).Append(f.Festival is null && text.AsSpan(f.DateStart).StartsWith("the ", StringComparison.Ordinal) ? " " : ", ");
            at = f.DateStart;
        }
        sb.Append(text, at, text.Length - at);
        return sb.ToString();
    }
}

/// <summary>A campaign's weekday reference: one date whose weekday is known, from which every other is counted.</summary>
/// <param name="Date">The date.</param>
/// <param name="Weekday">Its weekday, Monday 0.</param>
internal readonly record struct WeekdayReference(HarptosDate Date, int Weekday);
