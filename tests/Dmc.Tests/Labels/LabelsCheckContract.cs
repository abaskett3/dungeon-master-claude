using Dmc.Tests.Support;

namespace Dmc.Tests.Labels;

/// <summary>
/// <c>dmc labels check</c>, the check for DM labels in changes the player can see (spec 039 User Stories 1 to 3,
/// contracts/dmc-labels.md, tasks T005 and T006), in this process and through the published binary: an edit of a watched
/// file that adds a name the player has not met is refused in one line with exit code 2; a name met through a row from
/// the PC, the PC's sheet, the player's words or quoted speech stands; anything else passes silently.
/// </summary>
public abstract class LabelsCheckContract
{
    /// <summary>Run <c>dmc labels check</c> with this on stdin.</summary>
    protected abstract ProcessResult Check(string stdin);

    /// <summary>Run <c>dmc labels</c> with these arguments and this on stdin (spec 046: <c>check --shadow</c>).</summary>
    protected abstract ProcessResult Labels(string[] args, string stdin);

    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>The campaign folder in it.</summary>
    string Root => LabelFixtures.Root(_folder);

    /// <summary>The game state's full path.</summary>
    string GameState => Path.Combine(Root, "game-state.md");

    /// <summary>A fresh copy of the fixture for each test.</summary>
    [TestInitialize]
    public void Start() => _folder = LabelFixtures.NewFolder();

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>The hook's result for an Edit of the game state that adds a line.</summary>
    /// <param name="line">The line added.</param>
    /// <param name="log">The session's log; null for none.</param>
    ProcessResult AddToGameState(string line, string? log = null) =>
        Check(LabelFixtures.Edit(_folder, GameState, "- **Present**: Wren, Tobin\n", "- **Present**: Wren, Tobin\n" + line + "\n", log));

    /// <summary>Asserts a refusal: exit code 2, nothing on stdout, one line on stderr that starts so.</summary>
    /// <param name="result">The result.</param>
    /// <param name="start">How the line starts.</param>
    static void Refused(ProcessResult result, string start)
    {
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout);
        Assert.HasCount(1, result.StderrLines, result.ToString());
        StringAssert.StartsWith(result.Stderr, start);
    }

    /// <summary>Asserts the edit stands: exit code 0 and no output.</summary>
    /// <param name="result">The result.</param>
    static void Stands(ProcessResult result)
    {
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout + result.Stderr, result.ToString());
    }

    /// <summary>An unmet full name is refused in one line.</summary>
    [TestMethod]
    public void AnUnmetFullNameIsRefusedInOneLine()
    {
        var result = AddToGameState("- Mossa Venn is at the foot of the hill.");
        Refused(result, "dmc labels: game-state.md: \"Mossa Venn\" is your label for Mossa Venn, and the player has not met that name: no row from Wren Talloway has it");
        StringAssert.Contains(result.Stderr, "Describe the person as Wren Talloway knows them; if Wren Talloway has learned the name in play, first add the row from Wren Talloway with its source.");
    }

    /// <summary>A part of a full name is a label.</summary>
    [TestMethod]
    public void APartOfAFullNameIsALabel() =>
        Refused(AddToGameState("- Mossa waits."), "dmc labels: game-state.md: \"Mossa\" is your label for Mossa Venn");

    /// <summary>A name row is a label and the minor table too.</summary>
    [TestMethod]
    public void ANameRowIsALabelAndTheMinorTableToo()
    {
        Refused(AddToGameState("- The Grey Widow waits."), "dmc labels: game-state.md: \"the Grey Widow\" is your label for Mossa Venn");
        Refused(AddToGameState("- Harrow poles the ferry."), "dmc labels: game-state.md: \"Harrow\" is your label for Quill Harrow");
    }

    /// <summary>Every unmet label is named on the one line.</summary>
    [TestMethod]
    public void EveryUnmetLabelIsNamedOnTheOneLine() =>
        Refused(AddToGameState("- Mossa Venn and Quill Harrow wait."), "dmc labels: game-state.md: \"Mossa Venn\" is your label for Mossa Venn (also: \"Quill Harrow\")");

    /// <summary>A row from the PC meets the name.</summary>
    [TestMethod]
    public void ARowFromThePcMeetsTheName() => Stands(AddToGameState("- Tobin's boat is tied up."));

    /// <summary>The surname the row lacks is still a label.</summary>
    [TestMethod]
    public void TheSurnameTheRowLacksIsStillALabel() =>
        Refused(AddToGameState("- Tobin Reed's boat is tied up."), "dmc labels: game-state.md: \"Tobin Reed\" is your label for Tobin Reed");

    /// <summary>The PC's own name and sheet are met.</summary>
    [TestMethod]
    public void ThePcsOwnNameAndSheetAreMet()
    {
        Stands(AddToGameState("- Wren Talloway rests."));
        File.WriteAllText(Path.Combine(Root, "records", "dobbin-talloway.json"), """{ "person": "Dobbin Talloway", "rows": [], "limits": [] }""");
        Stands(AddToGameState("- A letter from Dobbin."));
    }

    /// <summary>Quoted speech in a session log meets the name.</summary>
    [TestMethod]
    public void QuotedSpeechInASessionLogMeetsTheName() => Stands(AddToGameState("- Pella Drum cooks."));

    /// <summary>
    /// Narration in a session log meets the name too (spec 046 User Story 1, scenario 2): the player has seen the log.
    /// Before such a log is written, the name is refused.
    /// </summary>
    [TestMethod]
    public void NarrationInASessionLogMeetsTheName()
    {
        Refused(AddToGameState("- Venn watches."), "dmc labels: game-state.md: \"Venn\" is your label for Mossa Venn");
        File.WriteAllText(Path.Combine(Root, "story", "sessions", "session-002.md"),
            "# Session 2\n\n- **Played on**: 2026-11-02\n\n- Mossa Venn crossed the quay without a word.\n");
        Stands(AddToGameState("- Venn watches."));
    }

    /// <summary>The player's words meet the name.</summary>
    [TestMethod]
    public void ThePlayersWordsMeetTheName()
    {
        string log = LabelFixtures.Log(_folder, ("user", "I ask the tower guard about Mossa."));
        Stands(AddToGameState("- Mossa waits.", log));
    }

    /// <summary>
    /// Quoted speech and narration in DMC's reply both meet the name (spec 046 User Story 1, scenario 1): the reply is on
    /// the player's screen. A reply that does not name her leaves the edit refused.
    /// </summary>
    [TestMethod]
    public void QuotedSpeechAndNarrationInDmcsReplyMeetTheName()
    {
        string quoted = LabelFixtures.Log(_folder, ("user", "Who are you?"), ("assistant", "She bows. “Mossa. Mossa Venn.”"));
        Stands(AddToGameState("- Mossa Venn waits.", quoted));
        string narrated = LabelFixtures.Log(_folder, ("user", "Who is that?"), ("assistant", "Mossa Venn watches you from the tower."));
        Stands(AddToGameState("- Mossa Venn waits.", narrated));
        string silent = LabelFixtures.Log(_folder, ("user", "Who is that?"), ("assistant", "A woman in grey watches you from the tower."));
        Refused(AddToGameState("- Mossa Venn waits.", silent), "dmc labels: game-state.md: \"Mossa Venn\"");
    }

    /// <summary>A label the old text already holds is not new.</summary>
    [TestMethod]
    public void ALabelTheOldTextAlreadyHoldsIsNotNew()
    {
        const string line = "- Mossa Venn is at the foot of the hill.";
        Stands(Check(LabelFixtures.Edit(_folder, GameState, line, line + " She has a lamp.")));
    }

    /// <summary>A write is compared with the file on disk.</summary>
    [TestMethod]
    public void AWriteIsComparedWithTheFileOnDisk()
    {
        File.WriteAllText(GameState, "# Game state\n\n- Mossa Venn is watching.\n");
        Stands(Check(LabelFixtures.Write(_folder, GameState, "# Game state\n\n- Mossa Venn is watching.\n- Night falls.\n")));
        Refused(Check(LabelFixtures.Write(_folder, GameState, "# Game state\n\n- Quill Harrow is watching.\n")), "dmc labels: game-state.md: \"Quill Harrow\"");
    }

    /// <summary>A write that creates a session log is all new.</summary>
    [TestMethod]
    public void AWriteThatCreatesASessionLogIsAllNew()
    {
        string log = Path.Combine(Root, "story", "sessions", "session-002.md");
        Refused(Check(LabelFixtures.Write(_folder, log, "# Session 2\n\n- Ash Brook arrives.\n")), "dmc labels: story/sessions/session-002.md: \"Ash Brook\"");
    }

    /// <summary>Each edit of a MultiEdit is checked against its own old text.</summary>
    [TestMethod]
    public void EachEditOfAMultiEditIsCheckedAgainstItsOwnOldText() =>
        Refused(Check(LabelFixtures.MultiEdit(_folder, GameState, ("Wren, Tobin", "Wren, Tobin, Mossa Venn"), ("Mossa Venn", "Mossa Venn"))),
            "dmc labels: game-state.md: \"Mossa Venn\"");

    /// <summary>A name part that is an ordinary word matches only with its capital.</summary>
    [TestMethod]
    public void ANamePartThatIsAnOrdinaryWordMatchesOnlyWithItsCapital()
    {
        Stands(AddToGameState("- They camp by the brook."));
        Refused(AddToGameState("- Brook camps by the river."), "dmc labels: game-state.md: \"Brook\" is your label for Ash Brook");
    }

    /// <summary>An ordinary word in the player's words does not meet a name part.</summary>
    [TestMethod]
    public void AnOrdinaryWordInThePlayersWordsDoesNotMeetANamePart()
    {
        string log = LabelFixtures.Log(_folder, ("user", "We wade across the brook."));
        Refused(AddToGameState("- Brook watches from the bank.", log), "dmc labels: game-state.md: \"Brook\"");
    }

    /// <summary>A one-word name matches only with its capital.</summary>
    [TestMethod]
    public void AOneWordNameMatchesOnlyWithItsCapital()
    {
        Stands(AddToGameState("- Wren wears a red cloak."));
        Refused(AddToGameState("- Red waits by the door."), "dmc labels: game-state.md: \"Red\" is your label for Ash Brook");
    }

    /// <summary>A speaker on the PC's record is not met.</summary>
    [TestMethod]
    public void ASpeakerOnThePcsRecordIsNotMet() =>
        Refused(AddToGameState("- Sedge Marrow waits at the gate."), "dmc labels: game-state.md: \"Sedge Marrow\"");

    /// <summary>An earlier campaign's PC is a person and their words are not met.</summary>
    [TestMethod]
    public void AnEarlierCampaignsPcIsAPersonAndTheirWordsAreNotMet()
    {
        string earlier = Path.Combine(_folder, "adventures", "salt-before");
        Directory.CreateDirectory(Path.Combine(earlier, "records"));
        Directory.CreateDirectory(Path.Combine(earlier, "character-sheets"));
        File.WriteAllText(Path.Combine(earlier, "character-sheets", "pc-kael-dunmore.md"), "# Kael Dunmore\n\n- **Friends**: Mossa Venn.\n");
        File.WriteAllText(Path.Combine(earlier, "records", "kael-dunmore.json"), """{ "person": "Kael Dunmore", "rows": [], "limits": [] }""");
        File.WriteAllText(Path.Combine(Root, "player-options.md"), "# Player options\n\n## Continuity\n\n- **Continues**: salt-before\n");
        Refused(AddToGameState("- Kael Dunmore and Mossa Venn are at the inn."), "dmc labels: game-state.md: \"Kael Dunmore\" is your label for Kael Dunmore (also: \"Mossa Venn\")");
    }

    /// <summary>A usage word is not a label.</summary>
    [TestMethod]
    public void AUsageWordIsNotALabel() => Stands(AddToGameState("- Auntie is here."));

    /// <summary>A possessive is still the name.</summary>
    [TestMethod]
    public void APossessiveIsStillTheName() =>
        Refused(AddToGameState("- Mossa's lamp is lit."), "dmc labels: game-state.md: \"Mossa\"");

    /// <summary>Canon, the summary and the session logs are watched.</summary>
    [TestMethod]
    public void CanonSummaryAndSessionLogsAreWatched()
    {
        foreach (string file in new[] { "story/canon.md", "story/summary.md", "story/sessions/session-001.md" })
        {
            string path = Path.Combine(Root, file);
            Refused(Check(LabelFixtures.Edit(_folder, path, "x", "Mossa Venn")), $"dmc labels: {file}: \"Mossa Venn\"");
        }
    }

    /// <summary>Other files are not watched.</summary>
    [TestMethod]
    public void OtherFilesAreNotWatched()
    {
        foreach (string file in new[] { "story/dm-notes.md", "records/mossa-venn.json", "character-sheets/pc-wren-talloway.md", "story/canon-archive.md", "story/sessions/old/session-000.md" })
            Stands(Check(LabelFixtures.Edit(_folder, Path.Combine(Root, file), "x", "Mossa Venn")));
    }

    /// <summary>A campaign with no records is never checked.</summary>
    [TestMethod]
    public void ACampaignWithNoRecordsIsNeverChecked()
    {
        DmcFolders.Delete(_folder);
        _folder = LabelFixtures.NewFolder(withRecords: false);
        Stands(AddToGameState("- Mossa Venn is at the foot of the hill."));
    }

    /// <summary>A closed campaign is never checked.</summary>
    [TestMethod]
    public void AClosedCampaignIsNeverChecked()
    {
        File.WriteAllText(Path.Combine(Root, ".closed"), "closed\n");
        Stands(AddToGameState("- Mossa Venn is at the foot of the hill."));
    }

    /// <summary>Bad input and other tools pass silently.</summary>
    [TestMethod]
    public void BadInputAndOtherToolsPassSilently()
    {
        Stands(Check(""));
        Stands(Check("not json"));
        Stands(Check("""{ "tool_name": "Edit" }"""));
        Stands(Check($$"""{ "tool_name": "Read", "cwd": "{{_folder.Replace("\\", "\\\\")}}", "tool_input": { "file_path": "{{GameState.Replace("\\", "\\\\")}}" } }"""));
        Stands(Check(LabelFixtures.Edit(DmcFolders.NewTemp(), GameState, "x", "Mossa Venn")));
    }

    /// <summary>Adds or replaces a record of the fixture's campaign.</summary>
    /// <param name="file">The record's file name.</param>
    /// <param name="json">Its JSON.</param>
    void AddRecord(string file, string json) => File.WriteAllText(Path.Combine(Root, "records", file), json);

    /// <summary>
    /// A rank does not hide a name the player has seen (spec 046 User Story 2): "Sergeant Orra Pike" stands once the player
    /// has seen "Orra Pike", and is refused by its full name when they have not.
    /// </summary>
    [TestMethod]
    public void ARankDoesNotHideANameThePlayerHasSeen()
    {
        AddRecord("orra-pike.json", """{ "person": "Sergeant Orra Pike", "rows": [], "limits": [] }""");
        Refused(AddToGameState("- Sergeant Orra Pike drills the guard."), "dmc labels: game-state.md: \"Sergeant Orra Pike\" is your label for Sergeant Orra Pike");
        string seen = LabelFixtures.Log(_folder, ("user", "Who drills them?"), ("assistant", "Orra Pike, the sergeant, barks at the line."));
        Stands(AddToGameState("- Sergeant Orra Pike drills the guard.", seen));
    }

    /// <summary>
    /// A description is not a label, and an epithet in capitals still is (spec 046 User Story 3): minor-table rows named
    /// "the miller's widow" and "The Brackley twins" are no labels, while "the Grey Widow" is, and so is the surname in the
    /// twins' row ("Brackley").
    /// </summary>
    [TestMethod]
    public void ADescriptionIsNotALabelButAnEpithetIs()
    {
        AddRecord("minor-npcs.json", """{ "notes": [], "minor": [ { "name": "Quill Harrow", "role": "ferryman", "source": "s1.3" }, { "name": "the miller's widow", "role": "weaver", "source": "s1.4" }, { "name": "The Brackley twins", "role": "runners", "source": "s1.4" } ] }""");
        Stands(AddToGameState("- the miller's widow weaves."));
        // The description is no label, but the surname in it still is.
        Refused(AddToGameState("- The Brackley twins run."), "dmc labels: game-state.md: \"Brackley\"");
        Refused(AddToGameState("- The Grey Widow waits."), "dmc labels: game-state.md: \"the Grey Widow\"");
    }

    /// <summary>The hook's JSON for an edit that adds a line, with the session's and the call's ids that shadow mode logs.</summary>
    /// <param name="line">The line added.</param>
    string ShadowInput(string line)
    {
        var input = System.Text.Json.Nodes.JsonNode.Parse(LabelFixtures.Edit(_folder, GameState, "- **Present**: Wren, Tobin\n", "- **Present**: Wren, Tobin\n" + line + "\n"))!.AsObject();
        input["session_id"] = "s-1";
        input["tool_use_id"] = "toolu_1";
        return input.ToJsonString();
    }

    /// <summary>The shadow log's path in the fixture.</summary>
    string ShadowLog => Path.Combine(_folder, ".dmc", "labels-shadow.tsv");

    /// <summary>
    /// Shadow mode logs each flag and refuses nothing (spec 046 User Story 4, scenario 1): exit 0, no output, and a row a
    /// flag under the header, appended on the next flag.
    /// </summary>
    [TestMethod]
    public void ShadowModeLogsEachFlagAndRefusesNothing()
    {
        Stands(Labels(["check", "--shadow"], ShadowInput("- Mossa Venn and Quill Harrow wait.")));
        var rows = File.ReadAllLines(ShadowLog);
        Assert.HasCount(3, rows);
        Assert.AreEqual("time\tsession\ttool_use_id\tcampaign\tfile\ttool\tword\tpersons\tline", rows[0]);
        StringAssert.EndsWith(rows[1], "\ts-1\ttoolu_1\tsalt-hollow\tgame-state.md\tEdit\tMossa Venn\tMossa Venn\t- Mossa Venn and Quill Harrow wait.");
        StringAssert.EndsWith(rows[2], "\tQuill Harrow\tQuill Harrow\t- Mossa Venn and Quill Harrow wait.");
        Stands(Labels(["check", "--shadow"], ShadowInput("- Ash Brook arrives.")));
        Assert.HasCount(4, File.ReadAllLines(ShadowLog));
    }

    /// <summary>An edit with no unmet name leaves the shadow log alone (spec 046 User Story 4, scenario 2).</summary>
    [TestMethod]
    public void ShadowModeWritesNothingForACleanEdit()
    {
        Stands(Labels(["check", "--shadow"], ShadowInput("- Tobin rows.")));
        Assert.IsFalse(File.Exists(ShadowLog));
    }

    /// <summary>A shadow log that cannot be written still lets the edit through silently (spec 046 User Story 4, scenario 3).</summary>
    [TestMethod]
    public void AShadowLogThatCannotBeWrittenStillLetsTheEditThrough()
    {
        Directory.CreateDirectory(ShadowLog); // a folder where the file should be
        Stands(Labels(["check", "--shadow"], ShadowInput("- Mossa Venn waits.")));
    }

    /// <summary>Any argument after <c>check</c> but <c>--shadow</c> is a usage error in one line.</summary>
    [TestMethod]
    public void OnlyShadowMayFollowCheck()
    {
        foreach (string[] args in new[] { new[] { "check", "--loud" }, ["check", "--shadow", "more"] })
        {
            var result = Labels(args, "");
            Assert.AreEqual(2, result.ExitCode, result.ToString());
            Assert.HasCount(1, result.StderrLines, result.ToString());
            StringAssert.Contains(result.Stderr, "dmc labels check takes only --shadow");
        }
    }
}

/// <summary>The label check in this process.</summary>
[TestClass]
public sealed class LabelsCheckInProcessTests : LabelsCheckContract
{
    /// <summary>Runs <c>dmc labels check</c> in this process.</summary>
    protected override ProcessResult Check(string stdin) => DmcRunner.InProcess(["labels", "check"], stdin);

    /// <summary>Runs <c>dmc labels</c> in this process.</summary>
    protected override ProcessResult Labels(string[] args, string stdin) => DmcRunner.InProcess(["labels", .. args], stdin);
}

/// <summary>The label check against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class LabelsCheckBlackBoxTests : LabelsCheckContract
{
    /// <summary>Runs <c>dmc labels check</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Check(string stdin) => DmcRunner.BlackBox(["labels", "check"], stdin);

    /// <summary>Runs <c>dmc labels</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Labels(string[] args, string stdin) => DmcRunner.BlackBox(["labels", .. args], stdin);
}
