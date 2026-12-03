using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// The rules of the game state's shape (spec 050 FR-001 to FR-004, FR-012, data-model.md): every entry has a source, one
/// value a key within its section and person, one place a person and a person the campaign knows, quests with an id, a
/// state, a closing source and a readable deadline, and full in-world dates. Each break is one line naming the entry.
/// </summary>
internal static partial class StateRules
{
    /// <summary>A quest's id: <c>q</c> and a number.</summary>
    [GeneratedRegex(@"^q[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex QuestId();

    /// <summary>The lists that were quests before the quest log (FR-012): an entry of one is refused, since a quest goes in <c>quests</c>.</summary>
    internal static readonly string[] FormerQuestLists = ["Active", "Completed", "Failed or abandoned"];

    /// <summary>The list of standing rules (a watch rota, a signal code), which are not quests.</summary>
    public const string StandingRules = "Standing rules";

    /// <summary>The persons a campaign knows, and which of them are player characters.</summary>
    /// <param name="All">Every person of the records, the minor table and the person sheets; empty when the campaign has none of them.</param>
    /// <param name="Pcs">The player characters: a <c>pc-</c> sheet's person.</param>
    internal sealed record Persons(HashSet<string> All, HashSet<string> Pcs)
    {
        /// <summary>No persons known: the person check is left out.</summary>
        public static Persons None => new(new(StringComparer.OrdinalIgnoreCase), new(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The persons of a campaign: its records, its minor table, and its person sheets (a PC's from its <c>pc-</c> file).</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static Persons PersonsOf(string campaignFolder)
    {
        var persons = Persons.None;
        var loaded = RecordFiles.Read(campaignFolder);
        foreach (var record in loaded.Records.Where(r => r.Of is null))
            persons.All.Add(record.Person);
        foreach (var row in loaded.Minor?.Rows ?? [])
            if (!string.IsNullOrWhiteSpace(row.Name))
                persons.All.Add(row.Name.Trim());
        foreach (var sheet in RecordSheet.Sheets(campaignFolder))
        {
            string? title = sheet.Lines.FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
            string? person = sheet.Record?.Person ?? (title is null ? null : RecordFiles.SheetPerson(title[2..]));
            if (person is null)
                continue;
            persons.All.Add(person);
            if (RecordSheet.IsPc(sheet.File))
                persons.Pcs.Add(person);
        }
        return persons;
    }

    /// <summary>Every break of the state's rules, one line each, in the file's order.</summary>
    /// <param name="scenes">Where scene sources are looked up.</param>
    /// <param name="state">The state.</param>
    /// <param name="persons">The persons the campaign knows; <see cref="Persons.None"/> leaves the person check out.</param>
    public static List<string> Check(SceneBook scenes, GameStateRecord state, Persons persons)
    {
        var errors = state.Problems.Select(p => $"{StateFile.Name}: {p}").ToList();
        bool checkPersons = persons.All.Count > 0;
        string? year = YearOf(state.Date);

        var keys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.Facts.Count; i++)
        {
            var fact = state.Facts[i];
            string where = At("fact", i, fact.Line);
            errors.AddRange(fact.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(fact.Key))
            {
                errors.Add($"{where}: no key");
                continue;
            }
            if (fact.Value is null)
                errors.Add($"{where} ({fact.Key}): no value");
            if (Source(scenes, fact.Source) is { } bad)
                errors.Add($"{where} ({fact.Key}): {bad}");
            if (Dated(fact.Value, year) is { } date)
                errors.Add($"{where} ({fact.Key}): {date}");
            if (GameStateRecord.Same(fact.Section, GameStateRecord.Scene) && GameStateRecord.Same(fact.Key, GameStateRecord.DateKey) && TimeError(fact.Value) is { } time)
                errors.Add($"{where} ({fact.Key}): {time}");
            if (GameStateRecord.Same(fact.Section, GameStateRecord.Scene) && GameStateRecord.Same(fact.Key, "Present"))
                errors.Add($"{where}: delete the Present line, and change nothing else for it: who is present prints from ## {StateMarkdown.Places} (everyone whose place is \"here\")");
            if (GameStateRecord.Same(fact.Section, GameStateRecord.Party) && PlaceKeys.Any(k => GameStateRecord.Same(fact.Key, k)))
                errors.Add($"{where} ({fact.Key}): a person's place goes under ## {StateMarkdown.Places}, one line a person, not in their block");
            if (fact.Person is not null && !GameStateRecord.Same(fact.Section, GameStateRecord.Party))
                errors.Add($"{where} ({fact.Key}): a fact with a \"person\" belongs in \"section\": \"{GameStateRecord.Party}\", where that person's block prints it");
            string slot = $"{fact.Section?.Trim()}\u0001{fact.Person?.Trim()}\u0001{fact.Key.Trim()}";
            if (keys.TryGetValue(slot, out int first))
                errors.Add($"{where} ({fact.Key}): a second value for a key that {Held("fact", first)} already holds; change that line instead");
            else
                keys[slot] = fact.Line > 0 ? -fact.Line : i + 1;
            if (checkPersons && fact.Person is { } person && !persons.All.Contains(person.Trim()))
                errors.Add($"{where} ({fact.Key}): {Unknown(person, persons)}");
        }

        for (int i = 0; i < state.Lists.Count; i++)
        {
            var entry = state.Lists[i];
            string where = At("list entry", i, entry.Line);
            errors.AddRange(entry.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(entry.List))
                errors.Add($"{where}: no list");
            if (string.IsNullOrWhiteSpace(entry.Text))
                errors.Add($"{where}: no text");
            if (Source(scenes, entry.Source) is { } bad)
                errors.Add($"{where}: {bad}");
            if (Dated(entry.Text, year) is { } date)
                errors.Add($"{where}: {date}");
            if (FormerQuestLists.Any(l => GameStateRecord.Same(entry.List, l)))
                errors.Add($"{where} ({entry.List}): a quest is \"- q3: by → to: text (source)\" under ## Quests, with its state, not a list entry");
            else if (GameStateRecord.Same(entry.List, "Standing orders") || GameStateRecord.Same(entry.List, "Plan and standing orders"))
                errors.Add($"{where}: a plan or errand is a quest under ## Quests; a rule with nothing to carry out goes under ## {StandingRules}");
        }

        var placed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.Places.Count; i++)
        {
            var place = state.Places[i];
            string where = At("place", i, place.Line);
            errors.AddRange(place.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(place.Person))
            {
                errors.Add($"{where}: no person");
                continue;
            }
            string person = place.Person.Trim();
            if (string.IsNullOrWhiteSpace(place.Where))
                errors.Add($"{where} ({person}): no place");
            else if (Dated(place.Where, year) is { } date)
                errors.Add($"{where} ({person}): {date}");
            // A place in the Location's own words stays behind when the scene moves (the slip test of 2026-11-30): "here" follows it.
            // "here (by the door)" or "here:" is not "here": it would drop off Present unseen (the quick check of 2026-12-01).
            else if (StatePrint.LooksHere(place.Where))
                errors.Add($"{where} ({person}): write \"here\" alone or \"here, <spot>\", with a comma, so the person is in the scene");
            else if (!StatePrint.IsHere(place.Where) && StatePrint.AtLocation(place.Where, state.SceneLocation))
                errors.Add($"{where} ({person}): the place is the scene's Location in its words; write \"here\" (or \"here, <spot>\"), so the place moves with the scene");
            if (Source(scenes, place.Source) is { } bad)
                errors.Add($"{where} ({person}): {bad}");
            if (placed.TryGetValue(person, out int first))
                errors.Add($"{where} ({person}): a second place for a person that {Held("place", first)} already holds; change that line instead");
            else
                placed[person] = place.Line > 0 ? -place.Line : i + 1;
            if (checkPersons && !persons.All.Contains(person))
                errors.Add($"{where}: {Unknown(person, persons)}");
        }

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < state.Quests.Count; i++)
            errors.AddRange(Quest(scenes, state.Quests[i], At("quest", i, state.Quests[i].Line), persons, ids, i + 1, year));
        return errors;
    }

    /// <summary>
    /// Every break of one quest's rules (FR-012, FR-013), for the state and for the quest history: an id <c>q</c> and a
    /// number not used before, text, who gave it and who carries it out, a source, a known person in <c>with</c>, a
    /// readable <c>due</c> or <c>ask</c> (not both), a state, and a closing source exactly when it is closed.
    /// </summary>
    /// <param name="scenes">Where scene sources are looked up.</param>
    /// <param name="quest">The quest.</param>
    /// <param name="where">The entry's name in a line: <c>game-state.md line 40</c>.</param>
    /// <param name="persons">The persons the campaign knows; <see cref="Persons.None"/> leaves the person check out.</param>
    /// <param name="ids">The ids seen so far, with the entry number that holds each; this quest's is added.</param>
    /// <param name="number">This entry's number.</param>
    /// <param name="year">The scene's year (<c>1492 DR</c>), named in a refusal of a date with none; null when unknown.</param>
    internal static List<string> Quest(SceneBook scenes, StateQuest quest, string where, Persons persons, Dictionary<string, int> ids, int number, string? year = null)
    {
        var errors = quest.Problems.Select(p => $"{where}: {p}").ToList();
        if (quest.Id is null || !QuestId().IsMatch(quest.Id))
            errors.Add($"{where}: \"id\" must be q and a number (q1)");
        else if (ids.TryGetValue(quest.Id, out int first))
            errors.Add($"{where}: id {quest.Id} is {Held("quest", first)}'s too; take the next free number");
        else
            ids[quest.Id] = quest.Line > 0 ? -quest.Line : number;
        string name = quest.Id is null ? where : $"{where} ({quest.Id})";
        if (string.IsNullOrWhiteSpace(quest.Text))
            errors.Add($"{name}: no text");
        if (string.IsNullOrWhiteSpace(quest.By) || string.IsNullOrWhiteSpace(quest.To))
            errors.Add($"{name}: needs \"by\" (who gave or made it) and \"to\" (who carries it out)");
        if (Source(scenes, quest.Source) is { } bad)
            errors.Add($"{name}: {bad}");
        if (Dated(quest.Text, year) is { } textDate)
            errors.Add($"{name}: {textDate}");
        foreach (var (field, value) in new[] { ("due", quest.Due), ("ask", quest.Ask) })
        {
            if (value is null)
                continue;
            if (Dated(value, year) is { } date)
                errors.Add($"{name}: {field}: {date}");
            else if (!QuestClock.Readable(value))
                errors.Add($"{name}: \"{field}\" must be a full in-world date with a clock time, the words said beside it (the 14th of Flamerule, 1492 DR, after lunch (about 1 PM))" + (Daylight.Reference(value) is { } light ? $"; {light}" : ""));
            else if (Daylight.Times(value).Count > 1)
                errors.Add($"{name}: \"{field}\" holds {Daylight.Times(value).Count} clock times; keep the one it is due at");
        }
        if (quest.Due is not null && quest.Ask is not null)
            errors.Add($"{name}: a quest has a \"due\" (a deadline) or an \"ask\" (a time to ask whether its event came), not both");
        foreach (string person in quest.With)
            if (persons.All.Count > 0 && !persons.All.Contains(person.Trim()))
                errors.Add($"{name}: with: {Unknown(person, persons)}");
        if (quest.State is null || !QuestState.All.Contains(quest.State, StringComparer.Ordinal))
            errors.Add($"{name}: \"state\" must be one of {string.Join(", ", QuestState.All)}");
        else if (quest.IsOpen && quest.Closed is not null)
            errors.Add($"{name}: an open quest has no \"closed\"");
        else if (!quest.IsOpen && Source(scenes, quest.Closed) is { } closed)
            errors.Add($"{name}: a {quest.State} quest needs \"closed\", the source of its closing: {closed}");
        return errors;
    }

    /// <summary>
    /// What is wrong with the scene's in-world date and time (FR-013): it needs one clock time beside its words, so a
    /// quest's deadline can be compared with it; null when it has one or holds no date.
    /// </summary>
    /// <param name="value">The fact's value.</param>
    internal static string? TimeError(string? value)
    {
        if (InWorldDate.Of(value) is null)
            return null;
        int count = Daylight.Times(value).Count;
        if (count == 0)
            return "write the clock time beside the words (dusk (about 7:35 PM))" + (Daylight.Reference(value) is { } light ? $"; {light}" : "");
        return count > 1 ? $"it holds {count} clock times; keep the one the scene is at now" : null;
    }

    /// <summary>The keys of a place, refused in a party block: the place goes under <c>## Places</c> (FR-019).</summary>
    static readonly string[] PlaceKeys = ["Place", "Location", "Where"];

    /// <summary>An entry's name in a line: <c>game-state.md line 12</c>, or <c>game-state.md fact 3</c> when it has no line.</summary>
    /// <param name="kind">The entry's kind: fact, list entry, place, quest.</param>
    /// <param name="index">Its index among its kind.</param>
    /// <param name="line">Its line, or 0.</param>
    static string At(string kind, int index, int line) => line > 0 ? $"{StateFile.Name} line {line}" : $"{StateFile.Name} {kind} {index + 1}";

    /// <summary>An earlier entry named by what <see cref="Check"/> stored for it: a negative line number, or a positive entry number.</summary>
    /// <param name="kind">The entry's kind.</param>
    /// <param name="stored">The stored number.</param>
    static string Held(string kind, int stored) => stored < 0 ? $"line {-stored}" : $"{kind} {stored}";

    /// <summary>
    /// What is wrong with a source (the records' rule, <see cref="RecordRules.SourceError"/>), or null; it names the
    /// latest scene of the logs, so the fix needs no look at them (the cost check of T047: each refusal is a request).
    /// </summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="source">The source.</param>
    static string? Source(SceneBook scenes, string? source) =>
        RecordRules.SourceError(scenes, source) is { } error ? error + LatestScene(scenes) : null;

    /// <summary>The latest scene of the logs, as the end of a refusal (<c>; the latest scene in the logs is s6.7</c>), or nothing.</summary>
    /// <param name="scenes">The campaign's scene book.</param>
    internal static string LatestScene(SceneBook scenes) => scenes.LatestScene is { } scene ? $"; the latest scene in the logs is {scene}" : "";

    /// <summary>What is wrong with the dates in a text (<see cref="RecordDates.Error"/>), naming the scene's year for a date with none.</summary>
    /// <param name="text">The text.</param>
    /// <param name="year">The scene's year, or null.</param>
    static string? Dated(string? text, string? year) =>
        RecordDates.Error(text) is { } error ? error + (year is not null && error.Contains("has no year", StringComparison.Ordinal) ? $"; the scene is in {year}" : "") : null;

    /// <summary>The year of the scene's in-world date with its era (<c>1492 DR</c>), or null.</summary>
    /// <param name="date">The scene's in-world date and time.</param>
    static string? YearOf(string? date) => date is not null && YearWithEra().Match(date) is { Success: true } m ? m.Value : null;

    /// <summary>A year and its era in a date: <c>1492 DR</c>.</summary>
    [GeneratedRegex(@"\b\d{1,5} (?!AM\b|PM\b)[A-Z]{2,3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex YearWithEra();

    /// <summary>
    /// The refusal of a name no person has, naming the one person whose full name holds it as a word (<c>Pim</c> for
    /// <c>Pim Kettering</c>) when there is exactly one.
    /// </summary>
    /// <param name="person">The name as written.</param>
    /// <param name="persons">The persons the campaign knows.</param>
    static string Unknown(string person, Persons persons)
    {
        string name = person.Trim();
        var fits = persons.All.Where(p => p.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(name, StringComparer.OrdinalIgnoreCase)
            || p.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return $"\"{person}\" is not a person of the records, the minor table or the sheets" + (fits.Count == 1 ? $"; write their full name, \"{fits[0]}\"" : "");
    }
}
