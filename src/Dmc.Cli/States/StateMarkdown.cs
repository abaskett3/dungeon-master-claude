using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// Reading <c>game-state.md</c>'s checked lines (spec 050 FR-019, plan.md § The Markdown file) into a
/// <see cref="GameStateRecord"/>, so the rules, the hook, the clock and the print work on the Markdown the model edits.
/// Each line is one of a few shapes, its source last in brackets:
/// <list type="bullet">
/// <item><c>## Section</c>; under it <c>### Name</c> is a person's block in Party status, a quest group under Quests
/// (<see cref="StatePrint.QuestLists"/>), and a list anywhere else.</item>
/// <item><c>- **Key**: value (s5.2)</c>, a fact (a bracket after the key, <c>**Conditions** (weather, light):</c>, is a label).</item>
/// <item><c>- text (s5.2)</c>, an entry of the list it stands in (the <c>### </c> heading, or the section's own).</item>
/// <item><c>- q2: Hessa → Benno: text; due …; with …; done s6.2 (s5.4)</c>, a quest under Quests.</item>
/// <item><c>- Wren: here, by the hearth (s5.2)</c>, a place under <c>## Places</c>.</item>
/// <item>The combat tracker: <c>No fight in progress.</c>, or Round, Current turn, the table and the stat blocks.</item>
/// </list>
/// HTML comments, the title, prose before the first section, blank lines and <c>- none</c> are skipped; any other line
/// is a problem naming its number and the shapes, so the hook refuses it.
/// </summary>
internal static partial class StateMarkdown
{
    /// <summary>The section that holds where each person is (FR-019): the one home of a place.</summary>
    public const string Places = "Places";

    /// <summary>The tracker's section.</summary>
    const string CombatSection = "Combat tracker";

    /// <summary>The tracker's line when no fight is running.</summary>
    internal const string NoFight = "No fight in progress.";

    /// <summary>A fact: <c>- **Key**: value</c>, with an optional bracket after the key as a label.</summary>
    [GeneratedRegex(@"^- \*\*(?<key>[^*]+?)\*\*(?:\s*\([^)]*\))?\s*:\s?(?<value>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex FactLine();

    /// <summary>A quest: <c>- q2: by → to: rest</c>.</summary>
    [GeneratedRegex(@"^- (?<id>[^\s:]+):\s*(?<by>.+?)\s*(?:→|->)\s*(?<to>.+?):\s+(?<rest>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex QuestLine();

    /// <summary>A closing: <c>done s6.2</c>, <c>dropped</c>, <c>missed s7.1</c>.</summary>
    [GeneratedRegex(@"^(?<state>done|dropped|missed|open)(?:\s+(?<closed>.+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Closing();

    /// <summary>The shapes a line may take, for a problem's line.</summary>
    const string Shapes = "write a fact as \"- **Key**: value (source)\", a list entry as \"- text (source)\", a quest as \"- q3: by → to: text (source)\" under ## Quests, a place as \"- Name: place (source)\" under ## Places";

    /// <summary>The state from the file's text. Never fails: a line it cannot read is a problem of the state.</summary>
    /// <param name="text">The text of <c>game-state.md</c>.</param>
    public static GameStateRecord Parse(string text)
    {
        var facts = new List<StateFact>();
        var lists = new List<StateEntry>();
        var places = new List<StatePlace>();
        var quests = new List<StateQuest>();
        var problems = new List<string>();
        string? round = null, turn = null;
        var rows = new List<IReadOnlyList<(string, string)>>();
        var blocks = new List<string>();
        List<string>? headers = null;
        bool fight = false, sawPlaces = false;

        string? section = null, sub = null;
        bool inComment = false;
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        for (int n = 1; n <= lines.Length; n++)
        {
            string raw = StripComments(lines[n - 1], ref inComment);
            string line = raw.TrimEnd();
            string trimmed = line.Trim();
            if (trimmed.Length == 0)
                continue;
            if (line.StartsWith("# ", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                section = line[3..].Trim();
                sub = null;
                headers = null;
                if (GameStateRecord.Same(section, Places))
                    sawPlaces = true;
                continue;
            }
            if (line.StartsWith("### ", StringComparison.Ordinal))
            {
                sub = line[4..].Trim();
                continue;
            }
            if (section is null)
            {
                // The title's paragraph is prose; a fact before the first section is an opening fact.
                if (FactLine().Match(trimmed) is { Success: true } opening)
                    facts.Add(Fact(opening, null, null, n));
                continue;
            }
            if (trimmed.Equals("- none", StringComparison.OrdinalIgnoreCase))
                continue;

            if (GameStateRecord.Same(section, CombatSection))
            {
                if (trimmed.Equals(NoFight, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (trimmed.StartsWith('|'))
                {
                    var cells = trimmed.Trim('|').Split('|').Select(c => c.Trim()).ToList();
                    if (cells.All(c => c.Length > 0 && c.All(ch => ch is '-' or ':')))
                        continue;
                    fight = true;
                    if (headers is null)
                        headers = cells.Select(StatePrint.ColumnKey).ToList();
                    else
                        rows.Add(cells.Select((c, i) => (i < headers.Count ? headers[i] : $"column {i + 1}", c)).ToList());
                    continue;
                }
                if (FactLine().Match(trimmed) is { Success: true } tracker)
                {
                    string key = tracker.Groups["key"].Value.Trim();
                    if (key.Equals("Round", StringComparison.OrdinalIgnoreCase))
                    {
                        round = tracker.Groups["value"].Value.Trim();
                        fight = true;
                        continue;
                    }
                    if (key.Equals("Current turn", StringComparison.OrdinalIgnoreCase))
                    {
                        turn = tracker.Groups["value"].Value.Trim();
                        fight = true;
                        continue;
                    }
                }
                if (line.StartsWith("- ", StringComparison.Ordinal) && fight)
                {
                    blocks.Add(trimmed[2..]);
                    continue;
                }
                if (raw.StartsWith(' ') && trimmed.StartsWith("- ", StringComparison.Ordinal) && blocks.Count > 0)
                {
                    blocks[^1] += "\n" + line;
                    continue;
                }
            }

            if (!line.StartsWith("- ", StringComparison.Ordinal))
            {
                problems.Add($"line {n}: dmc cannot read \"{Short(trimmed)}\": {Shapes}");
                continue;
            }

            if (GameStateRecord.Same(section, Places))
            {
                var (body, source) = SplitSource(trimmed[2..]);
                int colon = body.IndexOf(':');
                if (colon <= 0)
                {
                    problems.Add($"line {n}: a place is \"- Name: place (source)\"");
                    continue;
                }
                places.Add(new StatePlace(body[..colon].Trim(), source, Blank(body[(colon + 1)..]), [], n));
                continue;
            }

            if (GameStateRecord.Same(section, "Quests") && (sub is null || StatePrint.QuestLists.Any(l => GameStateRecord.Same(l, sub))))
            {
                quests.Add(Quest(trimmed, sub, n));
                continue;
            }

            bool party = GameStateRecord.Same(section, GameStateRecord.Party);
            if (party && sub is not null && !GameStateRecord.Same(sub, StatePrint.NotCompanions))
            {
                if (FactLine().Match(trimmed) is { Success: true } held)
                    facts.Add(Fact(held, section, sub, n));
                else
                    problems.Add($"line {n}: a line of {sub}'s block is a fact, \"- **Key**: value (source)\"");
                continue;
            }
            if (sub is null && FactLine().Match(trimmed) is { Success: true } fact)
            {
                facts.Add(Fact(fact, section, null, n));
                continue;
            }
            var (entry, from) = SplitSource(trimmed[2..]);
            lists.Add(new StateEntry(sub ?? section, from, Blank(entry), section, [], n));
        }

        if (inComment)
            problems.Add("a comment (<!--) is never closed (-->)");
        if (!sawPlaces)
            problems.Add($"no \"## {Places}\" section: where each person is goes there, one line a person (\"- Name: place (source)\")");
        var combat = fight ? new StateCombat(round, turn, rows, blocks) : null;
        return new GameStateRecord(facts, lists, places, quests, combat, problems);
    }

    /// <summary>A fact from its match, its source split off its value.</summary>
    /// <param name="match">The <see cref="FactLine"/> match.</param>
    /// <param name="section">Its section, or null for an opening fact.</param>
    /// <param name="person">Its person's block, or null.</param>
    /// <param name="line">Its line.</param>
    static StateFact Fact(Match match, string? section, string? person, int line)
    {
        var (value, source) = SplitSource(match.Groups["value"].Value);
        return new StateFact(match.Groups["key"].Value.Trim(), source, Blank(value), section, person, [], line);
    }

    /// <summary>A quest from its line: its fields after the text, each after <c>; </c>, and its source last.</summary>
    /// <param name="line">The line, trimmed.</param>
    /// <param name="group">The <c>### </c> heading it stands under, or null.</param>
    /// <param name="number">Its line number.</param>
    static StateQuest Quest(string line, string? group, int number)
    {
        var match = QuestLine().Match(line);
        if (!match.Success)
            return new StateQuest(null, null, null, null, Blank(line[2..]), [], null, null, null, null,
                ["a quest is \"- q3: by → to: what is to be done[; with names][; due or ask a date and clock time][; done, dropped or missed and the closing scene] (source)\""], number);
        var (rest, source) = SplitSource(match.Groups["rest"].Value);
        var parts = rest.Split("; ");
        string text = parts[0];
        string? due = null, ask = null, closed = null, state = QuestState.Open;
        var with = new List<string>();
        var problems = new List<string>();
        for (int i = 1; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (part.StartsWith("due ", StringComparison.Ordinal))
                due = Unpassed(part[4..]);
            else if (part.StartsWith("ask ", StringComparison.Ordinal))
                ask = Unpassed(part[4..]);
            else if (part.StartsWith("with ", StringComparison.Ordinal))
                with.AddRange(part[5..].Split(',').Select(w => w.Trim()).Where(w => w.Length > 0));
            else if (Closing().Match(part) is { Success: true } end)
            {
                state = end.Groups["state"].Value;
                closed = end.Groups["closed"].Success ? end.Groups["closed"].Value.Trim() : null;
            }
            else
                text += "; " + parts[i];
        }
        // The group under Quests says what the quest is; a line under the wrong one would print where it does not belong.
        if (group is not null)
        {
            bool fits = GameStateRecord.Same(group, StatePrint.QuestLists[0]) ? state == QuestState.Open
                : GameStateRecord.Same(group, StatePrint.QuestLists[1]) ? state is QuestState.Open or QuestState.Missed
                : state is QuestState.Done or QuestState.Dropped;
            if (!fits)
                problems.Add($"a {state} quest goes under ### {(state == QuestState.Open ? StatePrint.QuestLists[0] : state == QuestState.Missed ? StatePrint.QuestLists[1] : StatePrint.QuestLists[2])}");
        }
        return new StateQuest(match.Groups["id"].Value, source, match.Groups["by"].Value.Trim(), match.Groups["to"].Value.Trim(),
            Blank(text), with, due, ask, state, closed, problems, number);
    }

    /// <summary>A due or ask time without the print's <c>, passed</c> mark, which only the print adds.</summary>
    /// <param name="value">The time as written.</param>
    static string Unpassed(string value)
    {
        string v = value.Trim();
        int passed = v.IndexOf(", passed", StringComparison.Ordinal);
        return passed > 0 ? v[..passed] : v;
    }

    /// <summary>
    /// A line's text and its source: the last bracket at its end when it holds a source's shape (a scene, <c>setup</c>,
    /// <c>inference</c>, <c>player: "…"</c>, or several scenes, which the rules then refuse), else the whole text and no source.
    /// </summary>
    /// <param name="text">The text after the bullet or the label.</param>
    internal static (string Text, string? Source) SplitSource(string text)
    {
        string t = text.TrimEnd();
        if (!t.EndsWith(')'))
            return (t, null);
        int depth = 0;
        for (int i = t.Length - 1; i >= 0; i--)
        {
            if (t[i] == ')')
                depth++;
            else if (t[i] == '(' && --depth == 0)
            {
                string inner = t[(i + 1)..^1].Trim();
                bool source = RecordSource.IsWellFormed(inner)
                    || (inner.Contains(", ", StringComparison.Ordinal) && inner.Split(", ").All(RecordSource.IsWellFormed));
                return source ? (t[..i].TrimEnd(), inner) : (t, null);
            }
        }
        return (t, null);
    }

    /// <summary>A text, or null when it is empty.</summary>
    /// <param name="text">The text.</param>
    static string? Blank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>A line's start, for a problem's line.</summary>
    /// <param name="text">The line.</param>
    static string Short(string text) => text.Length > 60 ? text[..60] + "..." : text;

    /// <summary>A line without its HTML comments, carrying whether a comment is still open into the next line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="inComment">Whether a comment is open before it; set for the next line.</param>
    internal static string StripComments(string line, ref bool inComment)
    {
        var kept = new System.Text.StringBuilder();
        int i = 0;
        while (i < line.Length)
        {
            if (inComment)
            {
                int end = line.IndexOf("-->", i, StringComparison.Ordinal);
                if (end < 0)
                    return kept.ToString();
                inComment = false;
                i = end + 3;
                continue;
            }
            int start = line.IndexOf("<!--", i, StringComparison.Ordinal);
            if (start < 0)
            {
                kept.Append(line, i, line.Length - i);
                break;
            }
            kept.Append(line, i, start - i);
            inComment = true;
            i = start + 4;
        }
        return kept.ToString();
    }
}
