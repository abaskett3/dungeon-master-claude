namespace Dmc.States;

/// <summary>
/// The game state printed in the shape of <c>templates/campaign/game-state.md</c> (spec 050 FR-008): the Markdown the
/// file would hold, built on each run and never stored. The Present line and each party block's place print from
/// <c>places</c>, and the quests under Quests, open, missed by the clock or closed this session, so each is held once. Every reader in <c>dmc</c>
/// reads this print through <see cref="GameStateText.Lines"/>, so their parsing stays as it is.
/// </summary>
internal static class StatePrint
{
    /// <summary>The template's sections, in its order, after the opening fields.</summary>
    internal static readonly string[] Sections =
        ["Scene", "Party status", "Combat tracker", StateRules.StandingRules, "Quests", "Clocks", "Reserved by the player", "Pending"];

    /// <summary>
    /// The headings under Quests, in their order (FR-014): the open quests (<c>Active</c>, which the scene read takes its
    /// words from), those past their deadline or marked missed, and those closed since the last <c>dmc state archive</c>.
    /// </summary>
    internal static readonly string[] QuestLists = ["Active", "Missed", "Closed this session"];

    /// <summary>The block under Party status for persons with the party who are not companions.</summary>
    public const string NotCompanions = "With the party, not companions";

    /// <summary>The scene's list of events, printed right after Present as the template orders it.</summary>
    const string Happening = "What is happening";

    /// <summary>The template's fields of the scene, in its order; Present comes after Conditions and prints from <c>places</c>.</summary>
    static readonly string[] SceneOrder = ["Location", "In-world date and time", "Conditions"];

    /// <summary>The template's tracker columns, by the row's keys.</summary>
    static readonly (string Key, string Header)[] Columns =
    [
        ("init", "Init"), ("name", "Combatant"), ("ac", "AC"), ("hp", "HP"), ("conditions", "Conditions"),
        ("cell", "Position (map cell)"), ("acted", "Acted this round"), ("readied", "Readied (trigger → action)"),
    ];

    /// <summary>A tracker row's key for a table header of <c>game-state.md</c>: the template's column, or the header itself for another.</summary>
    /// <param name="header">The header cell.</param>
    internal static string ColumnKey(string header) =>
        Columns.FirstOrDefault(c => c.Header.Equals(header, StringComparison.OrdinalIgnoreCase)).Key ?? header;

    /// <summary>The state as Markdown lines, with each entry's source in brackets at its end or without.</summary>
    /// <param name="state">The state.</param>
    /// <param name="sources">True to end each entry with its source.</param>
    public static List<string> Print(GameStateRecord state, bool sources)
    {
        var lines = new List<string> { "# Game state", "" };
        string Src(string? source) => sources && !string.IsNullOrWhiteSpace(source) ? $" ({source})" : "";
        string Fact(StateFact f) => $"- **{f.Key}**: {f.Value}{Src(f.Source)}";
        bool Unsectioned(string? section) => string.IsNullOrWhiteSpace(section);

        var opening = state.Facts.Where(f => Unsectioned(f.Section) && f.Person is null).ToList();
        lines.AddRange(opening.Select(Fact));
        lines.AddRange(state.Lists.Where(e => Unsectioned(e.Section)).Select(e => $"- **{e.List}**: {e.Text}{Src(e.Source)}"));

        var others = state.Facts.Select(f => f.Section).Concat(state.Lists.Select(e => e.Section))
            .Where(s => !Unsectioned(s) && !Sections.Contains(s!.Trim(), StringComparer.OrdinalIgnoreCase))
            .Select(s => s!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (string section in Sections.Concat(others))
        {
            lines.Add("");
            lines.Add($"## {section}");
            lines.Add("");
            int before = lines.Count;
            var facts = state.Facts.Where(f => f.Person is null && GameStateRecord.Same(f.Section, section)).ToList();
            var entries = state.Lists.Where(e => GameStateRecord.Same(e.Section, section)).ToList();
            switch (section)
            {
                case "Scene":
                    foreach (string key in SceneOrder)
                        if (facts.FirstOrDefault(f => GameStateRecord.Same(f.Key, key)) is { } known)
                        {
                            lines.Add(Fact(known));
                            // The month's daylight beside the date, so DMC reads dawn and dusk the same way (FR-013).
                            if (sources && GameStateRecord.Same(key, GameStateRecord.DateKey) && Daylight.Reference(known.Value) is { } light)
                                lines.Add($"- **Daylight**: {light}");
                        }
                    lines.Add($"- **Present**: {Present(state, sources)}");
                    // What is happening comes before the other facts (The player was about to), in the template's order.
                    lines.AddRange(OneLineLists(entries.Where(e => GameStateRecord.Same(e.List, Happening)).ToList(), sources));
                    lines.AddRange(facts.Where(f => !string.IsNullOrWhiteSpace(f.Key) && !SceneOrder.Contains(f.Key.Trim(), StringComparer.OrdinalIgnoreCase)).Select(Fact));
                    lines.AddRange(OneLineLists(entries.Where(e => !GameStateRecord.Same(e.List, Happening)).ToList(), sources));
                    break;
                case "Party status":
                    Party(state, lines, facts, entries, sources);
                    break;
                case "Combat tracker":
                    Combat(state.Combat, lines);
                    lines.AddRange(facts.Select(Fact));
                    lines.AddRange(OneLineLists(entries, sources));
                    break;
                case StateRules.StandingRules:
                    lines.AddRange(facts.Select(Fact));
                    lines.AddRange(entries.Select(e => $"- {e.Text}{Src(e.Source)}"));
                    break;
                case "Quests":
                    lines.AddRange(facts.Select(Fact));
                    string? now = state.Date;
                    var groups = new[]
                    {
                        state.Quests.Where(q => q.IsOpen && !QuestClock.Overdue(q, now)).ToList(),
                        state.Quests.Where(q => q.State == QuestState.Missed || QuestClock.Overdue(q, now)).ToList(),
                        state.Quests.Where(q => q.State is QuestState.Done or QuestState.Dropped).ToList(),
                    };
                    for (int g = 0; g < QuestLists.Length; g++)
                    {
                        if (g > 0)
                            lines.Add("");
                        lines.Add($"### {QuestLists[g]}");
                        lines.Add("");
                        lines.AddRange(groups[g].Count == 0 ? ["- none"] : groups[g].Select(q => Quest(q, now, sources)));
                    }
                    foreach (string list in entries.Where(e => !string.IsNullOrWhiteSpace(e.List)).Select(e => e.List!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        lines.Add("");
                        lines.Add($"### {list}");
                        lines.Add("");
                        lines.AddRange(entries.Where(e => GameStateRecord.Same(e.List, list)).Select(e => $"- {e.Text}{Src(e.Source)}"));
                    }
                    break;
                default:
                    lines.AddRange(facts.Select(Fact));
                    lines.AddRange(entries.Where(e => GameStateRecord.Same(e.List, section)).Select(e => $"- {e.Text}{Src(e.Source)}"));
                    lines.AddRange(OneLineLists(entries.Where(e => !GameStateRecord.Same(e.List, section)).ToList(), sources));
                    break;
            }
            if (lines.Count == before)
                lines.Add("- none");
        }
        return lines;
    }

    /// <summary>The Present line's text: each person whose place is the scene (<see cref="AtScene"/>), in <c>places</c> order, or <c>none</c>.</summary>
    /// <param name="state">The state.</param>
    /// <param name="sources">True to end the line with the places' sources.</param>
    static string Present(GameStateRecord state, bool sources)
    {
        string? location = state.SceneLocation;
        var here = state.Places.Where(p => !string.IsNullOrWhiteSpace(p.Person) && AtScene(p.Where, location)).ToList();
        if (here.Count == 0)
            return "none";
        string names = string.Join(", ", here.Select(p => p.Person!.Trim()));
        var marks = here.Select(p => p.Source).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToList();
        return sources && marks.Count > 0 ? $"{names} ({string.Join(", ", marks)})" : names;
    }

    /// <summary>The Party status blocks: one a person with facts there, each opening with the person's place.</summary>
    /// <param name="state">The state.</param>
    /// <param name="lines">Receives the lines.</param>
    /// <param name="facts">The section's facts with no person.</param>
    /// <param name="entries">The section's list entries.</param>
    /// <param name="sources">True to end each entry with its source.</param>
    static void Party(GameStateRecord state, List<string> lines, List<StateFact> facts, List<StateEntry> entries, bool sources)
    {
        string Src(string? source) => sources && !string.IsNullOrWhiteSpace(source) ? $" ({source})" : "";
        var persons = state.Facts.Where(f => f.Person is not null && GameStateRecord.Same(f.Section, GameStateRecord.Party))
            .Select(f => f.Person!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        lines.AddRange(facts.Select(f => $"- **{f.Key}**: {f.Value}{Src(f.Source)}"));
        foreach (string person in persons)
        {
            if (lines[^1].Length > 0)
                lines.Add("");
            lines.Add($"### {person}");
            lines.Add("");
            if (state.Places.FirstOrDefault(p => GameStateRecord.Same(p.Person, person)) is { } place)
                lines.Add($"- **Place**: {Shown(place.Where, state.SceneLocation)}{Src(place.Source)}");
            lines.AddRange(state.Facts.Where(f => GameStateRecord.Same(f.Person, person) && GameStateRecord.Same(f.Section, GameStateRecord.Party))
                .Select(f => $"- **{f.Key}**: {f.Value}{Src(f.Source)}"));
        }
        if (lines[^1].Length > 0)
            lines.Add("");
        lines.Add($"### {NotCompanions}");
        lines.Add("");
        var guests = entries.Where(e => GameStateRecord.Same(e.List, NotCompanions)).ToList();
        lines.AddRange(guests.Count == 0 ? ["- none"] : guests.Select(e => $"- {e.Text}{Src(e.Source)}"));
        lines.AddRange(OneLineLists(entries.Where(e => !GameStateRecord.Same(e.List, NotCompanions)).ToList(), sources));
    }

    /// <summary>The place word that means the scene, wherever its Location is: <c>here</c>, or <c>here, by the stove</c> for a spot in it.</summary>
    internal const string Here = "here";

    /// <summary>
    /// Whether a place is <see cref="Here"/>: the word alone, or followed by a comma and a spot, ignoring case. A person
    /// here moves with the scene when its Location changes, so the scene's move never leaves them behind (spec 050's slip
    /// test, 2026-11-30: 20 of the treatment's 37 written contradictions were places that did not follow the Location).
    /// </summary>
    /// <param name="place">A person's place.</param>
    internal static bool IsHere(string? place)
    {
        string p = place?.Trim() ?? "";
        return p.Equals(Here, StringComparison.OrdinalIgnoreCase)
            || (p.Length > Here.Length && p.StartsWith(Here, StringComparison.OrdinalIgnoreCase) && p[Here.Length] == ',');
    }

    /// <summary>
    /// Whether a place starts with the word <see cref="Here"/> but is not <see cref="IsHere"/> (<c>here (by the door)</c>,
    /// <c>here: asleep</c>), so the rules refuse it instead of printing the person away from the scene (research R15).
    /// </summary>
    /// <param name="place">A person's place.</param>
    internal static bool LooksHere(string? place)
    {
        string p = place?.Trim() ?? "";
        return !IsHere(p) && p.StartsWith(Here, StringComparison.OrdinalIgnoreCase)
            && (p.Length == Here.Length || !char.IsLetterOrDigit(p[Here.Length]));
    }

    /// <summary>Whether a person with this place is in the scene: <see cref="Here"/>, or the Location in its words (<see cref="AtLocation"/>).</summary>
    /// <param name="place">A person's place.</param>
    /// <param name="location">The scene's Location, or null.</param>
    internal static bool AtScene(string? place, string? location) => IsHere(place) || AtLocation(place, location);

    /// <summary>A place as the print shows it: <see cref="Here"/> as the scene's Location (and its spot), any other place as written.</summary>
    /// <param name="place">A person's place.</param>
    /// <param name="location">The scene's Location, or null.</param>
    internal static string? Shown(string? place, string? location)
    {
        if (!IsHere(place) || string.IsNullOrWhiteSpace(location))
            return place;
        string spot = place!.Trim()[Here.Length..];
        return location.Trim() + spot;
    }

    /// <summary>
    /// Whether a place is the scene's location: the same words, ignoring case and the spaces around them, or the
    /// location followed by a comma and more (<c>the Marrow ford, east bank</c> at <c>the Marrow ford</c>).
    /// </summary>
    /// <param name="place">A person's place.</param>
    /// <param name="location">The scene's Location, or null.</param>
    internal static bool AtLocation(string? place, string? location)
    {
        if (string.IsNullOrWhiteSpace(place) || string.IsNullOrWhiteSpace(location))
            return false;
        string p = place.Trim(), l = location.Trim();
        return p.Equals(l, StringComparison.OrdinalIgnoreCase)
            || (p.Length > l.Length && p.StartsWith(l, StringComparison.OrdinalIgnoreCase) && p[l.Length] == ',');
    }

    /// <summary>The tracker as the template's comment lays it out, or its line when no fight is running.</summary>
    /// <param name="combat">The tracker, or null.</param>
    /// <param name="lines">Receives the lines.</param>
    static void Combat(StateCombat? combat, List<string> lines)
    {
        if (combat is null)
        {
            lines.Add("No fight in progress.");
            return;
        }
        lines.Add($"- **Round**: {combat.Round}");
        lines.Add($"- **Current turn**: {combat.Turn}");
        lines.Add("");
        var extra = combat.Rows.SelectMany(r => r.Select(c => c.Column))
            .Where(c => !Columns.Any(k => k.Key.Equals(c, StringComparison.OrdinalIgnoreCase))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var headers = Columns.Select(c => c.Header).Concat(extra).ToList();
        var keys = Columns.Select(c => c.Key).Concat(extra).ToList();
        lines.Add("| " + string.Join(" | ", headers) + " |");
        lines.Add("|" + string.Concat(headers.Select(_ => "---|")));
        foreach (var row in combat.Rows)
            lines.Add("| " + string.Join(" | ", keys.Select(k => row.FirstOrDefault(c => c.Column.Equals(k, StringComparison.OrdinalIgnoreCase)).Text ?? "")) + " |");
        if (combat.Blocks.Count > 0)
        {
            lines.Add("");
            lines.AddRange(combat.Blocks.Select(b => $"- {b}"));
        }
    }

    /// <summary>
    /// A quest's line: its id, who gave it to whom, what, its deadline or check-by time, who else it involves, and its
    /// end: <c>- q3: Hessa → Benno: Sell the eels; due the 4th of Eleint, 1492 DR, dusk (about 7 PM), passed; with Old Wenna (s5.2)</c>.
    /// </summary>
    /// <param name="quest">The quest.</param>
    /// <param name="now">The scene's in-world date and time, which tells a deadline that has passed.</param>
    /// <param name="sources">True to end it with its source, and a closed quest's closing source.</param>
    internal static string Quest(StateQuest quest, string? now, bool sources)
    {
        var line = new System.Text.StringBuilder($"- {quest.Id}: {quest.By} → {quest.To}: {quest.Text}");
        if (quest.Due is { } due)
            line.Append($"; due {due}").Append(quest.IsOpen && QuestClock.Passed(due, now) == true ? ", passed" : "");
        if (quest.Ask is { } ask)
            line.Append($"; ask {ask}").Append(quest.IsOpen && QuestClock.Passed(ask, now) == true ? ", passed: has it happened?" : "");
        if (quest.With.Count > 0)
            line.Append($"; with {string.Join(", ", quest.With)}");
        if (!quest.IsOpen)
            line.Append($"; {quest.State}").Append(sources && !string.IsNullOrWhiteSpace(quest.Closed) ? $" {quest.Closed}" : "");
        if (sources && !string.IsNullOrWhiteSpace(quest.Source))
            line.Append($" ({quest.Source})");
        return line.ToString();
    }

    /// <summary>The entries of lists that are not their section's own, one line a list: <c>- **List**: a; b</c>.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="sources">True to end each entry with its source.</param>
    static IEnumerable<string> OneLineLists(List<StateEntry> entries, bool sources) =>
        entries.Where(e => !string.IsNullOrWhiteSpace(e.List)).GroupBy(e => e.List!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => $"- **{g.Key}**: " + string.Join("; ", g.Select(e => e.Text + (sources && !string.IsNullOrWhiteSpace(e.Source) ? $" ({e.Source})" : ""))));
}
