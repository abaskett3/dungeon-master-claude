using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.Campaign;
using Dmc.Size;

namespace Dmc.States;

/// <summary>
/// The game-state migration's draft (spec 050 T016, FR-009): one entry for each line of <c>game-state.md</c> that holds
/// content, with what a program can tell of it (a fact, a list entry, the Present line or the tracker; its section,
/// person and list; its one scene mark), written beside the migration's backup
/// (<see cref="BackupFolder.StateDraftSuffix"/>), never in the campaign. The model completes it: the places from the
/// Present line, the orders from Plan and standing orders and Pending, a source for each entry with none.
/// </summary>
internal static partial class StateDraft
{
    /// <summary>What a draft entry is.</summary>
    internal static class Kind
    {
        /// <summary>A labelled line: a fact.</summary>
        public const string Fact = "fact";

        /// <summary>A bullet with no label: a list entry.</summary>
        public const string List = "list";

        /// <summary>The scene's Present line: the places, which the model splits.</summary>
        public const string Present = "present";

        /// <summary>A line of a running fight's tracker.</summary>
        public const string Combat = "combat";
    }

    /// <summary>One line of <c>game-state.md</c> as the draft gives it.</summary>
    /// <param name="Kind">What it is (<see cref="Kind"/>).</param>
    /// <param name="Line">The line: <c>game-state.md:14</c>.</param>
    /// <param name="Section">The <c>## </c> heading it is under; null for the opening fields.</param>
    /// <param name="Person">The Party status block it is in; null for none.</param>
    /// <param name="Key">A fact's label, or a list entry's list.</param>
    /// <param name="Text">The value, or the line's text.</param>
    /// <param name="Source">The line's one scene mark; null when it has none or several.</param>
    internal sealed record Entry(string Kind, string Line, string? Section, string? Person, string? Key, string Text, string? Source);

    /// <summary>A labelled bullet: the bold label, an optional bracketed hint (a template's, or a source: <c>**Location** (s5.2):</c>), a colon, the value.</summary>
    [GeneratedRegex(@"^\s*[-*]\s+\*\*(?<label>[^*]+?)\*\*\s*(?:\((?<hint>[^)]*)\))?\s*:\s*(?<value>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Labelled();

    /// <summary>A bullet with no label: its text.</summary>
    [GeneratedRegex(@"^\s*[-*]\s+(?<value>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Bullet();

    /// <summary>A scene mark: <c>s40</c> or <c>s40.2</c>, as a whole word.</summary>
    [GeneratedRegex(@"(?<![\w.])s\d+(?:\.\d+)?\b", RegexOptions.CultureInvariant)]
    private static partial Regex SceneMark();

    /// <summary>The draft's path for a campaign: beside the backup the migration made (the marked one, else the latest).</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <exception cref="DmcException">The campaign has no backup.</exception>
    public static string PathFor(string campaignFolder, string campaign) =>
        BackupFolder.Companion(BackupFolder.Resolve(campaignFolder, campaign, null), BackupFolder.StateDraftSuffix);

    /// <summary>The entries of a campaign's <c>game-state.md</c>, in line order; none when it has none.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<Entry> FromMarkdown(string campaignFolder)
    {
        var entries = new List<Entry>();
        string path = Path.Combine(campaignFolder, StateFile.MarkdownName);
        if (!File.Exists(path))
            return entries;
        var lines = Measurement.ReadLines(path);
        string? section = null, block = null;
        bool inComment = false;
        for (int i = 0; i < lines.Count; i++)
        {
            string text = lines[i].Text.TrimEnd('\r', '\n');
            if (inComment)
            {
                int end = text.IndexOf("-->", StringComparison.Ordinal);
                if (end < 0)
                    continue;
                inComment = false;
                text = text[(end + 3)..];
            }
            text = InlineComment().Replace(text, "");
            int open = text.IndexOf("<!--", StringComparison.Ordinal);
            if (open >= 0)
            {
                inComment = true;
                text = text[..open];
            }
            if (text.Trim().Length == 0 || text.StartsWith("# ", StringComparison.Ordinal))
                continue;
            if (text.StartsWith("## ", StringComparison.Ordinal))
            {
                section = text[3..].Trim();
                block = null;
                continue;
            }
            if (text.StartsWith("### ", StringComparison.Ordinal))
            {
                block = text[4..].Trim();
                continue;
            }
            string where = $"{StateFile.MarkdownName}:{i + 1}";
            string trimmed = text.Trim();
            if (trimmed is "- none" or "No fight in progress." || trimmed.StartsWith('|') && section == "Combat tracker" && trimmed.Contains("---", StringComparison.Ordinal))
                continue;
            string? person = section == GameStateRecord.Party && block is not null && block != StatePrint.NotCompanions ? block : null;
            if (section == "Combat tracker")
            {
                entries.Add(new Entry(Kind.Combat, where, section, null, null, trimmed, Mark(trimmed)));
                continue;
            }
            if (Labelled().Match(text) is { Success: true } labelled)
            {
                string label = labelled.Groups["label"].Value.Trim();
                string value = labelled.Groups["value"].Value.Trim();
                string kind = section == GameStateRecord.Scene && label == "Present" ? Kind.Present : Kind.Fact;
                // A source written after the label (the live run of 2026-11-30 found play writing them there) counts first.
                string? source = Mark(labelled.Groups["hint"].Value) ?? Mark(value);
                entries.Add(new Entry(kind, where, section, person, label, value, source));
                continue;
            }
            string body = Bullet().Match(text) is { Success: true } bullet ? bullet.Groups["value"].Value.Trim() : trimmed;
            string? list = block is not null && person is null ? block : section;
            entries.Add(new Entry(Kind.List, where, section, person, list, body, Mark(body)));
        }
        return entries;
    }

    /// <summary>A comment within one line.</summary>
    [GeneratedRegex(@"<!--.*?-->", RegexOptions.CultureInvariant)]
    private static partial Regex InlineComment();

    /// <summary>
    /// A text's scene mark, the latest by session and then scene when it cites several (both live runs of 2026-11-30
    /// ruled a line citing several scenes to its latest), or null when it has none.
    /// </summary>
    /// <param name="text">The text.</param>
    static string? Mark(string text) =>
        SceneMark().Matches(text).Select(m => m.Value)
            .OrderByDescending(Order).ThenByDescending(m => m.Length).FirstOrDefault();

    /// <summary>A scene mark's session and scene numbers, for <see cref="Mark"/>'s order; a mark with no scene (<c>s6</c>) sorts first in its session.</summary>
    /// <param name="mark">The mark, <c>s6</c> or <c>s6.2</c>.</param>
    static (long Session, long Scene) Order(string mark)
    {
        string[] parts = mark[1..].Split('.');
        return (long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
            parts.Length > 1 ? long.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : -1);
    }

    /// <summary>Writes the draft; refuses when it exists, so the model's work on it is never overwritten.</summary>
    /// <param name="path">The draft's path.</param>
    /// <param name="entries">The entries.</param>
    /// <exception cref="DmcException">The draft exists.</exception>
    public static void Write(string path, IReadOnlyList<Entry> entries)
    {
        if (File.Exists(path))
            throw new DmcException($"{Path.GetFileName(path)} exists: work on it with Edit");
        using var stream = File.Create(path);
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        writer.WriteStartObject();
        writer.WriteStartArray("entries");
        foreach (var e in entries)
        {
            writer.WriteStartObject();
            writer.WriteString("kind", e.Kind);
            writer.WriteString("line", e.Line);
            Optional(writer, "section", e.Section);
            Optional(writer, "person", e.Person);
            Optional(writer, "key", e.Key);
            writer.WriteString("text", e.Text);
            Optional(writer, "source", e.Source);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>Writes a string property when it has a value.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="key">The property's name.</param>
    /// <param name="value">Its value, or null to write nothing.</param>
    static void Optional(Utf8JsonWriter writer, string key, string? value)
    {
        if (value is not null)
            writer.WriteString(key, value);
    }
}
