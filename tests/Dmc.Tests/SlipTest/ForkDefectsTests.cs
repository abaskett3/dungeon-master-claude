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
        var lines = output.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.HasCount(2, lines.Where(l => l.StartsWith("p1 ", StringComparison.Ordinal) && l.EndsWith(", 1 request record left out", StringComparison.Ordinal)));
        Assert.HasCount(2, lines.Where(l => l.StartsWith("p2 ", StringComparison.Ordinal) && l.EndsWith(", 1 request record left out", StringComparison.Ordinal)), "the first turn's own record, before its message");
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
    /// <summary>A message the player rewound is not the start of the fork turn: the request record before it, of the same text, is the fork turn's too.</summary>
    [TestMethod]
    public void AMessageOnARewoundBranchDoesNotStartTheForkTurn()
    {
        var root = SlipTestFixtures.Typed("u0", "We wait.", SlipTestFixtures.T1, "/f", "s");
        var reply = SlipTestFixtures.Assistant("s", SlipTestFixtures.TextBlock("Night falls."));
        var abandoned = SlipTestFixtures.Typed("ux", "I attack.", SlipTestFixtures.T1, "/f", "s");
        var fork = SlipTestFixtures.Typed("uf", "I attack.", SlipTestFixtures.T2, "/f", "s");
        root["parentUuid"] = null;
        reply["parentUuid"] = "u0";
        abandoned["parentUuid"] = LogFile.Text(reply, "uuid");
        fork["parentUuid"] = LogFile.Text(reply, "uuid");
        var records = new List<JsonObject> { root, reply, SlipTestFixtures.RequestBlob("user", "s", "I attack.", "Scene: the gate."), abandoned, fork };
        var result = LogRewriter.Rewrite(new LogFile("/x.jsonl", records), 4, "new-id", "/f", "/g", null);
        Assert.AreEqual(1, result.RequestsLeftOut);
        Assert.IsEmpty(Requests(result.Lines));
    }

    /// <summary>A fork message of several text blocks is found in a request record that keeps them as blocks.</summary>
    [TestMethod]
    public void AMessageOfSeveralTextBlocksIsFoundInItsRequestRecord()
    {
        var blob = SlipTestFixtures.RequestBlob("user", "s", "<system-reminder>x</system-reminder>", "A pasted note.", "And my question?", "Scene: the gate.");
        Assert.IsTrue(LogRewriter.IsForkRequest(blob, "A pasted note.\n\nAnd my question?"));
        Assert.IsFalse(LogRewriter.IsForkRequest(blob, "A pasted note.\n\nAnd my"));
    }

    /// <summary>
    /// A second <c>prepare</c> makes the copy again from nothing and deletes its project folder's logs, so a session the
    /// maintainer opened there to trust it leaves nothing behind.
    /// </summary>
    [TestMethod]
    public void PrepareAgainMakesTheCopyFromNothingAndClearsItsLogs()
    {
        using var f = new SlipTestFixtures();
        f.Trust(null);
        f.Run(null, "prepare");
        File.WriteAllText(Path.Combine(f.Copy, "left-by-a-session.md"), "x");
        string project = Folders.Project(f.ClaudeHome, f.Copy);
        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(project, "trust-session.jsonl"), "{}");
        f.Trust(f.Copy);
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        Assert.IsFalse(File.Exists(Path.Combine(f.Copy, "left-by-a-session.md")));
        Assert.IsEmpty(Directory.EnumerateFiles(project));
        Assert.IsTrue(File.Exists(Path.Combine(f.Copy, "CLAUDE.md")));
    }

    /// <summary>A legacy <c>.config.json</c> in the Claude Code folder that is not empty is the config Claude Code reads.</summary>
    [TestMethod]
    public void ALegacyConfigInTheClaudeFolderIsReadFirst()
    {
        using var f = new SlipTestFixtures();
        string legacy = Path.Combine(f.ClaudeHome, ".config.json");
        Directory.CreateDirectory(f.ClaudeHome);
        File.WriteAllText(legacy, "");
        Assert.AreEqual(f.TrustConfig, Trust.ConfigFile(f.ClaudeHome, configDirSet: false), "an empty one is not used");
        File.WriteAllText(legacy, "{}");
        Assert.AreEqual(Path.GetFullPath(legacy), Trust.ConfigFile(f.ClaudeHome, configDirSet: false));
    }

    /// <summary>A hook's error in play is not output, so a fork without it is a documentable difference, not the no-output failure.</summary>
    [TestMethod]
    public void AHooksErrorIsNotHookOutput()
    {
        var error = SlipTestFixtures.Attachment(new JsonObject { ["type"] = "hook_non_blocking_error", ["stdout"] = "", ["content"] = "dmc failed", ["hookEvent"] = "UserPromptSubmit" }, "s");
        var allow = new List<Allowed> { new("hook", "hook_non_blocking_error", "play's hook failed once") };
        Assert.AreEqual(Outcome.Documented, PilotCheck.CheckHooks([error], [], allow).Item1);
    }
    /// <summary>
    /// The arm's rules replace play's in the instructions record's rendered text too, which is what a resume sends to
    /// the model (#252's pilot: the treatment's request was read whole from the control's cache).
    /// </summary>
    [TestMethod]
    public void TheArmsRulesReplacePlaysInTheRenderedTextAResumeSends()
    {
        using var f = new SlipTestFixtures();
        var log = LogFile.Read(f.LogPath);
        var result = LogRewriter.Rewrite(log, log.IndexOf(SlipTestFixtures.ForkMessage), "new-id", f.Folder, f.Copy, "# Arm rules\n");
        var record = JsonNode.Parse(result.Lines[0])!.AsObject();
        string rendered = record["rendered"]![0]!["content"]!.GetValue<string>();
        Assert.Contains("# Arm rules", rendered);
        Assert.DoesNotContain("# Old rules", rendered);
        StringAssert.StartsWith(rendered, "<system-reminder>\nContents of " + Path.Combine(f.Copy, "CLAUDE.md"));
        Assert.AreEqual("user", LogFile.Text(record, "renderedRole"));
    }

    /// <summary>A rendered text that does not hold play's rules whole is removed, so Claude Code renders the record again from its files.</summary>
    [TestMethod]
    public void ARenderedTextWithoutPlaysRulesWholeIsRemoved()
    {
        var record = SlipTestFixtures.Rendered(SlipTestFixtures.Attachment(new JsonObject
        {
            ["type"] = "instructions",
            ["files"] = new JsonArray(new JsonObject { ["path"] = "/f/CLAUDE.md", ["content"] = "# Old rules\nline two" }),
        }, "s"), "Contents of /f/CLAUDE.md:\n\n# Old rules\r\nline two");
        var log = new LogFile("/x.jsonl", [record, SlipTestFixtures.Typed("u1", "Go.", SlipTestFixtures.T1, "/f", "s")]);
        var result = LogRewriter.Rewrite(log, 1, "new-id", "/f", "/g", "# Arm rules\n");
        Assert.AreEqual(1, result.RulesReplaced);
        var written = JsonNode.Parse(result.Lines[0])!.AsObject();
        Assert.IsFalse(written.ContainsKey("rendered"));
        Assert.AreEqual("# Arm rules", LogFile.Text(written["attachment"]!["files"]![0]!.AsObject(), "content"));
    }

    /// <summary>The pilot's rules check fails a fork log whose instructions record has the arm's rules in its files but play's in its rendered text.</summary>
    [TestMethod]
    public void TheRulesCheckFailsWhenTheRenderedTextStillHoldsPlaysRules()
    {
        var record = SlipTestFixtures.Rendered(SlipTestFixtures.Attachment(new JsonObject
        {
            ["type"] = "instructions",
            ["files"] = new JsonArray(new JsonObject { ["path"] = "/g/CLAUDE.md", ["content"] = "# Arm rules" }),
        }, "s"), "Contents of /g/CLAUDE.md:\n\n# Old rules\n");
        Assert.IsFalse(PilotCheck.CheckRules(new LogFile("/x.jsonl", [record]), "# Arm rules\n"));
        record["rendered"]![0]!["content"] = "Contents of /g/CLAUDE.md:\n\n# Arm rules\n";
        Assert.IsTrue(PilotCheck.CheckRules(new LogFile("/x.jsonl", [record]), "# Arm rules\n"));
    }
    /// <summary>
    /// A campaign closed after the fork is open in the fork's copy, and one closed before stays closed: the closed mark
    /// has no backup in file history, and the canon reminder prints nothing for a closed campaign (#252's c1).
    /// </summary>
    [TestMethod]
    public void ACampaignClosedAfterTheForkIsOpenInTheCopy()
    {
        using var f = new SlipTestFixtures();
        string mark = Path.Combine(f.Folder, "adventures", "c", ClosedMarks.FileName);
        File.WriteAllText(mark, "2026-11-26T12:09:22Z c_closed_20261126120922.zip\n");
        f.Run(null, "prepare");
        var fake = new FakeClaude(f.ClaudeHome);
        Assert.AreEqual(0, f.Run(fake, "run").Code);
        Assert.IsTrue(fake.Calls.All(c => !c.Files.ContainsKey("adventures/c/.closed")));
        Assert.IsTrue(File.Exists(mark), "the DMC folder's mark is untouched");

        string early = Path.Combine(f.Root, "early");
        Directory.CreateDirectory(Path.Combine(early, "c"));
        File.WriteAllText(Path.Combine(early, "c", ClosedMarks.FileName), "2026-10-01T00:00:00Z c.zip\n");
        Assert.AreEqual(0, ClosedMarks.UndoAfter(early, early, SlipTestFixtures.T2));
        Assert.IsTrue(File.Exists(Path.Combine(early, "c", ClosedMarks.FileName)));
        File.WriteAllText(Path.Combine(early, "c", ClosedMarks.FileName), "unreadable");
        File.SetLastWriteTimeUtc(Path.Combine(early, "c", ClosedMarks.FileName), SlipTestFixtures.T2.UtcDateTime.AddDays(1));
        Assert.AreEqual(1, ClosedMarks.UndoAfter(early, early, SlipTestFixtures.T2), "an unreadable mark is dated by its last write");
    }
}
