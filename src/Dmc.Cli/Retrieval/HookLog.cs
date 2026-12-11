using System.Text.Json;

namespace Dmc.Retrieval;

/// <summary>
/// What the prompt hook printed in a session's current part, read from its log: each part that prints once per scene,
/// person or place reads its own headers here to know what is already in DMC's context (<see cref="CanonReminder"/>,
/// <see cref="RowsReminder"/>, <see cref="PlaceReminder"/>).
/// </summary>
internal static class HookLog
{
    /// <summary>
    /// Every line the <c>UserPromptSubmit</c> hook added to the log after its latest compaction boundary, in order, with
    /// any carriage return removed. A missing or unreadable log has none. Only the log lines that could be a boundary or
    /// hold the hook's output are parsed.
    /// </summary>
    /// <param name="log">The session's log, a JSON-lines file.</param>
    internal static List<string> LinesSinceCompaction(string log)
    {
        var lines = new List<string>();
        if (!File.Exists(log))
            return lines;
        foreach (string line in File.ReadLines(log))
        {
            bool boundary = line.Contains("compact_boundary", StringComparison.Ordinal);
            if (!boundary && !line.Contains("UserPromptSubmit", StringComparison.Ordinal))
                continue;
            JsonDocument record;
            try
            {
                record = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                continue;
            }
            using (record)
            {
                var root = record.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    continue;
                if (boundary && String(root, "type") == "system" && String(root, "subtype") == "compact_boundary")
                {
                    lines.Clear();
                    continue;
                }
                if (String(root, "type") != "attachment" || !root.TryGetProperty("attachment", out var attachment)
                    || attachment.ValueKind != JsonValueKind.Object || String(attachment, "hookEvent") != "UserPromptSubmit")
                    continue;
                lines.AddRange((String(attachment, "content") ?? "").Split('\n').Select(l => l.TrimEnd('\r')));
            }
        }
        return lines;
    }

    /// <summary>A string property of a JSON object, or null.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property's name.</param>
    static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
