using System.Text.RegularExpressions;

namespace Dmc.Size;

/// <summary>
/// The Arc plan flags <c>dmc size NAME --arc</c> prints (spec 016 FR-026, research R2, contracts/size-arc-flags.md): signs
/// that play has overtaken the plan in <c>story/dm-notes.md</c>, for the full save alone to fix. They are not part of
/// <c>--check</c>, which the resume runs and whose leftover lines reach the player, so the player never sees them. Each
/// line starts <see cref="Prefix"/>. Nothing is printed unless the Arc plan holds something besides its Character arcs
/// and Last played line: no file records that a module is finished, and a module campaign keeps only Character arcs
/// there until it is (the template's comment).
/// </summary>
internal static partial class ArcFlags
{
    /// <summary>The start of every line.</summary>
    internal const string Prefix = "arc: ";

    /// <summary>The section of <c>dm-notes.md</c> with each antagonist's next move.</summary>
    const string Antagonists = "Antagonists";

    /// <summary>The current stage's start: <c>current since s12</c>.</summary>
    [GeneratedRegex(@"current since s(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex CurrentSince();

    /// <summary>A stage's budget: <c>about 4 sessions</c>.</summary>
    [GeneratedRegex(@"about (\d+) sessions?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Budget();

    /// <summary>A next move's in-world date: <c>due: the 14th of Nightal</c>, in any calendar's words. A <c>due:</c> with nothing after it is none.</summary>
    [GeneratedRegex(@"\bdue:[ \t]*(?<date>[\p{L}\p{N}][^`;\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex DueDate();

    /// <summary>
    /// A planned encounter as <c>dmc-plan-encounter</c> writes it in the Arc plan, <c>`crisis: boss battle, stop the
    /// ritual`</c>: a beat, a type and an objective in backticks. A <c>due:</c> or <c>close:</c> mark is none.
    /// </summary>
    [GeneratedRegex(@"`(?!\s*(?:due|close)\b)[^`:]+:[^`,]+,[^`]+`", RegexOptions.IgnoreCase)]
    private static partial Regex PlannedEncounter();

    /// <summary>The word played, on the line of an encounter that is over.</summary>
    [GeneratedRegex(@"\bplayed\b", RegexOptions.IgnoreCase)]
    private static partial Regex Played();

    /// <summary>The mark <c>close: &lt;why&gt;</c>, which keeps a danger near another on purpose.</summary>
    [GeneratedRegex(@"\bclose:[ \t]*[\p{L}\p{N}]", RegexOptions.IgnoreCase)]
    private static partial Regex CloseOnPurpose();

    /// <summary>DONE or RESOLVED as a whole word, in capitals, as <see cref="Flags"/> reads a finished line.</summary>
    [GeneratedRegex(@"\b(DONE|RESOLVED)\b")]
    private static partial Regex DoneWord();

    /// <summary>The word dead, in any case.</summary>
    [GeneratedRegex(@"\bdead\b", RegexOptions.IgnoreCase)]
    private static partial Regex DeadWord();

    /// <summary>A sheet's Status line whose value starts with dead, in any case, bold or not.</summary>
    [GeneratedRegex(@"^\s*-\s*\*\*Status\*\*\s*:\s*\**\s*dead\b", RegexOptions.IgnoreCase)]
    private static partial Regex DeadStatus();

    /// <summary><c>game-state.md</c>'s current session.</summary>
    [GeneratedRegex(@"^\s*-\s*\*\*Current session\*\*\s*:\s*(\d+)")]
    private static partial Regex CurrentSession();

    /// <summary>The Character arcs item of the Arc plan, a top-level list item.</summary>
    [GeneratedRegex(@"^[-*]\s+(\*\*)?Character arcs\b", RegexOptions.IgnoreCase)]
    private static partial Regex CharacterArcs();

    /// <summary>A Last played line.</summary>
    [GeneratedRegex(@"^[\s\-*>]*Last played\b", RegexOptions.IgnoreCase)]
    private static partial Regex LastPlayed();

    /// <summary>
    /// The Arc plan flags of a campaign, in the contract's order: a dead person named ahead (one line each), no current
    /// stage, no budget on it, over its budget, and a living antagonist's next move with no in-world date (one line each), then the dates of the plan's dangers (<see cref="DangerDates"/>; plan 403). None when
    /// the Arc plan holds no plan (see the class summary) or <c>dm-notes.md</c> is missing.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name in <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A file cannot be read.</exception>
    public static List<string> Find(string dmcFolder, string campaign)
    {
        string root = Path.Combine(dmcFolder, "adventures", campaign);
        string notesPath = Path.Combine(root, "story", "dm-notes.md");
        if (!File.Exists(notesPath))
            return [];
        var notes = Measurement.ReadLines(notesPath);
        var plan = Content(Measurement.SectionLines(notes, Flags.ArcPlan));
        if (!HoldsAPlan(plan))
            return [];
        var antagonists = Content(Measurement.SectionLines(notes, Antagonists));

        var lines = new List<string>();
        var dead = DeadTitles(root);
        foreach (string title in dead)
        {
            bool named = plan.Concat(antagonists).Any(l => !DoneWord().IsMatch(l) && !DeadWord().IsMatch(l) && NamesDead(l, title));
            if (named)
                lines.Add($"{Prefix}the plan still names {title}, whose sheet says dead: revise the stages ahead (step 5, Revise)");
        }

        string? current = plan.FirstOrDefault(l => CurrentSince().IsMatch(l));
        if (current is null)
            lines.Add($"{Prefix}no current stage (current since sN): add it (step 5, Arc plan)");
        else if (Budget().Match(current) is not { Success: true } budget)
            lines.Add($"{Prefix}the current stage has no budget in sessions: add one (step 5, Arc plan)");
        else
        {
            int since = int.Parse(CurrentSince().Match(current).Groups[1].ValueSpan);
            int sessions = int.Parse(budget.Groups[1].ValueSpan);
            if (SessionNow(root) is { } now && now >= since + sessions)
                lines.Add($"{Prefix}the current stage began at s{since} with a budget of {sessions} and this is s{now}: tighten or revise (step 5, Pace)");
        }

        // A dead antagonist has no next move: the first flag already asks for the plan to drop them.
        foreach (var (name, block) in Entries(antagonists))
            if (!dead.Any(t => NamesDead(name, t)) && !block.Any(l => DueDate().IsMatch(l)))
                lines.Add($"{Prefix}{name}'s next move has no in-world date (due: ...): add one (step 5, Clocks)");
        lines.AddRange(DangerDates(plan, Dmc.Calendar.CalendarFile.Of(root).System));
        return lines;
    }

    /// <summary>
    /// What the dates of the Arc plan's dangers show (plan 403, issue #413), so that a save sees it whatever it judges:
    /// fewer dates than lines that plan an encounter (one line), a date the campaign's calendar cannot read (one line
    /// each), and two dates a day or less apart (one line a pair), unless one of the two says <c>close:</c> and why. A
    /// line marked DONE or played counts for none of them. A date with no year is read in the year the others give, and
    /// may stand across the turn of the year from another.
    /// </summary>
    /// <param name="plan">The Arc plan's content lines.</param>
    /// <param name="calendar">The campaign's calendar.</param>
    static IEnumerable<string> DangerDates(IReadOnlyList<string> plan, Dmc.Calendar.CalendarSystem calendar)
    {
        var ahead = plan.Where(l => !DoneWord().IsMatch(l) && !Played().IsMatch(l)).ToList();
        var due = ahead.SelectMany(l => DueDate().Matches(l).Select(m => (Text: m.Groups["date"].Value.Trim(), Close: CloseOnPurpose().IsMatch(l)))).ToList();
        int encounters = ahead.Count(l => PlannedEncounter().IsMatch(l));
        if (due.Count < encounters)
            yield return $"{Prefix}{encounters} lines plan an encounter and {due.Count} dangers have an in-world date (due: ...): add the date each comes (step 5, Arc plan)";

        var found = due.Select(d => (d.Text, d.Close, Date: calendar.Find(d.Text).Cast<Dmc.Calendar.CalendarSystem.Found?>().FirstOrDefault())).ToList();
        int year = found.Select(f => f.Date?.Date?.Year).FirstOrDefault(y => y is not null) ?? 1;
        var dated = new List<(string Text, bool Close, long Day, bool HasYear)>();
        foreach (var (text, close, date) in found)
        {
            var read = date is not { } d ? null
                : d.Date ?? (d.HasYear ? null : d.Festival is { } festival ? calendar.FromFestival(year, festival) : calendar.FromMonth(year, d.Month, d.Day));
            if (read is { } day)
                dated.Add((text, close, calendar.Absolute(day), date is { HasYear: true }));
            else
                yield return $"{Prefix}the calendar cannot read the date \"{text}\": write its day and month (step 5, Arc plan)";
        }

        for (int i = 0; i < dated.Count; i++)
            for (int j = i + 1; j < dated.Count; j++)
            {
                long apart = Math.Abs(dated[i].Day - dated[j].Day);
                if (!dated[i].HasYear || !dated[j].HasYear)
                    apart = Math.Min(apart, Math.Abs(calendar.DaysIn(year) - apart));
                if (apart <= 1 && !dated[i].Close && !dated[j].Close)
                    yield return $"{Prefix}two dangers are a day or less apart ({dated[i].Text}; {dated[j].Text}): put ordinary life between them, or write close: and why on one (step 5, Revise)";
            }
    }

    /// <summary>The texts of a section's lines outside HTML comments, its heading and blank lines left out.</summary>
    /// <param name="section">The section's lines, heading first.</param>
    static List<string> Content(IReadOnlyList<Line> section) =>
        ReadSet.OutsideComments(section.Skip(1)).Where(t => t.Trim().Length > 0).ToList();

    /// <summary>
    /// Whether an Arc plan holds a plan: a line besides its Character arcs item (with the lines indented under it) and
    /// its Last played line.
    /// </summary>
    /// <param name="plan">The Arc plan's content lines.</param>
    static bool HoldsAPlan(IReadOnlyList<string> plan)
    {
        bool inArcs = false;
        foreach (string line in plan)
        {
            bool indented = line.Length > 0 && char.IsWhiteSpace(line[0]);
            if (CharacterArcs().IsMatch(line))
                inArcs = true;
            else if (inArcs && indented)
                continue;
            else
            {
                inArcs = false;
                if (!LastPlayed().IsMatch(line))
                    return true;
            }
        }
        return false;
    }

    /// <summary>Words that may come before a person's own name in a sheet's title, besides the read set's common words.</summary>
    static readonly HashSet<string> TitleWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "auntie", "aunt", "uncle", "granny", "gran", "grandmother", "grandfather", "mother", "father", "brother", "sister",
        "goodwife", "goodman", "widow", "master", "mistress", "lady", "lord", "sir", "dame", "elder", "warden", "priest",
        "priestess", "healer", "scout", "sheriff", "mayor", "king", "queen", "prince", "princess", "baron", "baroness",
    };

    /// <summary>
    /// Whether a text names a dead person: their whole title, or the first word of it that is not a title word, their
    /// own name ("Hush" in "Auntie Hush", "Brunna" in "Warden Brunna Kelderak"). A family or place name alone does not
    /// count, as it would under <see cref="ReadSet.Mentions"/>: "Kelderak Deep" does not name Brunna, and a living
    /// relative who shares a surname gets no flag that only a false "dead" could clear (the code review of PR #230).
    /// A dead person called only by their surname is missed.
    /// </summary>
    /// <param name="text">A line of the plan, or an antagonist's name.</param>
    /// <param name="title">The dead person's sheet title.</param>
    internal static bool NamesDead(string text, string title)
    {
        if (ReadSet.WholeWordAt(text, title) >= 0)
            return true;
        string? own = title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim(',', '.', ';', ':', '(', ')', '"', '\''))
            .FirstOrDefault(w => w.Length >= 3 && !ReadSet.IsCommonNameWord(w) && !TitleWords.Contains(w));
        return own is not null && !own.Equals(title, StringComparison.OrdinalIgnoreCase) && ReadSet.WholeWordAt(text, own) >= 0;
    }

    /// <summary>The titles of the campaign's sheets whose Status says dead; <c>minor-npcs.md</c> and the history files are not sheets.</summary>
    /// <param name="root">The campaign folder.</param>
    static List<string> DeadTitles(string root)
    {
        string folder = Path.Combine(root, "character-sheets");
        if (!Directory.Exists(folder))
            return [];
        var titles = new List<string>();
        foreach (string path in Directory.EnumerateFiles(folder, "*.md").Order(StringComparer.Ordinal))
        {
            string file = Path.GetFileName(path);
            if (!PersonRecords.RecordFiles.IsPersonSheet(file))
                continue;
            var lines = Measurement.ReadLines(path);
            if (!lines.Any(l => DeadStatus().IsMatch(l.Text)))
                continue;
            var first = lines.FirstOrDefault(l => l.Text.StartsWith("# ", StringComparison.Ordinal));
            titles.Add(first.Text is { } t ? t[2..].Trim() : Path.GetFileNameWithoutExtension(file));
        }
        return titles;
    }

    /// <summary><c>game-state.md</c>'s current session, or null when it is missing or has none.</summary>
    /// <param name="root">The campaign folder.</param>
    static int? SessionNow(string root)
    {
        string path = Path.Combine(root, "game-state.md");
        if (!File.Exists(path))
            return null;
        foreach (var line in Measurement.ReadLines(path))
            if (CurrentSession().Match(line.Text) is { Success: true } match)
                return int.Parse(match.Groups[1].ValueSpan);
        return null;
    }

    /// <summary>
    /// The Antagonists entries, each its name and its lines: a <c>### </c> block each, or, where the section has none, a
    /// top-level list item each (the template's "For each"), named by its bold name or its first words.
    /// </summary>
    /// <param name="antagonists">The section's content lines.</param>
    static List<(string Name, List<string> Lines)> Entries(IReadOnlyList<string> antagonists)
    {
        bool blocks = antagonists.Any(l => l.StartsWith("### ", StringComparison.Ordinal));
        var entries = new List<(string Name, List<string> Lines)>();
        foreach (string line in antagonists)
        {
            if (blocks ? line.StartsWith("### ", StringComparison.Ordinal) : line.StartsWith("- ", StringComparison.Ordinal))
                entries.Add((EntryName(blocks ? line[4..] : line[2..]), [line]));
            else if (entries.Count > 0)
                entries[^1].Lines.Add(line);
        }
        return entries;
    }

    /// <summary>An entry's name: its bold part, else its text up to a bracket or colon.</summary>
    /// <param name="text">The heading or item text, without its mark.</param>
    static string EntryName(string text)
    {
        var bold = Regex.Match(text, @"\*\*(.+?)\*\*");
        string name = bold.Success ? bold.Groups[1].Value : text;
        int cut = name.IndexOfAny(['(', ':']);
        return (cut > 0 ? name[..cut] : name).Trim();
    }
}
