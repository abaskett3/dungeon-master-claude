using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dmc.Calendar;

/// <summary>
/// A day of a campaign's calendar (spec 037 FR-001, spec 056): a year and the day of that year, from 1. Two dates
/// compare by year, then day. Which day of which month it is, and how to write it, is its <see cref="CalendarSystem"/>'s.
/// </summary>
/// <param name="Year">The year, in the calendar's era.</param>
/// <param name="DayOfYear">The day of the year, from 1.</param>
internal readonly record struct CalendarDate(int Year, int DayOfYear) : IComparable<CalendarDate>
{
    /// <inheritdoc />
    public int CompareTo(CalendarDate other) => (Year, DayOfYear).CompareTo((other.Year, other.DayOfYear));

    /// <summary>Whether one date is before another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator <(CalendarDate a, CalendarDate b) => a.CompareTo(b) < 0;

    /// <summary>Whether one date is after another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator >(CalendarDate a, CalendarDate b) => a.CompareTo(b) > 0;

    /// <summary>Whether one date is on or before another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator <=(CalendarDate a, CalendarDate b) => a.CompareTo(b) <= 0;

    /// <summary>Whether one date is on or after another.</summary>
    /// <param name="a">The first date.</param>
    /// <param name="b">The second date.</param>
    public static bool operator >=(CalendarDate a, CalendarDate b) => a.CompareTo(b) >= 0;
}

/// <summary>
/// A calendar built from its definition (spec 056, <c>kit/templates/calendar.md</c>): the months of a year in order,
/// each with its days, where a month of one day is a named day written by its name (Harptos's festival days); an
/// optional leap day after a named month every so many years; an era written after the year; and an optional week, which
/// runs through every day of the year from the campaign's weekday reference, or with <c>monthly</c> starts again on the
/// 1st of every month that is not a festival. It holds the arithmetic and the reading and writing of dates only, and
/// no calendar of its own: the kit's definitions are in <c>kit/templates/calendars/</c>, and a campaign names one, or
/// writes its own, in <c>calendar.json</c> (<see cref="CalendarFile"/>).
/// </summary>
internal sealed class CalendarSystem
{
    /// <summary>The name of the shipped calendar a campaign keeps when its <c>calendar.json</c> names none (the player, 2026-12-07).</summary>
    public const string DefaultName = "harptos";

    /// <summary>The folder of the shipped definitions among the generated files.</summary>
    const string ShippedFolder = "templates/calendars/";

    /// <summary>One entry of a year: a month, a festival of several days, or a named day (one day).</summary>
    /// <param name="Name">The name, as written.</param>
    /// <param name="Days">How many days it has.</param>
    /// <param name="Festival">Whether it is a festival, which a monthly week leaves out.</param>
    internal readonly record struct Entry(string Name, int Days, bool Festival);

    /// <summary>One slot of a year: an entry placed at its first day of the year.</summary>
    /// <param name="Month">The month's number, from 1, among the entries of more than one day; 0 for a named day.</param>
    /// <param name="Entry">The entry.</param>
    /// <param name="First">The slot's first day of the year.</param>
    readonly record struct Slot(int Month, Entry Entry, int First)
    {
        /// <summary>The named day's name, or null for a month.</summary>
        public string? Named => Month == 0 ? Entry.Name : null;
    }

    /// <summary>The calendar's name, for messages: <c>Harptos</c>.</summary>
    public string Name { get; }

    /// <summary>The era written after a year: <c>DR</c>.</summary>
    public string Era { get; }

    /// <summary>The months: the entries of more than one day, in order, numbered from 1 by their place here.</summary>
    public IReadOnlyList<string> Months { get; }

    /// <summary>The named days (one-day entries and the leap day), in the year's order.</summary>
    public IReadOnlyList<string> NamedDays { get; }

    /// <summary>The days of the week in order, or empty when the calendar has no week.</summary>
    public IReadOnlyList<string> Weekdays { get; }

    /// <summary>Whether the week starts again on the 1st of each month that is not a festival.</summary>
    public bool MonthlyWeek { get; }

    /// <summary>The most days any month has: a larger ordinal is no day of a month.</summary>
    public int LongestMonth { get; }

    /// <summary>Whether every month has the same number of days.</summary>
    public bool EvenMonths { get; }

    /// <summary>The leap day's name, or null.</summary>
    public string? LeapName { get; }

    /// <summary>A leap year comes every this many years; 0 for none.</summary>
    public int LeapEvery => _leapEvery;

    /// <summary>The backing field of <see cref="LeapEvery"/>.</summary>
    readonly int _leapEvery;

    /// <summary>The slots of a common year, and of a leap year.</summary>
    readonly List<Slot> _common, _leap;

    /// <summary>The days of a common year.</summary>
    readonly int _commonDays;

    /// <summary>The month names as a regular expression's alternation, longest first.</summary>
    internal string MonthNames { get; }

    /// <summary>The named days as a regular expression's alternation, a leading <c>the</c> optional, longest first.</summary>
    internal string NamedDayNames { get; }

    /// <summary>
    /// A date's year after it (code review of PR 330): a number of up to four digits with the era, right after the date or
    /// up to three words on (<c>, 1493 DR</c>, <c>, dusk, 1492 DR</c>, <c>, 12 AT</c>), or four digits right after it and before punctuation or the end
    /// (<c> 1492, at dusk</c>). A bare count is no year (<c>the 3rd of Ches, 120 orcs</c>).
    /// </summary>
    internal string YearForm { get; }

    /// <summary>A date in a text, built from the names (see <see cref="Find"/>).</summary>
    readonly Regex _dateInText;

    /// <summary>The end of a range's first part right before a date: the date is the range's end, and gets no weekday.</summary>
    readonly Regex _rangeBefore;

    /// <summary>Builds a calendar from its parts, checked: every name once, every month of at least one day, an era.</summary>
    /// <param name="name">The calendar's name.</param>
    /// <param name="era">The era.</param>
    /// <param name="entries">The year's entries in order.</param>
    /// <param name="leap">The leap day's name, the entry it follows, and how often; null for none.</param>
    /// <param name="weekdays">The days of the week, or empty.</param>
    /// <param name="monthlyWeek">Whether the week starts again each month.</param>
    /// <exception cref="DmcException">The parts do not make a calendar.</exception>
    public CalendarSystem(string name, string era, IReadOnlyList<Entry> entries, (string Name, string After, int Every)? leap,
        IReadOnlyList<string> weekdays, bool monthlyWeek)
    {
        if (string.IsNullOrWhiteSpace(era))
            throw new DmcException($"calendar \"{name}\": no \"era\" (the letters written after a year)");
        if (entries.Count == 0)
            throw new DmcException($"calendar \"{name}\": no months");
        if (entries.FirstOrDefault(e => e.Days < 1 || string.IsNullOrWhiteSpace(e.Name)) is { Name: not null } bad)
            throw new DmcException($"calendar \"{name}\": the month \"{bad.Name}\" has no name or no days");
        var names = entries.Select(e => e.Name).Concat(leap is { } l ? [l.Name] : []).Concat(weekdays).ToList();
        if (names.GroupBy(n => Bare(n), StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
            throw new DmcException($"calendar \"{name}\": \"{twice.Key}\" is named twice");
        if (!entries.Any(e => e.Days > 1))
            throw new DmcException($"calendar \"{name}\": no month of more than one day");
        Name = name;
        Era = era.Trim();
        Months = [.. entries.Where(e => e.Days > 1).Select(e => e.Name)];
        Weekdays = [.. weekdays];
        MonthlyWeek = monthlyWeek && weekdays.Count > 0;
        LongestMonth = entries.Where(e => e.Days > 1).Max(e => e.Days);
        EvenMonths = entries.Where(e => e.Days > 1).Select(e => e.Days).Distinct().Count() == 1;
        if (leap is { } lp)
        {
            if (lp.Every < 1)
                throw new DmcException($"calendar \"{name}\": the leap day comes every {lp.Every} years");
            if (!entries.Any(e => e.Name == lp.After))
                throw new DmcException($"calendar \"{name}\": the leap day follows \"{lp.After}\", which is not a month");
            LeapName = lp.Name;
            _leapEvery = lp.Every;
        }
        _common = Slots(entries, leap, false);
        _leap = Slots(entries, leap, true);
        _commonDays = entries.Sum(e => e.Days);
        NamedDays = [.. _leap.Where(s => s.Month == 0).Select(s => s.Entry.Name)];
        MonthNames = Alternation(Months);
        NamedDayNames = string.Join('|', NamedDays.OrderByDescending(n => n.Length).Select(n =>
            n.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? @"(?:the\s+)?" + Pattern(n[4..]) : Pattern(n)));
        string eraPattern = EraPattern;
        YearForm = @"(?:[,\s]+[\p{L}'’]+){0,3}?,?\s+(?<y>\d{1,4})\s*" + eraPattern + @"|,?\s+(?<y>\d{4})(?=\s*(?:$|[,.;:)\]]))";
        string weekdayNames = weekdays.Count > 0 ? Alternation(weekdays) : "(?!)";
        string named = NamedDays.Count > 0 ? NamedDayNames : "(?!)";
        _dateInText = new Regex(
            @"(?<weekday>\b(?:" + weekdayNames + @"),?\s+)?" +
            @"(?:(?<the>\bthe\s+)?(?<day>(?<![\w.])\d{1,2})(?:st|nd|rd|th),?\s+(?:of\s+)?(?<month>" + MonthNames + @")\b" +
            @"|\b(?<month2>" + MonthNames + @")\s+(?:the\s+)?(?<day2>\d{1,2})(?:st|nd|rd|th)\b" +
            @"|\b(?<festival>" + named + @")\b)" +
            @"(?<year>" + YearForm + ")?",
            RegexOptions.CultureInvariant);
        _rangeBefore = new Regex(
            @"(?:\d{1,2}(?:st|nd|rd|th)|\b(?:" + MonthNames + "|" + named + @"))(?:,?\s+(?:\d{1,4}\s*" + eraPattern + @"|\d{3,4}))?\s*(?:\bto|\bthrough|\band|\bor|-|–|—)\s*$",
            RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// The era as a regular expression, ending where the era does: its words as <see cref="Pattern"/> writes them, then no
    /// letter or digit, so an era that ends in a point (<c>A.R.</c>) is read before a comma or the end of a line.
    /// </summary>
    internal string EraPattern => Pattern(Era) + @"(?!\w)";

    /// <summary>A name as a regular expression: escaped, any run of spaces matching any whitespace.</summary>
    /// <param name="name">The name.</param>
    static string Pattern(string name) => string.Join(@"\s+", name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));

    /// <summary>Names as a regular expression's alternation, longest first so a longer name wins.</summary>
    /// <param name="names">The names.</param>
    static string Alternation(IEnumerable<string> names) => string.Join('|', names.OrderByDescending(n => n.Length).Select(Pattern));

    /// <summary>A name without a leading <c>the</c>.</summary>
    /// <param name="name">The name.</param>
    static string Bare(string name) => name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name[4..] : name;

    /// <summary>The slots of a year in order.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="leap">The leap day, or null.</param>
    /// <param name="leapYear">Whether the year has the leap day.</param>
    static List<Slot> Slots(IReadOnlyList<Entry> entries, (string Name, string After, int Every)? leap, bool leapYear)
    {
        var slots = new List<Slot>();
        int day = 1, month = 0;
        foreach (var entry in entries)
        {
            slots.Add(new Slot(entry.Days > 1 ? ++month : 0, entry, day));
            day += entry.Days;
            if (leap is { } l && leapYear && l.After == entry.Name)
            {
                slots.Add(new Slot(0, new Entry(l.Name, 1, true), day));
                day++;
            }
        }
        return slots;
    }

    /// <summary>The shipped calendars, by name, read once from the embedded <c>kit/templates/calendars/</c>.</summary>
    static readonly Lazy<Dictionary<string, CalendarSystem>> _shipped = new(() =>
    {
        var shipped = new Dictionary<string, CalendarSystem>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Kit.GeneratedFiles.All.Where(f => f.Path.StartsWith(ShippedFolder, StringComparison.Ordinal) && f.Path.EndsWith(".json", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(file.Bytes);
            shipped[Path.GetFileNameWithoutExtension(file.Path)] = Parse(doc.RootElement);
        }
        return shipped;
    });

    /// <summary>The names of the shipped calendars, in order.</summary>
    public static IReadOnlyList<string> ShippedNames => [.. _shipped.Value.Keys.Order(StringComparer.Ordinal)];

    /// <summary>A shipped calendar by name, or null.</summary>
    /// <param name="name">Its name: the definition's file name without <c>.json</c>.</param>
    public static CalendarSystem? Shipped(string name) => _shipped.Value.GetValueOrDefault(name);

    /// <summary>The calendar a campaign keeps when it names none: Harptos proper.</summary>
    public static CalendarSystem Default => Shipped(DefaultName) ?? throw new InvalidOperationException($"the kit has no {DefaultName} calendar");

    /// <summary>
    /// A calendar from its definition: <c>name</c>, <c>era</c>, <c>months</c> (each <c>name</c>, <c>days</c> and an
    /// optional <c>festival</c>), an optional <c>leap</c> (<c>name</c>, <c>after</c>, <c>every</c>) and an optional
    /// <c>week</c> (<c>days</c> and an optional <c>monthly</c>).
    /// </summary>
    /// <param name="e">The definition.</param>
    /// <param name="week">A week that replaces the definition's (a campaign's own), or null.</param>
    /// <exception cref="DmcException">It is no calendar.</exception>
    public static CalendarSystem Parse(JsonElement e, JsonElement? week = null)
    {
        if (e.ValueKind != JsonValueKind.Object)
            throw new DmcException("a calendar is an object with a name, an era and its months");
        string name = Str(e, "name") ?? "the campaign's";
        string era = Str(e, "era") ?? "";
        if (!e.TryGetProperty("months", out var months) || months.ValueKind != JsonValueKind.Array)
            throw new DmcException($"calendar \"{name}\": no \"months\" list");
        var entries = new List<Entry>();
        foreach (var m in months.EnumerateArray())
        {
            string? monthName = m.ValueKind == JsonValueKind.Object ? Str(m, "name") : null;
            int days = m.ValueKind == JsonValueKind.Object && m.TryGetProperty("days", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetInt32(out int n) ? n : 0;
            bool festival = m.ValueKind == JsonValueKind.Object && m.TryGetProperty("festival", out var f) && f.ValueKind == JsonValueKind.True;
            if (monthName is null)
                throw new DmcException($"calendar \"{name}\": a month has no \"name\"");
            entries.Add(new Entry(monthName, days, festival));
        }
        (string, string, int)? leap = null;
        if (e.TryGetProperty("leap", out var l) && l.ValueKind == JsonValueKind.Object)
        {
            int every = l.TryGetProperty("every", out var ev) && ev.ValueKind == JsonValueKind.Number && ev.TryGetInt32(out int k) ? k : 0;
            leap = (Str(l, "name") ?? throw new DmcException($"calendar \"{name}\": the leap day has no \"name\""),
                Str(l, "after") ?? throw new DmcException($"calendar \"{name}\": the leap day has no \"after\""), every);
        }
        var weekElement = week ?? (e.TryGetProperty("week", out var w) ? w : (JsonElement?)null);
        var (weekdays, monthly) = weekElement is { } we ? ParseWeek(we, name) : ([], false);
        return new CalendarSystem(name, era, entries, leap, weekdays, monthly);
    }

    /// <summary>A week from its definition: <c>days</c>, two or more names, and an optional <c>monthly</c>.</summary>
    /// <param name="we">The week.</param>
    /// <param name="name">The calendar's name, for messages.</param>
    /// <exception cref="DmcException">It is no week.</exception>
    public static (List<string> Days, bool Monthly) ParseWeek(JsonElement we, string name)
    {
        if (we.ValueKind != JsonValueKind.Object || !we.TryGetProperty("days", out var wd) || wd.ValueKind != JsonValueKind.Array || wd.GetArrayLength() < 2)
            throw new DmcException($"calendar \"{name}\": a week needs its \"days\", two or more");
        var days = new List<string>();
        foreach (var day in wd.EnumerateArray())
            days.Add(day.ValueKind == JsonValueKind.String && day.GetString() is { Length: > 0 } s ? s : throw new DmcException($"calendar \"{name}\": a day of the week has no name"));
        return (days, we.TryGetProperty("monthly", out var mo) && mo.ValueKind == JsonValueKind.True);
    }

    /// <summary>A string property, or null.</summary>
    /// <param name="e">The object.</param>
    /// <param name="key">The property.</param>
    static string? Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s.Trim() : null;

    /// <summary>A copy of this calendar with another week, or none.</summary>
    /// <param name="weekdays">The days of the week, or empty.</param>
    /// <param name="monthly">Whether it starts again each month.</param>
    internal CalendarSystem WithWeek(IReadOnlyList<string> weekdays, bool monthly) =>
        new(Name, Era, [.. _common.Select(s => s.Entry)], LeapName is { } n ? (n, AfterLeap(), _leapEvery) : null, weekdays, monthly);

    /// <summary>The entry the leap day follows.</summary>
    string AfterLeap() => _leap[_leap.FindIndex(s => s.Entry.Name == LeapName) - 1].Entry.Name;

    /// <summary>Whether a year has the leap day: one divisible by its count.</summary>
    /// <param name="year">The year.</param>
    public bool IsLeap(int year) => _leapEvery > 0 && year % _leapEvery == 0;

    /// <summary>The days of a year.</summary>
    /// <param name="year">The year.</param>
    public int DaysIn(int year) => IsLeap(year) ? _commonDays + 1 : _commonDays;

    /// <summary>The slots of a year.</summary>
    /// <param name="year">The year.</param>
    List<Slot> SlotsOf(int year) => IsLeap(year) ? _leap : _common;

    /// <summary>How many days a month has, or 0 when there is no such month.</summary>
    /// <param name="month">The month, from 1 (<see cref="Months"/>).</param>
    public int DaysOfMonth(int month) =>
        month < 1 || month > Months.Count ? 0 : _common.First(s => s.Month == month).Entry.Days;

    /// <summary>The date of a day of a month, or null when there is no such day.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, from 1 (<see cref="Months"/>).</param>
    /// <param name="day">The day, from 1.</param>
    public CalendarDate? FromMonth(int year, int month, int day)
    {
        if (month < 1 || month > Months.Count)
            return null;
        var slot = SlotsOf(year).First(s => s.Month == month);
        return day < 1 || day > slot.Entry.Days ? null : new CalendarDate(year, slot.First + day - 1);
    }

    /// <summary>The date of a named day, or null when the name is none or the year has no such day (a leap day).</summary>
    /// <param name="year">The year.</param>
    /// <param name="festival">The named day, with or without <c>the</c>, in any case.</param>
    public CalendarDate? FromFestival(int year, string festival)
    {
        string name = FestivalName(festival) ?? "";
        foreach (var slot in SlotsOf(year))
            if (slot.Named == name)
                return new CalendarDate(year, slot.First);
        return null;
    }

    /// <summary>A named day as the calendar writes it, or null when the text names none.</summary>
    /// <param name="text">A named day, with or without <c>the</c>, in any case, its words split by any whitespace.</param>
    public string? FestivalName(string text)
    {
        string t = Regex.Replace(text.Trim(), @"\s+", " ");
        foreach (string name in NamedDays)
            if (string.Equals(Bare(name), Bare(t), StringComparison.OrdinalIgnoreCase))
                return name;
        return null;
    }

    /// <summary>A date's month and day, or its named day.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The month (0 on a named day), the day of the month (0 on a named day), and the named day or null.</returns>
    public (int Month, int Day, string? Festival) Parts(CalendarDate date)
    {
        foreach (var slot in SlotsOf(date.Year))
            if (date.DayOfYear >= slot.First && date.DayOfYear < slot.First + slot.Entry.Days)
                return slot.Named is { } named ? (0, 0, named) : (slot.Month, date.DayOfYear - slot.First + 1, null);
        throw new ArgumentOutOfRangeException(nameof(date), date.DayOfYear, "no such day of the year");
    }

    /// <summary>A date as the kit writes it, with no weekday: <c>the 12th of Eleint, 1493 DR</c>, or <c>Midsummer, 1493 DR</c>.</summary>
    /// <param name="date">The date.</param>
    public string Text(CalendarDate date)
    {
        var (month, day, festival) = Parts(date);
        string year = date.Year.ToString(CultureInfo.InvariantCulture);
        return festival is null ? $"the {Ordinal(day)} of {Months[month - 1]}, {year} {Era}" : $"{festival}, {year} {Era}";
    }

    /// <summary>
    /// A date with its weekday when it has one: <c>Wednesday the 12th of Eleint, 1493 DR</c>, <c>Monday, Highharvestide,
    /// 1493 DR</c>; with none (no week, no reference, a festival in a monthly week), as <see cref="Text"/> writes it.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="reference">The campaign's weekday reference, or null.</param>
    public string FullText(CalendarDate date, WeekdayReference? reference)
    {
        string text = Text(date);
        if (Weekday(date, reference) is not { } weekday)
            return text;
        // A named day takes a comma, as Full writes it: "Monday, the Feast of the Moon, 1493 DR".
        return Parts(date).Festival is null ? $"{weekday} {text}" : $"{weekday}, {text}";
    }

    /// <summary>A day number as an ordinal: <c>1st</c>, <c>2nd</c>, <c>3rd</c>, <c>11th</c>, <c>22nd</c>.</summary>
    /// <param name="n">The number.</param>
    public static string Ordinal(int n)
    {
        string suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return n.ToString(CultureInfo.InvariantCulture) + suffix;
    }

    /// <summary>A number from 1 to 99 in words (<c>thirty</c>, <c>twenty-eight</c>); larger ones in digits.</summary>
    /// <param name="n">The number.</param>
    public static string Words(int n)
    {
        string[] ones = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
            "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"];
        string[] tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];
        if (n is < 0 or > 99)
            return n.ToString(CultureInfo.InvariantCulture);
        return n < 20 ? ones[n] : n % 10 == 0 ? tens[n / 10] : $"{tens[n / 10]}-{ones[n % 10]}";
    }

    /// <summary>The leap years among years 0 to <paramref name="year"/> - 1 (negative below 0), by floor division.</summary>
    /// <param name="year">The year.</param>
    long LeapsBefore(long year) => _leapEvery == 0 ? 0 : year > 0 ? (year + _leapEvery - 1) / _leapEvery : year / _leapEvery;

    /// <summary>The days from the first day of year 0 to a date: a count to subtract one date from another.</summary>
    /// <param name="date">The date.</param>
    public long Absolute(CalendarDate date) => (long)_commonDays * date.Year + LeapsBefore(date.Year) + date.DayOfYear - 1;

    /// <summary>The date of a day count from the first day of year 0 (<see cref="Absolute"/>).</summary>
    /// <param name="absolute">The day count.</param>
    public CalendarDate FromAbsolute(long absolute)
    {
        double mean = _commonDays + (_leapEvery > 0 ? 1.0 / _leapEvery : 0);
        int year = (int)Math.Floor(absolute / mean);
        while (Absolute(new CalendarDate(year, 1)) > absolute)
            year--;
        while (Absolute(new CalendarDate(year + 1, 1)) <= absolute)
            year++;
        return new CalendarDate(year, (int)(absolute - Absolute(new CalendarDate(year, 1))) + 1);
    }

    /// <summary>The date a number of days later (earlier when negative), across years.</summary>
    /// <param name="date">The date.</param>
    /// <param name="days">The days to add.</param>
    public CalendarDate AddDays(CalendarDate date, int days) => FromAbsolute(Absolute(date) + days);

    /// <summary>The days from one date to another: positive when <paramref name="to"/> is later.</summary>
    /// <param name="from">The first date.</param>
    /// <param name="to">The second date.</param>
    public long DaysBetween(CalendarDate from, CalendarDate to) => Absolute(to) - Absolute(from);

    /// <summary>Whether the week runs through the year and so needs a campaign's weekday reference.</summary>
    public bool NeedsReference => Weekdays.Count > 0 && !MonthlyWeek;

    /// <summary>
    /// A date's weekday, or null: none without a week; in a monthly week, the day of its month counted from the week's
    /// first day, and none on a festival or a named day; else counted from the campaign's reference through every day.
    /// </summary>
    /// <param name="date">The date.</param>
    /// <param name="reference">The campaign's weekday reference, or null.</param>
    public string? Weekday(CalendarDate date, WeekdayReference? reference)
    {
        if (Weekdays.Count == 0)
            return null;
        int n = Weekdays.Count;
        if (MonthlyWeek)
        {
            var slot = SlotsOf(date.Year).First(s => date.DayOfYear >= s.First && date.DayOfYear < s.First + s.Entry.Days);
            return slot.Month == 0 || slot.Entry.Festival ? null : Weekdays[(date.DayOfYear - slot.First) % n];
        }
        if (reference is not { } r)
            return null;
        long offset = DaysBetween(r.Date, date) % n;
        return Weekdays[(int)((r.Weekday + offset + n) % n)];
    }

    /// <summary>The index of a weekday's name, from 0, or -1 when the text is none.</summary>
    /// <param name="name">The name, in any case.</param>
    public int WeekdayIndex(string name)
    {
        for (int i = 0; i < Weekdays.Count; i++)
            if (string.Equals(Weekdays[i], name.Trim(), StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>One date found in a text.</summary>
    /// <param name="Index">Where its words start, weekday included.</param>
    /// <param name="Length">How long its words are.</param>
    /// <param name="Date">The date when the text gives a year, else null.</param>
    /// <param name="Month">The month, from 1, or 0 for a named day.</param>
    /// <param name="Day">The day of the month, or 0 for a named day.</param>
    /// <param name="Festival">The named day, or null.</param>
    /// <param name="HasWeekday">Whether a weekday is written before it.</param>
    /// <param name="DateStart">Where the date's words start after any weekday.</param>
    /// <param name="HasYear">Whether a year follows it, whether or not the day exists in that year.</param>
    internal readonly record struct Found(int Index, int Length, CalendarDate? Date, int Month, int Day, string? Festival, bool HasWeekday, int DateStart, bool HasYear = false);

    /// <summary>
    /// The dates in a text, in order: an optional weekday, then a day and its month (<c>the 12th of Eleint</c>,
    /// <c>12th Eleint</c>), a month and its day (<c>Eleint 12th</c>), or a named day; then an optional year (<c>, 1493
    /// DR</c>, <c> 1493</c>). A day its month does not have is found but has no date. A named day with no year is found
    /// too (a holiday's name, not a date, to the year rule).
    /// </summary>
    /// <param name="text">The text.</param>
    public List<Found> Find(string? text)
    {
        var found = new List<Found>();
        if (string.IsNullOrEmpty(text))
            return found;
        foreach (Match m in _dateInText.Matches(text))
        {
            int? year = m.Groups["y"].Success && int.TryParse(m.Groups["y"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int y) ? y : null;
            int month = 0, day = 0;
            string? festival = null;
            CalendarDate? date = null;
            if (m.Groups["festival"].Success)
            {
                festival = FestivalName(m.Groups["festival"].Value);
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
    public CalendarDate? First(string? text) => Find(text).Select(f => f.Date).FirstOrDefault(d => d is not null);

    /// <summary>A month's number from its name, from 1, or 0.</summary>
    /// <param name="name">The name, its words split by any whitespace.</param>
    public int MonthIndex(string name)
    {
        string n = Regex.Replace(name, @"\s+", " ");
        for (int i = 0; i < Months.Count; i++)
            if (string.Equals(Months[i], n, StringComparison.Ordinal))
                return i + 1;
        return 0;
    }

    /// <summary>
    /// A text with each of its dates written full (spec 037 FR-010): a date with its year gains its weekday (<c>the 30th
    /// of Eleint, 1493 DR</c> → <c>Sunday the 30th of Eleint, 1493 DR</c>). A date that already carries a weekday, has
    /// no year, has no weekday of its own, or ends a range, is left as written: <c>dmc</c> returns what it can compute
    /// and decides nothing. A calendar with no week, or one whose week needs a reference it is not given, returns the
    /// text as it is.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="reference">The campaign's weekday reference, or null.</param>
    public string Full(string text, WeekdayReference? reference)
    {
        if (string.IsNullOrEmpty(text) || Weekdays.Count == 0 || (NeedsReference && reference is null))
            return text;
        var dates = Find(text);
        if (dates.Count == 0)
            return text;
        var sb = new StringBuilder(text.Length + 16 * dates.Count);
        int at = 0;
        foreach (var f in dates)
        {
            if (f.HasWeekday || f.Date is not { } date || _rangeBefore.IsMatch(text.AsSpan(0, f.DateStart)) || Weekday(date, reference) is not { } weekday)
                continue;
            sb.Append(text, at, f.DateStart - at);
            sb.Append(weekday).Append(f.Festival is null && text.AsSpan(f.DateStart).StartsWith("the ", StringComparison.Ordinal) ? " " : ", ");
            at = f.DateStart;
        }
        sb.Append(text, at, text.Length - at);
        return sb.ToString();
    }
}

/// <summary>A campaign's weekday reference: one date whose weekday is known, from which every other is counted.</summary>
/// <param name="Date">The date.</param>
/// <param name="Weekday">Its weekday's index in the calendar's week, from 0.</param>
internal readonly record struct WeekdayReference(CalendarDate Date, int Weekday);
