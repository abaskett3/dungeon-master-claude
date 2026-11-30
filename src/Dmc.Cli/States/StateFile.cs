using System.Text;
using System.Text.Json;
using Dmc.PersonRecords;
using Dmc.Size;

namespace Dmc.States;

/// <summary>
/// Reading a campaign's <c>game-state.json</c> (spec 050 FR-001, data-model.md): parsed with <see cref="JsonDocument"/>
/// into a <see cref="GameStateRecord"/> whose fields are kept as the file gives them, so <see cref="StateRules"/> can say
/// what is wrong. Reads only.
/// </summary>
internal static class StateFile
{
    /// <summary>The file's name in the campaign folder.</summary>
    public const string Name = "game-state.json";

    /// <summary>The Markdown file it replaces, which a campaign before the new standard still has.</summary>
    public const string MarkdownName = "game-state.md";

    /// <summary>The keys the file may have.</summary>
    static readonly string[] RootKeys = ["facts", "lists", "places", "orders", "combat"];

    /// <summary>The keys a fact may have.</summary>
    static readonly string[] FactKeys = ["key", "source", "value", "section", "person"];

    /// <summary>The keys a list entry may have.</summary>
    static readonly string[] EntryKeys = ["list", "source", "text", "section"];

    /// <summary>The keys a place may have.</summary>
    static readonly string[] PlaceKeys = ["person", "source", "place"];

    /// <summary>The keys an order may have.</summary>
    static readonly string[] OrderKeys = ["id", "source", "by", "to", "text", "due", "state", "closed", "kept"];

    /// <summary>The keys the tracker may have.</summary>
    static readonly string[] CombatKeys = ["round", "turn", "rows", "blocks"];

    /// <summary>The path of a campaign's <c>game-state.json</c>.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Name);

    /// <summary>Whether a campaign holds its state in <c>game-state.json</c>.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static bool Has(string campaignFolder) => File.Exists(PathIn(campaignFolder));

    /// <summary>A campaign's state; null with the error line when it is not a JSON object, null with none when the file is missing.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="error">The error line, or null.</param>
    public static GameStateRecord? Read(string campaignFolder, out string? error)
    {
        error = null;
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return null;
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = $"{Name}: cannot be read: {e.Message.TrimEnd('.', '\r', '\n')}";
            return null;
        }
        error = Parse(text, out var state);
        return state;
    }

    /// <summary>The state from its text; the error line when it is not a JSON object.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="state">The state, or null on an error.</param>
    /// <returns>Null when the state was read, else the error line.</returns>
    public static string? Parse(string text, out GameStateRecord? state)
    {
        state = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return $"{Name}: must be a JSON object";
            var problems = RecordFiles.UnknownKeys(root, RootKeys, "the state has facts, lists, places, orders, combat");
            var facts = RecordFiles.ReadList(root, "facts", ReadFact, problems);
            var lists = RecordFiles.ReadList(root, "lists", ReadEntry, problems);
            var places = RecordFiles.ReadList(root, "places", ReadPlace, problems);
            var orders = RecordFiles.ReadList(root, "orders", ReadOrder, problems);
            StateCombat? combat = null;
            if (root.TryGetProperty("combat", out var c) && c.ValueKind != JsonValueKind.Null)
            {
                if (c.ValueKind == JsonValueKind.Object)
                    combat = ReadCombat(c, problems);
                else
                    problems.Add("\"combat\" must be null or the tracker's object");
            }
            state = new GameStateRecord(facts, lists, places, orders, combat, problems);
            return null;
        }
        catch (JsonException e)
        {
            return $"{Name}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
        }
    }

    /// <summary>A fact as the file gives it; a number value is taken as its text.</summary>
    /// <param name="element">The fact's JSON.</param>
    static StateFact ReadFact(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new StateFact(null, null, null, null, null, ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, FactKeys, "a fact has key, source, value, section, person");
        string? value = RecordFiles.String(element, "value");
        if (element.TryGetProperty("value", out var v))
        {
            if (v.ValueKind == JsonValueKind.Number)
                value = v.GetRawText();
            else if (v.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                problems.Add("\"value\" must be text or a number");
        }
        RecordFiles.TextFields(element, ["key", "source", "section", "person"], problems);
        return new StateFact(RecordFiles.String(element, "key"), RecordFiles.String(element, "source"), value,
            RecordFiles.String(element, "section"), RecordFiles.String(element, "person"), problems);
    }

    /// <summary>A list entry as the file gives it.</summary>
    /// <param name="element">The entry's JSON.</param>
    static StateEntry ReadEntry(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new StateEntry(null, null, null, null, ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, EntryKeys, "a list entry has list, source, text, section");
        RecordFiles.TextFields(element, EntryKeys, problems);
        return new StateEntry(RecordFiles.String(element, "list"), RecordFiles.String(element, "source"),
            RecordFiles.String(element, "text"), RecordFiles.String(element, "section"), problems);
    }

    /// <summary>A place as the file gives it.</summary>
    /// <param name="element">The place's JSON.</param>
    static StatePlace ReadPlace(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new StatePlace(null, null, null, ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, PlaceKeys, "a place has person, source, place");
        RecordFiles.TextFields(element, PlaceKeys, problems);
        return new StatePlace(RecordFiles.String(element, "person"), RecordFiles.String(element, "source"),
            RecordFiles.String(element, "place"), problems);
    }

    /// <summary>An order as the file gives it.</summary>
    /// <param name="element">The order's JSON.</param>
    static StateOrder ReadOrder(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new StateOrder(null, null, null, null, null, null, null, null, [], ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, OrderKeys, "an order has id, source, by, to, text, due, state, closed, kept");
        RecordFiles.TextFields(element, ["id", "source", "by", "to", "text", "due", "state", "closed"], problems);
        var kept = new List<Kept>();
        if (element.TryGetProperty("kept", out var k))
        {
            if (k.ValueKind != JsonValueKind.Array)
                problems.Add("\"kept\" must be a list");
            else
                foreach (var item in k.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        problems.Add("each \"kept\" must be an object with reason and source");
                        continue;
                    }
                    problems.AddRange(RecordFiles.UnknownKeys(item, ["reason", "source"], "a kept has reason, source"));
                    kept.Add(new Kept(RecordFiles.String(item, "reason"), RecordFiles.String(item, "source")));
                }
        }
        return new StateOrder(RecordFiles.String(element, "id"), RecordFiles.String(element, "source"), RecordFiles.String(element, "by"),
            RecordFiles.String(element, "to"), RecordFiles.String(element, "text"), RecordFiles.String(element, "due"),
            RecordFiles.String(element, "state"), RecordFiles.String(element, "closed"), kept, problems);
    }

    /// <summary>The tracker as the file gives it.</summary>
    /// <param name="element">The tracker's JSON.</param>
    /// <param name="problems">Receives what is wrong with its shape.</param>
    static StateCombat ReadCombat(JsonElement element, List<string> problems)
    {
        problems.AddRange(RecordFiles.UnknownKeys(element, CombatKeys, "the tracker has round, turn, rows, blocks"));
        var rows = new List<IReadOnlyList<(string, string)>>();
        if (element.TryGetProperty("rows", out var r))
        {
            if (r.ValueKind != JsonValueKind.Array)
                problems.Add("the tracker's \"rows\" must be a list");
            else
                foreach (var row in r.EnumerateArray())
                {
                    if (row.ValueKind != JsonValueKind.Object)
                    {
                        problems.Add("each tracker row must be an object");
                        continue;
                    }
                    rows.Add(row.EnumerateObject().Select(p => (p.Name, p.Value.ValueKind switch
                    {
                        JsonValueKind.String => p.Value.GetString() ?? "",
                        JsonValueKind.Null => "",
                        _ => p.Value.GetRawText(),
                    })).ToList());
                }
        }
        var blocks = new List<string>();
        if (element.TryGetProperty("blocks", out var b))
        {
            if (b.ValueKind == JsonValueKind.Array && b.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String))
                blocks.AddRange(b.EnumerateArray().Select(x => x.GetString()!));
            else
                problems.Add("the tracker's \"blocks\" must be a list of texts");
        }
        string? Text(string name) => element.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()
            : null;
        return new StateCombat(Text("round"), Text("turn"), rows, blocks);
    }
}

/// <summary>
/// The game state as the readers in <c>dmc</c> see it (spec 050 FR-008, plan § Readers): the print of
/// <c>game-state.json</c> without sources where the campaign has one, else <c>game-state.md</c>'s lines. Every reader
/// of the present moment goes through here, so a campaign on either side of the migration reads the same way.
/// </summary>
internal static class GameStateText
{
    /// <summary>
    /// The lines of a campaign's game state; none when it has neither file. A <c>game-state.json</c> that does not read
    /// gives its own lines, so <c>dmc size</c> still measures what the resume reads and no reader finds a scene in it.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <exception cref="DmcException">The Markdown file cannot be read.</exception>
    public static List<Line> Lines(string campaignFolder)
    {
        if (StateFile.Has(campaignFolder))
            return StateFile.Read(campaignFolder, out _) is { } state
                ? Measurement.Split(Encoding.UTF8.GetBytes(string.Join("\n", StatePrint.Print(state, sources: false)) + "\n"))
                : Measurement.ReadLines(StateFile.PathIn(campaignFolder));
        string path = Path.Combine(campaignFolder, StateFile.MarkdownName);
        return File.Exists(path) ? Measurement.ReadLines(path) : [];
    }

    /// <summary>Whether a campaign has a game state in either shape.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static bool Exists(string campaignFolder) =>
        StateFile.Has(campaignFolder) || File.Exists(Path.Combine(campaignFolder, StateFile.MarkdownName));

    /// <summary>The file the resume reads for the state: <c>game-state.json</c> where it exists (plan R1), else <c>game-state.md</c>.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string FileRead(string campaignFolder) =>
        StateFile.Has(campaignFolder) ? StateFile.Name : StateFile.MarkdownName;
}
