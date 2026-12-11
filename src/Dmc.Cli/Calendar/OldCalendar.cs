using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dmc.Calendar;

/// <summary>
/// A campaign's old calendar and its spans, from <c>calendar.json</c> (spec 037 FR-002, plan § The old calendar and the
/// anchors): months of a fixed length with no years, a few other names for a month (<c>the second month</c>), and the
/// spans that place each old date in Harptos. A span is a run of old days with an anchor that both calendars have: an
/// old date's count of days from the anchor is placed the same count from the anchor's Harptos date. The facts are the
/// campaign's, never <c>dmc</c>'s: the migration writes them from the player's rulings.
/// </summary>
/// <param name="Months">The old months, in order.</param>
/// <param name="Days">The days of each old month.</param>
/// <param name="Aliases">Other names of a month (<c>the second month</c> → <c>Alturiak</c>), longest first.</param>
/// <param name="AliasSpan">The span an alias or a new-year day always takes, or null to place it by its date.</param>
/// <param name="NewYearMonth">The month <c>the Nth day of the new year</c> names, or null when the campaign writes none.</param>
/// <param name="Spans">The spans, in the file's order.</param>
/// <param name="Lines">Which spans a line takes, by its file or its words, first match wins.</param>
/// <param name="Default">The spans a line takes when no rule of <paramref name="Lines"/> matches.</param>
/// <param name="Holidays">The holiday words listed for the player's review.</param>
internal sealed record OldCalendar(
    IReadOnlyList<string> Months,
    int Days,
    IReadOnlyList<(string Alias, string Month)> Aliases,
    string? AliasSpan,
    string? NewYearMonth,
    IReadOnlyList<Span> Spans,
    IReadOnlyList<LineRule> Lines,
    IReadOnlyList<string> Default,
    IReadOnlyList<string> Holidays)
{
    /// <summary>The days of an old year.</summary>
    public int YearDays => Months.Count * Days;

    /// <summary>An old date's day of the old year, from 1.</summary>
    /// <param name="month">The month's name.</param>
    /// <param name="day">The day.</param>
    public int Position(string month, int day) => IndexOf(month) * Days + day;

    /// <summary>A month's index, from 0, or -1.</summary>
    /// <param name="month">The month's name.</param>
    public int IndexOf(string month)
    {
        for (int i = 0; i < Months.Count; i++)
            if (string.Equals(Months[i], month, StringComparison.Ordinal))
                return i;
        return -1;
    }

    /// <summary>The Harptos date of an old date, or null when no span of those offered holds it.</summary>
    /// <param name="month">The old month's name, an alias resolved.</param>
    /// <param name="day">The day.</param>
    /// <param name="spans">The spans this line may take, in order; the first that holds the date places it.</param>
    /// <param name="span">The span that placed it.</param>
    public CalendarDate? Place(string month, int day, IEnumerable<string> spans, out Span? span)
    {
        span = null;
        if (IndexOf(month) < 0 || day < 1 || day > Days)
            return null;
        int p = Position(month, day);
        foreach (string name in spans)
        {
            var s = Spans.FirstOrDefault(x => x.Name == name);
            if (s is null || !Holds(s, p))
                continue;
            span = s;
            int offset = Mod(p - s.From, YearDays) - Mod(s.Anchor - s.From, YearDays);
            return CalendarSystem.Default.AddDays(s.To, offset);
        }
        return null;
    }

    /// <summary>Whether a span holds an old day, counting round the end of the old year.</summary>
    /// <param name="span">The span.</param>
    /// <param name="position">The old day of the year.</param>
    bool Holds(Span span, int position) => Mod(position - span.From, YearDays) <= Mod(span.Until - span.From, YearDays);

    /// <summary>A modulus that is never negative.</summary>
    /// <param name="a">The number.</param>
    /// <param name="n">The modulus.</param>
    static int Mod(int a, int n) => ((a % n) + n) % n;

    /// <summary>The spans a line takes: the first rule whose file prefix or words match, else the default.</summary>
    /// <param name="file">The line's campaign path, with <c>/</c>.</param>
    /// <param name="line">The line's text.</param>
    public IReadOnlyList<string> SpansFor(string file, string line)
    {
        foreach (var rule in Lines)
            if ((rule.Files is null || file.StartsWith(rule.Files, StringComparison.Ordinal))
                && (rule.Text is null || line.Contains(rule.Text, StringComparison.Ordinal)))
                return rule.Spans;
        return Default;
    }

    /// <summary>
    /// Reads the old calendar from a campaign's <c>calendar.json</c>; null when the file has no <c>old</c> section (a
    /// campaign with nothing to convert).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <exception cref="DmcException">The file does not read, or a span, rule or name in it is wrong.</exception>
    public static OldCalendar? Read(string campaignFolder) => ReadFile(CalendarFile.PathIn(campaignFolder));

    /// <summary>Reads the old calendar from a <c>calendar.json</c> anywhere; null when it is missing or has no <c>old</c> section.</summary>
    /// <param name="path">The file.</param>
    /// <exception cref="DmcException">The file does not read, or a span, rule or name in it is wrong.</exception>
    public static OldCalendar? ReadFile(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return Parse(doc.RootElement);
        }
        catch (JsonException e)
        {
            throw new DmcException($"{CalendarFile.Name} is not JSON: {e.Message}");
        }
    }

    /// <summary>Reads the old calendar from a parsed <c>calendar.json</c>; null when it has no <c>old</c> section.</summary>
    /// <param name="root">The root element.</param>
    /// <exception cref="DmcException">A span, rule or name is wrong.</exception>
    public static OldCalendar? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("old", out var old) || old.ValueKind != JsonValueKind.Object)
            return null;
        var months = Strings(old, "months");
        if (months.Count == 0)
            throw new DmcException($"{CalendarFile.Name}: \"old\".\"months\" names no month");
        int days = old.TryGetProperty("days", out var d) && d.TryGetInt32(out int n) && n is >= 1 and <= 60 ? n : throw new DmcException($"{CalendarFile.Name}: \"old\".\"days\" is not a number of days");
        var aliases = new List<(string, string)>();
        if (old.TryGetProperty("aliases", out var a) && a.ValueKind == JsonValueKind.Object)
            foreach (var p in a.EnumerateObject())
                aliases.Add((p.Name, p.Value.GetString() ?? ""));
        aliases.Sort((x, y) => y.Item1.Length.CompareTo(x.Item1.Length));
        string? aliasSpan = Text(old, "aliasSpan");
        string? newYear = Text(old, "newYearMonth");

        var shell = new OldCalendar(months, days, aliases, aliasSpan, newYear, [], [], [], []);
        var spans = new List<Span>();
        if (root.TryGetProperty("spans", out var s) && s.ValueKind == JsonValueKind.Array)
            foreach (var e in s.EnumerateArray())
                spans.Add(shell.SpanOf(e));
        var lines = new List<LineRule>();
        if (root.TryGetProperty("lines", out var l) && l.ValueKind == JsonValueKind.Array)
            foreach (var e in l.EnumerateArray())
                lines.Add(new LineRule(Text(e, "files"), Text(e, "text"), Strings(e, "spans")));
        var calendar = shell with { Spans = spans, Lines = lines, Default = Strings(root, "default"), Holidays = Strings(root, "holidays") };
        foreach (string name in calendar.Default.Concat(lines.SelectMany(r => r.Spans)).Append(aliasSpan).OfType<string>())
            if (spans.All(x => x.Name != name))
                throw new DmcException($"{CalendarFile.Name}: no span is named \"{name}\"");
        foreach (var (alias, month) in aliases)
            if (calendar.IndexOf(month) < 0)
                throw new DmcException($"{CalendarFile.Name}: the alias \"{alias}\" names no old month (\"{month}\")");
        return calendar;
    }

    /// <summary>A span from its JSON: <c>name</c>, <c>from</c>, <c>until</c> and <c>anchor</c> as old dates, <c>to</c> as the anchor's Harptos date.</summary>
    /// <param name="e">The span's element.</param>
    Span SpanOf(JsonElement e)
    {
        string name = Text(e, "name") ?? throw new DmcException($"{CalendarFile.Name}: a span has no name");
        int Old(string key) => OldDate(Text(e, key)) ?? throw new DmcException($"{CalendarFile.Name}: span \"{name}\": \"{key}\" is not an old date");
        var to = CalendarSystem.Default.First(Text(e, "to")) ?? throw new DmcException($"{CalendarFile.Name}: span \"{name}\": \"to\" is not a Harptos date with its year");
        return new Span(name, Old("from"), Old("until"), Old("anchor"), to);
    }

    /// <summary>An old date's day of the old year from its words (<c>the 4th of Flamerule</c>), or null.</summary>
    /// <param name="text">The words.</param>
    int? OldDate(string? text)
    {
        if (text is null)
            return null;
        var m = Regex.Match(text, @"^(?:the\s+)?(\d{1,2})(?:st|nd|rd|th)\s+of\s+(.+)$", RegexOptions.CultureInvariant);
        if (!m.Success)
            return null;
        int day = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        string month = m.Groups[2].Value.Trim();
        return IndexOf(month) >= 0 && day >= 1 && day <= Days ? Position(month, day) : null;
    }

    /// <summary>A string property, or null.</summary>
    /// <param name="e">The element.</param>
    /// <param name="key">The property.</param>
    static string? Text(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>A property that is an array of strings, or an empty list.</summary>
    /// <param name="e">The element.</param>
    /// <param name="key">The property.</param>
    static List<string> Strings(JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array
            ? [.. v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)]
            : [];
}

/// <summary>A span of old days placed in Harptos by its anchor.</summary>
/// <param name="Name">Its name, as rules name it.</param>
/// <param name="From">Its first old day of the year.</param>
/// <param name="Until">Its last old day of the year (it may run round the old year's end).</param>
/// <param name="Anchor">The anchor's old day of the year.</param>
/// <param name="To">The anchor's Harptos date.</param>
internal sealed record Span(string Name, int From, int Until, int Anchor, CalendarDate To);

/// <summary>Which spans a line takes: one in a file under <paramref name="Files"/>, or holding <paramref name="Text"/>, or both.</summary>
/// <param name="Files">A campaign path prefix, or null for any file.</param>
/// <param name="Text">Words the line holds, or null for any line.</param>
/// <param name="Spans">The spans, in the order they are tried.</param>
internal sealed record LineRule(string? Files, string? Text, IReadOnlyList<string> Spans);
