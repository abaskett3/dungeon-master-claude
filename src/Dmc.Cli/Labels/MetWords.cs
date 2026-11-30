using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.Labels;

/// <summary>
/// What the player has seen (spec 039 FR-004, as spec 046 FR-001 to FR-003 changed it): the texts a label is looked
/// for in. A label is seen when one of them holds it as a whole word, ignoring case, or holds it without its leading
/// titles (<see cref="Label.Bare"/>):
/// <list type="number">
/// <item>a row whose speaker is a PC, and the PCs' own records and sheets (<see cref="LabelSet.PcTexts"/>);</item>
/// <item>the player's typed messages in this play session's log;</item>
/// <item>DMC's replies in this play session's log, narration included;</item>
/// <item>the session logs of the campaign and of the campaigns it continues, in full.</item>
/// </list>
/// Spec 039 counted only quoted speech in 3 and 4. Narration is on the player's screen too, so a later edit that repeats
/// a name from it shows the player nothing new (spec 046 § Background).
/// </summary>
internal sealed partial class MetWords
{
    /// <summary>A session log's date line: <c>- **Played on**: 2026-11-26</c>.</summary>
    [GeneratedRegex(@"^\s*-\s*\*\*Played on\*\*:\s*(\d{4}-\d{2}-\d{2})", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex PlayedOn();

    /// <summary>The texts.</summary>
    readonly List<string> _texts;

    /// <summary>Met words from their texts.</summary>
    /// <param name="texts">The texts a label is looked for in.</param>
    internal MetWords(IEnumerable<string> texts) => _texts = texts.Where(t => t.Length > 0).ToList();

    /// <summary>
    /// Whether the player has seen a label: one of the texts holds it, or its <see cref="Label.Bare"/> name, as a whole
    /// word, with its capital when the label matches only so (<see cref="Label.CaseSensitive"/>: "the brook" does not
    /// meet "Brook"), else in any case. A bare name is matched with its capital when it is one word.
    /// </summary>
    /// <param name="label">The label.</param>
    public bool Has(Label label) =>
        Holds(label.Word, label.CaseSensitive) || (label.Bare is { } bare && Holds(bare, !bare.Contains(' ')));

    /// <summary>Whether one of the texts holds a word as a whole word.</summary>
    /// <param name="word">The word, of one or more words.</param>
    /// <param name="caseSensitive">True to match only with its capital.</param>
    bool Holds(string word, bool caseSensitive)
    {
        var options = RegexOptions.CultureInvariant | (caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
        var pattern = new Regex($@"(?<![\w'’-]){Regex.Escape(word)}(?!\w|-\w)", options);
        return _texts.Any(t => pattern.IsMatch(t));
    }

    /// <summary>
    /// The texts of the campaign's files that the four sources use, read once: the PCs' words, names and files (source 1)
    /// and each session log's text with the day it was played (source 4).
    /// </summary>
    /// <param name="Pc">The texts of source 1.</param>
    /// <param name="Logs">Each session log's text, with its "Played on" day, or null when it gives none.</param>
    internal sealed record CampaignTexts(IReadOnlyList<string> Pc, IReadOnlyList<(DateOnly? Played, string Text)> Logs);

    /// <summary>Reads the campaign's texts for <see cref="Build"/> (sources 1 and 4).</summary>
    /// <param name="labels">The campaign's labels, with its PCs, their words and its folders.</param>
    public static CampaignTexts Read(LabelSet labels)
    {
        var pc = new List<string> { string.Join("\n", labels.PcWords), string.Join("\n", labels.Pcs) };
        pc.AddRange(labels.PcTexts);
        var logs = new List<(DateOnly?, string)>();
        foreach (string folder in labels.Folders)
            logs.AddRange(SessionLogs(folder).Select(text => (Played(text), text)));
        return new CampaignTexts(pc, logs);
    }

    /// <summary>What the player has seen, from the four sources.</summary>
    /// <param name="campaign">The campaign's texts (<see cref="Read"/>).</param>
    /// <param name="playerMessages">The player's typed messages in this play session, before the edit.</param>
    /// <param name="replies">DMC's reply texts in this play session, before the edit, in full.</param>
    /// <param name="playedBefore">
    /// For the backtest, only session logs played before this day count, and those that give no day; null for all. The
    /// backtest passes the day the play session started, so today's copy of the log being written does not count (spec
    /// 046 FR-002).
    /// </param>
    public static MetWords Build(CampaignTexts campaign, IEnumerable<string> playerMessages, IEnumerable<string> replies, DateOnly? playedBefore = null)
    {
        var texts = new List<string>(campaign.Pc);
        texts.AddRange(playerMessages);
        texts.AddRange(replies);
        texts.AddRange(campaign.Logs.Where(l => playedBefore is not { } day || l.Played is not { } played || played < day).Select(l => l.Text));
        return new MetWords(texts);
    }

    /// <summary>
    /// The local day a play session started: the time of the first record of its Claude Code log that has one. The hook
    /// counts a session log only when it was played before that day, as the backtest does, so the log this session is
    /// writing does not meet a name the session itself put there (spec 046 FR-002). Null when the log gives no time.
    /// </summary>
    /// <param name="log">The Claude Code log.</param>
    public static DateOnly? SessionStart(string log)
    {
        foreach (string line in File.ReadLines(log))
        {
            if (!line.Contains("\"timestamp\"", StringComparison.Ordinal))
                continue;
            try
            {
                using var record = JsonDocument.Parse(line);
                if (record.RootElement.TryGetProperty("timestamp", out var stamp) && stamp.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParse(stamp.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                    return DateOnly.FromDateTime(time.LocalDateTime);
            }
            catch (JsonException)
            {
            }
        }
        return null;
    }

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
