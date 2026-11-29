using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.Labels;

/// <summary>
/// What the player has met (spec 039 FR-004, research R3): the texts a label is looked for in. A label is met when one
/// of them holds it as a whole word, ignoring case:
/// <list type="number">
/// <item>a row whose speaker is a PC, and the PCs' own records and sheets (<see cref="LabelSet.PcTexts"/>);</item>
/// <item>the player's typed messages in this play session's log;</item>
/// <item>quoted speech in DMC's replies in this play session's log;</item>
/// <item>quoted speech in the session logs of the campaign and of the campaigns it continues.</item>
/// </list>
/// Narration outside quotes is not one: naming someone in narration before the PC learns the name is the same slip.
/// </summary>
internal sealed partial class MetWords
{
    /// <summary>Speech in straight or curly double quotes, on one line.</summary>
    [GeneratedRegex("\"([^\"\\n]{1,600})\"|“([^”\\n]{1,600})”", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();

    /// <summary>A session log's date line: <c>- **Played on**: 2026-11-26</c>.</summary>
    [GeneratedRegex(@"^\s*-\s*\*\*Played on\*\*:\s*(\d{4}-\d{2}-\d{2})", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex PlayedOn();

    /// <summary>The texts.</summary>
    readonly List<string> _texts;

    /// <summary>Met words from their texts.</summary>
    /// <param name="texts">The texts a label is looked for in.</param>
    internal MetWords(IEnumerable<string> texts) => _texts = texts.Where(t => t.Length > 0).ToList();

    /// <summary>
    /// Whether the player has met a label: one of the texts holds it as a whole word, with its capital when the label
    /// matches only so (<see cref="Label.CaseSensitive"/>: "the brook" does not meet "Brook"), else in any case.
    /// </summary>
    /// <param name="label">The label.</param>
    public bool Has(Label label)
    {
        var options = RegexOptions.CultureInvariant | (label.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
        var pattern = new Regex($@"(?<![\w'’-]){Regex.Escape(label.Word)}(?!\w|-\w)", options);
        return _texts.Any(t => pattern.IsMatch(t));
    }

    /// <summary>
    /// The texts of the campaign's files that the four sources use, read once: the PCs' words, names and files (source 1)
    /// and each session log's quoted speech with the day it was played (source 4).
    /// </summary>
    /// <param name="Pc">The texts of source 1.</param>
    /// <param name="Logs">Each session log's quoted speech, with its "Played on" day, or null when it gives none.</param>
    internal sealed record CampaignTexts(IReadOnlyList<string> Pc, IReadOnlyList<(DateOnly? Played, string Quoted)> Logs);

    /// <summary>Reads the campaign's texts for <see cref="Build"/> (sources 1 and 4).</summary>
    /// <param name="labels">The campaign's labels, with its PCs, their words and its folders.</param>
    public static CampaignTexts Read(LabelSet labels)
    {
        var pc = new List<string> { string.Join("\n", labels.PcWords), string.Join("\n", labels.Pcs) };
        pc.AddRange(labels.PcTexts);
        var logs = new List<(DateOnly?, string)>();
        foreach (string folder in labels.Folders)
            logs.AddRange(SessionLogs(folder).Select(text => (Played(text), QuotedIn(text))));
        return new CampaignTexts(pc, logs);
    }

    /// <summary>What the player has met, from the four sources.</summary>
    /// <param name="campaign">The campaign's texts (<see cref="Read"/>).</param>
    /// <param name="playerMessages">The player's typed messages in this play session.</param>
    /// <param name="replies">DMC's reply texts in this play session.</param>
    /// <param name="playedBefore">For the backtest, only session logs played before this day count, and those that give no day; null for all.</param>
    public static MetWords Build(CampaignTexts campaign, IEnumerable<string> playerMessages, IEnumerable<string> replies, DateOnly? playedBefore = null)
    {
        var texts = new List<string>(campaign.Pc);
        texts.AddRange(playerMessages);
        texts.AddRange(replies.Select(QuotedIn));
        texts.AddRange(campaign.Logs.Where(l => playedBefore is not { } day || l.Played is not { } played || played < day).Select(l => l.Quoted));
        return new MetWords(texts);
    }

    /// <summary>The quoted speech of a text, one quotation a line.</summary>
    /// <param name="text">The text.</param>
    internal static string QuotedIn(string text) =>
        string.Join("\n", Quoted().Matches(text).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value));

    /// <summary>The texts of a campaign folder's session logs, in file order.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    static IEnumerable<string> SessionLogs(string campaignFolder)
    {
        string sessions = Path.Combine(campaignFolder, "story", "sessions");
        if (!Directory.Exists(sessions))
            yield break;
        foreach (string path in Directory.EnumerateFiles(sessions, "*.md").Order(StringComparer.Ordinal))
            yield return File.ReadAllText(path);
    }

    /// <summary>The day a session log says it was played, or null when it says none.</summary>
    /// <param name="text">The log's text.</param>
    internal static DateOnly? Played(string text) =>
        PlayedOn().Match(text) is { Success: true } m && DateOnly.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;

    /// <summary>DMC's reply texts in a session's log: the text blocks of every assistant record that is not a subagent's.</summary>
    /// <param name="log">The log, a JSON-lines file.</param>
    internal static IEnumerable<string> Replies(string log)
    {
        foreach (string line in File.ReadLines(log))
        {
            if (!line.Contains("\"type\":\"assistant\"", StringComparison.Ordinal))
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
                if (record.RootElement.TryGetProperty("isSidechain", out var side) && side.ValueKind == JsonValueKind.True)
                    continue;
                if (!record.RootElement.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var block in content.EnumerateArray())
                    if (block.ValueKind == JsonValueKind.Object && RecordFiles.String(block, "type") == "text" && RecordFiles.String(block, "text") is { Length: > 0 } text)
                        yield return text;
            }
        }
    }
}
