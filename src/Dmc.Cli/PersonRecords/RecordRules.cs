using System.Text.RegularExpressions;

namespace Dmc.PersonRecords;

/// <summary>
/// The rules every record of a campaign must meet (spec 032 FR-001 to FR-003, data-model.md § Rules): checked after each
/// edit (<c>dmc records edited</c>) and by <c>dmc records check</c>. Each break is one line naming the file, the row
/// and what is wrong; the first is the one a refusal prints. A usage that makes one word mean two persons to the same
/// speaker is a note, not a break.
/// </summary>
internal static partial class RecordRules
{
    /// <summary>The breaks and the notes for a campaign's records.</summary>
    /// <param name="Errors">One line per break, in file and row order; empty when every record passes.</param>
    /// <param name="Notes">One line per word that means two persons or more to one speaker.</param>
    internal sealed record Outcome(List<string> Errors, List<string> Notes);

    /// <summary>Checks every record of a campaign.</summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="records">The campaign's records.</param>
    /// <param name="pending">
    /// The persons with a sheet and no record yet, for the check after each edit (T059): a row that names one as its
    /// speaker or in its never list gets a note, not a refusal, so two records that name each other can be written
    /// one at a time. Null, as at the full save, refuses them.
    /// </param>
    public static Outcome Check(SceneBook scenes, IReadOnlyList<PersonRecord> records, IReadOnlyCollection<string>? pending = null)
    {
        var errors = new List<string>();
        var notes = new List<string>();
        // The persons of the campaigns this one continues are speakers too (T060): a carried-over person keeps their record there.
        var known = new HashSet<string>(records.Select(r => r.Person).Concat(scenes.LinkedPersons()), StringComparer.Ordinal);
        // A check of shape alone (migration 010's records-in-place) cannot see the campaigns this one continues, so in
        // a campaign that continues another it takes every person a row names as known (T075); in one that continues
        // none, a speaker with no record is still a misspelling.
        if (scenes.TakesUnseenSpeakers)
            known.UnionWith(records.SelectMany(r => r.Rows).SelectMany(row => (row.Never ?? []).Append(row.From ?? ""))
                .Where(p => p.Length > 0 && p != Speaker.Anyone && !Speaker.IsGroup(p)));
        var waiting = new HashSet<string>((pending ?? []).Where(p => !known.Contains(p)), StringComparer.Ordinal);
        var persons = new HashSet<string>(known.Concat(waiting), StringComparer.Ordinal);
        foreach (var group in records.GroupBy(r => r.Person, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"two records for \"{group.Key}\": {string.Join(", ", group.Select(r => r.Label))}");
        foreach (var record in records)
        {
            foreach (string problem in record.Problems)
                errors.Add($"{record.Label}: {problem}");
            string slug = RecordFiles.Slug(record.Person);
            if (!record.FileName.Equals(slug, StringComparison.Ordinal) && !(RecordFiles.AsciiSlug(record.Person) is { } old && old.Length > ".json".Length && record.FileName.Equals(old, StringComparison.Ordinal)))
                errors.Add($"{record.Label}: the record of \"{record.Person}\" must be {RecordFiles.Folder}/{slug}");
            if (record.Of is { } of && !scenes.IsLinked(of))
                errors.Add($"{record.Label}: \"of\" names {of}, which is not a campaign this one continues");
            for (int i = 0; i < record.Rows.Count; i++)
                errors.AddRange(RowErrors(scenes, persons, waiting, notes, record, i));
            for (int i = 0; i < record.Limits.Count; i++)
            {
                var limit = record.Limits[i];
                string where = $"{record.Label} limit {i + 1}";
                errors.AddRange(limit.Problems.Select(p => $"{where}: {p}"));
                if (string.IsNullOrWhiteSpace(limit.Text))
                    errors.Add($"{where}: no text");
                if (SourceError(scenes, limit.Source) is { } error)
                    errors.Add($"{where}: {error}");
                if (record.HasSheetContent && RecordDates.Error(limit.Text, scenes.Calendar) is { } date)
                    errors.Add($"{where}: {date}");
            }
            errors.AddRange(SheetErrors(scenes, record));
            notes.AddRange(DayNotes(record, scenes.Calendar));
            notes.AddRange(Combat.Replaced(record).Select(label =>
                $"{record.Label} still has \"{label}\" beside combat, which prints that line now: move what combat does not hold, then remove it."));
        }
        foreach (var group in records.Where(r => r.Sheet is not null).GroupBy(r => r.Sheet!, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            errors.Add($"two records print the sheet {group.Key}: {string.Join(", ", group.Select(r => r.Label))}");
        return new Outcome(errors, [.. Notes(records), .. notes]);
    }

    /// <summary>A sheet file name a record may print as: <c>pc-…md</c> or <c>npc-…md</c>, with no folder (spec 036 FR-007).</summary>
    [GeneratedRegex(@"^(?:pc|npc)-[^/\\]+\.md$", RegexOptions.CultureInvariant)]
    private static partial Regex SheetName();

    /// <summary>
    /// The breaks of a record's facts and lists (spec 036, data-model.md rules 8 to 12): each fact's key, value and
    /// source, one value a key, the checked keys' values, each entry's list, text and source, full dates in both, and
    /// the <c>sheet</c> a record with any of them names, and a <c>title</c> that is the person's name with what follows it.
    /// </summary>
    /// <param name="scenes">Where a scene source is looked up; it also says whether the calendar has a year.</param>
    /// <param name="record">The record.</param>
    static IEnumerable<string> SheetErrors(SceneBook scenes, PersonRecord record)
    {
        if (record.Sheet is { } sheet && !SheetName().IsMatch(sheet))
            yield return $"{record.Label}: sheet \"{sheet}\" must be a sheet's file name, pc-<name>.md or npc-<name>.md";
        else if (record.Sheet is null && record.HasSheetContent)
            yield return $"{record.Label}: a record with combat, facts or lists names its sheet (\"sheet\": \"npc-{Path.GetFileNameWithoutExtension(record.FileName)}.md\")";
        if (record.Title is { } title && record.Sheet is null)
            yield return $"{record.Label}: a title is the title of the sheet the record prints: name the sheet (\"sheet\")";
        else if (record.Title is { } t && !string.Equals(RecordFiles.SheetPerson(t), record.Person, StringComparison.OrdinalIgnoreCase))
            yield return $"{record.Label}: title \"{t}\" must be the person's name, {record.Person}, with what the sheet's title adds after it in brackets";
        foreach (string problem in record.Combat?.Problems ?? [])
            yield return $"{record.Label} combat: {problem}";
        var keys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < record.Facts.Count; i++)
        {
            var fact = record.Facts[i];
            string where = $"{record.Label} fact {i + 1}" + (fact.Key is { } k ? $" (\"{k}\")" : "");
            foreach (string problem in fact.Problems)
                yield return $"{where}: {problem}";
            if (string.IsNullOrWhiteSpace(fact.Key))
                yield return $"{where}: no key";
            else if (keys.TryGetValue(fact.Key.Trim(), out int first))
                yield return $"{where}: a second value for \"{fact.Key.Trim()}\" (fact {first + 1} says \"{record.Facts[first].Value}\"): change that fact, or put this one back";
            else
                keys[fact.Key.Trim()] = i;
            if (string.IsNullOrWhiteSpace(fact.Value))
                yield return $"{where}: no value";
            else if (fact.Key is { } key && CheckedKeys.ValueError(key.Trim(), fact.Value) is { } bad)
                yield return $"{where}: {bad}";
            if (SourceError(scenes, fact.Source) is { } source)
                yield return $"{where}: {source}";
            if (RecordDates.Error(fact.Value, scenes.Calendar) is { } date)
                yield return $"{where}: {date}";
        }
        for (int i = 0; i < record.Lists.Count; i++)
        {
            var entry = record.Lists[i];
            string where = $"{record.Label} list {i + 1}" + (entry.List is { } l ? $" (\"{l}\")" : "");
            foreach (string problem in entry.Problems)
                yield return $"{where}: {problem}";
            if (string.IsNullOrWhiteSpace(entry.List))
                yield return $"{where}: no list (the list's name, such as Looks or History)";
            if (string.IsNullOrWhiteSpace(entry.Text))
                yield return $"{where}: no text";
            if (SourceError(scenes, entry.Source) is { } source)
                yield return $"{where}: {source}";
            if (RecordDates.Error(entry.Text, scenes.Calendar) is { } date)
                yield return $"{where}: {date}";
        }
    }

    /// <summary>
    /// The warnings for a record that holds a sheet (T052): each fact, entry, limit and <c>when</c> whose text has
    /// <c>the</c> and a day with no month next to it (<see cref="RecordDates.Warning"/>). A record of rows and limits alone
    /// gets none, as it gets no date check.
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="calendar">The campaign's calendar.</param>
    static IEnumerable<string> DayNotes(PersonRecord record, Calendar.CalendarSystem calendar)
    {
        if (!record.HasSheetContent)
            yield break;
        for (int i = 0; i < record.Facts.Count; i++)
            if (RecordDates.Warning(record.Facts[i].Value, calendar) is { } w)
                yield return $"{record.Label} fact {i + 1}" + (record.Facts[i].Key is { } k ? $" (\"{k}\")" : "") + $": {w}.";
        for (int i = 0; i < record.Lists.Count; i++)
            if (RecordDates.Warning(record.Lists[i].Text, calendar) is { } w)
                yield return $"{record.Label} list {i + 1}" + (record.Lists[i].List is { } l ? $" (\"{l}\")" : "") + $": {w}.";
        for (int i = 0; i < record.Limits.Count; i++)
            if (RecordDates.Warning(record.Limits[i].Text, calendar) is { } w)
                yield return $"{record.Label} limit {i + 1}: {w}.";
        for (int i = 0; i < record.Rows.Count; i++)
            if (RecordDates.Warning(record.Rows[i].When, calendar) is { } w)
                yield return $"{record.Label} row {i + 1}" + (record.Rows[i].Word is { } word ? $" (\"{word}\")" : "") + $": {w}.";
    }

    /// <summary>The breaks of one row; a speaker or never-person who has a sheet and no record yet adds a note instead.</summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="persons">The full names of the records, of the campaigns this one continues, and of <paramref name="waiting"/>.</param>
    /// <param name="waiting">The persons with a sheet and no record yet.</param>
    /// <param name="notes">Where a note on a person in <paramref name="waiting"/> goes.</param>
    /// <param name="record">The record.</param>
    /// <param name="index">The row's index.</param>
    static IEnumerable<string> RowErrors(SceneBook scenes, HashSet<string> persons, HashSet<string> waiting, List<string> notes, PersonRecord record, int index)
    {
        var row = record.Rows[index];
        string where = $"{record.Label} row {index + 1}" + (row.Word is { } w ? $" (\"{w}\")" : "");
        foreach (string problem in row.Problems)
            yield return $"{where}: {problem}";
        if (row.Kind is null)
            yield return $"{where}: no kind (usage, name or relationship)";
        else if (!RowKind.All.Contains(row.Kind, StringComparer.Ordinal))
            yield return $"{where}: kind \"{row.Kind}\" is not usage, name or relationship";
        if (string.IsNullOrWhiteSpace(row.Word))
            yield return $"{where}: no word";
        if (SpeakerError(persons, row) is { } speaker)
            yield return $"{where}: {speaker}";
        else if (row.From is { } speakerName && waiting.Contains(speakerName))
            notes.Add(Waiting(where, speakerName));
        foreach (string never in row.Never ?? [])
            if (!persons.Contains(never) && !Speaker.IsGroup(never))
                yield return $"{where}: never \"{never}\" is not a person of the records or group: …{Hint(persons, never)}";
            else if (waiting.Contains(never))
                notes.Add(Waiting(where, never));
        if (SourceError(scenes, row.Source) is { } source)
            yield return $"{where}: {source}";
        if (record.HasSheetContent && RecordDates.Error(row.When, scenes.Calendar) is { } date)
            yield return $"{where}: {date}";
        for (int j = 0; j < index; j++)
        {
            var other = record.Rows[j];
            if (Same(other.Kind, row.Kind) && Same(other.From, row.From) && Same(other.Word, row.Word))
                yield return $"{where}: the same row as row {j + 1}";
        }
        if (row.From is { } from && row.Word is { } word)
            for (int j = 0; j < record.Rows.Count; j++)
            {
                var other = record.Rows[j];
                if (j != index && Same(other.Word, word) && other.Never is { } list && list.Contains(from, StringComparer.Ordinal))
                    yield return $"{where}: {Speaker.Shown(from)} never says \"{word}\" for {record.Person} (row {j + 1}, {other.Source})";
            }
    }

    /// <summary>The end of the note on a row that names a person with a sheet and no record yet.</summary>
    const string WaitingEnd = " has a sheet and no record yet; write theirs (the full save's check refuses the row until then).";

    /// <summary>The note on a row that names a person with a sheet and no record yet.</summary>
    /// <param name="where">The row, as a finding names it.</param>
    /// <param name="person">The person.</param>
    static string Waiting(string where, string person) => $"{where}: \"{person}\"{WaitingEnd}";

    /// <summary>Whether a note is one on a person with a sheet and no record yet, which the edit hook gives only for the record edited.</summary>
    /// <param name="note">The note.</param>
    internal static bool IsWaitingNote(string note) => note.EndsWith(WaitingEnd, StringComparison.Ordinal);

    /// <summary>What is wrong with a row's speaker for its kind, or null when nothing is.</summary>
    /// <param name="persons">The full names of the campaign's records.</param>
    /// <param name="row">The row.</param>
    static string? SpeakerError(HashSet<string> persons, Row row)
    {
        if (string.IsNullOrWhiteSpace(row.From))
            return "no speaker (from): say who uses the word, or anyone for a name";
        string from = row.From;
        if (from == Speaker.Anyone)
            return row.Kind is RowKind.Usage or RowKind.Relationship ? $"a word anyone says is kind name, not {row.Kind}" : null;
        if (Speaker.IsGroup(from))
            return row.Kind switch
            {
                RowKind.Relationship => "a relationship is from a person, not a group",
                RowKind.Name => "kind name is from anyone; a group's word is kind usage",
                _ => null,
            };
        if (!persons.Contains(from))
            return $"speaker \"{from}\" is not a person of the records, anyone, or group: …{Hint(persons, from)}";
        return row.Kind == RowKind.Name ? "kind name is from anyone; a person's word is kind usage" : null;
    }

    /// <summary>What is wrong with a source, or null when nothing is.</summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="source">The source.</param>
    internal static string? SourceError(SceneBook scenes, string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return "no source (a scene such as s4.2, player: \"…\", setup, or inference)";
        if (!RecordSource.IsWellFormed(source))
            return $"source \"{source}\" is not a scene (s4.2), player: \"…\", setup, or inference";
        if (RecordSource.Scene(source) is { } scene && scenes.Missing(scene) is { } missing)
            return missing;
        return null;
    }

    /// <summary>
    /// One note per person speaker whose usage rows give one word for two persons or more, not a pronoun; one per
    /// pronoun row, which no check or reminder reads (spec 047); and one per record with no <c>pronouns</c>, which the
    /// reply check needs (plan 384): notes, not refusals, so a record written before them can still be edited. The edit
    /// hook gives only the notes an edit brings, so a record gets the last when it is made without pronouns.
    /// </summary>
    /// <param name="records">The records.</param>
    internal static List<string> Notes(IReadOnlyList<PersonRecord> records) =>
        [.. records.Where(r => string.IsNullOrWhiteSpace(r.Pronouns))
            .Select(r => $"{r.Label}: no pronouns: add \"pronouns\" (she/her, he/him, they/them, or what the person uses), which the check of your replies reads."),
         .. records.SelectMany(r => r.Rows.Select((row, i) => (Record: r, Row: row, At: i)))
            .Where(x => Pronouns.Is(x.Row.Word))
            .Select(x => $"{x.Record.Label} row {x.At + 1}: \"{x.Row.Word!.Trim()}\" is a pronoun, not a name, and nothing reads it: remove the row"),
         .. records.SelectMany(r => r.Rows.Where(row => row.Kind == RowKind.Usage && row.From is { } f && f != Speaker.Anyone && !Speaker.IsGroup(f) && row.Word is not null && !Pronouns.Is(row.Word))
                .Select(row => (Record: r, Row: row)))
            .GroupBy(x => (x.Row.From!, x.Row.Word!.ToLowerInvariant()))
            .Select(g => (g.First().Row, Persons: g.Select(x => x.Record.Person).Distinct(StringComparer.Ordinal).ToList()))
            .Where(x => x.Persons.Count > 1)
            .Select(x => $"to {x.Row.From}, \"{x.Row.Word}\" now means {string.Join(" and ", x.Persons)}; the hook prints both.")];

    /// <summary>Whether two optional strings are equal, ignoring case.</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>A "did you mean" when a speaker is a word of exactly one person's name.</summary>
    /// <param name="persons">The full names.</param>
    /// <param name="who">The speaker as written.</param>
    static string Hint(HashSet<string> persons, string who)
    {
        var hits = persons.Where(p => p.Split(' ').Any(w => w.Equals(who, StringComparison.OrdinalIgnoreCase))).ToList();
        return hits.Count == 1 ? $" (did you mean \"{hits[0]}\"?)" : "";
    }
}

/// <summary>
/// Where scene sources are looked up (spec 032 research R2): this campaign's session logs, and those of each linked
/// campaign it continues. A scene <c>sN.M</c> exists when <c>story/sessions/session-NNN.md</c> exists and has a real
/// heading <c>### Scene M:</c> (so the template's commented <c>### Scene N:</c> is none, T061); <c>sN</c> when the
/// file exists. The scene in play counts too: the one after the last heading of this campaign's latest session log,
/// whose block is written only when the scene ends (T064). Every check takes it, the full save's and the rewind's too,
/// which run mid-session (T074, undoing T067); a row citing the scene after a full save's last one passes until the
/// next scene is logged.
/// </summary>
/// <param name="campaignFolder">The campaign whose records are checked.</param>
/// <param name="linked">The folder name and folder of each campaign it continues.</param>
internal sealed partial class SceneBook(string campaignFolder, IReadOnlyDictionary<string, string> linked)
{
    /// <summary>The scene numbers of each session log read so far, by path; null for a file that does not exist.</summary>
    readonly Dictionary<string, HashSet<int>?> _scenes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The number of this campaign's latest session log, once found; 0 for none.</summary>
    int? _latest;

    /// <summary>True for a book that finds every scene and every linked campaign: for a check of shape only.</summary>
    bool _lenient;

    /// <summary>True for a book of shape only for a campaign that continues another, whose persons it cannot see.</summary>
    bool _unseen;

    /// <summary>The campaign's calendar, once read (or given to a lenient book).</summary>
    Calendar.CalendarSystem? _calendar;

    /// <summary>
    /// The calendar the campaign's dates are checked against (spec 056): its <c>calendar.json</c>'s, or the default when
    /// the book has no campaign folder or the file does not read.
    /// </summary>
    public Calendar.CalendarSystem Calendar => _calendar ??= campaignFolder.Length == 0
        ? global::Dmc.Calendar.CalendarSystem.Default
        : global::Dmc.Calendar.CalendarFile.Of(campaignFolder).System;

    /// <summary>A real scene heading of a session log, built from <see cref="Size.ReadSet.ScenePattern"/> so the two never differ, with its number.</summary>
    static readonly Regex SceneHeading = new(Size.ReadSet.ScenePattern.Replace("[0-9]+", "([0-9]+)", StringComparison.Ordinal), RegexOptions.CultureInvariant);

    /// <summary>A session log's file name, with its number.</summary>
    [GeneratedRegex(@"^session-(\d+)\.md$", RegexOptions.CultureInvariant)]
    private static partial Regex SessionFile();

    /// <summary>
    /// A book that finds every scene and every linked campaign, for a check of the records' shape alone: migration 010's
    /// <c>records-in-place</c>, which sees only the campaign's own files. The check after each edit has already looked up
    /// each scene when the record was written.
    /// </summary>
    /// <param name="continues">True when the campaign continues another, whose persons a row may name (T075).</param>
    /// <param name="calendar">The campaign's calendar, read from its files by the caller; the default when null.</param>
    public static SceneBook Lenient(bool continues = false, Calendar.CalendarSystem? calendar = null) =>
        new("", new Dictionary<string, string>()) { _lenient = true, _unseen = continues, _calendar = calendar };

    /// <summary>A book for a campaign with no linked campaigns.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static SceneBook Alone(string campaignFolder) => new(campaignFolder, new Dictionary<string, string>());

    /// <summary>A book for a campaign in a DMC folder, with the campaigns it continues (<see cref="RecordIndex.Earlier"/>).</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    public static SceneBook For(string dmcFolder, string campaign) =>
        new(Path.Combine(dmcFolder, "adventures", campaign), RecordIndex.Earlier(dmcFolder, campaign));

    /// <summary>Whether this book's check takes a person it cannot see as known: shape only, in a campaign that continues another.</summary>
    public bool TakesUnseenSpeakers => _lenient && _unseen;

    /// <summary>Whether a campaign is one this one continues.</summary>
    /// <param name="name">Its folder name.</param>
    public bool IsLinked(string name) => _lenient || linked.ContainsKey(name);

    /// <summary>The persons of the records of the campaigns this one continues (T060); none for a lenient book.</summary>
    public IEnumerable<string> LinkedPersons() =>
        _lenient ? [] : linked.Values.SelectMany(folder => RecordFiles.Read(folder).Records.Select(r => r.Person));

    /// <summary>Why a scene cannot be found, or null when it exists.</summary>
    /// <param name="scene">The scene.</param>
    public string? Missing(RecordSource.SceneRef scene)
    {
        if (_lenient)
            return null;
        string folder;
        if (scene.Campaign is null)
            folder = campaignFolder;
        else if (!linked.TryGetValue(scene.Campaign, out folder!))
            return $"{scene.Campaign} is not a campaign this one continues";
        var numbers = Scenes(Path.Combine(folder, "story", "sessions", $"session-{scene.Session:000}.md"));
        string name = (scene.Campaign is null ? "" : scene.Campaign + " ") + $"s{scene.Session}" + (scene.Scene is { } n ? $".{n}" : "");
        if (numbers is null)
            return $"scene {name} is not in the session logs";
        if (scene.Scene is { } m && !numbers.Contains(m) && !(scene.Campaign is null && scene.Session == Latest() && m == (numbers.Count == 0 ? 1 : numbers.Max() + 1)))
            return $"scene {name} is not in the session logs";
        return null;
    }

    /// <summary>The scene numbers of a session log's real headings, read once; null when it does not exist.</summary>
    /// <param name="log">The session log's path.</param>
    HashSet<int>? Scenes(string log)
    {
        if (_scenes.TryGetValue(log, out var numbers))
            return numbers;
        if (File.Exists(log))
        {
            numbers = [];
            foreach (string line in File.ReadLines(log))
                if (SceneHeading.Match(line) is { Success: true } heading && int.TryParse(heading.Groups[1].Value, out int number))
                    numbers.Add(number);
        }
        return _scenes[log] = numbers;
    }

    /// <summary>The number of this campaign's latest session log; 0 when it has none. A number that overflows counts as none (T081).</summary>
    int Latest()
    {
        if (_latest is { } latest)
            return latest;
        string sessions = Path.Combine(campaignFolder, "story", "sessions");
        _latest = Directory.Exists(sessions)
            ? Directory.EnumerateFiles(sessions, "session-*.md").Select(p => SessionFile().Match(Path.GetFileName(p)))
                .Where(m => m.Success).Select(m => int.TryParse(m.Groups[1].Value, out int n) ? n : 0).DefaultIfEmpty(0).Max()
            : 0;
        return _latest.Value;
    }
}
