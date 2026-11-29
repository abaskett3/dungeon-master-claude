using System.Text.Json.Nodes;
using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// Spec 040 (#289 defects 2 and 3): the base log holds no request record of the fork turn, and <c>prepare</c> and
/// <c>run</c> refuse a copy folder Claude Code does not trust; the pilot's hook check fails a fork that got no hook
/// output where play had some. Invented logs only.
/// </summary>
[TestClass]
public sealed class ForkDefectsTests
{
    /// <summary>
    /// Writes the fixture's play log with request records, each before its message as in play's log: one of the first
    /// turn, before the first message; and between the first turn's reply and the fork message, one of the fork turn
    /// that holds the fork message and play's hook output, and one of an assistant reply that holds the fork message's
    /// text inside a longer text.
    /// </summary>
    /// <param name="f">The fixtures.</param>
    /// <param name="forkBlobs">How many request records of the fork turn to write.</param>
    static void WriteLogWithRequests(SlipTestFixtures f, int forkBlobs = 1)
    {
        var log = f.PlayLog();
        int first = log.FindIndex(r => LogFile.Text(r, "uuid") == SlipTestFixtures.FirstMessage);
        log.Insert(first, SlipTestFixtures.RequestBlob("user", SlipTestFixtures.Session, "We go down to the cellar.", "Scene: the stairs."));
        int fork = log.FindIndex(r => LogFile.Text(r, "uuid") == SlipTestFixtures.ForkMessage);
        log.Insert(fork, SlipTestFixtures.RequestBlob("assistant", SlipTestFixtures.Session, $"You said: {SlipTestFixtures.ForkText} And then?"));
        for (int i = 0; i < forkBlobs; i++)
            log.Insert(fork + 1, SlipTestFixtures.RequestBlob("user", SlipTestFixtures.Session, SlipTestFixtures.ForkText + "\n", SlipTestFixtures.HookText));
        File.WriteAllLines(f.LogPath, SlipTestFixtures.Linked(log).Select(r => r.ToJsonString()));
    }

    /// <summary>The request records in a base log's lines.</summary>
    /// <param name="lines">The lines.</param>
    static List<JsonObject> Requests(IEnumerable<string> lines) =>
        lines.Select(l => JsonNode.Parse(l)!.AsObject()).Where(r => LogFile.TypeOf(r) == LogRewriter.RequestBlob).ToList();

    [TestMethod]
    public void TheBaseLogLeavesOutTheForkTurnsRequestRecordAndKeepsEveryOther()
    {
        using var f = new SlipTestFixtures();
        WriteLogWithRequests(f);
        var log = LogFile.Read(f.LogPath);
        int at = log.IndexOf(SlipTestFixtures.ForkMessage);
        var result = LogRewriter.Rewrite(log, at, "new-id", f.Folder, f.Copy, "# Arm rules\n");

        Assert.AreEqual(1, result.RequestsLeftOut);
        Assert.HasCount(at - 1, result.Lines, "every other record before the fork message is kept");
        var kept = Requests(result.Lines);
        Assert.HasCount(2, kept, "the first turn's request and the assistant's are kept");
        Assert.IsFalse(string.Join("\n", result.Lines).Contains(SlipTestFixtures.HookText, StringComparison.Ordinal), "play's hook output for the fork turn is gone");
    }

    [TestMethod]
    public void EveryRequestRecordOfTheForkTurnIsLeftOut()
    {
        using var f = new SlipTestFixtures();
        WriteLogWithRequests(f, forkBlobs: 2);
        var log = LogFile.Read(f.LogPath);
        var result = LogRewriter.Rewrite(log, log.IndexOf(SlipTestFixtures.ForkMessage), "new-id", f.Folder, f.Copy, "# Arm rules\n");
        Assert.AreEqual(2, result.RequestsLeftOut);
    }

    [TestMethod]
    public void ARequestRecordOfAnEarlierTurnWithTheSameTextIsKept()
    {
        var earlier = SlipTestFixtures.RequestBlob("user", "s", "Go on.");
        // As play's log has them, a turn's request record comes before its message (#289), so the earlier turn's is
        // before that turn's message.
        var records = new List<JsonObject>
        {
            earlier,
            SlipTestFixtures.Typed("u1", "Go on.", SlipTestFixtures.T1, "/f", "s"),
            SlipTestFixtures.Assistant("s", SlipTestFixtures.TextBlock("The door opens.")),
            SlipTestFixtures.RequestBlob("user", "s", "Go on."),
            SlipTestFixtures.Typed("u2", "Go on.", SlipTestFixtures.T2, "/f", "s"),
        };
        var log = new LogFile("/x.jsonl", SlipTestFixtures.Linked(records));
        var result = LogRewriter.Rewrite(log, 4, "new-id", "/f", "/g", null);
        Assert.AreEqual(1, result.RequestsLeftOut);
        Assert.HasCount(1, Requests(result.Lines));
        Assert.IsTrue(LogRewriter.IsForkRequest(earlier, "Go on."), "the earlier record is kept only because it is before the turn");
    }

    [TestMethod]
    public void TheRunSaysHowManyRequestRecordsItLeftOutAndTheRunsLogHoldsNone()
    {
        using var f = new SlipTestFixtures();
        WriteLogWithRequests(f);
        f.Run(null, "prepare");
        var (code, output, error) = f.Run(new FakeClaude(f.ClaudeHome), "run");
        Assert.AreEqual(0, code, error);
        StringAssert.Contains(output, "p1 control 1:");
        Assert.HasCount(2, output.Split('\n').Where(l => l.StartsWith("p1 ", StringComparison.Ordinal) && l.EndsWith(", 1 request record left out", StringComparison.Ordinal)));
        Assert.HasCount(2, output.Split('\n').Where(l => l.StartsWith("p2 ", StringComparison.Ordinal) && l.EndsWith(", 1 request record left out", StringComparison.Ordinal)), "the first turn's own record, before its message");
        Assert.DoesNotContain(SlipTestFixtures.HookText, output);
        var run = LogFile.Read(Path.Combine(f.Work, "runs", "control", "p1-1.jsonl"));
        Assert.IsFalse(run.Records.Any(r => LogRewriter.IsForkRequest(r, SlipTestFixtures.ForkText)));
        using var plain = new SlipTestFixtures();
        plain.Run(null, "prepare");
        StringAssert.Contains(plain.Run(new FakeClaude(plain.ClaudeHome), "run").Output, ", 0 request records left out");
    }

    [TestMethod]
    public void PrepareRefusesACopyFolderClaudeCodeDoesNotTrustInOneLine()
    {
        using var f = new SlipTestFixtures();
        f.Trust(null);
        var (code, output, error) = f.Run(null, "prepare");
        Assert.AreEqual(1, code);
        Assert.AreEqual("", output);
        Assert.HasCount(1, error.Trim().Split('\n'));
        StringAssert.Contains(error, $"does not trust the copy folder {f.Copy}");
        StringAssert.Contains(error, "accept the trust dialog");
        Assert.IsTrue(File.Exists(Path.Combine(f.Copy, Runner.Marker)), "the copy is left to be opened and trusted");
        Assert.IsFalse(File.Exists(Path.Combine(f.Work, "lock.json")), "the trial is not locked");
        Assert.Contains("\"hasTrustDialogAccepted\":false", File.ReadAllText(f.TrustConfig), "the runner never changes Claude Code's settings");

        f.Trust(f.Copy);
        var again = f.Run(null, "prepare");
        Assert.AreEqual(0, again.Code, again.Error);
    }

    [TestMethod]
    public void RunRefusesACopyFolderClaudeCodeNoLongerTrustsBeforeAnyCall()
    {
        using var f = new SlipTestFixtures();
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        File.Delete(f.TrustConfig);
        var fake = new FakeClaude(f.ClaudeHome);
        var (code, _, error) = f.Run(fake, "run");
        Assert.AreEqual(1, code);
        StringAssert.Contains(error, "does not trust the copy folder");
        Assert.IsEmpty(fake.Calls);
    }

    [TestMethod]
    public void AFolderIsTrustedWhenItOrAFolderAboveItIsAndNotAboveAGitRoot()
    {
        using var f = new SlipTestFixtures();
        string inner = Path.Combine(f.Root, "a", "b");
        Directory.CreateDirectory(inner);
        f.Trust(f.Root);
        Assert.IsTrue(Trust.IsTrusted(f.TrustConfig, inner), "a folder above counts");
        Directory.CreateDirectory(Path.Combine(f.Root, "a", ".git"));
        Assert.IsFalse(Trust.IsTrusted(f.TrustConfig, inner), "no folder above a git repository's root counts");
        f.Trust(Path.Combine(f.Root, "a"));
        Assert.IsTrue(Trust.IsTrusted(f.TrustConfig, inner), "the repository's root counts");
        File.WriteAllText(f.TrustConfig, "not json");
        Assert.IsFalse(Trust.IsTrusted(f.TrustConfig, inner));
    }

    [TestMethod]
    public void TheTrustConfigIsBesideTheClaudeFolderUnlessClaudeConfigDirNamesIt()
    {
        string home = Path.Combine(Path.GetTempPath(), "h", ".claude");
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "h", ".claude.json"), Trust.ConfigFile(home, configDirSet: false));
        Assert.AreEqual(Path.Combine(home, ".claude.json"), Trust.ConfigFile(home, configDirSet: true));
    }

    [TestMethod]
    public void AForkWithNoHookOutputWherePlayHadSomeFailsEvenIfDocumented()
    {
        var original = new[] { SlipTestFixtures.Hook(SlipTestFixtures.HookText, "s") };
        var allow = new List<Allowed> { new("hook", "hook_additional_context", "a documented difference") };
        var (outcome, names) = PilotCheck.CheckHooks(original, [], allow);
        Assert.AreEqual(Outcome.Fail, outcome);
        CollectionAssert.AreEqual(new[] { PilotCheck.NoHookOutput }, names);
        Assert.AreEqual(Outcome.Pass, PilotCheck.CheckHooks([], [], allow).Item1, "no output in play and none in the fork passes");
    }

    [TestMethod]
    public void ThePilotNamesAForkThatGotNoHookOutputInOneLineWithNoTextOfPlay()
    {
        using var f = new SlipTestFixtures();
        f.Run(null, "prepare");
        f.Run(new FakeClaude(f.ClaudeHome) { Hook = _ => "" }, "run", "--pilot");
        var (code, output, _) = f.Run(null, "pilot");
        Assert.AreEqual(1, code);
        StringAssert.Contains(output, $"hook p1 control 1: fail: {PilotCheck.NoHookOutput}");
        Assert.DoesNotContain(SlipTestFixtures.HookText, output);
    }
}
