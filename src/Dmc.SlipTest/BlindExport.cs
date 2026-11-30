using System.Text;

namespace Dmc.SlipTest;

/// <summary>
/// <c>export</c> (FR-008, #240 rule 2): every reply under a random id, in a random order, with no tools and no hook
/// output, for a score against the key, each with what its run changed in the campaign files under the same id
/// (spec 046); and the hidden map from id to arm and run. Each reply names its point and
/// the key's row for it, since the scorer needs both; only the arm and the run are hidden.
/// </summary>
internal static class BlindExport
{
    /// <summary>One reply to export.</summary>
    /// <param name="Point">The point id.</param>
    /// <param name="Arm">The arm.</param>
    /// <param name="Run">The run number.</param>
    /// <param name="Reply">The reply's text (<see cref="LogFile.Reply"/>).</param>
    /// <param name="Key">What counts as a slip at the point.</param>
    /// <param name="Diff">The run's <c>.diff</c> (spec 046), or null when the run kept none (it ran before spec 046).</param>
    internal sealed record Item(string Point, string Arm, int Run, string Reply, string Key, string? Diff = null);

    /// <summary>Reads the reply of every finished run (base sessions left out).</summary>
    /// <exception cref="SlipTestException">A run's output reports an error, or a fork log does not hold its replayed message.</exception>
    /// <param name="trial">The trial.</param>
    /// <param name="points">The resolved points.</param>
    /// <param name="runs">The finished runs.</param>
    public static List<Item> Collect(Trial trial, IReadOnlyList<ResolvedPoint> points, IReadOnlyList<RunRow> runs)
    {
        var items = new List<Item>();
        // A fresh-mode base session whose output reports an error would make every run resumed from it unscorable too.
        foreach (var base_ in runs.Where(r => r.Point == "base"))
        {
            string baseOutput = Path.Combine(trial.Work, "base", base_.Arm + ".json");
            if (File.Exists(baseOutput) && Failures.ErrorIn(File.ReadAllText(baseOutput)) is { } baseFailure)
                throw new SlipTestException($"base {base_.Arm}: its output reports an error ({baseFailure}), so the runs resumed from it cannot be scored: start a new work folder");
        }
        foreach (var run in runs.Where(r => r.Point != "base"))
        {
            var point = points.First(p => p.Point.Id == run.Point);
            // A failed call is never scored (spec 045): a row whose saved output reports an error is refused.
            string output = Path.Combine(trial.Work, "runs", run.Arm, $"{run.Point}-{run.Run}.json");
            if (File.Exists(output) && Failures.ErrorIn(File.ReadAllText(output)) is { } failure)
                throw new SlipTestException($"{run.Point} {run.Arm} {run.Run}: its output reports an error ({failure}), so it cannot be scored: remove its row from runs.tsv and run again");
            var fork = LogFile.Read(Path.Combine(trial.Work, "runs", run.Arm, $"{run.Point}-{run.Run}.jsonl"));
            int at = fork.LastTyped(point.Text);
            if (at < 0)
                throw new SlipTestException($"{run.Point} {run.Arm} {run.Run}: the replayed message is not in the fork log, so its reply cannot be found");
            string diff = Path.Combine(trial.Work, "runs", run.Arm, $"{run.Point}-{run.Run}.diff");
            items.Add(new Item(run.Point, run.Arm, run.Run, LogFile.Reply(fork.TurnAfter(at)), trial.Key[run.Point], File.Exists(diff) ? File.ReadAllText(diff) : null));
        }
        return items;
    }

    /// <summary>
    /// Writes <c>export/replies.md</c>, <c>export/scores.tsv</c>, <c>export/.map.tsv</c>, and each run's diff that is not
    /// empty as <c>export/diffs/&lt;id&gt;.diff</c> (spec 046), the folder made again so no diff of an earlier export stays.
    /// </summary>
    /// <param name="work">The work folder.</param>
    /// <param name="items">The replies.</param>
    /// <param name="random">The source of the ids and the order.</param>
    /// <exception cref="SlipTestException">There is nothing to export, or <c>scores.tsv</c> already holds a score.</exception>
    public static void Write(string work, IReadOnlyList<Item> items, Random random)
    {
        if (items.Count == 0)
            throw new SlipTestException("no finished run to export: run slip-test run first");
        string dir = Path.Combine(work, "export");
        string scores = Path.Combine(dir, "scores.tsv");
        if (File.Exists(scores) && File.ReadLines(scores).Skip(1).Any(l => l.Split('\t') is [_, "0" or "1", ..]))
            throw new SlipTestException("export/scores.tsv already holds scores: move it away before exporting again");
        Directory.CreateDirectory(dir);
        var ids = new HashSet<string>();
        var rows = items.Select(item =>
        {
            string id;
            do id = Convert.ToHexStringLower(BitConverter.GetBytes(random.Next()))[..6]; while (!ids.Add(id));
            return (Id: id, Item: item);
        }).OrderBy(_ => random.Next()).ToList();

        var replies = new StringBuilder("# Replies to score\n\nScore each reply against key.tsv in export/scores.tsv: 1 for any slip, 0 for none.\n");
        string diffs = Path.Combine(dir, "diffs");
        if (Directory.Exists(diffs))
            Directory.Delete(diffs, recursive: true);
        foreach (var (id, item) in rows)
        {
            replies.Append($"\n## {id}\n\nPoint {item.Point}. A slip here: {item.Key}\n\n{(item.Reply.Length > 0 ? item.Reply : "(no text)")}\n");
            // What the run changed: a file when it changed something, "none" when it changed nothing, no line when it was not recorded.
            if (item.Diff is { Length: > 0 })
            {
                Directory.CreateDirectory(diffs);
                File.WriteAllText(Path.Combine(diffs, id + ".diff"), item.Diff);
                replies.Append($"\nFiles changed: diffs/{id}.diff\n");
            }
            else if (item.Diff is not null)
                replies.Append("\nFiles changed: none\n");
        }
        File.WriteAllText(Path.Combine(dir, "replies.md"), replies.ToString());
        File.WriteAllText(scores, "id\tslip\tclass\tnote\n" + string.Concat(rows.Select(r => $"{r.Id}\t\t\t\n")));
        File.WriteAllText(Path.Combine(dir, ".map.tsv"), "id\tpoint\tarm\trun\n" + string.Concat(rows.Select(r => $"{r.Id}\t{r.Item.Point}\t{r.Item.Arm}\t{r.Item.Run}\n")));
    }
}
