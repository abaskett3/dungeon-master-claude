using System.Text.Json.Nodes;
using Dmc.SlipTest;
using Dmc.Tests.Support;

namespace Dmc.Tests.Labels;

/// <summary>
/// <c>slip-test labels</c> and <c>labels-score</c>, the offline trial of the label check (spec 039 User Story 4, SC-002,
/// contracts/slip-test-labels.md, task T009): on a fixture project folder of three invented logs, the sheets of the hand
/// check and the score match a key written before the code.
/// </summary>
[TestClass]
public sealed class LabelBacktestTests
{
    /// <summary>The temporary DMC folder.</summary>
    string _folder = "";

    /// <summary>The temporary Claude Code folder.</summary>
    string _home = "";

    /// <summary>The temporary work folder.</summary>
    string _work = "";

    /// <summary>A fresh fixture, Claude Code folder and work folder for each test.</summary>
    [TestInitialize]
    public void Start()
    {
        _folder = LabelFixtures.NewFolder();
        _home = DmcFolders.NewTemp();
        _work = DmcFolders.NewTemp();
    }

    /// <summary>The other folders a test made: the copies of spec 043 and the folders the test moved off.</summary>
    readonly List<string> _more = [];

    /// <summary>Deletes them.</summary>
    [TestCleanup]
    public void End()
    {
        foreach (string folder in _more)
            DmcFolders.Delete(folder);
        DmcFolders.Delete(_folder);
        DmcFolders.Delete(_home);
        DmcFolders.Delete(_work);
    }

    /// <summary>Runs <c>slip-test</c> in this process.</summary>
    /// <param name="args">The command line.</param>
    (int Code, string Out, string Err) SlipTest(params string[] args)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var error = new StringWriter { NewLine = "\n" };
        int code = Dmc.SlipTest.Program.Run(args, output, error, _home, null, DateTimeOffset.UnixEpoch, new Random(1));
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>Writes a log of records into the DMC folder's project folder.</summary>
    /// <param name="name">The session id.</param>
    /// <param name="records">The records.</param>
    void Log(string name, params JsonObject[] records)
    {
        string project = Path.Combine(_home, "projects", Folders.Slug(_folder));
        Directory.CreateDirectory(project);
        File.WriteAllLines(Path.Combine(project, name + ".jsonl"), records.Select(r => r.ToJsonString()));
    }

    /// <summary>A record the player typed.</summary>
    /// <param name="time">Its time.</param>
    /// <param name="text">The message.</param>
    JsonObject User(string time, string text) => new()
    {
        ["type"] = "user", ["timestamp"] = time, ["cwd"] = _folder,
        ["message"] = new JsonObject { ["role"] = "user", ["content"] = text },
    };

    /// <summary>An assistant record with some content blocks.</summary>
    /// <param name="time">Its time.</param>
    /// <param name="blocks">The blocks.</param>
    static JsonObject Assistant(string time, params JsonObject[] blocks) => new()
    {
        ["type"] = "assistant", ["timestamp"] = time,
        ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = new JsonArray(blocks.Select(b => (JsonNode)b).ToArray()) },
    };

    /// <summary>A text block.</summary>
    /// <param name="text">The text.</param>
    static JsonObject Text(string text) => new() { ["type"] = "text", ["text"] = text };

    /// <summary>A tool call.</summary>
    /// <param name="id">The call's id.</param>
    /// <param name="tool">The tool.</param>
    /// <param name="input">Its input.</param>
    static JsonObject Call(string id, string tool, JsonObject input) => new() { ["type"] = "tool_use", ["id"] = id, ["name"] = tool, ["input"] = input };

    /// <summary>A tool result with Claude Code's <c>toolUseResult</c> that names the file a Write replaced.</summary>
    /// <param name="id">The call's id.</param>
    /// <param name="original">The file before, or null for a file the Write created.</param>
    static JsonObject Result(string id, string? original) => new()
    {
        ["type"] = "user",
        ["message"] = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(new JsonObject { ["type"] = "tool_result", ["tool_use_id"] = id }) },
        ["toolUseResult"] = new JsonObject { ["type"] = original is null ? "create" : "update", ["originalFile"] = original },
    };

    /// <summary>An Edit's input that adds a line to the game state.</summary>
    /// <param name="line">The line.</param>
    JsonObject AddToGameState(string line) => new()
    {
        ["file_path"] = Path.Combine(LabelFixtures.Root(_folder), "game-state.md"),
        ["old_string"] = "- **Present**: Wren, Tobin\n",
        ["new_string"] = "- **Present**: Wren, Tobin\n" + line + "\n",
    };

    /// <summary>The fixture's three logs: one before the held-out day, one held out, one background session.</summary>
    void ThreeLogs()
    {
        string root = LabelFixtures.Root(_folder);
        Log("a-before",
            User("2026-11-10T12:00:00Z", "We wait on the quay."),
            Assistant("2026-11-10T12:00:05Z", Text("The tower window is dark."), Call("e1", "Edit", AddToGameState("- Mossa Venn is in the tower."))));
        Log("b-held",
            User("2026-11-20T12:00:00Z", "Who poles the ferry?"),
            Assistant("2026-11-20T12:00:05Z", Text("“I'm Quill Harrow,” the ferryman says."),
                Call("e2", "Edit", AddToGameState("- Quill Harrow poles the ferry.")),
                Call("e3", "Edit", AddToGameState("- Ash Brook arrives at dusk."))),
            Assistant("2026-11-20T12:00:09Z",
                Call("w1", "Write", new JsonObject { ["file_path"] = Path.Combine(root, "story", "sessions", "session-002.md"), ["content"] = "# Session 2\n\n- Tobin rows.\n" }),
                Call("w2", "Write", new JsonObject { ["file_path"] = Path.Combine(root, "story", "canon.md"), ["content"] = "# Canon\n\n## People\n\n- **Pella Drum**: the cook.\n" }),
                Call("r1", "Read", new JsonObject { ["file_path"] = Path.Combine(root, "story", "dm-notes.md") })),
            Result("w1", null));
        var background = User("2026-11-21T12:00:00Z", "tick");
        background["sessionKind"] = "background";
        Log("c-background", background, Assistant("2026-11-21T12:00:05Z", Call("e4", "Edit", AddToGameState("- Mossa Venn again."))));
    }

    /// <summary>The sheets hold every flag, the sample and the counts.</summary>
    [TestMethod]
    public void TheSheetsHoldEveryFlagTheSampleAndTheCounts()
    {
        ThreeLogs();
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--work", _work);
        Assert.AreEqual(0, code, error);

        var flags = File.ReadAllLines(Path.Combine(_work, "flags.tsv"));
        Assert.AreEqual("id\theld\tcheck\tlog\ttime\tcampaign\tfile\ttool\tword\tpersons\tline\treal\tnote", flags[0]);
        Assert.HasCount(3, flags);
        StringAssert.StartsWith(flags[1], "F001\tno\tno\ta-before\t2026-11-10T12:00:05.0000000+00:00\tsalt-hollow\tgame-state.md\tEdit\tMossa Venn\tMossa Venn\t- Mossa Venn is in the tower.\t\t");
        StringAssert.StartsWith(flags[2], "F002\tyes\tyes\tb-held\t2026-11-20T12:00:05.0000000+00:00\tsalt-hollow\tgame-state.md\tEdit\tAsh Brook\tAsh Brook\t- Ash Brook arrives at dusk.\t\t");

        // The held-out edits with no flag that add a capitalised word: Quill Harrow (met in quoted speech), the new
        // session log (Tobin, a row from the PC) and canon (Pella Drum, quoted in a session log played before).
        var sample = File.ReadAllLines(Path.Combine(_work, "sample.tsv"));
        Assert.AreEqual("id\tlog\ttime\tcampaign\tfile\ttool\tadded\treal\tnote", sample[0]);
        Assert.HasCount(4, sample);
        CollectionAssert.AreEquivalent(new[] { "game-state.md", "story/sessions/session-002.md", "story/canon.md" }, sample.Skip(1).Select(l => l.Split('\t')[4]).ToArray());

        string summary = File.ReadAllText(Path.Combine(_work, "summary.txt"));
        Assert.AreEqual(summary, output);
        var lines = summary.Split('\n');
        Assert.AreEqual("campaigns read from: " + Folders.Full(_folder), lines[1]);
        Assert.AreEqual(LabelBacktest.TodaysRecords, lines[2]);
        foreach (string line in new[]
        {
            "held out: play sessions started on or after 2026-11-18; seed 258", "logs read: 3", "logs left out, session kind background: 1",
            "logs held out: 1", "logs before the held-out day: 1", "watched edits checked, held out: 4", "watched edits checked, before: 1",
            "edits flagged, held out: 1", "flags, held out: 1", "flags, before: 1", "writes with no original file, held out: 1",
            "eligible unflagged edits, held out: 3", "flags to check, held out: 1", "sample of unflagged edits, held out: 3",
        })
            StringAssert.Contains(summary, line + "\n");
    }

    /// <summary>The since day moves the held-out sessions.</summary>
    [TestMethod]
    public void TheSinceDayMovesTheHeldOutSessions()
    {
        ThreeLogs();
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work, "--since", "2026-11-01").Code);
        StringAssert.Contains(File.ReadAllText(Path.Combine(_work, "summary.txt")), "flags, held out: 2\n");
    }

    /// <summary>A work folder inside the DMC folder is refused.</summary>
    [TestMethod]
    public void AWorkFolderInsideTheDmcFolderIsRefused()
    {
        ThreeLogs();
        var (code, _, error) = SlipTest("labels", "--folder", _folder, "--work", Path.Combine(_folder, "trial"));
        Assert.AreEqual(1, code);
        StringAssert.StartsWith(error, "slip-test: refused to write");
    }

    /// <summary>A malformed command line gives the usage.</summary>
    [TestMethod]
    public void AMalformedCommandLineGivesTheUsage()
    {
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels", "--work", _work).Err);
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels-score", "--work", _work, "--folder", _folder).Err);
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels", "--folder", _folder, "--work", _work, "--since", "yesterday").Err);
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels", "--folder", _folder, "--work", _work, "--records-from").Err);
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels-score", "--work", _work, "--records-from", _folder).Err);
        Assert.AreEqual($"slip-test: {LabelBacktest.Usage}\n", SlipTest("labels-score", "--work", _work, "--shadow").Err);
        var help = SlipTest("labels", "--help");
        Assert.AreEqual((0, LabelBacktest.Usage + "\n"), (help.Code, help.Out));
    }

    /// <summary>
    /// Spec 046 User Story 6: a session log counts as seen only when it was played before the play session began. The
    /// held-out session starts on 2026-11-20; a log of that day naming Ash Brook in narration does not meet the name, and
    /// one of the day before does.
    /// </summary>
    [TestMethod]
    public void ASessionLogOfThePlaySessionsOwnDayDoesNotMeetAName()
    {
        ThreeLogs();
        string log = Path.Combine(LabelFixtures.Root(_folder), "story", "sessions", "session-002.md");
        File.WriteAllText(log, "# Session 2\n\n- **Played on**: 2026-11-20\n\n- Ash Brook came in at dusk.\n");
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work).Code);
        StringAssert.Contains(File.ReadAllText(Path.Combine(_work, "flags.tsv")), "\tAsh Brook\t");
        File.WriteAllText(log, "# Session 2\n\n- **Played on**: 2026-11-19\n\n- Ash Brook came in at dusk.\n");
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work).Code);
        Assert.DoesNotContain("\tAsh Brook\t", File.ReadAllText(Path.Combine(_work, "flags.tsv")));
    }

    /// <summary>Writes the DMC folder's shadow log with its header and these rows.</summary>
    /// <param name="rows">Each row: session, tool call id, word, line.</param>
    void ShadowLog(params (string Session, string Call, string Word, string Line)[] rows)
    {
        string path = Path.Combine(_folder, ".dmc", "labels-shadow.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, new[] { Dmc.Labels.LabelCheck.ShadowHeader }
            .Concat(rows.Select(r => string.Join('\t', "2026-11-20T12:00:05.0000000Z", r.Session, r.Call, "salt-hollow", "game-state.md", "Edit", r.Word, r.Word, r.Line))));
    }

    /// <summary>
    /// Spec 046 User Story 5: with <c>--shadow</c> the held-out flags are the shadow log's. The log flags Ash Brook (as the
    /// replay does) and Quill Harrow (which the replay meets), and names a call the logs lack; the edit the shadow log
    /// flagged leaves the sample, and the summary counts where they disagree.
    /// </summary>
    [TestMethod]
    public void ShadowFlagsReplaceTheReplaysForHeldOutSessions()
    {
        ThreeLogs();
        ShadowLog(("b-held", "e3", "Ash Brook", "- Ash Brook arrives at dusk."), ("b-held", "e2", "Quill Harrow", "- Quill Harrow poles the ferry."),
            ("b-held", "e9", "Mossa Venn", "- Mossa Venn."));
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--shadow", "--work", _work);
        Assert.AreEqual(0, code, error);
        var flags = File.ReadAllLines(Path.Combine(_work, "flags.tsv"));
        Assert.HasCount(4, flags);
        StringAssert.StartsWith(flags[1], "F001\tno\tno\ta-before\t");
        StringAssert.Contains(flags[2], "\tb-held\t2026-11-20T12:00:05.0000000+00:00\tsalt-hollow\tgame-state.md\tEdit\tQuill Harrow\tQuill Harrow\t- Quill Harrow poles the ferry.\t");
        StringAssert.Contains(flags[3], "\tAsh Brook\tAsh Brook\t- Ash Brook arrives at dusk.\t");
        var sample = File.ReadAllLines(Path.Combine(_work, "sample.tsv"));
        Assert.HasCount(3, sample);
        Assert.IsFalse(sample.Any(l => l.Contains("Quill Harrow", StringComparison.Ordinal)));
        foreach (string line in new[]
        {
            "held-out flags from the shadow log: " + Path.Combine(Folders.Full(_folder), ".dmc", "labels-shadow.tsv"),
            "shadow log rows: 3", "shadow log rows of a held-out session with no edit in its log: 1",
            "held-out edits flagged by the replay, not the shadow log: 0", "held-out edits flagged by the shadow log, not the replay: 1",
            "flags, held out: 2", "flags, before: 1",
        })
            StringAssert.Contains(output, line + "\n");
    }

    /// <summary>Spec 046 User Story 5, scenario 4: <c>--shadow</c> with no shadow log stops in one line and writes nothing.</summary>
    [TestMethod]
    public void ShadowWithNoShadowLogStops()
    {
        ThreeLogs();
        var (code, _, error) = SlipTest("labels", "--folder", _folder, "--shadow", "--work", _work);
        Assert.AreEqual(1, code);
        StringAssert.StartsWith(error, "slip-test: no shadow log in ");
        Assert.IsFalse(File.Exists(Path.Combine(_work, "flags.tsv")));
    }

    /// <summary>
    /// Spec 043: makes the fixture with records the copy, and a new fixture with no records the DMC folder whose logs
    /// are read; returns the copy.
    /// </summary>
    string CopyWithRecords()
    {
        string copy = _folder;
        _more.Add(copy);
        _folder = LabelFixtures.NewFolder(withRecords: false);
        return copy;
    }

    /// <summary>The sheets of a run, with no summary: <c>flags.tsv</c> and <c>sample.tsv</c>.</summary>
    /// <param name="work">The work folder.</param>
    static (string Flags, string Sample) Sheets(string work) =>
        (File.ReadAllText(Path.Combine(work, "flags.tsv")), File.ReadAllText(Path.Combine(work, "sample.tsv")));

    /// <summary>Spec 043 US1: a copy's records check the live logs as records in the DMC folder would.</summary>
    [TestMethod]
    public void ACopysRecordsCheckTheLiveLogs()
    {
        ThreeLogs();
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work).Code);
        var before = Sheets(_work);

        string copy = CopyWithRecords();
        ThreeLogs();
        string work = DmcFolders.NewTemp();
        _more.Add(work);
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", work);
        Assert.AreEqual(0, code, error);
        Assert.AreEqual(before, Sheets(work));
        Assert.AreEqual("campaigns read from: " + Folders.Full(copy), output.Split('\n')[1]);
    }

    /// <summary>Spec 043 US1: without the option, a DMC folder with no records checks nothing.</summary>
    [TestMethod]
    public void WithoutTheOptionAFolderWithNoRecordsChecksNothing()
    {
        CopyWithRecords();
        ThreeLogs();
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--work", _work);
        Assert.AreEqual(0, code, error);
        Assert.HasCount(1, File.ReadAllLines(Path.Combine(_work, "flags.tsv")));
        StringAssert.Contains(output, "watched edits in a campaign with no records: 5\n");
    }

    /// <summary>Spec 043 US1: the copy's session logs meet names, and the DMC folder's do not.</summary>
    [TestMethod]
    public void TheCopysSessionLogsMeetNames()
    {
        string copy = CopyWithRecords();
        ThreeLogs();
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", _work).Code);
        Assert.DoesNotContain("Pella Drum", Sheets(_work).Flags);

        // The DMC folder still has the session log that quotes her; only the copy's counts.
        File.Delete(Path.Combine(LabelFixtures.Root(copy), "story", "sessions", "session-001.md"));
        Assert.IsTrue(File.Exists(Path.Combine(LabelFixtures.Root(_folder), "story", "sessions", "session-001.md")));
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", _work).Code);
        Assert.Contains("\tstory/canon.md\tWrite\tPella Drum\t", Sheets(_work).Flags);
    }

    /// <summary>Spec 043 US1: the campaign the copy's campaign continues is read from the copy too.</summary>
    [TestMethod]
    public void TheCopysEarlierCampaignIsReadToo()
    {
        string copy = CopyWithRecords();
        string earlier = Path.Combine(copy, "adventures", "salt-before");
        Directory.CreateDirectory(Path.Combine(earlier, "records"));
        File.WriteAllText(Path.Combine(earlier, "records", "ivo-marsh.json"), """{ "person": "Ivo Marsh", "rows": [], "limits": [] }""");
        File.WriteAllText(Path.Combine(LabelFixtures.Root(copy), "player-options.md"), "# Player options\n\n## Continuity\n\n- **Continues**: salt-before\n");
        Log("d-held", User("2026-11-22T12:00:00Z", "We wait."), Assistant("2026-11-22T12:00:05Z", Call("e5", "Edit", AddToGameState("- Ivo Marsh waits."))));
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", _work).Code);
        Assert.Contains("\tgame-state.md\tEdit\tIvo Marsh\tIvo Marsh\t", Sheets(_work).Flags);
    }

    /// <summary>Spec 043 US1: a campaign the copy lacks counts its edits as in a campaign with no records.</summary>
    [TestMethod]
    public void ACampaignTheCopyLacksIsCountedWithNoRecords()
    {
        string copy = CopyWithRecords();
        Directory.Delete(LabelFixtures.Root(copy), recursive: true);
        ThreeLogs();
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", _work);
        Assert.AreEqual(0, code, error);
        StringAssert.Contains(output, "watched edits in a campaign with no records: 5\n");
    }

    /// <summary>Spec 043 edge case: the DMC folder as its own copy gives the same sheets as without the option.</summary>
    [TestMethod]
    public void TheSameFolderAsTheCopyChangesNothing()
    {
        ThreeLogs();
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work).Code);
        var before = Sheets(_work);
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--records-from", _folder, "--work", _work).Code);
        Assert.AreEqual(before, Sheets(_work));
    }

    /// <summary>Spec 043 US2: the score of a summary with the new lines is the score of one without them.</summary>
    [TestMethod]
    public void TheScoreReadsASummaryWithTheNewLines()
    {
        ThreeLogs();
        Assert.AreEqual(0, SlipTest("labels", "--folder", _folder, "--work", _work).Code);
        string flags = Path.Combine(_work, "flags.tsv"), sample = Path.Combine(_work, "sample.tsv"), summary = Path.Combine(_work, "summary.txt");
        File.WriteAllText(flags, File.ReadAllText(flags).Replace("\tAsh Brook\tAsh Brook\t- Ash Brook arrives at dusk.\t\t", "\tAsh Brook\tAsh Brook\t- Ash Brook arrives at dusk.\tyes\t"));
        File.WriteAllLines(sample, File.ReadAllLines(sample).Select((l, i) => i == 0 ? l : l[..l.LastIndexOf("\t\t", StringComparison.Ordinal)] + "\tno\t"));
        var withLines = SlipTest("labels-score", "--work", _work);
        Assert.AreEqual(0, withLines.Code, withLines.Err);
        StringAssert.Contains(File.ReadAllText(summary), LabelBacktest.TodaysRecords);

        var old = File.ReadAllLines(summary).Where(l => !l.StartsWith("campaigns read from: ", StringComparison.Ordinal) && l != LabelBacktest.TodaysRecords);
        File.WriteAllLines(summary, old);
        Assert.AreEqual(withLines.Out, SlipTest("labels-score", "--work", _work).Out);
        StringAssert.Contains(withLines.Out, "held-out flags to check: 1 (real 1, not real 0, unlabelled 0)\n");
    }

    /// <summary>Spec 043 US3: a work folder inside the copy or its logs is refused, and so is a copy that is not a DMC folder.</summary>
    [TestMethod]
    public void AWorkFolderInsideTheCopyIsRefused()
    {
        string copy = CopyWithRecords();
        ThreeLogs();
        foreach (string work in new[] { Path.Combine(copy, "trial"), Path.Combine(_home, "projects", Folders.Slug(copy), "trial") })
        {
            var (code, _, error) = SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", work);
            Assert.AreEqual(1, code);
            StringAssert.StartsWith(error, "slip-test: refused to write");
            Assert.IsFalse(File.Exists(Path.Combine(work, "flags.tsv")));
        }
        StringAssert.Contains(SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", Path.Combine(copy, "trial")).Err, $"it is inside {Folders.Full(copy)} or its Claude Code logs");
        string plain = DmcFolders.NewTemp();
        _more.Add(plain);
        Assert.AreEqual($"slip-test: {plain} is not a DMC folder\n", SlipTest("labels", "--folder", _folder, "--records-from", plain, "--work", _work).Err);
        // An empty or malformed path is refused in one line too, not with a stack trace (code review of PR #313).
        var empty = SlipTest("labels", "--folder", _folder, "--records-from", "", "--work", _work);
        Assert.AreEqual((1, "slip-test:  is not a DMC folder\n"), (empty.Code, empty.Err));
        var emptyFolder = SlipTest("labels", "--folder", "", "--work", _work);
        Assert.AreEqual((1, "slip-test:  is not a DMC folder\n"), (emptyFolder.Code, emptyFolder.Err));
    }

    /// <summary>Spec 043: a campaign that only the copy holds is still checked (code review of PR #313).</summary>
    [TestMethod]
    public void ACampaignOnlyTheCopyHoldsIsChecked()
    {
        string copy = CopyWithRecords();
        ThreeLogs();
        Directory.Delete(LabelFixtures.Root(_folder), recursive: true);
        var (code, output, error) = SlipTest("labels", "--folder", _folder, "--records-from", copy, "--work", _work);
        Assert.AreEqual(0, code, error);
        StringAssert.Contains(output, "watched edits checked (salt-hollow): 5\n");
    }

    /// <summary>Writes labelled sheets: so many checked flags real and not, and so many sampled edits that miss a name.</summary>
    /// <param name="real">Checked flags labelled yes.</param>
    /// <param name="notReal">Checked flags labelled no.</param>
    /// <param name="misses">Sampled edits labelled yes.</param>
    /// <param name="clean">Sampled edits labelled no.</param>
    /// <param name="eligible">The eligible unflagged edits the summary counts.</param>
    void Labelled(int real, int notReal, int misses, int clean, int eligible)
    {
        var flags = new List<string> { "id\theld\tcheck\tlog\ttime\tcampaign\tfile\ttool\tword\tpersons\tline\treal\tnote" };
        for (int i = 0; i < real + notReal; i++)
            flags.Add($"F{i + 1:000}\tyes\tyes\tb\tt\tc\tgame-state.md\tEdit\tW\tP\tline\t{(i < real ? "yes" : "no")}\t");
        flags.Add("F999\tno\tno\ta\tt\tc\tgame-state.md\tEdit\tW\tP\tline\tno\t");
        var sample = new List<string> { "id\tlog\ttime\tcampaign\tfile\ttool\tadded\treal\tnote" };
        for (int i = 0; i < misses + clean; i++)
            sample.Add($"S{i + 1:000}\tb\tt\tc\tgame-state.md\tEdit\tadded\t{(i < misses ? "Yes" : "no")}\t");
        File.WriteAllLines(Path.Combine(_work, "flags.tsv"), flags);
        File.WriteAllLines(Path.Combine(_work, "sample.tsv"), sample);
        File.WriteAllText(Path.Combine(_work, "summary.txt"), $"held out: play sessions started on or after 2026-11-18; seed 258\neligible unflagged edits, held out: {eligible}\n");
    }

    /// <summary>The score passes at eighty percent of twenty or more.</summary>
    [TestMethod]
    public void TheScorePassesAtEightyPercentOfTwentyOrMore()
    {
        Labelled(real: 17, notReal: 3, misses: 2, clean: 98, eligible: 400);
        var (code, output, error) = SlipTest("labels-score", "--work", _work);
        Assert.AreEqual(0, code, error);
        Assert.AreEqual("""
            held-out flags to check: 20 (real 17, not real 3, unlabelled 0)
            precision: 85.0% of 20 (90% interval 67.8% to 93.8%)
            pass line, 80.0% or more real of at least 20 checked flags: pass
            misses: 2 of 100 sampled unflagged edits add an unmet name (2.0%, 90% interval 0.7% to 5.9%); about 8 of 400 eligible edits (3 to 23)

            """.Replace("\r\n", "\n"), output);
        Assert.AreEqual(output, File.ReadAllText(Path.Combine(_work, "score.txt")));
    }

    /// <summary>The score fails below eighty percent.</summary>
    [TestMethod]
    public void TheScoreFailsBelowEightyPercent()
    {
        Labelled(real: 15, notReal: 5, misses: 0, clean: 0, eligible: 0);
        StringAssert.Contains(SlipTest("labels-score", "--work", _work).Out, "of at least 20 checked flags: fail\n");
    }

    /// <summary>Fewer than twenty checked flags are undecided.</summary>
    [TestMethod]
    public void FewerThanTwentyCheckedFlagsAreUndecided()
    {
        Labelled(real: 19, notReal: 0, misses: 0, clean: 0, eligible: 0);
        StringAssert.Contains(SlipTest("labels-score", "--work", _work).Out, "undecided: fewer than 20 checked flags; wait for more play\n");
    }

    /// <summary>An unlabelled flag leaves the trial unscored and a bad label is refused.</summary>
    [TestMethod]
    public void AnUnlabelledFlagLeavesTheTrialUnscoredAndABadLabelIsRefused()
    {
        Labelled(real: 20, notReal: 0, misses: 0, clean: 0, eligible: 0);
        string path = Path.Combine(_work, "flags.tsv");
        string text = File.ReadAllText(path);
        int at = text.IndexOf("\tline\tyes\t", StringComparison.Ordinal);
        File.WriteAllText(path, text[..at] + "\tline\t\t" + text[(at + "\tline\tyes\t".Length)..]);
        StringAssert.Contains(SlipTest("labels-score", "--work", _work).Out, "not scored: label every flag to check\n");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\tline\t\t", "\tline\tmaybe\t"));
        Assert.AreEqual("slip-test: flags.tsv F001: real is \"maybe\": write yes, no, or leave it empty\n", SlipTest("labels-score", "--work", _work).Err);
    }

    /// <summary>The score needs the sheets.</summary>
    [TestMethod]
    public void TheScoreNeedsTheSheets() =>
        StringAssert.StartsWith(SlipTest("labels-score", "--work", _work).Err, "slip-test: no flags.tsv in");
}
