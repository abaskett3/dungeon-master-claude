using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.ContextCheck;
using Dmc.Size;

namespace Dmc.Maps;

/// <summary>
/// The fight map checked against the Combat tracker (plan 383, issue #381). The edit hook, <c>dmc records edited</c>,
/// runs it on each Edit or Write of the active campaign's <c>maps/live.json</c> while <c>game-state.md</c>'s Combat
/// tracker shows a fight and the tracker was written earlier in the same turn, so a map that tells the fight differently
/// from the tracker is fixed in the same turn, before the reply's text. It checks the turn order, the size of a Large or
/// bigger creature, and each creature's cell, only on tracker rows that match exactly one token: a check that cries wolf
/// teaches DMC to ignore it.
/// </summary>
internal static partial class FightCheck
{
    /// <summary>The most disagreements one report names.</summary>
    public const int MostItems = 3;

    /// <summary>The words in a row that mark a creature the map may not show: it is skipped.</summary>
    static readonly string[] HiddenWords = ["hidden", "unseen", "invisible"];

    /// <summary>The sizes a Combatant cell may end with, and the token size each needs at the least.</summary>
    static readonly (string Word, int Size)[] Sizes = [("Large", 2), ("Huge", 3), ("Gargantuan", 4)];

    /// <summary>One row of the tracker's table.</summary>
    /// <param name="Name">The combatant's name, any trailing brackets removed.</param>
    /// <param name="Size">The token size its Combatant cell asks for (2 for Large, and so on), or 0 for none named.</param>
    /// <param name="Position">Its Position cell, or null when the table has none.</param>
    /// <param name="Skip">True for a row the checks leave alone: a group, or a hidden creature.</param>
    /// <param name="Init">The number its Init cell starts with, or null for none.</param>
    internal sealed record Row(string Name, int Size, string? Position, bool Skip, int? Init = null);

    /// <summary>A running fight as the tracker tells it.</summary>
    /// <param name="Rows">The table's rows, in the table's order.</param>
    /// <param name="CurrentTurn">The Current turn line's value up to its next colon, or null when it has none.</param>
    internal sealed record Tracker(IReadOnlyList<Row> Rows, string? CurrentTurn);

    /// <summary>
    /// The check at an edit of the map: what <see cref="Disagreement"/> finds, when the session's log shows that the
    /// Combat tracker was written since the player's last message. A map edited before the tracker in a turn (111 of
    /// Highharvestide's 233 turns that edited both) is compared with the tracker as the reply before left it, so it is
    /// not checked; nor is a map with no log to tell.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="dmcFolder">The DMC folder, against which a relative path in the log is read.</param>
    /// <param name="log">The session's log, or null for none.</param>
    /// <param name="mapBefore">The map's text before the edit (the whole file, or an Edit's old text), or null when not known.</param>
    /// <returns>The disagreement, or null.</returns>
    /// <exception cref="DmcException">A file exists and cannot be read; the hook lets the edit stand.</exception>
    public static string? AtMapEdit(string campaignFolder, string dmcFolder, string? log, string? mapBefore) =>
        log is not null && File.Exists(log) && TrackerEditedThisTurn(log, Path.Combine(campaignFolder, "game-state.md"), dmcFolder)
            ? Disagreement(campaignFolder, mapBefore)
            : null;

    /// <summary>
    /// What the map and the tracker disagree on in a campaign, at most <see cref="MostItems"/> things joined by "; ";
    /// null when they agree, when no fight is running, when the map is missing or does not read (<c>dmc redraw</c>
    /// reports a map that does not read), or when the edit took the map's turn order away: the fight is ending, and
    /// the tracker is cleared after it.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="mapBefore">The map's text before the edit, or null when not known.</param>
    /// <exception cref="DmcException">A file exists and cannot be read; the hook lets the edit stand.</exception>
    public static string? Disagreement(string campaignFolder, string? mapBefore = null)
    {
        string gameState = Path.Combine(campaignFolder, "game-state.md");
        string mapPath = Path.Combine(campaignFolder, "maps", "live.json");
        if (!File.Exists(gameState) || !File.Exists(mapPath) || Read(Measurement.ReadLines(gameState)) is not { } tracker)
            return null;
        MapModel map;
        try
        {
            map = MapChecker.Check(MapChecker.LoadMap(mapPath));
        }
        catch (DmcException)
        {
            return null;
        }
        if ((map.Initiative ?? []).Count == 0 && mapBefore is not null && TurnOrderText().IsMatch(mapBefore))
            return null;
        var items = Compare(tracker, map);
        return items.Count == 0 ? null : string.Join("; ", items.Take(MostItems));
    }

    /// <summary>
    /// True when the session's log shows an Edit, MultiEdit or Write of <c>game-state.md</c> since the player's last
    /// message whose new text holds a line of the Combat tracker: its Round or Current turn line, or a table row. Reads
    /// the log from its end, so only the turn is read.
    /// </summary>
    /// <param name="log">The session's log.</param>
    /// <param name="gameState">The full path of the campaign's <c>game-state.md</c>.</param>
    /// <param name="dmcFolder">The DMC folder, against which a relative path is read.</param>
    internal static bool TrackerEditedThisTurn(string log, string gameState, string dmcFolder)
    {
        bool edited = false;
        TranscriptReader.ScanBackwards(log, line =>
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                return false; // a cut last line, or junk
            }
            using (document)
            {
                var record = document.RootElement;
                if (record.ValueKind != JsonValueKind.Object || !record.TryGetProperty("type", out var type))
                    return false;
                if (type.ValueEquals("user"))
                    return TranscriptReader.Classify(line).Kind == RecordKind.Player;
                if (!type.ValueEquals("assistant") || !record.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                    return false;
                edited = content.EnumerateArray().Any(block => EditsTracker(block, gameState, dmcFolder));
                return edited;
            }
        });
        return edited;
    }

    /// <summary>True when a content block is an Edit, MultiEdit or Write of this <c>game-state.md</c> whose new text holds a line of the Combat tracker.</summary>
    /// <param name="block">A block of an assistant message.</param>
    /// <param name="gameState">The full path of the campaign's <c>game-state.md</c>.</param>
    /// <param name="dmcFolder">The DMC folder, against which a relative path is read.</param>
    static bool EditsTracker(JsonElement block, string gameState, string dmcFolder)
    {
        if (block.ValueKind != JsonValueKind.Object || PersonRecords.RecordFiles.String(block, "type") != "tool_use"
            || PersonRecords.RecordFiles.String(block, "name") is not ("Edit" or "MultiEdit" or "Write")
            || !block.TryGetProperty("input", out var input) || input.ValueKind != JsonValueKind.Object
            || PersonRecords.RecordFiles.String(input, "file_path") is not { } file)
            return false;
        string path = Path.GetFullPath(Path.IsPathRooted(file) ? file : Path.Combine(dmcFolder, file));
        if (!string.Equals(path, Path.GetFullPath(gameState), StringComparison.OrdinalIgnoreCase))
            return false;
        var texts = new List<string?> { PersonRecords.RecordFiles.String(input, "new_string"), PersonRecords.RecordFiles.String(input, "content") };
        if (input.TryGetProperty("edits", out var edits) && edits.ValueKind == JsonValueKind.Array)
            texts.AddRange(edits.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).Select(e => PersonRecords.RecordFiles.String(e, "new_string")));
        return texts.Any(t => t is not null && TrackerLine().IsMatch(t));
    }

    /// <summary>
    /// The running fight in a <c>game-state.md</c>: its Combat tracker section outside comments, when it has a
    /// <c>**Round**</c> line. The table's columns are found by their header's start (<c>Init</c>, <c>Combatant</c>,
    /// <c>Position</c>). A Combatant cell's name is read without bold or italic marks and its trailing brackets; a
    /// bracket that names a size (<c>(Large)</c>) gives the row's size, and one that gives a count (<c>(x2)</c>) makes it a group.
    /// </summary>
    /// <param name="gameState">The lines of <c>game-state.md</c>.</param>
    /// <returns>The fight, or null when none is running or the table has no Combatant column.</returns>
    internal static Tracker? Read(IReadOnlyList<Line> gameState)
    {
        var lines = ReadSet.OutsideComments(Measurement.SectionLines(gameState, "Combat tracker")).ToList();
        if (!lines.Any(l => RoundLine().IsMatch(l)))
            return null;
        string? current = lines.Select(l => CurrentLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value.Trim();
        var table = lines.Select(l => l.Trim()).Where(l => l.StartsWith('|')).ToList();
        if (table.Count == 0)
            return new Tracker([], current);
        var header = TableCells(table[0]);
        int combatant = header.FindIndex(h => h.StartsWith("Combatant", StringComparison.OrdinalIgnoreCase));
        int position = header.FindIndex(h => h.StartsWith("Position", StringComparison.OrdinalIgnoreCase));
        int init = header.FindIndex(h => h.StartsWith("Init", StringComparison.OrdinalIgnoreCase));
        if (combatant < 0)
            return null;
        var rows = new List<Row>();
        foreach (string line in table.Skip(1).Where(l => !Separator().IsMatch(l)))
        {
            var cells = TableCells(line);
            if (combatant >= cells.Count || cells[combatant].Length == 0)
                continue;
            string name = Unmarked(cells[combatant]);
            var brackets = new List<string>();
            while (TrailingBracket().Match(name) is { Success: true } bracket)
            {
                brackets.Add(bracket.Value.Trim().Trim('(', ')').Trim());
                name = Unmarked(name[..bracket.Index]);
            }
            int size = Sizes.Where(s => brackets.Any(b => string.Equals(b, s.Word, StringComparison.OrdinalIgnoreCase))).Select(s => s.Size).FirstOrDefault();
            bool group = Group().IsMatch(name) || brackets.Any(b => Group().IsMatch(b));
            bool hidden = cells.Any(c => HiddenWords.Any(w => c.Contains(w, StringComparison.OrdinalIgnoreCase)));
            int? order = init >= 0 && init < cells.Count && LeadingNumber().Match(cells[init]) is { Success: true } number
                         && int.TryParse(number.Value, out int n) ? n : null;
            rows.Add(new Row(name, size, position >= 0 && position < cells.Count ? cells[position] : null, group || hidden || name.Length == 0, order));
        }
        return new Tracker(rows, current);
    }

    /// <summary>A cell's text trimmed of spaces and of the bold and italic marks around it: <c>**Kibil**</c> is Kibil.</summary>
    /// <param name="text">The text.</param>
    static string Unmarked(string text) => text.Trim().Trim('*', '_').Trim();

    /// <summary>The cells of a table line, trimmed, without the empty ends outside its first and last bar.</summary>
    /// <param name="line">A line that starts with <c>|</c>.</param>
    static List<string> TableCells(string line)
    {
        var cells = line.Split('|').Select(c => c.Trim()).ToList();
        cells.RemoveAt(0);
        if (cells.Count > 0 && line.EndsWith('|'))
            cells.RemoveAt(cells.Count - 1);
        return cells;
    }

    /// <summary>
    /// The one token a name means: one whose id or name is the name, or whose name is the name and its id ("Spear-carrier
    /// a"), or whose name starts with the name and a space ("Shale 69/103"), ignoring case. Null when none or several.
    /// </summary>
    /// <param name="tokens">The map's tokens.</param>
    /// <param name="name">A combatant's name.</param>
    internal static Token? TokenOf(IReadOnlyList<Token> tokens, string name)
    {
        if (name.Length == 0)
            return null;
        var found = tokens.Where(t => string.Equals(t.Id, name, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals($"{t.Name} {t.Id}", name, StringComparison.OrdinalIgnoreCase)
                                      || t.Name.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The disagreements, in the order the issue lists its checks: the turn order (none while two or more rows are on the
    /// map, another order than the tracker's, another current turn), then each row's size and cell. The tracker's order
    /// is its Init numbers, highest first, when every matched row has one, ties and the rest in the table's order; an
    /// order that starts at another creature on the map is the same order.
    /// </summary>
    /// <param name="tracker">The fight as the tracker tells it.</param>
    /// <param name="map">The map, checked.</param>
    internal static List<string> Compare(Tracker tracker, MapModel map)
    {
        var items = new List<string>();
        var found = tracker.Rows.Where(r => !r.Skip).Select(r => (Row: r, Token: TokenOf(map.Tokens, r.Name)))
            .Where(m => m.Token is not null).Select(m => (m.Row, Token: m.Token!)).ToList();
        // A token that two rows match is as unclear as a row that matches two tokens: neither row is checked.
        var once = found.GroupBy(m => m.Token.Id).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet();
        var matched = found.Where(m => once.Contains(m.Token.Id)).ToList();
        var ordered = matched.All(m => m.Row.Init is not null) ? matched.OrderByDescending(m => m.Row.Init).ToList() : matched;

        var order = map.Initiative ?? [];
        if (order.Count == 0 && matched.Count >= 2)
            items.Add($"the map has no turn order (\"initiative\") while the tracker's {matched.Count} combatants on it have one");
        if (order.Count > 0)
        {
            var inBoth = ordered.Where(m => order.Any(t => t.Id == m.Token.Id)).Select(m => m.Token.Id).ToList();
            var mapOrder = order.Select(t => t.Id).Where(inBoth.Contains).ToList();
            if (!SameCycle(inBoth, mapOrder))
                items.Add($"the turn order is {Names(inBoth, map)} on the tracker but {Names(mapOrder, map)} on the map");
            if (tracker.CurrentTurn is { } turn && CurrentName(turn) is var name && CurrentToken(tracker, matched, name) is { } now && map.Current?.Id != now.Id)
                items.Add($"the tracker's current turn is {name}, the map's {(map.Current is null ? "no one" : Label(map.Current, map))}");
        }
        foreach (var (row, token) in matched)
        {
            if (row.Size > token.Size && !MapRules.IsCoarse(map.CellFt))
                items.Add($"{row.Name} is {Sizes.First(s => s.Size == row.Size).Word} on the tracker but size {token.Size} on the map");
            if (row.Position is { } position && CellsIn(position, map) is { Count: > 0 } cells && !cells.Any(token.Cells.Contains))
                items.Add($"{row.Name} is at {string.Join(" / ", cells.Select(c => Cells.CellName(c.Col, c.Row)))} on the tracker but at {Cells.CellName(token.Col, token.Row)} on the map");
        }
        return items;
    }

    /// <summary>True when two orders of the same creatures go round the same way: one is the other started at another creature.</summary>
    /// <param name="a">Token ids in one order.</param>
    /// <param name="b">The same ids in another.</param>
    static bool SameCycle(List<string> a, List<string> b) =>
        a.Count == b.Count && (a.Count == 0 || Enumerable.Range(0, a.Count).Any(k => a.Skip(k).Concat(a.Take(k)).SequenceEqual(b)));

    /// <summary>
    /// The token of the creature whose turn the tracker says it is, among the matched rows only: the row with that name,
    /// or else the one matched token the name means. Null when that row was skipped or the name means no matched token.
    /// </summary>
    /// <param name="tracker">The fight as the tracker tells it.</param>
    /// <param name="matched">The rows tied to one token each.</param>
    /// <param name="name">The current turn's name.</param>
    static Token? CurrentToken(Tracker tracker, List<(Row Row, Token Token)> matched, string name)
    {
        var row = tracker.Rows.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (row is not null)
            return matched.Where(m => ReferenceEquals(m.Row, row)).Select(m => m.Token).FirstOrDefault();
        return TokenOf(matched.Select(m => m.Token).ToList(), name);
    }

    /// <summary>The names of these tokens, in order, joined with commas.</summary>
    /// <param name="ids">Token ids.</param>
    /// <param name="map">The map that has them.</param>
    static string Names(IEnumerable<string> ids, MapModel map) =>
        string.Join(", ", ids.Select(id => Label(map.Tokens.First(t => t.Id == id), map)));

    /// <summary>A token as a report names it: its name, with its id after it when another token shares the name ("Spear-carrier a").</summary>
    /// <param name="token">The token.</param>
    /// <param name="map">The map that has it.</param>
    static string Label(Token token, MapModel map) =>
        map.Tokens.Count(t => string.Equals(t.Name, token.Name, StringComparison.OrdinalIgnoreCase)) > 1 ? $"{token.Name} {token.Id}" : token.Name;

    /// <summary>The name a Current turn value starts with: the value with a trailing bracket removed ("(name)" stays as is).</summary>
    /// <param name="turn">The value of the Current turn line up to its next colon.</param>
    static string CurrentName(string turn) => Unmarked(TrailingBracket().Replace(turn, "")) is { Length: > 0 } name ? name : turn;

    /// <summary>
    /// The cells a Position cell names that are on the map, in order (<c>K11</c> in "K11 (behind Hala)", ignoring case;
    /// <c>D6</c> and <c>E7</c> in "D6 → E7"). A creature is where the map has it when any of them is in its footprint.
    /// </summary>
    /// <param name="position">The Position cell.</param>
    /// <param name="map">The map.</param>
    static List<(int Col, int Row)> CellsIn(string position, MapModel map)
    {
        var cells = new List<(int Col, int Row)>();
        foreach (Match match in CellText().Matches(position))
        {
            try
            {
                cells.Add(Cells.Parse(match.Value, map.Cols, map.Rows, "the tracker's cell"));
            }
            catch (DmcException)
            {
                // Not a cell of this map: not one the map can show.
            }
        }
        return cells.Distinct().ToList();
    }

    /// <summary>The Current turn line, its colon after the bold or inside it; group 1 is its value up to the next colon.</summary>
    [GeneratedRegex(@"^\s*-?\s*\*\*Current turn(?:\*\*:|:\*\*)\s*([^:]*)", RegexOptions.IgnoreCase)]
    private static partial Regex CurrentLine();

    /// <summary>The Round line, its colon after the bold or inside it.</summary>
    [GeneratedRegex(@"^\s*-?\s*\*\*Round(?:\*\*:|:\*\*)", RegexOptions.IgnoreCase)]
    private static partial Regex RoundLine();

    /// <summary>A line of the Combat tracker in an edit's new text: its Round or Current turn line, or a table row.</summary>
    [GeneratedRegex(@"\*\*(?:Round|Current turn)\b|^\s*\|", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex TrackerLine();

    /// <summary>A map's text with a turn order in it: an <c>"initiative"</c> list that starts with a name or id.</summary>
    [GeneratedRegex(@"""initiative""\s*:\s*\[\s*""")]
    private static partial Regex TurnOrderText();

    /// <summary>The whole number a cell starts with: <c>18</c> in "18 (Dex 14)".</summary>
    [GeneratedRegex(@"^\s*\d{1,3}\b")]
    private static partial Regex LeadingNumber();

    /// <summary>A table's separator line, <c>|---|---|</c>.</summary>
    [GeneratedRegex(@"^\|[\s:\-|]*$")]
    private static partial Regex Separator();

    /// <summary>A bracket at the end of a name, such as <c> (Large)</c> or <c> (unseen)</c>.</summary>
    [GeneratedRegex(@"\s*\([^()]*\)\s*$")]
    private static partial Regex TrailingBracket();

    /// <summary>A group row: a name with a count, "3 cultists", "Spearmen ×3", "Goblins x4".</summary>
    [GeneratedRegex(@"^\d|×|\bx\s?\d+\b", RegexOptions.IgnoreCase)]
    private static partial Regex Group();

    /// <summary>Cell-like text: letters then digits, as a word ("K11", "aa3").</summary>
    [GeneratedRegex(@"\b[A-Za-z]{1,3}\d{1,3}\b")]
    private static partial Regex CellText();
}
