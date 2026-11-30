using System.Globalization;

namespace Dmc.SlipTest;

/// <summary>
/// Calls that failed (spec 045): a run or base session whose Claude Code call errored, printed no result, or reported an
/// error result (an API error, a usage limit). Each one is a row of the work folder's <c>failures.tsv</c>, with its
/// output kept beside the run's files, so a failure is never dropped silently; the call is not a row of
/// <c>runs.tsv</c>, so the next <c>run</c> repeats it, and <c>export</c> refuses a <c>runs.tsv</c> row whose output reports an
/// error, so a failed call is never scored.
/// </summary>
internal static class Failures
{
    /// <summary>The header of <c>failures.tsv</c>.</summary>
    public const string Header = "time\tpoint\tarm\trun\tcost_usd\terror";

    /// <summary>The longest error text a row keeps.</summary>
    const int MaxError = 200;

    /// <summary>The work folder's <c>failures.tsv</c>.</summary>
    /// <param name="work">The work folder.</param>
    public static string FilePath(string work) => Path.Combine(work, "failures.tsv");

    /// <summary>
    /// Records a failed call: one row of <c>failures.tsv</c>, its whole output, when it printed any, as
    /// <c>&lt;stem&gt;.failed-&lt;n&gt;.json</c>, and what a run changed in the copy's campaign files before it failed, as
    /// <c>&lt;stem&gt;.failed-&lt;n&gt;.diff</c> (spec 047), so a partial run's changes are never taken for the next run's.
    /// n counts from 1 and is the first that neither file has, so a repeated failure keeps every output and its diff
    /// shares its number.
    /// </summary>
    /// <param name="work">The work folder.</param>
    /// <param name="stem">The call's files without extension: <c>runs/&lt;arm&gt;/&lt;point&gt;-&lt;n&gt;</c>, or <c>base/&lt;arm&gt;</c>.</param>
    /// <param name="point">The point id, or <c>base</c>.</param>
    /// <param name="arm">The arm's name.</param>
    /// <param name="run">The run number; 0 for a base session.</param>
    /// <param name="cost">What Claude Code says the call cost, or null when it is unknown (no result was read); the cell is then empty.</param>
    /// <param name="error">What went wrong: Claude Code's error text or the runner's.</param>
    /// <param name="raw">Claude Code's whole output, or null when it printed none the runner read.</param>
    /// <param name="now">The time to record.</param>
    /// <param name="diff">What the run changed (<see cref="RunChanges.Diff"/>, empty for nothing), or null when it is not recorded (a base session).</param>
    public static void Record(string work, string stem, string point, string arm, int run, double? cost, string error, string? raw, DateTimeOffset now, string? diff = null)
    {
        string path = FilePath(work);
        if (!File.Exists(path))
            File.WriteAllText(path, Header + "\n");
        File.AppendAllText(path, string.Join('\t', now.ToString("O", CultureInfo.InvariantCulture), point, arm,
            run.ToString(CultureInfo.InvariantCulture), cost?.ToString("0.######", CultureInfo.InvariantCulture) ?? "", OneLine(error)) + "\n");
        if (string.IsNullOrEmpty(raw) && diff is null)
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(stem)!);
        int n = 1;
        while (File.Exists($"{stem}.failed-{n}.json") || File.Exists($"{stem}.failed-{n}.diff"))
            n++;
        if (!string.IsNullOrEmpty(raw))
            File.WriteAllText($"{stem}.failed-{n}.json", raw);
        if (diff is not null)
            File.WriteAllText($"{stem}.failed-{n}.diff", diff);
    }

    /// <summary>The number of failed calls and their known cost, from <c>failures.tsv</c>; none when it does not exist.</summary>
    /// <param name="work">The work folder.</param>
    public static (int Count, double Cost) Totals(string work)
    {
        string path = FilePath(work);
        if (!File.Exists(path))
            return (0, 0);
        var rows = File.ReadLines(path).Skip(1).Where(l => l.Trim().Length > 0).Select(l => l.Split('\t')).ToList();
        return (rows.Count, rows.Sum(r => r.Length > 4 && double.TryParse(r[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double c) ? c : 0));
    }

    /// <summary>
    /// What error a run's saved output reports, or null when it reports none: an error result, or output that is not
    /// Claude Code's JSON result.
    /// </summary>
    /// <param name="json">The run's <c>.json</c> file's text.</param>
    public static string? ErrorIn(string json)
    {
        try
        {
            var result = ClaudeRunner.Parse(json);
            return result.IsError ? result.Error ?? "an error result" : null;
        }
        catch (SlipTestException e)
        {
            return e.Message;
        }
    }

    /// <summary>A text as one line of a row: tabs and line ends as spaces, and no longer than <see cref="MaxError"/>.</summary>
    /// <param name="text">The text.</param>
    static string OneLine(string text)
    {
        string line = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        return line.Length > MaxError ? line[..MaxError] : line;
    }
}
