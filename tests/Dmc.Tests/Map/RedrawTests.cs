using Dmc.Commands;
using Dmc.Maps;
using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// <c>dmc redraw</c>, the Stop hook's command, against a temporary toolkit folder with one active campaign: it redraws
/// the map the player's page shows only when it changed, says nothing otherwise, reports a refused file, and a slip in the
/// reply the hook passes (plan 384), with exit code 2, and never loops (<c>stop_hook_active</c>). What the reply check
/// reports is tested in <c>ReplyCheckTests</c>; the hook as Claude Code runs it, with the published binary, in
/// <c>ToolkitTests</c>.
/// </summary>
[TestClass]
public sealed class RedrawTests
{
    /// <summary>The temporary toolkit root, which holds <c>adventures/</c>.</summary>
    string _root = "";

    /// <summary>The active campaign's <c>maps/</c> folder.</summary>
    string _maps = "";

    /// <summary>
    /// Creates a toolkit folder with an active campaign called <c>test</c> and the goblin hall and standard scene in its
    /// <c>maps/</c>, both dated a minute back, so that they are older than any drawing the tests make.
    /// </summary>
    [TestInitialize]
    public void MakeRoot()
    {
        _root = Path.Combine(Path.GetTempPath(), "dmc-tests-" + Guid.NewGuid().ToString("N"));
        _maps = Path.Combine(_root, "adventures", "test", "maps");
        Directory.CreateDirectory(_maps);
        File.WriteAllText(Path.Combine(_root, "adventures", ".active-campaign"), "test\n");
        WriteFile(_maps, "goblin-hall.json", Place());
        WriteFile(_maps, "live.json", Scene());
        foreach (string name in new[] { "goblin-hall.json", "live.json" })
            File.SetLastWriteTimeUtc(InMaps(name), DateTime.UtcNow.AddSeconds(-60));
    }

    /// <summary>Deletes the toolkit folder.</summary>
    [TestCleanup]
    public void RemoveRoot() => Directory.Delete(_root, recursive: true);

    /// <summary>The URLs the redraws asked to open; no real browser is started.</summary>
    readonly List<string> _opened = [];

    /// <summary>Run <c>dmc redraw</c> in this process against the temporary toolkit, with this hook input.</summary>
    ProcessResult Redraw(string stdin = "{\"stop_hook_active\": false}") =>
        DmcRunner.InProcess(["redraw"], stdin, [new RedrawCommand(_root, _opened.Add)]);

    /// <summary>Run <c>dmc redraw</c> and check, from that one run, that it exited 0 and printed nothing at all.</summary>
    void AssertSilent(string stdin = "{\"stop_hook_active\": false}", string? because = null)
    {
        var result = Redraw(stdin);
        Assert.AreEqual(0, result.ExitCode, $"{because}: {result}");
        Assert.AreEqual("", result.Stdout + result.Stderr, because);
    }

    /// <summary>The path of a file in <c>maps/</c>.</summary>
    string InMaps(string name) => Path.Combine(_maps, name);

    /// <summary>The text of <c>live-data.js</c>, the picture the page shows.</summary>
    string Data() => File.ReadAllText(InMaps("live-data.js"));

    /// <summary>The lines of <c>live-source.txt</c>.</summary>
    string[] Record() => File.ReadAllLines(InMaps("live-source.txt")).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

    /// <summary>Draws a file as <c>dmc map</c> does, so the page and the record exist.</summary>
    void Draw(string name, params string[] more) =>
        Assert.AreEqual(0, DmcRunner.InProcess(["map", InMaps(name), .. more]).ExitCode);

    /// <summary>
    /// Rewrites a map file after the drawing, as an edit would: the picture is dated ten seconds back first, so that the
    /// file is newer than it without being dated in the future (a redraw has to be able to catch up with it).
    /// </summary>
    void Edit(string name, object data)
    {
        File.SetLastWriteTimeUtc(InMaps("live-data.js"), DateTime.UtcNow.AddSeconds(-10));
        WriteFile(_maps, name, data);
    }

    /// <summary>The standard scene with this title, so that a redraw shows in the data.</summary>
    static PyDict Moved(string title)
    {
        var scene = Scene();
        scene["title"] = title;
        return scene;
    }

    /// <summary>A scene with a wall where a creature stands, which <c>dmc map</c> refuses.</summary>
    static PyDict Refused()
    {
        var scene = Scene();
        scene["tokens"] = Arr(Obj(("id", "@"), ("name", "Thorin"), ("at", "A1")));
        return scene;
    }

    [TestMethod]
    public void AMapDrawnByDmcMapIsRecordedWithItsBasePlace()
    {
        Draw("live.json");
        CollectionAssert.AreEqual(new[] { "live.json", "goblin-hall.json" }, Record());
        WriteFile(_maps, "test-bout.json", Place());
        Draw("test-bout.json");
        CollectionAssert.AreEqual(new[] { "test-bout.json" }, Record());
        // --measure draws nothing and records nothing.
        Assert.AreEqual(0, DmcRunner.InProcess(["map", InMaps("live.json"), "--measure", "B2", "E2"]).ExitCode);
        CollectionAssert.AreEqual(new[] { "test-bout.json" }, Record());
    }

    [TestMethod]
    public void NothingChangedMeansNoOutputAndNoDrawing()
    {
        Draw("live.json");
        string before = Data();
        var stamp = File.GetLastWriteTimeUtc(InMaps("live-data.js"));
        AssertSilent();
        Assert.AreEqual(before, Data());
        Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(InMaps("live-data.js")));
    }

    [TestMethod]
    public void AnUnchangedSceneIsNotEvenParsed()
    {
        Draw("live.json");
        // Garbage that is older than the picture: only modification times are looked at, so nothing is said.
        File.WriteAllText(InMaps("live.json"), "not json");
        File.SetLastWriteTimeUtc(InMaps("live.json"), DateTime.UtcNow.AddSeconds(-60));
        File.WriteAllText(InMaps("goblin-hall.json"), "not json either");
        File.SetLastWriteTimeUtc(InMaps("goblin-hall.json"), DateTime.UtcNow.AddSeconds(-60));
        AssertSilent();
    }

    [TestMethod]
    public void AChangedFileIsDrawnAgainInSilence()
    {
        Draw("live.json");
        Edit("live.json", Moved("After the move"));
        AssertSilent();
        StringAssert.Contains(Data(), "After the move");
        // Drawn: the next call finds nothing to do.
        string drawn = Data();
        AssertSilent();
        Assert.AreEqual(drawn, Data());
    }

    /// <summary>
    /// The files <c>dmc map</c> writes are LF on every platform, so a campaign's map files are the same bytes on Windows and
    /// Linux and git sees no line-ending change (spec 018 FR-003).
    /// </summary>
    [TestMethod]
    public void TheMapFilesAreWrittenWithLfOnEveryPlatform()
    {
        Draw("live.json");
        foreach (string name in new[] { "live.html", "live-data.js", "live-source.txt" })
        {
            byte[] bytes = File.ReadAllBytes(InMaps(name));
            Assert.IsNotEmpty(bytes, name);
            Assert.AreEqual(-1, Array.IndexOf(bytes, (byte)0x0D), name + " holds a CR");
        }
    }

    [TestMethod]
    public void LiveJsonIsDrawnWhateverThePageShowedBefore()
    {
        WriteFile(_maps, "test-bout.json", Moved("Bout"));
        Draw("test-bout.json");
        Edit("live.json", Moved("The fight"));
        AssertSilent();
        StringAssert.Contains(Data(), "The fight");
        CollectionAssert.AreEqual(new[] { "live.json", "goblin-hall.json" }, Record(), "the record follows the drawing");
    }

    [TestMethod]
    public void AMapDrawnByHandIsFollowedWhileLiveJsonIsUnchanged()
    {
        WriteFile(_maps, "test-bout.json", Moved("Bout"));
        Draw("test-bout.json");
        AssertSilent();
        Edit("test-bout.json", Moved("Bout, round 2"));
        AssertSilent();
        StringAssert.Contains(Data(), "Bout, round 2");
        CollectionAssert.AreEqual(new[] { "test-bout.json", "goblin-hall.json" }, Record());
    }

    [TestMethod]
    public void ANewerBasePlaceDrawsTheSceneAgain()
    {
        Draw("live.json");
        var place = Place();
        place["title"] = "Goblin hall, flooded";
        Edit("goblin-hall.json", place);
        AssertSilent();
        StringAssert.Contains(Data(), "Goblin hall, flooded");
    }

    [TestMethod]
    public void ABasePlaceInASubfolderIsResolvedAsLoadingAMapDoes()
    {
        Directory.CreateDirectory(InMaps("places"));
        WriteFile(InMaps("places"), "hall.json", Place());
        var scene = Scene();
        scene["base"] = "places/hall";
        WriteFile(_maps, "live.json", scene);
        File.SetLastWriteTimeUtc(InMaps("live.json"), DateTime.UtcNow.AddSeconds(-60));
        Draw("live.json");
        CollectionAssert.AreEqual(new[] { "live.json", "places/hall.json" }, Record());
        var place = Place();
        place["title"] = "Hall in a subfolder";
        File.SetLastWriteTimeUtc(InMaps("live-data.js"), DateTime.UtcNow.AddSeconds(-10));
        WriteFile(InMaps("places"), "hall.json", place);
        AssertSilent();
        StringAssert.Contains(Data(), "Hall in a subfolder");
    }

    [TestMethod]
    public void APageDrawnBeforeTheRecordExistedFollowsLiveJson()
    {
        Draw("live.json");
        File.Delete(InMaps("live-source.txt"));
        Edit("live.json", Moved("Old page"));
        AssertSilent();
        StringAssert.Contains(Data(), "Old page");
    }

    [TestMethod]
    public void ARecordThatPointsOutsideMapsIsIgnored()
    {
        Draw("live.json");
        File.WriteAllText(InMaps("live-source.txt"), "..\\..\\outside.json\n");
        Edit("live.json", Moved("Stayed inside"));
        AssertSilent();
        StringAssert.Contains(Data(), "Stayed inside");
    }

    [TestMethod]
    public void ThePictureIsRefreshedOnlyWhenOneAlreadySitsBesideThePage()
    {
        Draw("live.json");
        Edit("live.json", Moved("No picture yet"));
        AssertSilent();
        Assert.IsFalse(File.Exists(InMaps("live.png")), "redraw does not start writing pictures");

        Draw("live.json", "--png");
        Assert.IsTrue(File.Exists(InMaps("live.png")));
        File.SetLastWriteTimeUtc(InMaps("live.png"), DateTime.UtcNow.AddSeconds(-30));
        Edit("live.json", Moved("With a picture"));
        AssertSilent();
        Assert.IsTrue(File.GetLastWriteTimeUtc(InMaps("live.png")) > DateTime.UtcNow.AddSeconds(-20), "live.png was written again");
    }

    [TestMethod]
    public void ARefusedFileIsOneLineOnStderrAndExitCodeTwo()
    {
        Draw("live.json");
        string before = Data();
        Edit("live.json", Refused());
        var result = Redraw();
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout);
        Assert.HasCount(1, result.StderrLines, result.Stderr);
        StringAssert.StartsWith(result.Stderr, "dmc redraw: live.json was not drawn");
        StringAssert.Contains(result.Stderr, "is on A1, which is a wall");
        StringAssert.EndsWith(result.Stderr.Trim(), "Fix it now; if it is still refused it will be reported again when your next reply ends.");
        Assert.AreEqual(before, Data(), "a refused file draws nothing");
        // Still refused and still newer than the picture: the next reply reports it again.
        Assert.AreEqual(2, Redraw().ExitCode);
    }

    [TestMethod]
    public void AStopHookThatIsAlreadyActiveNeverBlocksAgainButTheNextTurnDoes()
    {
        Draw("live.json");
        Edit("live.json", Refused());
        AssertSilent("{\"stop_hook_active\": true}", "a second refusal in the same turn is not reported");
        // The file is still newer than the picture, so the next turn's Stop hook reports it.
        Assert.AreEqual(2, Redraw("{\"stop_hook_active\": false}").ExitCode);

        // The corrected file is drawn even when a Stop hook is active: that is the reply after the one-line report.
        Edit("live.json", Moved("Corrected"));
        AssertSilent("{\"stop_hook_active\": true}");
        StringAssert.Contains(Data(), "Corrected");
    }

    [TestMethod]
    public void RunByHandAtATerminalItDoesNotWaitForInput()
    {
        Draw("live.json");
        Edit("live.json", Refused());
        using var output = new StringWriter { NewLine = "\n" };
        using var errors = new StringWriter { NewLine = "\n" };
        int exitCode = CommandLine.Run(["redraw"], new Io(new UnreadableInput(), output, errors, InIsTerminal: true), [new RedrawCommand(_root, _opened.Add)]);
        Assert.AreEqual(2, exitCode, "by hand it acts as if stop_hook_active were false");
        Assert.AreEqual("", output.ToString());
        Assert.HasCount(1, errors.ToString().TrimEnd().Split('\n'));
    }

    /// <summary>Standard input at a terminal: reading it would wait for a person, so a test fails if the command tries.</summary>
    sealed class UnreadableInput : TextReader
    {
        /// <summary>Fails the test: nothing may wait for a terminal.</summary>
        public override string ReadToEnd() => throw new InvalidOperationException("dmc redraw read a terminal");

        /// <summary>Fails the test: nothing may wait for a terminal.</summary>
        public override int Peek() => throw new InvalidOperationException("dmc redraw read a terminal");

        /// <summary>Fails the test: nothing may wait for a terminal.</summary>
        public override int Read() => throw new InvalidOperationException("dmc redraw read a terminal");
    }

    [TestMethod]
    public void TheFirstMapOfAFightIsDrawnAndOpenedWhenThereIsNoPage()
    {
        AssertSilent();
        Assert.IsTrue(File.Exists(InMaps("live-data.js")));
        Assert.HasCount(1, _opened);
        Assert.EndsWith("/live.html", _opened[0]);
        AssertSilent(because: "nothing changed");
        Assert.HasCount(1, _opened);
    }

    [TestMethod]
    public void SwitchingFromAnotherMapToTheSceneOpensThePageOnce()
    {
        Draw("goblin-hall.json");
        Edit("live.json", Moved("Bout"));
        AssertSilent();
        StringAssert.Contains(Data(), "Bout");
        Assert.HasCount(1, _opened);
        Edit("live.json", Moved("Round two"));
        AssertSilent();
        StringAssert.Contains(Data(), "Round two");
        Assert.HasCount(1, _opened, "the page already showed the scene");
    }

    [TestMethod]
    public void RedrawingTheMapTheLastDrawingShowedOpensNothing()
    {
        Draw("live.json");
        Edit("live.json", Moved("Moved"));
        AssertSilent();
        StringAssert.Contains(Data(), "Moved");
        Assert.IsEmpty(_opened);
        Draw("goblin-hall.json");
        File.SetLastWriteTimeUtc(InMaps("live-data.js"), DateTime.UtcNow.AddSeconds(-10));
        File.SetLastWriteTimeUtc(InMaps("live.json"), DateTime.UtcNow.AddSeconds(-60));
        WriteFile(_maps, "goblin-hall.json", Place());
        AssertSilent();
        Assert.IsEmpty(_opened);
    }

    [TestMethod]
    public void NoActiveCampaignOrNoPageYetMeansSilenceAndNoFiles()
    {
        File.Delete(InMaps("live.json"));
        AssertSilent(because: "no page and no live.json");
        Assert.IsFalse(File.Exists(InMaps("live-data.js")));
        Assert.IsEmpty(_opened);
        WriteFile(_maps, "live.json", Scene());
        File.SetLastWriteTimeUtc(InMaps("live.json"), DateTime.UtcNow.AddSeconds(-60));

        Draw("live.json");
        File.Delete(Path.Combine(_root, "adventures", ".active-campaign"));
        Edit("live.json", Moved("Unseen"));
        AssertSilent(because: "no active campaign");
        Assert.DoesNotContain("Unseen", Data());

        // A name that is a path, an empty file, and a campaign folder that does not exist.
        foreach (string name in new[] { "../test", "", "\n", "missing" })
        {
            File.WriteAllText(Path.Combine(_root, "adventures", ".active-campaign"), name);
            AssertSilent(because: name);
        }
        Assert.DoesNotContain("Unseen", Data());
    }

    [TestMethod]
    public void BadInputOnStdinIsNotAnError()
    {
        Draw("live.json");
        Edit("live.json", Moved("Any input"));
        foreach (string input in new[] { "", "not json", "[]", "{\"stop_hook_active\": \"yes\"}" })
            AssertSilent(input, input);
        StringAssert.Contains(Data(), "Any input");
    }

    /// <summary>
    /// Gives the active campaign a record of Watchman Hess (she/her) and Pip on the Present line, so the reply check
    /// (plan 384) has someone to check a reply against.
    /// </summary>
    void HessRecords()
    {
        string records = Path.Combine(_root, "adventures", "test", "records");
        Directory.CreateDirectory(records);
        File.WriteAllText(Path.Combine(records, "minor-npcs.json"),
            """{ "notes": [], "minor": [ { "name": "Watchman Hess", "pronouns": "she/her", "role": "militia watchman", "source": "setup" } ] }""");
        File.WriteAllText(Path.Combine(_root, "adventures", "test", "game-state.md"), "# Game state\n\n## Scene\n\n- **Present**: Pip, Watchman Hess\n");
    }

    /// <summary>The hook's input with this reply as <c>last_assistant_message</c>.</summary>
    /// <param name="reply">The reply.</param>
    /// <param name="active">The value of <c>stop_hook_active</c>.</param>
    static string Reply(string reply, bool active = false) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["stop_hook_active"] = active, ["last_assistant_message"] = reply });

    /// <summary>A line of Pip's with "he" for Hess (s4).</summary>
    const string Slip = "Pip is out of breath. \"And Hess was up there with me, and he says he saw something go into the breath-hole.\"";

    /// <summary>A slip in the hook's <c>last_assistant_message</c> is one line on standard error, with exit code 2.</summary>
    [TestMethod]
    public void ASlipInTheReplyIsOneLineAndExitCodeTwo()
    {
        HessRecords();
        var result = Redraw(Reply(Slip));
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout);
        Assert.HasCount(1, result.StderrLines, result.Stderr);
        StringAssert.StartsWith(result.Stderr, "dmc redraw: check your last reply: \"he\" for Watchman Hess, who is she/her: ");
        StringAssert.EndsWith(result.Stderr.Trim(), "If a line is wrong, give the player the corrected line now; if it is right, end your turn without a word.");
    }

    /// <summary>A right reply, a hook input with no reply, and a slip while <c>stop_hook_active</c> is true all exit 0 with nothing printed.</summary>
    [TestMethod]
    public void TheReplyCheckIsQuietWhenNothingIsWrongOrTheHookIsActive()
    {
        HessRecords();
        AssertSilent(Reply(Slip.Replace(" he ", " she ")), "a right pronoun");
        AssertSilent(Reply(Slip, active: true), "the reply after a report is not checked again");
        AssertSilent("{\"stop_hook_active\": false}", "no reply in the input");
        AssertSilent(Reply(Slip.Replace("Hess", "Hesk")), "no one the files know");
        File.Delete(Path.Combine(_root, "adventures", ".active-campaign"));
        AssertSilent(Reply(Slip), "no active campaign");
    }

    /// <summary>A refused map file and a slip in the same reply are two lines, with exit code 2.</summary>
    [TestMethod]
    public void ARefusedMapAndASlipAreTwoLines()
    {
        HessRecords();
        Draw("live.json");
        Edit("live.json", Refused());
        var result = Redraw(Reply(Slip));
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        Assert.HasCount(2, result.StderrLines, result.Stderr);
        StringAssert.StartsWith(result.StderrLines[0], "dmc redraw: live.json was not drawn");
        StringAssert.StartsWith(result.StderrLines[1], "dmc redraw: check your last reply:");
    }

    [TestMethod]
    public void StopHookActiveIsReadFromTheJson()
    {
        Assert.IsTrue(RedrawCommand.StopHookActive("{\"stop_hook_active\": true, \"cwd\": \"x\"}"));
        foreach (string input in new[] { "{\"stop_hook_active\": false}", "{}", "", "  ", "[]", "[true]", "\"stop_hook_active\"", "{\"stop_hook_active\": 1}", "{" })
            Assert.IsFalse(RedrawCommand.StopHookActive(input), input);
    }

    /// <summary>
    /// The fight map checked against the Combat tracker when the reply ends (plan 383, issue #381): a disagreement is one
    /// line and exit 2, after the map is drawn, whether or not the map changed; not again in a turn the hook already
    /// continued; and nothing with no fight, or once the files agree.
    /// </summary>
    [TestMethod]
    public void AFightMapThatDisagreesWithTheTrackerIsReported()
    {
        string campaign = Path.Combine(_root, "adventures", "test");
        FightFixtures.Write(campaign, FightFixtures.GameState(), FightFixtures.BarnMap(("initiative", null), ("current", null)));
        var reported = Redraw();
        Assert.AreEqual(2, reported.ExitCode, reported.ToString());
        Assert.AreEqual("", reported.Stdout);
        CollectionAssert.AreEqual(new[] { "dmc redraw: the map and the Combat tracker disagree: the map has no turn order (\"initiative\") while the tracker's 7 combatants on it have one. Fix whichever is wrong now; if that moves someone you narrated, say so in a line." }, reported.StderrLines);
        StringAssert.Contains(Data(), "The gable barn", "the map is drawn all the same");

        AssertSilent("{\"stop_hook_active\": true}", "the hook already continued this turn");
        Assert.AreEqual(2, Redraw().ExitCode, "a map that has not changed is checked too: the tracker may have moved on");

        File.WriteAllText(Path.Combine(campaign, "game-state.md"), FightFixtures.NoFight);
        AssertSilent(because: "no fight");
        FightFixtures.Write(campaign, FightFixtures.GameState(), FightFixtures.BarnMap());
        AssertSilent(because: "the files agree");
    }

    /// <summary>The page's party tabs (plan 394, issue #395): built once the page exists, again only when a party file changes, never with a word.</summary>
    [TestMethod]
    public void ThePartyTabsAreBuiltWhileThePageExists()
    {
        string campaign = Path.Combine(_root, "adventures", "test");
        string party = InMaps(PartyPage.DataFile);
        File.WriteAllText(Path.Combine(campaign, "game-state.md"), "# Game state\n\n## Party status\n\n### Pip\n\n- **HP**: 7 / 9 (temp 0)\n");
        File.Delete(InMaps("live.json"));
        AssertSilent(because: "no page and no scene");
        Assert.IsFalse(File.Exists(party), "no page, no tabs");

        WriteFile(_maps, "live.json", Scene());
        Draw("live.json");
        AssertSilent(because: "the tabs are built");
        StringAssert.Contains(File.ReadAllText(party), "[7, 9, 0]");

        File.SetLastWriteTimeUtc(party, DateTime.UtcNow.AddSeconds(-10));
        File.WriteAllText(Path.Combine(campaign, "game-state.md"), "# Game state\n\n## Party status\n\n### Pip\n\n- **HP**: 3 / 9 (temp 0)\n");
        AssertSilent("{\"stop_hook_active\": true}", "built in a continued turn too");
        StringAssert.Contains(File.ReadAllText(party), "[3, 9, 0]");
    }

    /// <summary>
    /// A member whose combat sheet the page cannot draw (plan 405): in a campaign at the standard that has it, one line and
    /// exit 2 once a turn until it is written; nothing below that standard; and a closed campaign gets no tabs.
    /// </summary>
    [TestMethod]
    public void AMissingCombatSheetIsReportedUntilItIsWritten()
    {
        string campaign = Path.Combine(_root, "adventures", "test");
        CombatFixtures.Write(campaign);
        string bram = Path.Combine(campaign, "records", "bram.json");
        File.WriteAllText(bram, CombatFixtures.Bram(combat: null));
        Draw("live.json");
        File.WriteAllText(Path.Combine(campaign, ".standard"), "22\n");
        AssertSilent(because: "the campaign's migration has not run");

        File.WriteAllText(Path.Combine(campaign, ".standard"), "23\n");
        var reported = Redraw();
        Assert.AreEqual(2, reported.ExitCode, reported.ToString());
        StringAssert.StartsWith(reported.StderrLines.Single(), "dmc redraw: the map page cannot show the combat sheet of Bram: records/bram.json has no combat. Write each record's combat now");
        AssertSilent("{\"stop_hook_active\": true}", "the hook already continued this turn");

        File.WriteAllText(bram, CombatFixtures.Bram());
        AssertSilent(because: "it is written");
        StringAssert.Contains(File.ReadAllText(InMaps(PartyPage.DataFile)), "Precision Attack");

        File.Delete(InMaps(PartyPage.DataFile));
        File.WriteAllText(Path.Combine(campaign, ".closed"), "closed\n");
        AssertSilent(because: "a closed campaign");
        Assert.IsFalse(File.Exists(InMaps(PartyPage.DataFile)));
    }

    /// <summary>A page an older <c>dmc</c> wrote is replaced when a reply ends, so an update reaches it without a redraw of the map (plan 405).</summary>
    [TestMethod]
    public void APageOfAnotherVersionIsReplaced()
    {
        Draw("live.json");
        File.WriteAllText(InMaps("live.html"), "<p>an older page</p>");
        AssertSilent(because: "the page is replaced without a word");
        StringAssert.Contains(File.ReadAllText(InMaps("live.html")), MapPage.Version);
    }
}
