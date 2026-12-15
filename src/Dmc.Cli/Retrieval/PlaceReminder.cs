using System.Text;
using Dmc.Size;

namespace Dmc.Retrieval;

/// <summary>
/// The place part of the prompt hook (plan 182, issue #182): the record of each place the game state's Scene Location or
/// the player's message names, once per place in a session's part, so what play has fixed and ruled out about where the
/// party is, or where the player talks of going, is in DMC's context when it narrates. It also prints in a fresh log,
/// as plan 182 made it when the resume read no place record; the resume reads each since plan 381, so there it may repeat
/// one the resume is about to read. Each place prints whole or waits for the next message.
/// </summary>
internal static class PlaceReminder
{
    /// <summary>The most bytes (UTF-8, with line ends) the part prints.</summary>
    public const int CapBytes = 1_200;

    /// <summary>The start of a place's header line; the place's name follows, then <see cref="HeaderEnd"/>.</summary>
    public const string HeaderStart = "Place, ";

    /// <summary>The end of a place's header line, which names where to add to it.</summary>
    public const string HeaderEnd = " (what play fixed here; add to it only as dmc-update-place says):";

    /// <summary>
    /// The lines for a hook's input: nothing when the input has no prompt or folder, the prompt is a command, there is no
    /// active open campaign with a place record, or no place is due.
    /// </summary>
    /// <param name="input">The hook's JSON (<c>prompt</c>, <c>cwd</c>, <c>transcript_path</c>).</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with, used when <c>cwd</c> is not a DMC folder; null for none.</param>
    /// <param name="cap">The most bytes the part may print: <see cref="CapBytes"/>, or less when the hook's other parts leave less.</param>
    /// <returns>The lines to print; empty for none.</returns>
    /// <exception cref="System.Text.Json.JsonException">The input is not JSON; the caller turns any failure into silence.</exception>
    public static List<string> For(string input, string? projectFolder, int cap = CapBytes)
    {
        var (_, prompt) = HookInput.Field(input, "prompt");
        if (string.IsNullOrWhiteSpace(prompt) || prompt.TrimStart().StartsWith('/'))
            return [];
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null || CanonReminder.ActiveCampaign(folder) is not { } campaign)
            return [];
        string root = Path.Combine(folder, "adventures", campaign);
        if (Campaign.ClosedCampaign.IsClosed(root))
            return [];
        var places = PlaceRecords.Read(root).Select(p => p.Record).ToList();
        if (places.Count == 0)
            return [];
        string gameState = Path.Combine(root, "game-state.md");
        var stateLines = File.Exists(gameState) ? Measurement.ReadLines(gameState) : [];
        string location = LocationText(stateLines);
        var (_, log) = HookInput.Field(input, "transcript_path");
        var printed = string.IsNullOrEmpty(log) ? new HashSet<string>(StringComparer.Ordinal)
            : Printed(Commands.ContextCheckCommand.ExpandUser(log, OperatingSystem.IsWindows()));
        return Lines(places, location, prompt, printed, Math.Min(cap, CapBytes));
    }

    /// <summary>The Scene section's Location line, outside comments; empty when there is none.</summary>
    /// <param name="gameState">The lines of <c>game-state.md</c>.</param>
    internal static string LocationText(IReadOnlyList<Line> gameState) =>
        string.Join("\n", ReadSet.OutsideComments(Measurement.SectionLines(gameState, "Scene"))
            .Where(t => t.Contains("**Location**", StringComparison.Ordinal)));

    /// <summary>
    /// The lines for the places due: each place whose name or an alias is a whole word in the Location text, then each in
    /// the message, in that order, less those already printed. Each prints its header, its first line, its ways to its
    /// neighbours, the ways other records give to it (a way is written on one of the two records only), what is not
    /// here, its map and its parent's first line; then as many of its <c>here</c> lines as fit, and a last line naming
    /// how many did not. A place whose lines before its <c>here</c> lines do not fit is left out and is due again on the
    /// next message; a smaller one after it may still print.
    /// </summary>
    /// <param name="places">The campaign's place records.</param>
    /// <param name="location">The Scene's Location text.</param>
    /// <param name="prompt">The player's message.</param>
    /// <param name="printed">The names of places already printed in this part of the session.</param>
    /// <param name="cap">The most bytes the lines may take.</param>
    internal static List<string> Lines(IReadOnlyList<PlaceRecords.Record> places, string location, string prompt, IReadOnlySet<string> printed, int cap = CapBytes)
    {
        var due = places.Where(p => Names(p, location)).Concat(places.Where(p => Names(p, prompt)))
            .Distinct().Where(p => !printed.Contains(p.Name)).ToList();
        var output = new List<string>();
        int used = 0;
        foreach (var place in due)
        {
            var block = new List<string> { HeaderStart + place.Name + HeaderEnd, PlaceRecords.FirstLine(place) };
            block.AddRange(place.Neighbours.Select(PlaceRecords.WayLine));
            foreach (var other in places.Where(p => p != place))
                foreach (var way in other.Neighbours.Where(w => place.Names.Contains(w.Place, StringComparer.OrdinalIgnoreCase)))
                    block.Add($"- {other.Name}'s record: {place.Name} is {PlaceRecords.Way(way)} from {other.Name} ({way.Source})");
            block.AddRange(place.NotHere.Select(PlaceRecords.NotHereLine));
            if (PlaceRecords.MapLine(place) is { } map)
                block.Add(map);
            if (place.Parent is { } parent
                && places.FirstOrDefault(p => p.Names.Contains(parent, StringComparer.OrdinalIgnoreCase)) is { } outer && outer != place)
                block.Add("- inside: " + PlaceRecords.FirstLine(outer));
            int bytes = block.Sum(Bytes);
            if (used + bytes > cap)
                continue;
            var here = place.Here.Select(PlaceRecords.HereLine).ToList();
            int shown = 0;
            while (shown < here.Count)
            {
                int left = here.Count - shown - 1;
                int reserve = left > 0 ? Bytes(More(left, place.Name)) : 0;
                if (used + bytes + Bytes(here[shown]) + reserve > cap)
                    break;
                bytes += Bytes(here[shown]);
                block.Add(here[shown++]);
            }
            if (shown < here.Count && used + bytes + Bytes(More(here.Count - shown, place.Name)) <= cap)
            {
                block.Add(More(here.Count - shown, place.Name));
                bytes += Bytes(block[^1]);
            }
            output.AddRange(block);
            used += bytes;
        }
        return output;
    }

    /// <summary>The line that says how many of a place's <c>here</c> lines did not fit.</summary>
    /// <param name="count">How many.</param>
    /// <param name="name">The place's name.</param>
    static string More(int count, string name) => $"- {count} more here: dmc recall {name}";

    /// <summary>Whether a text names a place by its name or an alias, as a whole word.</summary>
    /// <param name="place">The place.</param>
    /// <param name="text">The text.</param>
    static bool Names(PlaceRecords.Record place, string text) =>
        text.Length > 0 && place.Names.Any(n => ReadSet.WholeWordAt(text, n) >= 0);

    /// <summary>The names of the places this part printed in the log's current part (<see cref="HookLog.LinesSinceCompaction"/>).</summary>
    /// <param name="log">The session's log, a JSON-lines file.</param>
    internal static HashSet<string> Printed(string log) =>
        [.. HookLog.LinesSinceCompaction(log)
            .Where(l => l.StartsWith(HeaderStart, StringComparison.Ordinal) && l.EndsWith(HeaderEnd, StringComparison.Ordinal))
            .Select(l => l[HeaderStart.Length..^HeaderEnd.Length])];

    /// <summary>A line's bytes with its line break.</summary>
    /// <param name="line">The line.</param>
    static int Bytes(string line) => Encoding.UTF8.GetByteCount(line) + 1;
}
