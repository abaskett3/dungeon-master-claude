using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// Spec 045, user story 2: a failed Claude Code call is recorded in <c>failures.tsv</c> with its output, repeated by the
/// next run, reported by the score, and never scored. Invented files only.
/// </summary>
[TestClass]
public sealed class FailedCallTests
{
    /// <summary>A failed run is a row of failures.tsv with its output kept, is not a row of runs.tsv, and the next run repeats it (FR-005).</summary>
    [TestMethod]
    public void AFailedRunIsRecordedAndTheNextRunRepeatsIt()
    {
        using var f = new SlipTestFixtures();
        f.Run(null, "prepare");
        var (code, _, error) = f.Run(new FakeClaude(f.ClaudeHome) { Fails = true }, "run");
        Assert.AreEqual(1, code);
        StringAssert.Contains(error, "recorded in failures.tsv");
        Assert.IsEmpty(RunRow.ReadAll(f.Work));
        var rows = File.ReadAllLines(Failures.FilePath(f.Work));
        Assert.AreEqual(Failures.Header, rows[0]);
        Assert.HasCount(2, rows);
        string[] cells = rows[1].Split('\t');
        Assert.AreEqual("an error result", cells[5]);
        string stem = Path.Combine(f.Work, "runs", cells[2], $"{cells[1]}-{cells[3]}");
        Assert.IsTrue(File.Exists(stem + ".failed-1.json"), "the failed call's output is kept");

        Assert.AreEqual(1, f.Run(new FakeClaude(f.ClaudeHome) { Fails = true }, "run").Code);
        Assert.IsTrue(File.Exists(stem + ".failed-2.json"), "a second failure keeps its own output");
        Assert.HasCount(3, File.ReadAllLines(Failures.FilePath(f.Work)));

        Assert.AreEqual(0, f.Run(new FakeClaude(f.ClaudeHome), "run").Code);
        Assert.HasCount(4, RunRow.ReadAll(f.Work));
    }

    /// <summary>A usage limit or an API error is a failure even when Claude Code does not mark the result as an error (FR-005).</summary>
    [TestMethod]
    public void AUsageLimitOrAnApiErrorIsAFailure()
    {
        var limit = ClaudeRunner.Parse("""{"type":"result","subtype":"success","is_error":false,"result":"Claude AI usage limit reached|1764460800","session_id":"s"}""");
        Assert.IsTrue(limit.IsError);
        Assert.AreEqual("Claude AI usage limit reached|1764460800", limit.Error);
        Assert.IsTrue(ClaudeRunner.Parse("""{"type":"result","subtype":"success","result":"API Error: 529 overloaded","session_id":"s"}""").IsError);
        var max = ClaudeRunner.Parse("""{"type":"result","subtype":"error_max_turns","session_id":"s"}""");
        Assert.IsTrue(max.IsError);
        Assert.AreEqual("error_max_turns", max.Error);
        // A reply that happens to start so, with output tokens, is a reply.
        Assert.IsFalse(ClaudeRunner.Parse("""{"type":"result","subtype":"success","result":"API Error, the golem croaks.","session_id":"s","usage":{"output_tokens":40}}""").IsError);
        var ok = ClaudeRunner.Parse("""{"type":"result","subtype":"success","is_error":false,"result":"The door opens.","session_id":"s"}""");
        Assert.IsFalse(ok.IsError);
        Assert.IsNull(ok.Error);
    }

    /// <summary>Export refuses a row of runs.tsv whose saved output reports an error, so a failed call is never scored, and the score reports the failed calls (FR-006).</summary>
    [TestMethod]
    public void AFailedCallIsNeverScoredAndTheScoreReportsIt()
    {
        using var f = new SlipTestFixtures();
        f.Run(null, "prepare");
        f.Run(new FakeClaude(f.ClaudeHome) { Fails = true }, "run");
        Assert.AreEqual(0, f.Run(new FakeClaude(f.ClaudeHome), "run").Code);

        // A row recorded before this check, whose output is a usage limit, is refused.
        var row = RunRow.ReadAll(f.Work)[0];
        string output = Path.Combine(f.Work, "runs", row.Arm, $"{row.Point}-{row.Run}.json");
        string good = File.ReadAllText(output);
        File.WriteAllText(output, """{"type":"result","subtype":"success","is_error":false,"result":"Claude AI usage limit reached|1764460800","session_id":"s"}""");
        var (code, _, error) = f.Run(null, "export");
        Assert.AreEqual(1, code);
        StringAssert.Contains(error, $"{row.Point} {row.Arm} {row.Run}: its output reports an error (Claude AI usage limit reached|1764460800), so it cannot be scored");

        File.WriteAllText(output, good);
        Assert.AreEqual(0, f.Run(null, "export").Code);
        var map = File.ReadAllLines(Path.Combine(f.Work, "export", ".map.tsv")).Skip(1).Select(l => l.Split('\t')).ToList();
        File.WriteAllLines(Path.Combine(f.Work, "export", "scores.tsv"), ["id\tslip\tclass\tnote", .. map.Select(c => $"{c[0]}\t0\tfact\t")]);
        (code, var report, error) = f.Run(null, "score");
        Assert.AreEqual(0, code, error);
        StringAssert.Contains(report, "failed calls: 1, $0.02 (failures.tsv), not scored");
    }
}
