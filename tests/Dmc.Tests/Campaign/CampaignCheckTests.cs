using System.Text;
using Dmc.Campaign;
using Dmc.Tests.Support;
using static Dmc.Tests.Retrieval.RetrievalFixtures;

namespace Dmc.Tests.Campaign;

/// <summary>
/// <see cref="CampaignCheck"/> on invented session logs (plan 063, issue #358): a stretch with no beat moved drifts, a
/// stretch that moves beats with no encounter stays steady, older logs are not judged on beats, the template comment's
/// sample lines are not counted, slips well above the earlier average drift, and the report stays small.
/// </summary>
[TestClass]
public sealed class CampaignCheckTests
{
    /// <summary>The test's DMC folder.</summary>
    string _root = "";

    /// <summary>Makes the DMC folder.</summary>
    [TestInitialize]
    public void MakeFolder() => _root = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());

    /// <summary>Deletes it.</summary>
    [TestCleanup]
    public void RemoveFolder() => DmcFolders.Delete(_root);

    /// <summary>The scene block comment of the template, as a log made after plan 063 carries it.</summary>
    const string NewComment = "<!--\n### Scene N: short title\n\n- Beat: the Arc plan beat this scene moved\n- Encounter: kind, objective, how it ended\n- `Slip: what was wrong`\n-->\n";

    /// <summary>The scene block comment of the template before plan 063: no Beat line.</summary>
    const string OldComment = "<!--\n### Scene N: short title\n\n- `Slip: what was wrong`\n-->\n";

    /// <summary>Writes <c>story/sessions/session-NNN.md</c> of campaign <c>c</c>.</summary>
    /// <param name="number">The session.</param>
    /// <param name="beats">Scenes that move a beat.</param>
    /// <param name="encounters">Scenes that hold an encounter.</param>
    /// <param name="slips">Slip lines.</param>
    /// <param name="scenes">Scenes in all, at least the larger of beats and encounters.</param>
    /// <param name="tracked">Whether the log comes from the template with Beat lines.</param>
    /// <param name="comment">The scene block comment, when it is neither of the two above.</param>
    /// <param name="open">Whether the Session end is still blank, as in a sitting still going on.</param>
    void Log(int number, int beats = 0, int encounters = 0, int slips = 0, int scenes = 2, bool tracked = true,
        string? comment = null, bool open = false)
    {
        var text = new StringBuilder($"# Session {number}\n\n## Scenes\n\n{comment ?? (tracked ? NewComment : OldComment)}\n");
        for (int i = 1; i <= scenes; i++)
        {
            text.Append($"### Scene {i}: a scene (somewhere)\n\n- What happened.\n");
            if (i <= beats)
                text.Append("- Beat: the antagonist's first sign\n");
            if (i <= encounters)
                text.Append("- Encounter: ambush, daring escape, won\n");
            text.Append('\n');
        }
        for (int i = 0; i < slips; i++)
            text.Append("- `Slip: a wrong name (canon)`\n");
        text.Append($"\n## Session end\n\n- **Where we stopped**:{(open ? "" : " the gate")}\n- **Loose ends from this session**: none\n");
        Write(_root, $"adventures/c/story/sessions/session-{number:000}.md", text.ToString());
    }

    /// <summary>The report of campaign <c>c</c>.</summary>
    List<string> Report() => CampaignCheck.Report("c", CampaignCheck.Logs(Path.Combine(_root, "adventures", "c")));

    /// <summary>The last line, the verdict.</summary>
    string Verdict() => Report()[^1];

    /// <summary>Three sessions in a row with no Beat line drift, even with encounters in them.</summary>
    [TestMethod]
    public void ThreeSessionsWithNoBeatDrift()
    {
        Log(1, beats: 1, encounters: 1);
        Log(2, beats: 1);
        Log(3, encounters: 1);
        Log(4);
        Log(5, encounters: 1);
        Assert.AreEqual("check: drifting (no beat moved in 3 sessions)", Verdict());
    }

    /// <summary>A stretch that moves beats with no encounter at all is steady: encounters are never a reason.</summary>
    [TestMethod]
    public void BeatsWithNoEncounterAreSteady()
    {
        for (int s = 1; s <= 8; s++)
            Log(s, beats: 1);
        Assert.AreEqual("check: steady", Verdict());
        StringAssert.Contains(string.Join("\n", Report()), "since the last encounter: none yet");
    }

    /// <summary>Logs from before Beat lines are not judged on beats, and say so.</summary>
    [TestMethod]
    public void OlderLogsAreNotJudgedOnBeats()
    {
        for (int s = 1; s <= 5; s++)
            Log(s, tracked: false);
        var report = Report();
        Assert.AreEqual("check: steady", report[^1]);
        Assert.Contains("s5: 2 scenes, 0 slips (no Beat lines yet)", report);
    }

    /// <summary>A window holding an older log is not judged on beats; once three new logs have no beat, it drifts.</summary>
    [TestMethod]
    public void AMixedWindowWaitsForThreeNewLogs()
    {
        Log(1, tracked: false);
        Log(2, tracked: false);
        Log(3);
        Log(4);
        Assert.AreEqual("check: steady", Verdict());
        Log(5);
        Assert.AreEqual("check: drifting (no beat moved in 3 sessions)", Verdict());
    }

    /// <summary>The template comment's sample lines (a scene heading, Beat, Encounter, Slip) are not counted.</summary>
    [TestMethod]
    public void TheCommentsSampleLinesAreNotCounted()
    {
        Log(1, scenes: 0);
        var log = CampaignCheck.Logs(Path.Combine(_root, "adventures", "c")).Single();
        Assert.AreEqual(new CampaignCheck.Log(1, 0, 0, 0, 0, true), log);
    }

    /// <summary>Slips of at least 1 a session and twice the earlier average drift; a steady rate does not.</summary>
    [TestMethod]
    public void SlipsWellAboveTheEarlierAverageDrift()
    {
        for (int s = 1; s <= 4; s++)
            Log(s, beats: 1, slips: 1);
        for (int s = 5; s <= 7; s++)
            Log(s, beats: 1, slips: 1);
        Assert.AreEqual("check: steady", Verdict());
        for (int s = 8; s <= 10; s++)
            Log(s, beats: 1, slips: 3);
        Assert.AreEqual("check: drifting (slips up)", Verdict());
    }

    /// <summary>A campaign with no logs is steady and says so.</summary>
    [TestMethod]
    public void NoLogsYet()
    {
        Directory.CreateDirectory(Path.Combine(_root, "adventures", "c"));
        CollectionAssert.AreEqual(new[] { "check: c: no session logs yet", "check: steady" }, Report());
    }

    /// <summary>The report lists the last six sessions and stays within 1,000 bytes, with both reasons and long numbers.</summary>
    [TestMethod]
    public void TheReportIsSmall()
    {
        for (int s = 991; s <= 1010; s++)
            Log(s, encounters: 3, slips: s > 1007 ? 9 : 0, scenes: 12);
        var report = Report();
        Assert.HasCount(10, report);
        StringAssert.StartsWith(report[0], "check: c, sessions 1005 to 1010");
        Assert.AreEqual("check: drifting (no beat moved in 3 sessions; slips up)", report[^1]);
        Assert.IsLessThanOrEqualTo(1000, Encoding.UTF8.GetByteCount(string.Join("\n", report)));
    }

    /// <summary>A sitting that played no scene, and one still going on, are shown but not judged.</summary>
    [TestMethod]
    public void EmptyAndOpenSittingsAreNotJudged()
    {
        Log(1, beats: 1);
        Log(2, scenes: 0);
        Log(3, scenes: 0);
        Log(4, scenes: 0);
        Assert.AreEqual("check: steady", Verdict());
        Log(5);
        Log(6);
        Log(7, open: true);
        var report = Report();
        Assert.AreEqual("check: steady", report[^1]);
        Assert.Contains("s7: 2 scenes, 0 beats, 0 encounters, 0 slips (in progress)", report);
        Log(7);
        Assert.AreEqual("check: drifting (no beat moved in 3 sessions)", Verdict());
    }

    /// <summary>Beat lines in bold, with a citation, in lower case or with no list mark all count.</summary>
    [TestMethod]
    public void BeatLinesInOtherFormsCount()
    {
        Write(_root, "adventures/c/story/sessions/session-001.md",
            "# Session 1\n\n" + NewComment + "\n### Scene 1: a\n\n- **Beat:** the north moves\n- Beat (s1.1): the letter\n"
            + "- `beat: the oath`\nBeat: the gate\n- _Encounter_: chase, catch him, lost\n- **Slip**: a name (canon)\n- Beaten: not a beat\n");
        var log = CampaignCheck.Logs(Path.Combine(_root, "adventures", "c")).Single();
        Assert.AreEqual((4, 1, 1), (log.Beats, log.Encounters, log.Slips));
    }

    /// <summary>A line whose whole value is "none" is not counted, in any form; one that only starts with the word is (plan 409).</summary>
    [TestMethod]
    public void ALineThatSaysNoneIsNotCounted()
    {
        Write(_root, "adventures/c/story/sessions/session-001.md",
            "# Session 1\n\n" + NewComment + "\n### Scene 1: a\n\n- Slip: none.\n- Slip: none\n- `Slip: None.`\n- **Slip:** none\n- **Slip**: *none*.\n"
            + "- Beat: none\n- Encounter: None.\n- Slip: none of them knew her name (canon)\n");
        var log = CampaignCheck.Logs(Path.Combine(_root, "adventures", "c")).Single();
        Assert.AreEqual((0, 0, 1), (log.Beats, log.Encounters, log.Slips));
        Assert.IsTrue(log.SlipsTracked, "a log that says none tracks slips");
    }

    /// <summary>Logs from before the template's Slip line are left out of the earlier slip average.</summary>
    [TestMethod]
    public void LogsBeforeSlipLinesAreNotAveraged()
    {
        for (int s = 1; s <= 5; s++)
            Log(s, beats: 1, comment: "<!--\n### Scene N: short title\n-->\n");
        for (int s = 6; s <= 8; s++)
            Log(s, beats: 1, slips: 1);
        Assert.AreEqual("check: steady", Verdict());
        StringAssert.Contains(string.Join("\n", Report()), "slips: 1.0 a session in the last 3\n");
    }

    /// <summary>A log whose number does not fit is skipped, not a crash.</summary>
    [TestMethod]
    public void AnOversizedSessionNumberIsSkipped()
    {
        Log(1, beats: 1);
        Write(_root, "adventures/c/story/sessions/session-99999999999.md", "# Session\n");
        Assert.AreEqual(1, CampaignCheck.Logs(Path.Combine(_root, "adventures", "c")).Single().Number);
    }
}
