using System.Globalization;
using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// <c>dmc campaign check [NAME]</c> (plan 063, issue #358): whether a campaign's story is moving, counted from its session
/// logs alone, with no model call. For each of the last <see cref="Shown"/> logs it counts the scenes and the <c>Beat:</c>,
/// <c>Encounter:</c> and <c>Slip:</c> lines outside comments, then gives one verdict, steady or drifting. Drifting means no
/// beat moved in the last <see cref="Window"/> sessions, or slips of at least 1 a session there and at least twice the
/// earlier average. Encounters are reported but are never a reason: the story leads, not a fight count. It prints no
/// plan content, so the player may see every line.
/// </summary>
internal static partial class CampaignCheck
{
    /// <summary>How many of the latest logs the report lists.</summary>
    internal const int Shown = 6;

    /// <summary>How many of the latest logs the verdict judges.</summary>
    internal const int Window = 3;

    /// <summary>The start of every line.</summary>
    internal const string Prefix = "check: ";

    /// <summary>A session log's file name: <c>session-012.md</c>.</summary>
    [GeneratedRegex(@"^session-(\d+)\.md$")]
    private static partial Regex LogName();

    /// <summary>A real scene heading, as the resume finds them: <c>### Scene 3: ...</c>.</summary>
    [GeneratedRegex(@"^### Scene [0-9]+:")]
    private static partial Regex SceneHeading();

    /// <summary>A Beat, Encounter or Slip line: a list item, its label maybe in backticks.</summary>
    [GeneratedRegex(@"^\s*-\s*`?(Beat|Encounter|Slip):")]
    private static partial Regex Marked();

    /// <summary>What one session log holds.</summary>
    /// <param name="Number">The session's number.</param>
    /// <param name="Scenes">Its scene headings.</param>
    /// <param name="Beats">Its Beat lines.</param>
    /// <param name="Encounters">Its Encounter lines.</param>
    /// <param name="Slips">Its Slip lines.</param>
    /// <param name="Tracked">Whether it was made from a template that asks for Beat lines; an older log is not judged on beats.</param>
    internal sealed record Log(int Number, int Scenes, int Beats, int Encounters, int Slips, bool Tracked);

    /// <summary>The session logs of a campaign, oldest first.</summary>
    /// <param name="campaignFolder">The campaign's folder.</param>
    /// <exception cref="DmcException">A log cannot be read.</exception>
    internal static List<Log> Logs(string campaignFolder)
    {
        string sessions = Path.Combine(campaignFolder, "story", "sessions");
        if (!Directory.Exists(sessions))
            return [];
        var logs = new List<Log>();
        foreach (string path in Directory.GetFiles(sessions))
        {
            var name = LogName().Match(Path.GetFileName(path));
            if (!name.Success)
                continue;
            var lines = Measurement.ReadLines(path);
            bool tracked = lines.Any(l => l.Text.Contains("Beat:", StringComparison.Ordinal));
            int scenes = 0, beats = 0, encounters = 0, slips = 0;
            foreach (string text in ReadSet.OutsideComments(lines))
            {
                if (SceneHeading().IsMatch(text))
                    scenes++;
                var marked = Marked().Match(text);
                if (!marked.Success)
                    continue;
                switch (marked.Groups[1].Value)
                {
                    case "Beat": beats++; break;
                    case "Encounter": encounters++; break;
                    default: slips++; break;
                }
            }
            logs.Add(new Log(int.Parse(name.Groups[1].ValueSpan, CultureInfo.InvariantCulture), scenes, beats, encounters, slips, tracked));
        }
        return [.. logs.OrderBy(l => l.Number)];
    }

    /// <summary>The report's lines: one per shown log, the sessions since the last beat and encounter, the slips, the verdict.</summary>
    /// <param name="campaign">The campaign's folder name, for the first line.</param>
    /// <param name="logs">Its logs, oldest first.</param>
    internal static List<string> Report(string campaign, IReadOnlyList<Log> logs)
    {
        if (logs.Count == 0)
            return [$"{Prefix}{campaign}: no session logs yet", $"{Prefix}steady"];
        var shown = logs.Skip(Math.Max(0, logs.Count - Shown)).ToList();
        var lines = new List<string> { $"{Prefix}{campaign}, sessions {shown[0].Number} to {shown[^1].Number}" };
        foreach (var log in shown)
            lines.Add(log.Tracked
                ? $"s{log.Number}: {log.Scenes} scenes, {log.Beats} beats, {log.Encounters} encounters, {log.Slips} slips"
                : $"s{log.Number}: {log.Scenes} scenes, {log.Slips} slips (no Beat lines yet)");

        var tracked = logs.Where(l => l.Tracked).ToList();
        if (tracked.Count > 0)
            lines.Add($"since the last beat: {Since(tracked, l => l.Beats)}; since the last encounter: {Since(tracked, l => l.Encounters)}");

        var window = logs.Skip(Math.Max(0, logs.Count - Window)).ToList();
        var earlier = logs.Take(logs.Count - window.Count).ToList();
        double recent = window.Average(l => l.Slips);
        double before = earlier.Count > 0 ? earlier.Average(l => l.Slips) : 0;
        string slips = string.Create(CultureInfo.InvariantCulture, $"slips: {recent:0.0} a session in the last {window.Count}");
        if (earlier.Count > 0)
            slips += string.Create(CultureInfo.InvariantCulture, $", {before:0.0} before");
        lines.Add(slips);

        var reasons = new List<string>();
        if (window.Count == Window && window.All(l => l.Tracked) && window.All(l => l.Beats == 0))
            reasons.Add($"no beat moved in {Window} sessions");
        if (earlier.Count > 0 && recent >= 1 && recent >= 2 * before)
            reasons.Add("slips up");
        lines.Add(reasons.Count == 0 ? $"{Prefix}steady" : $"{Prefix}drifting ({string.Join("; ", reasons)})");
        return lines;
    }

    /// <summary>How many sessions since the latest one with a count above zero, as words; "none yet" when none has one.</summary>
    /// <param name="logs">The tracked logs, oldest first.</param>
    /// <param name="count">The count to look at.</param>
    static string Since(IReadOnlyList<Log> logs, Func<Log, int> count)
    {
        for (int i = logs.Count - 1; i >= 0; i--)
            if (count(logs[i]) > 0)
                return (logs.Count - 1 - i) switch { 0 => "0 sessions", 1 => "1 session", var n => $"{n} sessions" };
        return "none yet";
    }
}
