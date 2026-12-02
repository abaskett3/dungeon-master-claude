using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// A campaign's closed quests, frozen in <c>quest-history.json</c> (spec 050 FR-016, data-model.md § Quest history):
/// <c>{ "quests": [ … ] }</c>, in the order <c>dmc state archive</c> moved them. The resume does not read it. Its rules:
/// every entry is a closed quest by the quest rules (<see cref="StateRules.Quest"/>), and an edit may only add entries
/// at the end, never change or remove one. <see cref="Archive"/> is the full save's move of every closed quest, and
/// every open one past its deadline as missed, out of <c>game-state.md</c>.
/// </summary>
internal static class QuestHistory
{
    /// <summary>The file's name in the campaign folder.</summary>
    public const string Name = "quest-history.json";

    /// <summary>The path of a campaign's quest history.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Name);

    /// <summary>A campaign's history: its quests and what is wrong with the file's shape; empty when there is no file.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="error">The error line when the file cannot be read or is not the history's JSON, or null.</param>
    public static List<StateQuest> Read(string campaignFolder, out string? error)
    {
        error = null;
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return [];
        try
        {
            return Parse(File.ReadAllText(path), out error) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = $"{Name}: cannot be read: {e.Message.TrimEnd('.', '\r', '\n')}";
            return [];
        }
    }

    /// <summary>The history from its text; null with the error line when it is not the history's JSON.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="error">The error line, or null.</param>
    public static List<StateQuest>? Parse(string text, out string? error)
    {
        error = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = $"{Name}: must be a JSON object with \"quests\"";
                return null;
            }
            var problems = RecordFiles.UnknownKeys(root, ["quests"], "the quest history has quests");
            var quests = RecordFiles.ReadList(root, "quests", StateFile.ReadQuest, problems);
            if (problems.Count > 0)
            {
                error = $"{Name}: {problems[0]}";
                return null;
            }
            return quests;
        }
        catch (JsonException e)
        {
            error = $"{Name}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
            return null;
        }
    }

    /// <summary>
    /// Every break of the history's rules, one line each: each entry by the quest rules, closed, with an id used once
    /// in the history and not again in the state.
    /// </summary>
    /// <param name="scenes">Where scene sources are looked up.</param>
    /// <param name="history">The history's quests.</param>
    /// <param name="state">The state, whose quest ids must not repeat a history id; null to leave that out.</param>
    /// <param name="persons">The persons the campaign knows.</param>
    public static List<string> Check(SceneBook scenes, IReadOnlyList<StateQuest> history, GameStateRecord? state, StateRules.Persons persons)
    {
        var errors = new List<string>();
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < history.Count; i++)
        {
            string where = $"{Name} quest {i + 1}";
            errors.AddRange(StateRules.Quest(scenes, history[i], where, persons, ids, i + 1));
            if (history[i].IsOpen)
                errors.Add($"{where} ({history[i].Id}): the history holds closed quests only; an open one stays in {StateFile.Name}");
        }
        if (state is not null)
            for (int i = 0; i < state.Quests.Count; i++)
                if (state.Quests[i].Id is { } id && ids.ContainsKey(id))
                    errors.Add($"{StateFile.Name} {(state.Quests[i].Line > 0 ? $"line {state.Quests[i].Line}" : $"quest {i + 1}")}: id {id} is already in {Name}; a new quest takes the next free number");
        return errors;
    }

    /// <summary>
    /// The check after each edit of <c>quest-history.json</c> (FR-016): its shape and rules, and that every entry it had
    /// before is still there, unchanged and in its place; only new entries at the end may come.
    /// </summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    /// <param name="response">The hook's <c>tool_response</c>, or null.</param>
    public static RecordEdit.Outcome Decide(string folder, string campaign, string campaignFolder, JsonElement tool, string toolName, JsonElement? response)
    {
        string path = PathIn(campaignFolder);
        string now = File.Exists(path) ? File.ReadAllText(path) : "";
        if (Parse(now, out string? bad) is not { } after)
            return Refuse(bad!);
        var scenes = SceneBook.For(folder, campaign);
        var state = StateFile.Read(campaignFolder, out _);
        if (Check(scenes, after, state, StateRules.PersonsOf(campaignFolder)) is { Count: > 0 } errors)
            return Refuse(errors[0]);
        string was = RecordEdit.OriginalFile(response) ?? RecordEdit.Undone(now, tool, toolName);
        if (was.Length == 0 || Parse(was, out _) is not { } before)
            return RecordEdit.Outcome.Pass;
        for (int i = 0; i < before.Count; i++)
            if (i >= after.Count || before[i].Fingerprint != after[i].Fingerprint)
                return Refuse($"{Name}: quest {i + 1} ({before[i].Id}) was changed or removed; the history is never edited, only added to (a late follow-up is a new quest)");
        return RecordEdit.Outcome.Pass;
    }

    /// <summary>The refusal's one line.</summary>
    /// <param name="error">What is wrong.</param>
    static RecordEdit.Outcome Refuse(string error) =>
        new($"dmc records: {error}. Put {Name} back as it was.", null);

    /// <summary>
    /// <c>dmc state archive</c> (FR-016): moves every closed quest, and every open one past its deadline as
    /// <c>missed</c> with the scene time's source as its closing, from <c>game-state.md</c> (its lines taken out) to the end of
    /// <c>quest-history.json</c>, unchanged otherwise. Writes the history first, so a failure between the two writes
    /// leaves a quest in both files, never in neither. Returns one line a quest moved.
    /// </summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <exception cref="DmcException">The state or the history is missing, unreadable or breaks a rule.</exception>
    public static List<string> Archive(string folder, string campaign)
    {
        string root = Path.Combine(folder, "adventures", campaign);
        var state = StateFile.Read(root, out string? error);
        if (error is not null)
            throw new DmcException(error);
        if (state is null)
            throw new DmcException(Commands.StateCommand.Unchecked(campaign));
        var scenes = SceneBook.For(folder, campaign);
        var persons = StateRules.PersonsOf(root);
        var history = Read(root, out error);
        if (error is not null)
            throw new DmcException(error);
        var errors = StateRules.Check(scenes, state, persons);
        errors.AddRange(Check(scenes, history, state, persons));
        if (errors.Count > 0)
            throw new DmcException($"{errors[0]}; fix it before archiving");

        string historyPath = PathIn(root);
        var historyNode = File.Exists(historyPath) ? JsonNode.Parse(File.ReadAllText(historyPath))!.AsObject() : new JsonObject { ["quests"] = new JsonArray() };
        var archived = (JsonArray)historyNode["quests"]!;
        string missedBy = state.Fact(GameStateRecord.DateKey, GameStateRecord.Scene)?.Source ?? RecordSource.Inference;
        var lines = new List<string>();
        var moved = new List<StateQuest>();
        foreach (var quest in state.Quests)
        {
            bool overdue = QuestClock.Overdue(quest, state.Date);
            if (quest.IsOpen && !overdue)
                continue;
            moved.Add(quest);
            lines.Add(overdue ? $"{quest.Id}: missed (due {quest.Due})" : $"{quest.Id}: {quest.State}");
            archived.Add((JsonNode)Node(quest, overdue ? QuestState.Missed : quest.State, overdue ? missedBy : quest.Closed));
        }
        if (moved.Count == 0)
            return lines;
        File.WriteAllText(historyPath, Layout(historyNode));
        string statePath = StateFile.PathIn(root);
        File.WriteAllText(statePath, Without(File.ReadAllText(statePath), moved.Select(q => q.Line).ToHashSet()));
        return lines;
    }

    /// <summary>A quest as an entry of <c>quest-history.json</c>, with its closing.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="state">Its state in the history.</param>
    /// <param name="closed">The source of its closing.</param>
    static JsonObject Node(StateQuest quest, string? state, string? closed)
    {
        var node = new JsonObject { ["id"] = quest.Id, ["source"] = quest.Source, ["by"] = quest.By, ["to"] = quest.To, ["text"] = quest.Text };
        if (quest.With.Count > 0)
            node["with"] = new JsonArray(quest.With.Select(w => (JsonNode?)JsonValue.Create(w)).ToArray());
        if (quest.Due is not null)
            node["due"] = quest.Due;
        if (quest.Ask is not null)
            node["ask"] = quest.Ask;
        node["state"] = state;
        node["closed"] = closed;
        return node;
    }

    /// <summary>
    /// <c>game-state.md</c>'s text without the given lines (the quests archived), each quest group left with no quest
    /// given its <c>- none</c>, so the file keeps its shape and every other line as it was.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="drop">The line numbers to take out, from 1.</param>
    internal static string Without(string text, HashSet<int> drop)
    {
        bool crlf = text.Contains("\r\n", StringComparison.Ordinal);
        var lines = text.Replace("\r\n", "\n").Split('\n').Where((_, i) => !drop.Contains(i + 1)).ToList();
        // The file's last newline is kept apart, so a group at the end gets its "- none" before it, not in its place.
        bool endsInNewline = lines.Count > 1 && lines[^1].Length == 0;
        if (endsInNewline)
            lines.RemoveAt(lines.Count - 1);
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].StartsWith("### ", StringComparison.Ordinal) || !StatePrint.QuestLists.Any(g => GameStateRecord.Same(g, lines[i][4..])))
                continue;
            int next = i + 1;
            while (next < lines.Count && lines[next].Trim().Length == 0)
                next++;
            if (next < lines.Count && lines[next].StartsWith("- ", StringComparison.Ordinal))
                continue;
            // Heading, a blank line, "- none", then the blank lines that were there before the next heading.
            if (next - i >= 3)
                lines[i + 2] = "- none";
            else
                lines.InsertRange(i + 1, next - i == 2 ? ["", "- none"] : ["", "- none", ""]);
        }
        while (endsInNewline && lines.Count > 0 && lines[^1].Trim().Length == 0)
            lines.RemoveAt(lines.Count - 1);
        string result = string.Join("\n", lines) + (endsInNewline ? "\n" : "");
        return crlf ? result.Replace("\n", "\r\n") : result;
    }

    /// <summary>
    /// A JSON object in the layout of the kit's templates: each top-level key on its own line, a list one entry a line,
    /// and each entry on one line with a space inside its braces (<c>{ "key": "Campaign", … }</c>).
    /// </summary>
    /// <param name="root">The object.</param>
    internal static string Layout(JsonObject root)
    {
        var text = new StringBuilder("{\n");
        int n = 0;
        foreach (var (key, value) in root)
        {
            text.Append("  ").Append(Inline(JsonValue.Create(key))).Append(": ");
            if (value is JsonArray list && list.Count > 0)
            {
                text.Append("[\n");
                for (int i = 0; i < list.Count; i++)
                    text.Append("    ").Append(Inline(list[i])).Append(i < list.Count - 1 ? ",\n" : "\n");
                text.Append("  ]");
            }
            else
                text.Append(Inline(value));
            text.Append(++n < root.Count ? ",\n" : "\n");
        }
        return text.Append("}\n").ToString();
    }

    /// <summary>A JSON value on one line: <c>{ "a": 1, "b": [ "x" ] }</c>, strings with the relaxed escaping the drafts use.</summary>
    /// <param name="node">The value; null for JSON null.</param>
    static string Inline(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return "null";
            case JsonObject obj:
                return obj.Count == 0 ? "{}" : "{ " + string.Join(", ", obj.Select(p => Inline(JsonValue.Create(p.Key)) + ": " + Inline(p.Value))) + " }";
            case JsonArray list:
                return list.Count == 0 ? "[]" : "[" + string.Join(", ", list.Select(Inline)) + "]";
            default:
                using (var stream = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                        node.WriteTo(writer);
                    return Encoding.UTF8.GetString(stream.ToArray());
                }
        }
    }
}
