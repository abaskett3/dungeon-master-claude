using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Maps;

/// <summary>
/// The fight map checked against the Combat tracker (plan 383, issue #381). The edit hook, <c>dmc records edited</c>,
/// runs it on each Edit or Write of the active campaign's <c>maps/live.json</c> while <c>game-state.md</c>'s Combat
/// tracker shows a fight, so a map that tells the fight differently from the tracker is fixed in the same turn, before
/// the reply's text. It checks the turn order, the size of a Large or bigger creature, and each creature's cell, only
/// on tracker rows that match exactly one token: a check that cries wolf teaches DMC to ignore it.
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
    internal sealed record Row(string Name, int Size, string? Position, bool Skip);

    /// <summary>A running fight as the tracker tells it.</summary>
    /// <param name="Rows">The table's rows, in the table's order.</param>
    /// <param name="CurrentTurn">The Current turn line's value up to its next colon, or null when it has none.</param>
    internal sealed record Tracker(IReadOnlyList<Row> Rows, string? CurrentTurn);

    /// <summary>
    /// What the map and the tracker disagree on in a campaign, at most <see cref="MostItems"/> things joined by "; ";
    /// null when they agree, when no fight is running, or when the map is missing or does not read (<c>dmc redraw</c>
    /// reports a map that does not read).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <exception cref="DmcException">A file exists and cannot be read; the hook lets the edit stand.</exception>
    public static string? Disagreement(string campaignFolder)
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
        var items = Compare(tracker, map);
        return items.Count == 0 ? null : string.Join("; ", items.Take(MostItems));
    }

    /// <summary>
    /// The running fight in a <c>game-state.md</c>: its Combat tracker section outside comments, when it has a
    /// <c>**Round**</c> line. The table's columns are found by their header's start (<c>Combatant</c>, <c>Position</c>).
    /// </summary>
    /// <param name="gameState">The lines of <c>game-state.md</c>.</param>
    /// <returns>The fight, or null when none is running or the table has no Combatant column.</returns>
    internal static Tracker? Read(IReadOnlyList<Line> gameState)
    {
        var lines = ReadSet.OutsideComments(Measurement.SectionLines(gameState, "Combat tracker")).ToList();
        if (!lines.Any(l => l.Contains("**Round**", StringComparison.Ordinal)))
            return null;
        string? current = lines.Select(l => CurrentLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value.Trim();
        var table = lines.Select(l => l.Trim()).Where(l => l.StartsWith('|')).ToList();
        if (table.Count == 0)
            return new Tracker([], current);
        var header = TableCells(table[0]);
        int combatant = header.FindIndex(h => h.StartsWith("Combatant", StringComparison.OrdinalIgnoreCase));
        int position = header.FindIndex(h => h.StartsWith("Position", StringComparison.OrdinalIgnoreCase));
        if (combatant < 0)
            return null;
        var rows = new List<Row>();
        foreach (string line in table.Skip(1).Where(l => !Separator().IsMatch(l)))
        {
            var cells = TableCells(line);
            if (combatant >= cells.Count || cells[combatant].Length == 0)
                continue;
            string cell = cells[combatant];
            int size = Sizes.Where(s => cell.EndsWith($"({s.Word})", StringComparison.OrdinalIgnoreCase)).Select(s => s.Size).FirstOrDefault();
            string name = cell;
            while (TrailingBracket().Match(name) is { Success: true } bracket)
                name = name[..bracket.Index];
            bool group = Group().IsMatch(name);
            bool hidden = cells.Any(c => HiddenWords.Any(w => c.Contains(w, StringComparison.OrdinalIgnoreCase)));
            rows.Add(new Row(name.Trim(), size, position >= 0 && position < cells.Count ? cells[position] : null, group || hidden || name.Trim().Length == 0));
        }
        return new Tracker(rows, current);
    }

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
    /// map, another order than the table's, another current turn), then each row's size and cell.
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

        var order = map.Initiative ?? [];
        if (order.Count == 0 && matched.Count >= 2)
            items.Add($"the map has no turn order (\"initiative\") while the tracker's {matched.Count} combatants on it have one");
        if (order.Count > 0)
        {
            var inBoth = matched.Where(m => order.Any(t => t.Id == m.Token.Id)).Select(m => m.Token.Id).ToList();
            var mapOrder = order.Select(t => t.Id).Where(inBoth.Contains).ToList();
            if (!inBoth.SequenceEqual(mapOrder))
                items.Add($"the turn order is {Names(inBoth, map)} on the tracker but {Names(mapOrder, map)} on the map");
            if (tracker.CurrentTurn is { } turn && CurrentName(turn) is var name && TokenOf(map.Tokens, name) is { } now && map.Current?.Id != now.Id)
                items.Add($"the tracker's current turn is {name}, the map's {(map.Current is null ? "no one" : Label(map.Current, map))}");
        }
        foreach (var (row, token) in matched)
        {
            if (row.Size > token.Size && !MapRules.IsCoarse(map.CellFt))
                items.Add($"{row.Name} is {Sizes.First(s => s.Size == row.Size).Word} on the tracker but size {token.Size} on the map");
            if (row.Position is { } position && CellIn(position, map) is { } cell && !token.Cells.Contains(cell))
                items.Add($"{row.Name} is at {Cells.CellName(cell.Col, cell.Row)} on the tracker but at {Cells.CellName(token.Col, token.Row)} on the map");
        }
        return items;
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
        map.Tokens.Count(t => t.Name == token.Name) > 1 ? $"{token.Name} {token.Id}" : token.Name;

    /// <summary>The name a Current turn value starts with: the value with a trailing bracket removed ("(name)" stays as is).</summary>
    /// <param name="turn">The value of the Current turn line up to its next colon.</param>
    static string CurrentName(string turn) => TrailingBracket().Replace(turn, "").Trim() is { Length: > 0 } name ? name : turn;

    /// <summary>The first cell a Position cell names (<c>K11</c> in "K11 (behind Hala)", ignoring case) that is on the map; null for none.</summary>
    /// <param name="position">The Position cell.</param>
    /// <param name="map">The map.</param>
    static (int Col, int Row)? CellIn(string position, MapModel map)
    {
        var match = CellText().Match(position);
        if (!match.Success)
            return null;
        try
        {
            return Cells.Parse(match.Value, map.Cols, map.Rows, "the tracker's cell");
        }
        catch (DmcException)
        {
            return null;
        }
    }

    /// <summary>The Current turn line; group 1 is its value up to the next colon.</summary>
    [GeneratedRegex(@"^\s*-?\s*\*\*Current turn\*\*:\s*([^:]*)", RegexOptions.IgnoreCase)]
    private static partial Regex CurrentLine();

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
