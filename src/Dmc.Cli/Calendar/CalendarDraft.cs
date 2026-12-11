using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Campaign;

namespace Dmc.Calendar;

/// <summary>One line of the change list: where, the old words, the new, and the group it is listed under.</summary>
/// <param name="File">The campaign path, with <c>/</c>.</param>
/// <param name="Line">The line, from 1.</param>
/// <param name="Column">Where the old words start in the line, from 1.</param>
/// <param name="Old">The old words, exactly as the line has them.</param>
/// <param name="New">The new words; <see cref="CalendarDraft.Keep"/> to leave them, <see cref="CalendarDraft.Ask"/> for a ruling.</param>
/// <param name="Group">The heading it is listed under.</param>
internal sealed record CalendarChange(string File, int Line, int Column, string Old, string New, string Group);

/// <summary>
/// <c>dmc calendar draft</c> (spec 037 FR-004, plan § The draft): the change list of a campaign's old-calendar dates,
/// written to <c>exports/backups/&lt;campaign&gt;/&lt;campaign&gt;.calendar-draft.md</c> and nowhere else, for the player to review before
/// anything is rewritten. It reads every <c>.md</c> and <c>.json</c> file of the campaign except <c>import/</c>,
/// a legacy <c>backups/</c>, <c>exports/</c> and <c>maps/</c>, finds each old date with no year after it, places it by the spans
/// of <c>calendar.json</c>, and lists the lines holding a holiday word for review (<c>keep</c> until the player rules
/// otherwise). A date no span holds gets <c>?</c>: the run refuses a draft with one left. The prototype it follows is
/// the read-only scan the player reviewed on 2026-11-28.
/// </summary>
internal static class CalendarDraft
{
    /// <summary>The new words of a line left as it is.</summary>
    public const string Keep = "keep";

    /// <summary>The new words of a date that needs the player's ruling.</summary>
    public const string Ask = "?";

    /// <summary>The draft's header line that the player's approval writes.</summary>
    public const string ApprovedPrefix = "approved: ";

    /// <summary>The folders a draft never reads.</summary>
    static readonly string[] Skipped = ["import", "backups", "exports", "maps"];

    /// <summary>The weekday names, as an alternation.</summary>
    const string Weekdays = "Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday";

    /// <summary>The ordinal words of a new-year day.</summary>
    static readonly string[] NewYearWords = ["first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth"];

    /// <summary>The draft's path for a campaign.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    public static string PathFor(string campaignFolder, string campaign) =>
        Path.Combine(BackupFolder.Of(campaignFolder), campaign + ".calendar-draft.md");

    /// <summary>Whether a draft reads a campaign path: a <c>.md</c> or <c>.json</c> file outside the skipped folders, not <c>calendar.json</c>.</summary>
    /// <param name="rel">The campaign path, with <c>/</c>.</param>
    public static bool Reads(string rel) =>
        !Skipped.Contains(rel.Split('/')[0], StringComparer.Ordinal) && !rel.Split('/').Any(p => p.StartsWith('.')) && rel != CalendarFile.Name
        && (rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The calendar a draft was made with when it came from outside the campaign (<c>dmc calendar draft --calendar
    /// FILE</c>): kept beside the draft, and installed as the campaign's <c>calendar.json</c> by the run, so nothing but
    /// the run writes in a closed campaign.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    public static string CalendarPathFor(string campaignFolder, string campaign) =>
        Path.Combine(BackupFolder.Of(campaignFolder), campaign + ".calendar.json");

    /// <summary>The files a draft reads, by campaign path, in order.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<string> Files(string campaignFolder)
    {
        var files = new List<string>();
        foreach (string path in Directory.EnumerateFiles(campaignFolder, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(campaignFolder, path).Replace('\\', '/');
            if (Reads(rel))
                files.Add(rel);
        }
        files.Sort(StringComparer.Ordinal);
        return files;
    }

    /// <summary>Every change of a campaign, in file and line order, holiday lines included.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="old">The campaign's old calendar.</param>
    public static List<CalendarChange> Scan(string campaignFolder, OldCalendar old) =>
        Scan(Files(campaignFolder).Select(rel => (rel, File.ReadAllText(Path.Combine(campaignFolder, rel)))), old);

    /// <summary>Every change of a campaign's files given as text, in the given order, holiday lines included.</summary>
    /// <param name="files">Each file's campaign path, with <c>/</c>, and its text.</param>
    /// <param name="old">The campaign's old calendar.</param>
    public static List<CalendarChange> Scan(IEnumerable<(string Rel, string Text)> files, OldCalendar old)
    {
        var changes = new List<CalendarChange>();
        var dateRx = DateRegex(old);
        var newYearRx = new Regex(@"\bthe (?<n>" + string.Join('|', NewYearWords) + @") day of the new year\b", RegexOptions.CultureInvariant);
        var holidayRx = old.Holidays.Count == 0 ? null
            : new Regex(@"\b(?<w>" + string.Join('|', old.Holidays.OrderByDescending(h => h.Length).Select(Regex.Escape)) + @")\b", RegexOptions.CultureInvariant);
        foreach (var (rel, text) in files)
        {
            string[] lines = text.TrimStart('\uFEFF').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                var spans = old.SpansFor(rel, line);
                bool session = rel.Contains("sessions/", StringComparison.Ordinal);
                foreach (Match m in dateRx.Matches(line))
                {
                    if (m.Groups["yr"].Success)
                        continue;
                    changes.Add(DateChange(old, rel, i + 1, m, spans, session));
                }
                if (old.NewYearMonth is { } nym)
                    foreach (Match m in newYearRx.Matches(line))
                    {
                        int day = Array.IndexOf(NewYearWords, m.Groups["n"].Value) + 1;
                        var date = old.Place(nym, day, old.AliasSpan is { } s ? [s] : spans, out _);
                        changes.Add(new CalendarChange(rel, i + 1, m.Index + 1, m.Value, date is { } d ? CalendarSystem.Default.Text(d) : Ask, "\"the Nth day of the new year\""));
                    }
                if (holidayRx is not null)
                    foreach (Match m in holidayRx.Matches(line))
                        changes.Add(new CalendarChange(rel, i + 1, m.Index + 1, m.Value, Keep, $"holiday words ({m.Groups["w"].Value.ToLowerInvariant()})"));
            }
        }
        return changes;
    }

    /// <summary>The regular expression of an old date: an optional weekday, a day or a range of days, and an old month or an alias, then any year.</summary>
    /// <param name="old">The old calendar.</param>
    static Regex DateRegex(OldCalendar old)
    {
        string months = string.Join('|', old.Aliases.Select(a => Regex.Escape(a.Alias)).Concat(old.Months.Select(Regex.Escape)));
        return new Regex(
            @"(?:(?<wd>\b(?:" + Weekdays + @"))(?<wdsep>,?\s+))?(?<the>\bthe\s+)?(?<d1>(?<![\w.])\d{1,2})(?:st|nd|rd|th)" +
            @"(?:(?<j>\s+(?:to|and|or|through)\s+|\s*[-–]\s*)(?<the2>the\s+)?(?<d2>\d{1,2})(?:st|nd|rd|th))?" +
            @"(?:\s+of)?\s+(?<m>" + months + @")\b(?<yr>" + CalendarSystem.Default.YearForm.Replace("(?<y>", "(?:") + ")?",
            RegexOptions.CultureInvariant);
    }

    /// <summary>The change of one old date found in a line.</summary>
    /// <param name="old">The old calendar.</param>
    /// <param name="file">The campaign path.</param>
    /// <param name="line">The line number.</param>
    /// <param name="m">The date's match.</param>
    /// <param name="spans">The spans the line takes.</param>
    /// <param name="session">Whether the file is a session log.</param>
    static CalendarChange DateChange(OldCalendar old, string file, int line, Match m, IReadOnlyList<string> spans, bool session)
    {
        string written = m.Groups["m"].Value;
        string month = written;
        IReadOnlyList<string> tried = spans;
        foreach (var (alias, target) in old.Aliases)
            if (alias == written)
            {
                month = target;
                if (old.AliasSpan is { } s)
                    tried = [s];
            }
        int d1 = int.Parse(m.Groups["d1"].Value, CultureInfo.InvariantCulture);
        // A range that runs into its month from the one before ("the 27th to the 5th of the second month"): its first day
        // is of the month before.
        string firstMonth = month;
        if (m.Groups["d2"].Success && int.Parse(m.Groups["d2"].Value, CultureInfo.InvariantCulture) < d1 && old.IndexOf(month) is int mi and >= 0)
            firstMonth = old.Months[(mi + old.Months.Count - 1) % old.Months.Count];
        var first = old.Place(firstMonth, d1, tried, out var span);
        if (first is not { } a)
            return new CalendarChange(file, line, m.Index + 1, m.Value, Ask, "a ruling (which span)");
        string text;
        if (m.Groups["d2"].Success)
        {
            int d2 = int.Parse(m.Groups["d2"].Value, CultureInfo.InvariantCulture);
            if (old.Place(month, d2, tried, out _) is not { } b)
                return new CalendarChange(file, line, m.Index + 1, m.Value, Ask, "a ruling (which span)");
            var (am, ad, af) = CalendarSystem.Default.Parts(a);
            var (bm, bd, bf) = CalendarSystem.Default.Parts(b);
            text = af is null && bf is null && am == bm && a.Year == b.Year
                ? $"{(m.Groups["the"].Success ? "the " : "")}{CalendarSystem.Ordinal(ad)}{m.Groups["j"].Value}{(m.Groups["the2"].Success ? "the " : "")}{CalendarSystem.Ordinal(bd)} of {CalendarSystem.Default.Months[am - 1]}, {a.Year.ToString(CultureInfo.InvariantCulture)} {CalendarSystem.Default.Era}"
                : $"{Written(a, m.Groups["the"].Success)} to {CalendarSystem.Default.Text(b)}";
        }
        else
        {
            text = Written(a, m.Groups["the"].Success);
        }
        if (m.Groups["wd"].Success)
            text = CalendarSystem.Default.Parts(a).Festival is not null
                ? $"{m.Groups["wd"].Value}, {text}"
                : $"{m.Groups["wd"].Value}{m.Groups["wdsep"].Value}{text}";
        string group = (span?.Name ?? "?") + (session ? ", session logs" : "");
        return new CalendarChange(file, line, m.Index + 1, m.Value, text, group);
    }

    /// <summary>A Harptos date as the line wrote its old one: with <c>the</c> before a day when it had one.</summary>
    /// <param name="date">The date.</param>
    /// <param name="the">Whether the old words had <c>the</c>.</param>
    static string Written(CalendarDate date, bool the)
    {
        string text = CalendarSystem.Default.Text(date);
        return !the && text.StartsWith("the ", StringComparison.Ordinal) ? text[4..] : text;
    }

    /// <summary>Writes the draft: the header, the counts, then each group's lines.</summary>
    /// <param name="path">The draft's path.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="changes">The changes.</param>
    public static void Write(string path, string campaign, IReadOnlyList<CalendarChange> changes)
    {
        var sb = new StringBuilder();
        sb.Append("# The calendar change list: ").Append(campaign).Append("\n\n");
        sb.Append("approved: no\n\n");
        sb.Append("Nothing in the campaign has changed. Each line: `file:line:column`, the old words → the new. `keep` leaves the\n");
        sb.Append("words as they are; `?` needs a ruling, and the run refuses the list while one is left. To change a holiday\n");
        sb.Append("line, write its new words in place of `keep`; a date inside them is then not changed on its own. The player\n");
        sb.Append("approves the list by setting `approved:` to the date (yyyy-MM-dd) and their words.\n\n## Counts\n\n");
        var groups = changes.GroupBy(c => c.Group).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        foreach (var g in groups)
            sb.Append("- ").Append(g.Key).Append(": ").Append(g.Count().ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var g in groups)
        {
            sb.Append("\n## ").Append(g.Key).Append("\n\n");
            foreach (var c in g)
                sb.Append("- `").Append(c.File).Append(':').Append(c.Line.ToString(CultureInfo.InvariantCulture)).Append(':')
                  .Append(c.Column.ToString(CultureInfo.InvariantCulture)).Append("`: ").Append(c.Old).Append(" → ").Append(c.New).Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>A change line of a draft.</summary>
    static readonly Regex ChangeLine = new(@"^- `(?<file>[^`]+):(?<line>\d+):(?<col>\d+)`: (?<old>.*?) → (?<new>.*)$", RegexOptions.CultureInvariant);

    /// <summary>Reads a draft: whether and when it was approved, and its changes.</summary>
    /// <param name="path">The draft's path.</param>
    /// <param name="approved">The approval's words after <c>approved:</c>, or null when it says <c>no</c> or has none.</param>
    /// <exception cref="DmcException">The draft is missing.</exception>
    public static List<CalendarChange> Read(string path, out string? approved)
    {
        if (!File.Exists(path))
            throw new DmcException($"no change list: run dmc calendar draft first ({Path.GetFileName(path)})");
        approved = null;
        string group = "";
        var changes = new List<CalendarChange>();
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.TrimEnd();
            if (line.StartsWith(ApprovedPrefix, StringComparison.Ordinal))
            {
                string value = line[ApprovedPrefix.Length..].Trim();
                // Only a date is an approval (migration 012 step 6): "no", "not yet" or "pending" are not (code review of PR 330).
                approved = Regex.IsMatch(value, @"^\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant) ? value : null;
            }
            else if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                group = line[3..];
            }
            else if (ChangeLine.Match(raw.TrimEnd('\r')) is { Success: true } m)
            {
                changes.Add(new CalendarChange(m.Groups["file"].Value, int.Parse(m.Groups["line"].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups["col"].Value, CultureInfo.InvariantCulture), m.Groups["old"].Value, m.Groups["new"].Value, group));
            }
        }
        return changes;
    }
}
