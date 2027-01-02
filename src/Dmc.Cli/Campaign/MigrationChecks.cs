using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>What a check looks at: the campaign as backed up, the campaign as migrated, and the accounting.</summary>
/// <param name="Old">The backup's campaign files as text, by path.</param>
/// <param name="New">The migrated campaign's files as text, by path.</param>
/// <param name="Accounting">The accounting DMC wrote.</param>
internal sealed record CheckInput(IReadOnlyDictionary<string, string> Old, IReadOnlyDictionary<string, string> New, AccountingFile Accounting);

/// <summary>
/// The built-in shape checks a migration names in its <c>checks</c> (data-model.md § Check; research R7). Each is a small
/// named function that returns one failure line per problem, so a file left in the old shape fails verification whatever
/// DMC wrote in the accounting (FR-010). A migration can name only checks registered here; a test checks it.
/// </summary>
internal static partial class MigrationChecks
{
    /// <summary>The folder of the character sheets.</summary>
    const string Sheets = "character-sheets/";

    /// <summary>The DM notes, which hold the Opposition table and the Last played line.</summary>
    const string DmNotes = "story/dm-notes.md";

    /// <summary>Where finished fights and closed threads go (PR #173).</summary>
    const string DmNotesArchive = "story/dm-notes-archive.md";

    /// <summary>The canon, whose Timeline gets a line per finished fight.</summary>
    const string Canon = "story/canon.md";

    /// <summary>The registry: each check's name and function.</summary>
    static readonly Dictionary<string, Func<CheckInput, IEnumerable<string>>> Registry = new(StringComparer.Ordinal)
    {
        ["sheets-end-with-history"] = SheetsEndWithHistory,
        ["npc-sheets-have-names-line"] = NpcSheetsHaveNamesLine,
        ["no-dead-opposition-rows"] = NoDeadOppositionRows,
        ["fights-have-timeline"] = FightsHaveTimeline,
        ["one-last-played-line"] = OneLastPlayedLine,
        ["continuity-section"] = ContinuitySection,
        ["companions-have-play-card"] = CompanionsHavePlayCard,
        ["people-entries-named"] = PeopleEntriesNamed,
        ["dm-notes-have-arc-plan"] = DmNotesHaveArcPlan,
        ["arc-plan-guidance-current"] = ArcPlanGuidanceCurrent,
        ["wardrobe-sections-in-place"] = WardrobeSectionsInPlace,
        ["records-in-place"] = RecordsInPlace,
        ["sheets-in-records"] = SheetsInRecords,
        ["calendar-in-place"] = CalendarInPlace,
        ["fronts-and-clues-guidance-current"] = FrontsAndCluesGuidanceCurrent,
        ["party-words-in-place"] = PartyWordsInPlace,
        ["calendar-named"] = CalendarNamed,
        ["secrets-ledger-in-place"] = SecretsLedgerInPlace,
        ["places-in-place"] = PlacesInPlace,
        ["pronouns-filled"] = PronounsFilled,
        ["promises-in-place"] = PromisesInPlace,
        ["world-carried"] = WorldCarried,
        ["canon-stays-whole"] = CanonStaysWhole,
        ["dated-plan-guidance-current"] = DatedPlanGuidanceCurrent,
        ["combat-in-place"] = CombatInPlace,
    };

    /// <summary>The heading of a sheet's wardrobe section, without the <c>## </c> (migration 009, spec 030).</summary>
    const string Wardrobe = "Wardrobe and keepsakes";

    /// <summary>The game state, whose Party status names the companions.</summary>
    const string GameState = "game-state.md";

    /// <summary>The campaign's own player options, which hold the Continuity section (spec 011).</summary>
    const string PlayerOptions = "player-options.md";

    /// <summary>The names of every check, in the order they are registered.</summary>
    public static IReadOnlyCollection<string> Names => Registry.Keys;

    /// <summary>True when a check of this name exists.</summary>
    /// <param name="name">A name from a migration's <c>checks</c>.</param>
    public static bool Exists(string name) => Registry.ContainsKey(name);

    /// <summary>Runs one check.</summary>
    /// <param name="name">The check's name.</param>
    /// <param name="input">What it looks at.</param>
    /// <returns>Its failure lines, each starting with the check's name; none when it passes.</returns>
    /// <exception cref="DmcException">No check has this name.</exception>
    public static IEnumerable<string> Run(string name, CheckInput input) =>
        Registry.TryGetValue(name, out var check)
            ? check(input).Select(line => $"{name}: {line}")
            : throw new DmcException($"no check named {name}: update dmc");

    /// <summary>An HTML comment, possibly spanning lines.</summary>
    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Comment { get; }

    /// <summary>A session reference such as <c>s12</c> or <c>s12.3</c>.</summary>
    [GeneratedRegex(@"\bs\d+(?:\.\d+)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex SessionReference { get; }

    /// <summary>A line that starts, after list marks, quote marks and bold, with "Last played" (the form <c>dmc size</c> looks for).</summary>
    [GeneratedRegex(@"^[\s\-*>_]*Last played\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LastPlayed { get; }

    /// <summary>
    /// A line that starts, after heading marks, list marks, quote marks and bold, with "Character arcs": the Arc plan's
    /// line, or a subheading such as <c>### Character arcs</c>, for what each character wants.
    /// </summary>
    [GeneratedRegex(@"^[\s#\-*+>_]*Character arcs\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterArcs { get; }

    /// <summary>The character sheets of a campaign that have sections: <c>pc-*.md</c> and <c>npc-*.md</c>, not their <c>-history.md</c> files.</summary>
    /// <param name="files">The campaign's files.</param>
    /// <param name="npcOnly">True for the NPC and companion sheets only.</param>
    static IEnumerable<KeyValuePair<string, string>> SheetsOf(IReadOnlyDictionary<string, string> files, bool npcOnly) =>
        files.Where(f =>
        {
            if (!f.Key.StartsWith(Sheets, StringComparison.Ordinal) || !f.Key.EndsWith(".md", StringComparison.Ordinal))
                return false;
            string name = f.Key[Sheets.Length..];
            if (name.Contains('/') || name.EndsWith("-history.md", StringComparison.Ordinal))
                return false;
            return name.StartsWith("npc-", StringComparison.Ordinal) || (!npcOnly && name.StartsWith("pc-", StringComparison.Ordinal));
        }).OrderBy(f => f.Key, StringComparer.Ordinal);

    /// <summary>A file's lines with its HTML comments taken out (each becomes its line breaks).</summary>
    /// <param name="text">The file's text.</param>
    static string[] Lines(string text) =>
        Comment.Replace(text.Replace("\r\n", "\n"), m => new string('\n', m.Value.Count(c => c == '\n'))).Split('\n');

    /// <summary>The <c>## </c> headings of a file, without the <c>## </c>.</summary>
    /// <param name="text">The file's text.</param>
    static List<string> SectionHeadings(string text) =>
        [.. Lines(text).Where(l => l.StartsWith("## ", StringComparison.Ordinal)).Select(l => l[3..].Trim())];

    /// <summary>The lines of one <c>## </c> section, without its heading; null when the file has no such section.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="heading">The heading, compared ignoring case.</param>
    static List<string>? Section(string text, string heading)
    {
        List<string>? lines = null;
        foreach (string line in Lines(text))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (lines is not null)
                    break;
                if (line[3..].Trim().Equals(heading, StringComparison.OrdinalIgnoreCase))
                    lines = [];
                continue;
            }
            lines?.Add(line);
        }
        return lines;
    }

    /// <summary>
    /// The text of one <c>## </c> section with its HTML comments kept, without its heading; null when the file has no
    /// such section. A heading inside a comment does not start or end a section. <see cref="Section"/> strips the
    /// comments, which is right for content and wrong for a check of the template's guidance.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="heading">The heading, compared ignoring case.</param>
    static string? RawSection(string text, string heading)
    {
        string[] raw = text.Replace("\r\n", "\n").Split('\n');
        string[] stripped = Lines(text);
        System.Text.StringBuilder? section = null;
        for (int i = 0; i < raw.Length; i++)
        {
            if (stripped[i].StartsWith("## ", StringComparison.Ordinal))
            {
                if (section is not null)
                    break;
                if (stripped[i][3..].Trim().Equals(heading, StringComparison.OrdinalIgnoreCase))
                    section = new();
                continue;
            }
            section?.Append(raw[i]).Append('\n');
        }
        return section?.ToString();
    }


    /// <summary>
    /// Whether a section's template guidance is current: some comment in it names <paramref name="marker"/>, and no comment
    /// that opens with <paramref name="opening"/>, the words every version of the template's comment opens with, lacks
    /// it. An older template comment left beside the new one is not current.
    /// </summary>
    /// <param name="text">A section's raw text.</param>
    /// <param name="opening">The opening words of the template's comment, in every version.</param>
    /// <param name="marker">Words only the current version holds.</param>
    static bool GuidanceCurrent(string text, string opening, string marker)
    {
        var comments = Comment.Matches(text).Select(m => m.Value).ToList();
        bool Opens(string c) => c[4..].TrimStart().StartsWith(opening, StringComparison.OrdinalIgnoreCase);
        bool Names(string c) => c.Contains(marker, StringComparison.OrdinalIgnoreCase);
        return comments.Any(Names) && !comments.Any(c => Opens(c) && !Names(c));
    }

    /// <summary>The rows of the first table in some lines, after its header and separator; null when there is no table.</summary>
    /// <param name="lines">A section's lines.</param>
    static List<string>? TableRows(List<string> lines)
    {
        var table = lines.Select(l => l.Trim()).SkipWhile(l => !l.StartsWith('|')).TakeWhile(l => l.StartsWith('|')).ToList();
        if (table.Count < 2 || ContentUnits.Normalise(table[1]) is not null)
            return null;
        return table[2..];
    }

    /// <summary>The first cell of a table row, without bold or italic marks.</summary>
    /// <param name="row">A table row.</param>
    static string Who(string row)
    {
        string[] cells = row.Trim().Split('|');
        return cells.Length < 2 ? "" : cells[1].Replace("**", "").Replace("__", "").Trim();
    }

    /// <summary>The finished rows of the Opposition table of a <c>dm-notes.md</c>: those whose second cell starts <c>0 /</c> or <c>0/</c>.</summary>
    /// <param name="text">The file's text.</param>
    /// <returns>The rows, or null when there is no Opposition section with a table.</returns>
    static List<string>? DeadRows(string text) =>
        Section(text, "Opposition") is { } section && TableRows(section) is { } rows ? [.. rows.Where(Flags.NoneAlive)] : null;

    /// <summary><c>sheets-end-with-history</c> (migration 002): a PC or NPC sheet with a history section has it as its last <c>## </c> section.</summary>
    /// <param name="input">The campaigns.</param>
    static IEnumerable<string> SheetsEndWithHistory(CheckInput input)
    {
        foreach (var (path, text) in SheetsOf(input.New, npcOnly: false))
        {
            var headings = SectionHeadings(text);
            bool IsHistory(string h) => PersonRecords.RecordHistory.IsHistory(h);
            int history = headings.FindIndex(IsHistory);
            // Everything from the first history section on is history: two history-like sections may end a sheet together.
            if (history >= 0 && headings.Skip(history).FirstOrDefault(h => !IsHistory(h)) is { } after)
                yield return $"{path}: ## {headings[history]} is not the last section (## {after} follows it)";
        }
    }

    /// <summary>
    /// <c>npc-sheets-have-names-line</c> (migration 003): every NPC or companion sheet has the template's "Names they use"
    /// line; or, once the campaign has records (migration 010, spec 032 research R9), the "Names for places and things"
    /// line that replaced it, so a campaign below standard 3 can be brought to 10 in one migration.
    /// </summary>
    /// <param name="input">The campaigns.</param>
    static IEnumerable<string> NpcSheetsHaveNamesLine(CheckInput input)
    {
        bool records = input.New.Keys.Any(k => k.StartsWith(RecordsFolder, StringComparison.Ordinal));
        foreach (var (path, text) in SheetsOf(input.New, npcOnly: true))
        {
            var lines = Lines(text);
            if (!lines.Any(l => l.Contains("Names they use", StringComparison.OrdinalIgnoreCase))
                && !(records && lines.Any(l => l.Contains(NamesForPlaces, StringComparison.OrdinalIgnoreCase))))
                yield return $"{path} has no Names they use line";
        }
    }

    /// <summary>The folder of the records (migration 010), as a campaign path.</summary>
    const string RecordsFolder = "records/";

    /// <summary>
    /// Whether the campaign's <c>player-options.md</c> says it continues another, as dmc reads the line when it follows
    /// links (<see cref="CampaignLinks.ContinuesOf"/>: <c>none</c> is no link), so its records may name persons whose
    /// records are there. A side or world link is not one: the check after each edit knows only the persons of a
    /// campaign this one continues (T080).
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static bool ContinuesAnother(CheckInput input) =>
        input.New.TryGetValue(PlayerOptions, out var text) && CampaignLinks.ContinuesOf(text, "") is not null;

    /// <summary>The sheet line migration 010 leaves for the names of places and things.</summary>
    const string NamesForPlaces = "Names for places and things";

    /// <summary>
    /// <c>records-in-place</c> (migration 010, spec 032 FR-008): every sheet's person has a record; every record passes
    /// the rules of its shape (<see cref="PersonRecords.RecordRules"/>, scenes not looked up: the check after each edit
    /// did that); no sheet has a "Names they use" line; and no canon People entry has an <c>(also: …)</c> bracket.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> RecordsInPlace(CheckInput input)
    {
        // In a campaign that continues another, a row may name a person whose record is there, which this check cannot see (T075, T080).
        var records = new List<PersonRecords.PersonRecord>();
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith(RecordsFolder, StringComparison.Ordinal) && f.Key.EndsWith(".json", StringComparison.Ordinal)
                     && !PersonRecords.RecordArchives.IsOther(f.Key[RecordsFolder.Length..])).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (PersonRecords.RecordFiles.Parse("", path[RecordsFolder.Length..], text, out var record) is { } error)
                yield return error;
            else
                records.Add(record!);
        }
        foreach (string error in PersonRecords.RecordRules.Check(PersonRecords.SceneBook.Lenient(ContinuesAnother(input), CalendarOf(input)), records).Errors)
            yield return error;
        var persons = new HashSet<string>(records.Select(r => r.Person), StringComparer.OrdinalIgnoreCase);
        foreach (var (path, text) in SheetsOf(input.New, npcOnly: false))
        {
            var lines = Lines(text);
            string? title = lines.FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal)) is { } heading ? PersonRecords.RecordFiles.SheetPerson(heading[2..]) : null;
            if (title is not null && !persons.Contains(title))
                yield return $"{path}: {title} has no record in records/";
            if (lines.Any(l => l.Contains("**Names they use**", StringComparison.Ordinal)))
                yield return $"{path} still has a Names they use line";
        }
        if (input.New.TryGetValue(Canon, out string? canon) && Section(canon, Retrieval.Register.PeopleHeading) is { } people)
            foreach (string line in people.Where(l => l.Contains("(also:", StringComparison.OrdinalIgnoreCase)))
                yield return $"{Canon} People: an entry still has (also: …): {(line.Length > 80 ? line[..80] + "..." : line.Trim())}";
    }

    /// <summary>
    /// <c>calendar-in-place</c> (the calendar migration, spec 037 FR-010 and FR-002; spec 056): <c>calendar.json</c> is there,
    /// reads, names its calendar, and has the weekday reference its week needs, and when it records an old calendar, no date of that calendar is left without its
    /// year in the files a draft reads (a holiday word is the player's to rule, and not checked).
    /// </summary>
    /// <param name="input">The campaign before and after.</param>
    static IEnumerable<string> CalendarInPlace(CheckInput input)
    {
        if (!input.New.TryGetValue(Calendar.CalendarFile.Name, out string? text))
        {
            yield return $"no {Calendar.CalendarFile.Name}: write it with the campaign's weekday reference";
            yield break;
        }
        Calendar.OldCalendar? old;
        string? problem;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(text);
            problem = Calendar.CalendarFile.Of(doc.RootElement) is { Reference: null, System.NeedsReference: true }
                ? "no \"weekday\" reference"
                : !Calendar.CalendarFile.NamesCalendar(text) ? "no \"calendar\": name the calendar the campaign converts into" : null;
            old = Calendar.OldCalendar.Parse(doc.RootElement);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or DmcException)
        {
            // CalendarFile names the file in its message; the line below names it once.
            problem = e.Message.StartsWith(Calendar.CalendarFile.Name + ": ", StringComparison.Ordinal) ? e.Message[(Calendar.CalendarFile.Name.Length + 2)..] : e.Message;
            old = null;
        }
        if (problem is not null)
        {
            yield return $"{Calendar.CalendarFile.Name}: {problem}";
            yield break;
        }
        if (old is null)
            yield break;
        var files = input.New.Where(f => Calendar.CalendarDraft.Reads(f.Key)).OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (f.Key, f.Value));
        foreach (var change in Calendar.CalendarDraft.Scan(files, old).Where(c => c.New != Calendar.CalendarDraft.Keep).Take(10))
            yield return $"{change.File}:{change.Line}: an old date is left: {change.Old}";
    }

    /// <summary>The calendar of the migrated campaign's <c>calendar.json</c>, or the default when it has none that reads.</summary>
    /// <param name="input">The campaign before and after.</param>
    static Calendar.CalendarSystem CalendarOf(CheckInput input)
    {
        if (!input.New.TryGetValue(Calendar.CalendarFile.Name, out string? text))
            return Calendar.CalendarSystem.Default;
        try
        {
            return Calendar.CalendarFile.Parse(text).System;
        }
        catch (DmcException)
        {
            return Calendar.CalendarSystem.Default;
        }
    }

    /// <summary>
    /// <c>calendar-named</c> (migration 015, spec 056): a campaign's <c>calendar.json</c>, when it has one, reads: it names
    /// a calendar the kit ships or writes one of its own, and a weekday reference in it fits that calendar's week. A file
    /// with a reference and no <c>calendar</c>, from before spec 056, fails, since the default calendar has no week.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> CalendarNamed(CheckInput input)
    {
        if (!input.New.TryGetValue(Calendar.CalendarFile.Name, out string? text))
            yield break;
        string? problem = null;
        try
        {
            if (Calendar.CalendarFile.Parse(text) is { Reference: null, System.NeedsReference: true })
                problem = $"{Calendar.CalendarFile.Name}: no \"weekday\" reference for a week that runs through the year";
        }
        catch (DmcException e)
        {
            problem = e.Message;
        }
        if (problem is not null)
            yield return problem;
    }

    /// <summary>
    /// <c>sheets-in-records</c> (migration 011, spec 036 FR-013): no person sheet is left in <c>character-sheets/</c>
    /// (<c>minor-npcs.md</c> and the <c>-history.md</c> files stay); each person sheet the campaign had before is printed
    /// by a record that names it as <c>sheet</c> and holds its facts or lists; and every record passes the rules of its
    /// shape, as <see cref="RecordsInPlace"/> checks them.
    /// </summary>
    /// <param name="input">The campaign before and after.</param>
    static IEnumerable<string> SheetsInRecords(CheckInput input)
    {
        var records = new List<PersonRecords.PersonRecord>();
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith(RecordsFolder, StringComparison.Ordinal) && f.Key.EndsWith(".json", StringComparison.Ordinal)
                     && !PersonRecords.RecordArchives.IsOther(f.Key[RecordsFolder.Length..])).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (PersonRecords.RecordFiles.Parse("", path[RecordsFolder.Length..], text, out var record) is { } error)
                yield return error;
            else
                records.Add(record!);
        }
        foreach (string error in PersonRecords.RecordRules.Check(PersonRecords.SceneBook.Lenient(ContinuesAnother(input), CalendarOf(input)), records).Errors)
            yield return error;
        foreach (var (path, _) in SheetsOf(input.New, npcOnly: false))
            yield return $"{path} is still a Markdown sheet: move its lines into its person's record";
        var printed = new HashSet<string>(records.Where(r => r.HasSheetContent && r.Sheet is not null).Select(r => r.Sheet!), StringComparer.OrdinalIgnoreCase);
        foreach (var (path, _) in SheetsOf(input.Old, npcOnly: false))
            if (!printed.Contains(path[Sheets.Length..]))
                yield return $"{path}: no record prints it (\"sheet\": \"{path[Sheets.Length..]}\", with its facts and lists)";
        // The archives and the minor table (T041, T042): none left as Markdown, each one before held in records/.
        var archives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith(RecordsFolder, StringComparison.Ordinal) && PersonRecords.RecordArchives.IsArchiveFile(f.Key[RecordsFolder.Length..])))
            if (PersonRecords.RecordArchives.ParseArchive(path[RecordsFolder.Length..], text, out var archive) is { } error)
                yield return error;
            else
            {
                foreach (string problem in PersonRecords.RecordArchives.Errors(PersonRecords.SceneBook.Lenient(ContinuesAnother(input), CalendarOf(input)), archive!))
                    yield return problem;
                if (archive!.Archive is { } file)
                    archives.Add(file);
            }
        foreach (string path in input.New.Keys.Where(k => k.StartsWith(Sheets, StringComparison.Ordinal) && k.EndsWith("-history.md", StringComparison.Ordinal)))
            yield return $"{path} is still Markdown: move its lines into records/ as an archive";
        foreach (string path in input.Old.Keys.Where(k => k.StartsWith(Sheets, StringComparison.Ordinal) && k.EndsWith("-history.md", StringComparison.Ordinal)))
            if (!archives.Contains(path[Sheets.Length..]))
                yield return $"{path}: no archive in records/ prints it (\"archive\": \"{path[Sheets.Length..]}\")";
        string minor = RecordsFolder + PersonRecords.RecordArchives.MinorFile;
        if (input.New.ContainsKey(Sheets + PersonRecords.RecordArchives.MinorSheet))
            yield return $"{Sheets}{PersonRecords.RecordArchives.MinorSheet} is still Markdown: move its rows into {minor}";
        else if (input.Old.ContainsKey(Sheets + PersonRecords.RecordArchives.MinorSheet) && !input.New.ContainsKey(minor))
            yield return $"{Sheets}{PersonRecords.RecordArchives.MinorSheet}: no {minor} holds its rows";
        if (input.New.TryGetValue(minor, out string? table))
        {
            if (PersonRecords.RecordArchives.ParseMinor(table, out var read) is { } error)
                yield return error;
            else
                foreach (string problem in PersonRecords.RecordArchives.Errors(PersonRecords.SceneBook.Lenient(ContinuesAnother(input), CalendarOf(input)), read!, records))
                    yield return problem;
        }
    }

    /// <summary><c>no-dead-opposition-rows</c> (migration 004): the Opposition table of <c>story/dm-notes.md</c> has no row with none left alive.</summary>
    /// <param name="input">The campaigns.</param>
    static IEnumerable<string> NoDeadOppositionRows(CheckInput input)
    {
        if (!input.New.TryGetValue(DmNotes, out string? text) || DeadRows(text) is not { } dead)
        {
            yield return $"no Opposition table found in {DmNotes}";
            yield break;
        }
        foreach (string row in dead)
            yield return $"{DmNotes} Opposition still has {Who(row)}, with none left alive: move the row to {DmNotesArchive}";
    }

    /// <summary>
    /// <c>fights-have-timeline</c> (migration 004): every Opposition row that was finished in the backup is a row of
    /// <c>story/dm-notes-archive.md</c>, and a line under <c>## Timeline</c> in <c>story/canon.md</c> carries a session
    /// reference and the row's "Who" text (ignoring case).
    /// </summary>
    /// <param name="input">The campaigns.</param>
    static IEnumerable<string> FightsHaveTimeline(CheckInput input)
    {
        if (!input.Old.TryGetValue(DmNotes, out string? old) || DeadRows(old) is not { Count: > 0 } dead)
            yield break;
        var archived = input.New.TryGetValue(DmNotesArchive, out string? archive)
            ? Lines(archive).Where(l => l.TrimStart().StartsWith('|')).Select(Who).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];
        var timeline = input.New.TryGetValue(Canon, out string? canon) && Section(canon, "Timeline") is { } section
            ? section.Where(l => SessionReference.IsMatch(l)).ToList()
            : [];
        foreach (string row in dead)
        {
            string who = Who(row);
            if (!archived.Contains(who))
                yield return $"{who}: the finished row is not in {DmNotesArchive}";
            if (!timeline.Any(l => l.Contains(who, StringComparison.OrdinalIgnoreCase)))
                yield return $"{who}: no line under ## Timeline in {Canon} names it with a session reference (sN.M)";
        }
    }

    /// <summary><c>one-last-played-line</c> (migration 004): <c>story/dm-notes.md</c> has at most one Last played line and no Mix tracker section.</summary>
    /// <param name="input">The campaigns.</param>
    static IEnumerable<string> OneLastPlayedLine(CheckInput input)
    {
        if (!input.New.TryGetValue(DmNotes, out string? text))
            yield break;
        string[] lines = Lines(text);
        if (lines.Any(l => l.TrimStart().StartsWith('#') && l.Contains("Mix tracker", StringComparison.OrdinalIgnoreCase)))
            yield return $"{DmNotes} still has a Mix tracker section: one Last played line replaces it";
        int count = lines.Count(l => LastPlayed.IsMatch(l));
        if (count > 1)
            yield return $"{DmNotes} has {count} Last played lines, where one belongs";
    }

    /// <summary>
    /// <c>continuity-section</c> (migration 005, spec 011 R14): the campaign's <c>player-options.md</c> has no Predecessor
    /// line left, and has a <c>## Continuity</c> section holding its three lines (each <c>none</c> or names). A campaign
    /// with no player options is not checked.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> ContinuitySection(CheckInput input)
    {
        if (!input.New.TryGetValue(PlayerOptions, out string? text))
            yield break;
        // The lines as dmc reads them when it follows links, so the check and the links never disagree.
        var links = CampaignLinks.Parse(text);
        if (links.Predecessor is not null)
            yield return $"{PlayerOptions} still has a Predecessor line: the Continuity section replaces it";
        if (links.Section is not { } section)
        {
            yield return $"{PlayerOptions} has no ## Continuity section";
            yield break;
        }
        foreach (string name in CampaignLinks.SectionLines)
        {
            if (!section.Any(l => l.Name == name))
                yield return $"{PlayerOptions}'s Continuity section has no {name} line";
        }
    }

    /// <summary>
    /// <c>companions-have-play-card</c> (migration 006, spec 013 FR-012): each companion's sheet, found from
    /// <c>game-state.md</c>'s Party status as <c>dmc size</c> finds it (<see cref="ReadSet.MatchCompanion"/>), has
    /// <c>## Play card</c> as its first <c>## </c> section. A PC's sheet and a block with no sheet (a treasure kept under
    /// Party status) are not checked.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> CompanionsHavePlayCard(CheckInput input)
    {
        if (!input.New.TryGetValue(GameState, out string? state))
            yield break;
        var sheets = SheetFiles(input);
        var titles = sheets.Select(s => Lines(s.Value).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal)) is { } t
            ? t[2..].Trim() : Path.GetFileNameWithoutExtension(s.Key)).ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string block in ReadSet.CompanionBlocks(Measurement.Split(System.Text.Encoding.UTF8.GetBytes(state))))
        {
            int index = ReadSet.MatchCompanion(block, titles);
            if (index < 0)
                continue;
            var (path, text) = sheets[index];
            if (path[Sheets.Length..].StartsWith("pc-", StringComparison.Ordinal) || !seen.Add(path))
                continue;
            string? first = SectionHeadings(text).FirstOrDefault();
            if (!string.Equals(first, ReadSet.PlayCardHeading[3..], StringComparison.OrdinalIgnoreCase))
                yield return $"{path}: the companion {block} has no ## Play card as the sheet's first section";
        }
    }

    /// <summary>
    /// <c>people-entries-named</c> (migration 006, spec 013 FR-012, FR-018): every list item under <c>## People</c> in
    /// <c>story/canon.md</c> starts with a bold name (<see cref="Retrieval.Register.IsNamedOrNotAnEntry"/>), the shape the
    /// hook's register reads.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> PeopleEntriesNamed(CheckInput input)
    {
        if (!input.New.TryGetValue(Canon, out string? canon) || Section(canon, Retrieval.Register.PeopleHeading) is not { } people)
            yield break;
        foreach (string line in people.Where(l => !Retrieval.Register.IsNamedOrNotAnEntry(l)))
            yield return $"{Canon} People: an entry with no bold name first: {(line.Length > 80 ? line[..80] + "..." : line.Trim())}";
    }

    /// <summary>
    /// <c>dm-notes-have-arc-plan</c> (migration 007, spec 014 FR-005b): <c>story/dm-notes.md</c> has a <c>## Arc plan</c>
    /// section (the heading <see cref="Flags.ArcPlan"/>, as <c>dmc size</c> reads it), and a line or subheading in it,
    /// outside comments, that starts with "Character arcs", where § Fun first of the play rules sends what each character
    /// wants. A <c>### </c> subsection stays inside the section; a campaign with no <c>dm-notes.md</c> is not checked.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> DmNotesHaveArcPlan(CheckInput input)
    {
        if (!input.New.TryGetValue(DmNotes, out string? text))
            yield break;
        if (Section(text, Flags.ArcPlan) is not { } plan)
            yield return $"{DmNotes} has no ## {Flags.ArcPlan} section";
        else if (!plan.Any(l => CharacterArcs.IsMatch(l)))
            yield return $"{DmNotes}'s {Flags.ArcPlan} has no Character arcs line";
    }

    /// <summary>The <c>## Antagonists</c> heading of <c>story/dm-notes.md</c>.</summary>
    const string Antagonists = "Antagonists";

    /// <summary>
    /// <c>arc-plan-guidance-current</c> (migration 008, spec 015 FR-011): the template's guidance in
    /// <c>story/dm-notes.md</c> is the current one. Its Arc plan section, when there is one, holds a comment naming the
    /// Five Commandments, and it has a <c>## Antagonists</c> section whose comment asks for each antagonist's next move.
    /// Only comments count, so an arc that names its structure in a line of its own does not pass for the guidance. A
    /// campaign with no <c>dm-notes.md</c> is not checked, and one with no Arc plan is left to
    /// <c>dm-notes-have-arc-plan</c>.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> ArcPlanGuidanceCurrent(CheckInput input)
    {
        if (!input.New.TryGetValue(DmNotes, out string? text))
            yield break;
        if (RawSection(text, Flags.ArcPlan) is { } plan && !GuidanceCurrent(plan, "The current arc of a homebrew campaign", "Five Commandments"))
            yield return $"{DmNotes}'s {Flags.ArcPlan} has an older template comment";
        if (RawSection(text, Antagonists) is not { } antagonists)
            yield return $"{DmNotes} has no ## {Antagonists} section";
        else if (!GuidanceCurrent(antagonists, "For each: what they want", "next move"))
            yield return $"{DmNotes}'s {Antagonists} has an older template comment";
    }

    /// <summary>The <c>## Secrets</c> heading of <c>story/dm-notes.md</c>.</summary>
    const string Secrets = "Secrets";

    /// <summary>
    /// <c>fronts-and-clues-guidance-current</c> (migration 013, plan 053): <c>story/dm-notes.md</c>'s
    /// <c>## Antagonists</c> comment asks for grim portents, and its <c>## Secrets</c> comment asks for three clues. Only
    /// comments count, as in <see cref="ArcPlanGuidanceCurrent"/>. A campaign with no <c>dm-notes.md</c> is not checked.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> FrontsAndCluesGuidanceCurrent(CheckInput input)
    {
        if (!input.New.TryGetValue(DmNotes, out string? text))
            yield break;
        if (RawSection(text, Antagonists) is not { } antagonists)
            yield return $"{DmNotes} has no ## {Antagonists} section";
        else if (!GuidanceCurrent(antagonists, "For each: what they want", "portents"))
            yield return $"{DmNotes}'s {Antagonists} comment does not ask for portents";
        if (RawSection(text, Secrets) is not { } secrets)
            yield return $"{DmNotes} has no ## {Secrets} section";
        else if (!GuidanceCurrent(secrets, "Things the player has not discovered", "three clues"))
            yield return $"{DmNotes}'s {Secrets} comment does not ask for three clues";
    }

    /// <summary>
    /// <c>dated-plan-guidance-current</c> (migration 022, plan 403): the template's guidance asks for in-world dates. In
    /// <c>story/dm-notes.md</c> the Arc plan's comment asks for the date each stage's danger comes and the
    /// <c>## Antagonists</c> comment for a <c>due:</c> date on each next move, and no comment in <c>player-options.md</c>
    /// still sizes quests and scenes to the story timeline. Only comments count, as in
    /// <see cref="ArcPlanGuidanceCurrent"/>. A file the campaign lacks is not checked, and one with no Arc plan is left to
    /// <c>dm-notes-have-arc-plan</c>.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> DatedPlanGuidanceCurrent(CheckInput input)
    {
        if (input.New.TryGetValue(DmNotes, out string? notes))
        {
            if (RawSection(notes, Flags.ArcPlan) is { } plan && !GuidanceCurrent(plan, "The current arc of a homebrew campaign", "the in-world date its danger comes"))
                yield return $"{DmNotes}'s {Flags.ArcPlan} comment does not ask for the date each danger comes";
            if (RawSection(notes, Antagonists) is not { } antagonists)
                yield return $"{DmNotes} has no ## {Antagonists} section";
            else if (!GuidanceCurrent(antagonists, "For each: what they want", "`due:"))
                yield return $"{DmNotes}'s {Antagonists} comment does not ask for a due: date";
        }
        if (input.New.TryGetValue(PlayerOptions, out string? options)
            && Comment.Matches(options).Any(c => c.Value.Contains("Size quests and scenes to it", StringComparison.OrdinalIgnoreCase)))
            yield return $"{PlayerOptions}'s Story timeline comment still sizes quests and scenes to the timeline";
    }

    /// <summary>A number of a sheet that a rewrite must not lose: dice (<c>2d8</c>) or a whole number, each part of a range or a count (<c>150/600</c>) on its own, since a rewrite may part them.</summary>
    [GeneratedRegex(@"\d+(?:d\d+)*", RegexOptions.CultureInvariant)]
    private static partial Regex SheetNumber();

    /// <summary>
    /// <c>combat-in-place</c> (migration 023, plan 405): each member under Party status has a sheet printed by one record
    /// whose <c>combat</c> reads with no problem; no fact or list it replaces is still beside it; each <c>uses</c> names a
    /// part of the member's resources; and each number of a fact or entry the migration changed or removed is still
    /// somewhere in the record or the member's block, since <c>dmc campaign verify</c> sees a JSON file as one unit and would
    /// pass a record that lost a line. Session references are not numbers.
    /// </summary>
    /// <param name="input">The campaign before and after.</param>
    static IEnumerable<string> CombatInPlace(CheckInput input)
    {
        if (!input.New.TryGetValue(GameState, out string? state))
            yield break;
        var records = new List<(string Path, PersonRecords.PersonRecord Record)>();
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith(RecordsFolder, StringComparison.Ordinal) && f.Key.EndsWith(".json", StringComparison.Ordinal)
                     && !PersonRecords.RecordArchives.IsOther(f.Key[RecordsFolder.Length..])).OrderBy(f => f.Key, StringComparer.Ordinal))
            if (PersonRecords.RecordFiles.Parse("", path[RecordsFolder.Length..], text, out var record) is { } bad)
                yield return bad;
            else if (record!.Sheet is not null)
                records.Add((path, record));
        foreach (var (name, lines) in Dmc.Sheets.SheetExport.PartyBlocks(Dmc.Sheets.SheetText.Sections(Dmc.Sheets.SheetText.LinesWithoutComments(state))))
        {
            var fields = Dmc.Sheets.SheetText.Fields(lines);
            if (!Maps.PartyPage.IsMember(fields))
                continue;
            var named = records.Where(r => Dmc.Sheets.SheetExport.Names(r.Record.SheetTitle, r.Record.Sheet!, name)).ToList();
            if (named.Count != 1)
            {
                yield return $"{name.Trim()}: {named.Count} records print a sheet with this name as its title: the member's block and one record must name each other";
                continue;
            }
            var (path, record) = named[0];
            if (record.Combat is not { } combat)
            {
                yield return $"{path} has no combat";
                continue;
            }
            foreach (string problem in combat.Problems)
                yield return $"{path} combat: {problem}";
            foreach (string label in PersonRecords.Combat.Replaced(record))
                yield return $"{path} still has \"{label}\" beside combat";
            foreach (string uses in Maps.CombatSheet.UnnamedUses(combat, fields))
                yield return $"{path} combat uses \"{uses}\", which {name.Trim()}'s Class resources and Spell slots left do not name";
            if (!input.Old.TryGetValue(path, out string? before) || PersonRecords.RecordFiles.Parse("", path[RecordsFolder.Length..], before, out var old) is not null)
                continue;
            var kept = new HashSet<string>(Numbers(input.New[path]).Concat(Numbers(string.Join("\n", lines))), StringComparer.Ordinal);
            var still = new HashSet<string>(record.Facts.Select(f => f.Value).Concat(record.Lists.Select(e => e.Text)).OfType<string>(), StringComparer.Ordinal);
            foreach (var (label, text) in old!.Facts.Select(f => (f.Key, f.Value)).Concat(old.Lists.Select(e => (e.List, e.Text))))
                if (text is not null && !still.Contains(text) && Numbers(text).Where(n => !kept.Contains(n)).Distinct().ToList() is { Count: > 0 } lost)
                    yield return $"{path}: \"{label?.Trim()}\" had {string.Join(", ", lost)}, which the new record does not have: put it in combat, or with its words in Traits (Features and traits on a PC's)";
        }
    }

    /// <summary>The numbers of a text, its session references left out.</summary>
    /// <param name="text">The text.</param>
    static IEnumerable<string> Numbers(string text) => SheetNumber().Matches(SessionReference.Replace(text, "")).Select(m => m.Value);

    /// <summary>The Character arcs line of the Arc plan template's comment before spec 055, which migration 014 replaces.</summary>
    const string OldCharacterArcsLine = "- Character arcs: for the PC and each companion, what they want or must face in this arc, how the main plot meets it, and a moment that tests it.";

    /// <summary>A map token's kind as a map written before spec 055 named a party member.</summary>
    [GeneratedRegex("\"kind\"\\s*:\\s*\"ally\"", RegexOptions.CultureInvariant)]
    private static partial Regex OldPartyKind();

    /// <summary>
    /// <c>party-words-in-place</c> (migration 014, spec 055): the play rules' vocabulary. <c>game-state.md</c> has no
    /// <c>### With the party, not companions</c> block and no "No fight in progress." line; no map under <c>maps/</c>
    /// gives a token the kind <c>ally</c>; and <c>story/dm-notes.md</c>'s Arc plan comment, when it is the template's,
    /// has no comment holding the earlier template's Character arcs line, the one line migration 014's step 4 replaces; a
    /// comment the player or DMC reworded is kept, as the step says, and passes. A file the campaign lacks is not checked.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> PartyWordsInPlace(CheckInput input)
    {
        if (input.New.TryGetValue(GameState, out string? state))
        {
            if (state.Contains("### " + ReadSet.OldNotInParty, StringComparison.OrdinalIgnoreCase))
                yield return $"{GameState} still has the block \"{ReadSet.OldNotInParty}\"";
            if (state.Contains("No fight in progress.", StringComparison.Ordinal))
                yield return $"{GameState} still says \"No fight in progress.\"";
        }
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith("maps/", StringComparison.Ordinal)
                                                          && f.Key.EndsWith(".json", StringComparison.Ordinal))
                                              .OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (OldPartyKind().IsMatch(text))
                yield return $"{path} has a token of kind \"ally\", now \"party\"";
        }
        if (input.New.TryGetValue(DmNotes, out string? notes) && RawSection(notes, Flags.ArcPlan) is { } plan
            && Comment.Matches(plan).Any(c => c.Value.Split('\n').Any(l => l.Trim() == OldCharacterArcsLine)))
            yield return $"{DmNotes}'s {Flags.ArcPlan} comment still has the earlier Character arcs line, which does not say when an ally gets a character arc";
    }

    /// <summary>
    /// <c>secrets-ledger-in-place</c> (migration 016, plan 058): the campaign has <c>story/secrets.json</c>, and it reads
    /// as <see cref="Retrieval.Secrets.Parse"/> reads it. An empty ledger passes: a campaign may have no secret yet.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> SecretsLedgerInPlace(CheckInput input)
    {
        if (!input.New.TryGetValue(Retrieval.Secrets.Label, out string? ledger))
            yield return $"{Retrieval.Secrets.Label} is missing";
        else if (Retrieval.Secrets.Parse(ledger, out _) is { } bad)
            yield return bad;
    }

    /// <summary>
    /// <c>promises-in-place</c> (migration 019, plan 393): the campaign has <c>story/promises.json</c>, and it reads as
    /// <see cref="Retrieval.Promises.Parse"/> reads it; and <c>story/canon.md</c>'s Prices, debts and promises comment
    /// points at the ledger, as the template's does. An empty ledger passes: a campaign may have no promise with no end.
    /// A campaign with no canon, or no such section, is not checked for the comment.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> PromisesInPlace(CheckInput input)
    {
        if (!input.New.TryGetValue(Retrieval.Promises.Label, out string? ledger))
            yield return $"{Retrieval.Promises.Label} is missing";
        else if (Retrieval.Promises.Parse(ledger, out _) is { } bad)
            yield return bad;
        if (input.New.TryGetValue(Canon, out string? canon) && RawSection(canon, Size.ReadSet.Prices) is { } section
            && !GuidanceCurrent(section, "Never archived", "promises.json"))
            yield return $"{Canon}'s {Size.ReadSet.Prices} has an older template comment";
    }

    /// <summary>
    /// <c>world-carried</c> (migration 020, plan 399): the campaign's own files leave out nothing the digests say much about
    /// (<see cref="CarryOver.Find"/>), or <see cref="CarryOver.SettledPath"/> settles it. A campaign with no digest passes.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> WorldCarried(CheckInput input)
    {
        var found = CarryOver.Find(input.New);
        return [.. found.Problems, .. found.Open.Select(g => g.Line)];
    }

    /// <summary>
    /// <c>canon-stays-whole</c> (migration 021, plan 402): <c>story/canon.md</c>, above its first section, no longer says that
    /// a full save moves lines out of it. A campaign with no canon passes.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> CanonStaysWhole(CheckInput input)
    {
        if (input.New.TryGetValue(Canon, out string? canon) && canon.Split("\n## ")[0].Contains("The full save moves subjects", StringComparison.OrdinalIgnoreCase))
            yield return $"{Canon}'s opening still says a full save moves lines out of it";
    }

    /// <summary>
    /// <c>places-in-place</c> (migration 017, plan 182): every place record, <c>places/*.json</c>, reads as
    /// <see cref="Retrieval.PlaceRecords.Parse"/> reads it; <c>story/canon.md</c>'s <c>## Places</c> comment points at
    /// <c>places/</c>, as the template's does; and no line of that section opens with the name of a place with a record
    /// (<see cref="Retrieval.PlaceRecords.CanonLinesToMove"/>). A campaign with no record passes the first and the last: it
    /// may have no place that has earned one yet. A campaign with no canon, or no § Places, is not checked for it.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> PlacesInPlace(CheckInput input)
    {
        var places = new List<(string File, Retrieval.PlaceRecords.Record Record)>();
        foreach (var (path, text) in input.New.Where(f => Retrieval.PlaceRecords.IsRecordPath(f.Key)).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            string file = path[(Retrieval.PlaceRecords.Folder.Length + 1)..];
            if (Retrieval.PlaceRecords.Parse(file, text, out var record) is { } bad)
                yield return bad;
            else
                places.Add((file, record!));
        }
        if (!input.New.TryGetValue(Canon, out string? canon))
            yield break;
        if (RawSection(canon, "Places") is { } section && !GuidanceCurrent(section, "Locations, what is there", "places/"))
            yield return $"{Canon}'s Places has an older template comment";
        foreach (string line in Retrieval.PlaceRecords.CanonLinesToMove(places, canon))
            yield return line;
    }

    /// <summary>
    /// <c>pronouns-filled</c> (migration 018, plan 384): every person record in <c>records/</c> that reads has
    /// <c>pronouns</c>, and so does every named row of <c>records/minor-npcs.json</c>, which the check of DMC's replies
    /// reads. A record or table that does not read is left to <c>dmc records check</c>; a campaign with neither passes.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> PronounsFilled(CheckInput input)
    {
        string folder = PersonRecords.RecordFiles.Folder + "/";
        foreach (var (path, text) in input.New.Where(f => f.Key.StartsWith(folder, StringComparison.Ordinal) && f.Key.EndsWith(".json", StringComparison.Ordinal)
                                                          && !f.Key[folder.Length..].Contains('/')).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            string file = path[folder.Length..];
            if (file == PersonRecords.RecordArchives.MinorFile)
            {
                if (PersonRecords.RecordArchives.ParseMinor(text, out var table) is null)
                    foreach (var row in table!.Rows.Where(r => !string.IsNullOrWhiteSpace(r.Name) && string.IsNullOrWhiteSpace(r.Pronouns)))
                        yield return $"{path}: {row.Name!.Trim()} has no pronouns";
            }
            else if (!PersonRecords.RecordArchives.IsOther(file) && PersonRecords.RecordFiles.Parse("", file, text, out var record) is null
                     && string.IsNullOrWhiteSpace(record!.Pronouns))
                yield return $"{path} has no pronouns";
        }
    }

    /// <summary>
    /// Every sheet the read set considers (<c>ReadSet.Sheets</c>): the files directly in <c>character-sheets/</c> but
    /// <c>minor-npcs.md</c> and the <c>-history.md</c> files, in path order, so indexes and matches agree with <c>dmc size</c>.
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static List<KeyValuePair<string, string>> SheetFiles(CheckInput input) =>
        [.. input.New.Where(f => f.Key.StartsWith(Sheets, StringComparison.Ordinal) && f.Key.EndsWith(".md", StringComparison.Ordinal)
                                 && f.Key[Sheets.Length..] is var name && !name.Contains('/') && name != "minor-npcs.md"
                                 && !name.EndsWith("-history.md", StringComparison.Ordinal))
            .OrderBy(f => f.Key, StringComparer.Ordinal)];

    /// <summary>
    /// <c>wardrobe-sections-in-place</c> (migration 009, spec 030 FR-006): each PC's sheet (<c>pc-*.md</c>) and each
    /// companion's sheet, found from <c>game-state.md</c>'s Party status as <see cref="CompanionsHavePlayCard"/> finds
    /// it, has one <c>## Wardrobe and keepsakes</c> section, spelled exactly; and no sheet has another <c>## </c> or
    /// <c>### </c> heading that starts with "Wardrobe", in any case (a hand-made section the migration renames or merges).
    /// </summary>
    /// <param name="input">The migrated campaign.</param>
    static IEnumerable<string> WardrobeSectionsInPlace(CheckInput input)
    {
        var sheets = SheetFiles(input);
        var needs = new SortedSet<string>(sheets.Select(s => s.Key).Where(p => p[Sheets.Length..].StartsWith("pc-", StringComparison.Ordinal)),
            StringComparer.Ordinal);
        if (input.New.TryGetValue(GameState, out string? state))
        {
            var titles = sheets.Select(s => Lines(s.Value).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal)) is { } t
                ? t[2..].Trim() : Path.GetFileNameWithoutExtension(s.Key)).ToList();
            foreach (string block in ReadSet.CompanionBlocks(Measurement.Split(System.Text.Encoding.UTF8.GetBytes(state))))
            {
                int index = ReadSet.MatchCompanion(block, titles);
                if (index >= 0)
                    needs.Add(sheets[index].Key);
            }
        }
        foreach (var (path, text) in sheets)
        {
            var headings = Lines(text).Where(l => l.StartsWith("## ", StringComparison.Ordinal) || l.StartsWith("### ", StringComparison.Ordinal))
                .Select(l => l.TrimEnd()).ToList();
            int exact = headings.Count(h => h == $"## {Wardrobe}");
            if (needs.Contains(path) && exact == 0)
                yield return $"{path} has no ## {Wardrobe} section";
            if (exact > 1)
                yield return $"{path} has {exact} ## {Wardrobe} sections, not one";
            foreach (string other in headings.Where(h => h.TrimStart('#').TrimStart().StartsWith("Wardrobe", StringComparison.OrdinalIgnoreCase)
                                                         && h != $"## {Wardrobe}"))
                yield return $"{path} has {other}, not ## {Wardrobe}";
        }
    }
}
