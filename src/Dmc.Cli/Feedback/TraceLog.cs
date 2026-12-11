using System.Globalization;
using System.Text.Json;

namespace Dmc.Feedback;

/// <summary>
/// What a feedback trace needs from one Claude Code session log, read in one pass: the player's turns with DMC's replies,
/// tool calls and the reminder hook's output, every Read with its range, the compactions, and the model, effort and
/// Claude Code version. The record shapes are the ones <c>Digest/Session</c> and <c>Retrieval/CanonReminder</c> read:
/// <c>user</c>, <c>assistant</c>, <c>system</c> with subtype <c>compact_boundary</c>, and <c>attachment</c> with
/// <c>hookEvent</c> <c>UserPromptSubmit</c>. A line that is not JSON, and a subagent's record, are skipped.
/// </summary>
internal sealed class TraceLog
{
    /// <summary>One player turn: the message and what followed it until the next.</summary>
    internal sealed class Turn
    {
        /// <summary>The message's time, <c>HH:mm</c> UTC, or "?" when the record has none.</summary>
        public required string Time { get; init; }

        /// <summary>The player's message.</summary>
        public required string Player { get; init; }

        /// <summary>How many compactions came before the message.</summary>
        public required int Part { get; init; }

        /// <summary>The context size of the first API call after the message, in tokens, or null when no call followed.</summary>
        public double? Context { get; set; }

        /// <summary>How many Reads and <c>dmc</c> calls the log held when the message came.</summary>
        public required int LoadsBefore { get; init; }

        /// <summary>DMC's text blocks in the turn, in order.</summary>
        public List<Reply> Replies { get; } = [];

        /// <summary>One line per tool call in the turn: the tool and its file.</summary>
        public List<string> Calls { get; } = [];

        /// <summary>The reminder hook's output for the message.</summary>
        public List<string> Hooks { get; } = [];
    }

    /// <summary>One text block of DMC's, with where it falls among the loads.</summary>
    /// <param name="Text">The text.</param>
    /// <param name="Part">How many compactions came before it.</param>
    /// <param name="LoadsBefore">How many Reads and <c>dmc</c> calls came before it in the log.</param>
    internal readonly record struct Reply(string Text, int Part, int LoadsBefore);

    /// <summary>One Read call, or one Bash or PowerShell call of <c>dmc</c>, which can print campaign files too.</summary>
    /// <param name="Path">The <c>file_path</c> as given, or the <c>dmc</c> command.</param>
    /// <param name="Range">The lines it asked for, in words, or "a dmc command".</param>
    /// <param name="Turn">The turn's index, -1 before the first player message.</param>
    /// <param name="Part">How many compactions came before it.</param>
    internal readonly record struct FileRead(string Path, string Range, int Turn, int Part);

    /// <summary>The player's turns, in order.</summary>
    public List<Turn> Turns { get; } = [];

    /// <summary>Every Read call and <c>dmc</c> call, in order.</summary>
    public List<FileRead> Reads { get; } = [];

    /// <summary>The last model an API call names, or null.</summary>
    public string? Model { get; private set; }

    /// <summary>The last effort an assistant record names, or null.</summary>
    public string? Effort { get; private set; }

    /// <summary>The last Claude Code version a record names (its <c>version</c> field), or null.</summary>
    public string? ClaudeCodeVersion { get; private set; }

    /// <summary>Reads a log file. The file is opened for shared reading, as Claude Code is still writing it when the hook runs.</summary>
    /// <param name="path">The log.</param>
    public static TraceLog Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file, Io.Utf8Replacing);
        return Parse(reader);
    }

    /// <summary>Reads a log from a reader, line by line.</summary>
    /// <param name="reader">The log.</param>
    public static TraceLog Parse(TextReader reader)
    {
        var log = new TraceLog();
        int part = 0;
        bool afterPlayer = false;
        var pendingHooks = new List<string>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                continue;
            }
            using (doc)
            {
                var rec = doc.RootElement;
                if (rec.ValueKind != JsonValueKind.Object || (rec.TryGetProperty("isSidechain", out var side) && side.ValueKind == JsonValueKind.True))
                    continue;
                if (Text(rec, "version") is { Length: > 0 } version)
                    log.ClaudeCodeVersion = version;
                switch (Text(rec, "type"))
                {
                    case "system" when Text(rec, "subtype") == "compact_boundary":
                        part++;
                        break;
                    case "attachment":
                        if (rec.TryGetProperty("attachment", out var attachment) && attachment.ValueKind == JsonValueKind.Object
                            && Text(attachment, "hookEvent") == "UserPromptSubmit" && Text(attachment, "content") is { Length: > 0 } content)
                        {
                            if (afterPlayer && log.Turns.Count > 0)
                                log.Turns[^1].Hooks.Add(content);
                            else
                                pendingHooks.Add(content);
                        }
                        break;
                    case "assistant":
                        afterPlayer = false;
                        log.Assistant(rec, part);
                        break;
                    case "user":
                        if (log.User(rec, part, pendingHooks))
                        {
                            afterPlayer = true;
                            pendingHooks.Clear();
                        }
                        break;
                }
            }
        }
        return log;
    }

    /// <summary>An assistant record: its model, effort and context size, its text, and its tool calls.</summary>
    /// <param name="rec">The record.</param>
    /// <param name="part">How many compactions came before it.</param>
    void Assistant(JsonElement rec, int part)
    {
        if (Text(rec, "effort") is { Length: > 0 } effort)
            Effort = effort;
        if (!rec.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object)
            return;
        if (Text(msg, "model") is { Length: > 0 } model && !model.StartsWith('<'))
            Model = model;
        var turn = Turns.Count > 0 ? Turns[^1] : null;
        if (turn is not null && turn.Context is null && msg.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            turn.Context = Number(usage, "input_tokens") + Number(usage, "cache_read_input_tokens") + Number(usage, "cache_creation_input_tokens");
        if (!msg.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            return;
        foreach (var block in content.EnumerateArray())
        {
            if (block.ValueKind != JsonValueKind.Object)
                continue;
            string? type = Text(block, "type");
            if (type == "text" && Text(block, "text") is { Length: > 0 } text)
                turn?.Replies.Add(new Reply(text, part, Reads.Count));
            else if (type == "tool_use")
            {
                string name = Text(block, "name") ?? "?";
                var input = block.TryGetProperty("input", out var i) && i.ValueKind == JsonValueKind.Object ? i : default;
                string? path = input.ValueKind == JsonValueKind.Object ? Text(input, "file_path") : null;
                string? command = input.ValueKind == JsonValueKind.Object ? Text(input, "command") : null;
                string call = path is null ? name : $"{name} {path}";
                if (name is "Bash" or "PowerShell" && command is not null && command.TrimStart().StartsWith("dmc ", StringComparison.Ordinal))
                {
                    string one = command.Trim().Split('\n')[0];
                    Reads.Add(new FileRead(one, "a dmc command", Turns.Count - 1, part));
                    call = $"{name} {one}";
                }
                if (name == "Read" && path is not null)
                {
                    string range = Range(input);
                    Reads.Add(new FileRead(path, range, Turns.Count - 1, part));
                    call += $" ({range})";
                }
                turn?.Calls.Add(call);
            }
        }
    }

    /// <summary>A user record: a typed player message starts a turn. Tool results and injected text do not.</summary>
    /// <param name="rec">The record.</param>
    /// <param name="part">How many compactions came before it.</param>
    /// <param name="pendingHooks">Hook output recorded before the message, which belongs to it.</param>
    /// <returns>True when the record started a turn.</returns>
    bool User(JsonElement rec, int part, List<string> pendingHooks)
    {
        if (rec.TryGetProperty("isMeta", out var meta) && meta.ValueKind == JsonValueKind.True
            || rec.TryGetProperty("isCompactSummary", out var summary) && summary.ValueKind == JsonValueKind.True
            || !rec.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object
            || !msg.TryGetProperty("content", out var content))
            return false;
        string? text = content.ValueKind switch
        {
            JsonValueKind.String => content.GetString(),
            JsonValueKind.Array => content.EnumerateArray()
                .Where(b => b.ValueKind == JsonValueKind.Object && Text(b, "type") == "text")
                .Select(b => Text(b, "text")).FirstOrDefault(t => t is not null),
            _ => null,
        };
        if (string.IsNullOrEmpty(text) || !FeedbackTrace.IsPlayer(text))
            return false;
        string stamp = Text(rec, "timestamp") ?? "";
        var turn = new Turn { Time = stamp.Length >= 16 ? stamp[11..16] : "?", Player = text, Part = part, LoadsBefore = Reads.Count };
        turn.Hooks.AddRange(pendingHooks);
        Turns.Add(turn);
        return true;
    }

    /// <summary>The lines a Read asked for, in words: its <c>offset</c> (the first line) and <c>limit</c> (how many).</summary>
    /// <param name="input">The call's <c>input</c>.</param>
    static string Range(JsonElement input)
    {
        long? offset = Whole(input, "offset"), limit = Whole(input, "limit");
        return (offset, limit) switch
        {
            (null, null) => "whole file",
            ({ } o, null) => $"from line {o.ToString(CultureInfo.InvariantCulture)}",
            (null, { } l) => $"lines 1 to {l.ToString(CultureInfo.InvariantCulture)}",
            ({ } o, { } l) => $"lines {o.ToString(CultureInfo.InvariantCulture)} to {(o + l - 1).ToString(CultureInfo.InvariantCulture)}",
        };
    }

    /// <summary>A whole-number field, or null when it is missing or not a whole number.</summary>
    /// <param name="obj">The object.</param>
    /// <param name="name">The field.</param>
    static long? Whole(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long n) ? n : null;

    /// <summary>A number field, 0 when it is missing or not a number.</summary>
    /// <param name="obj">The object.</param>
    /// <param name="name">The field.</param>
    static double Number(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double d) && double.IsFinite(d) ? d : 0;

    /// <summary>A string field, or null when it is missing or not a string.</summary>
    /// <param name="obj">The object.</param>
    /// <param name="name">The field.</param>
    static string? Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
