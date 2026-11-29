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

    [TestMethod]
    public void AnUnmetFullNameIsRefusedInOneLine()
    {
        var result = AddToGameState("- Mossa Venn is at the foot of the hill.");
        Refused(result, "dmc labels: game-state.md: \"Mossa Venn\" is your label for Mossa Venn, and the player has not met that name: no row from Wren Talloway has it");
        StringAssert.Contains(result.Stderr, "Describe the person as Wren Talloway knows them; if Wren Talloway has learned the name in play, first add the row from Wren Talloway with its source.");
    }

    [TestMethod]
    public void APartOfAFullNameIsALabel() =>
        Refused(AddToGameState("- Mossa waits."), "dmc labels: game-state.md: \"Mossa\" is your label for Mossa Venn");

    [TestMethod]
    public void ANameRowIsALabelAndTheMinorTableToo()
    {
        Refused(AddToGameState("- The Grey Widow waits."), "dmc labels: game-state.md: \"the Grey Widow\" is your label for Mossa Venn");
        Refused(AddToGameState("- Harrow poles the ferry."), "dmc labels: game-state.md: \"Harrow\" is your label for Quill Harrow");
    }

    [TestMethod]
    public void EveryUnmetLabelIsNamedOnTheOneLine() =>
        Refused(AddToGameState("- Mossa Venn and Quill Harrow wait."), "dmc labels: game-state.md: \"Mossa Venn\" is your label for Mossa Venn (also: \"Quill Harrow\")");

    [TestMethod]
    public void ARowFromThePcMeetsTheName() => Stands(AddToGameState("- Tobin's boat is tied up."));

    [TestMethod]
    public void TheSurnameTheRowLacksIsStillALabel() =>
        Refused(AddToGameState("- Tobin Reed's boat is tied up."), "dmc labels: game-state.md: \"Tobin Reed\" is your label for Tobin Reed");

    [TestMethod]
    public void ThePcsOwnNameAndSheetAreMet()
    {
        Stands(AddToGameState("- Wren Talloway rests."));
        File.WriteAllText(Path.Combine(Root, "records", "dobbin-talloway.json"), """{ "person": "Dobbin Talloway", "rows": [], "limits": [] }""");
        Stands(AddToGameState("- A letter from Dobbin."));
    }

    [TestMethod]
    public void QuotedSpeechInASessionLogMeetsTheName() => Stands(AddToGameState("- Pella Drum cooks."));

    [TestMethod]
    public void NarrationInASessionLogDoesNot() =>
        Refused(AddToGameState("- Venn watches."), "dmc labels: game-state.md: \"Venn\" is your label for Mossa Venn");

    [TestMethod]
    public void ThePlayersWordsMeetTheName()
    {
        string log = LabelFixtures.Log(_folder, ("user", "I ask the tower guard about mossa."));
        Stands(AddToGameState("- Mossa waits.", log));
    }

    [TestMethod]
    public void QuotedSpeechInDmcsReplyMeetsTheNameAndNarrationDoesNot()
    {
        string quoted = LabelFixtures.Log(_folder, ("user", "Who are you?"), ("assistant", "She bows. “Mossa. Mossa Venn.”"));
        Stands(AddToGameState("- Mossa Venn waits.", quoted));
        string narrated = LabelFixtures.Log(_folder, ("user", "Who is that?"), ("assistant", "Mossa Venn watches you from the tower."));
        Refused(AddToGameState("- Mossa Venn waits.", narrated), "dmc labels: game-state.md: \"Mossa Venn\"");
    }

    [TestMethod]
    public void ALabelTheOldTextAlreadyHoldsIsNotNew()
    {
        const string line = "- Mossa Venn is at the foot of the hill.";
        Stands(Check(LabelFixtures.Edit(_folder, GameState, line, line + " She has a lamp.")));
    }

    [TestMethod]
    public void AWriteIsComparedWithTheFileOnDisk()
    {
        File.WriteAllText(GameState, "# Game state\n\n- Mossa Venn is watching.\n");
        Stands(Check(LabelFixtures.Write(_folder, GameState, "# Game state\n\n- Mossa Venn is watching.\n- Night falls.\n")));
        Refused(Check(LabelFixtures.Write(_folder, GameState, "# Game state\n\n- Quill Harrow is watching.\n")), "dmc labels: game-state.md: \"Quill Harrow\"");
    }

    [TestMethod]
    public void AWriteThatCreatesASessionLogIsAllNew()
    {
        string log = Path.Combine(Root, "story", "sessions", "session-002.md");
        Refused(Check(LabelFixtures.Write(_folder, log, "# Session 2\n\n- Ash Brook arrives.\n")), "dmc labels: story/sessions/session-002.md: \"Ash Brook\"");
    }

    [TestMethod]
    public void EachEditOfAMultiEditIsCheckedAgainstItsOwnOldText() =>
        Refused(Check(LabelFixtures.MultiEdit(_folder, GameState, ("Wren, Tobin", "Wren, Tobin, Mossa Venn"), ("Mossa Venn", "Mossa Venn"))),
            "dmc labels: game-state.md: \"Mossa Venn\"");

    [TestMethod]
    public void ANamePartThatIsAnOrdinaryWordMatchesOnlyWithItsCapital()
    {
        Stands(AddToGameState("- They camp by the brook."));
        Refused(AddToGameState("- Brook camps by the river."), "dmc labels: game-state.md: \"Brook\" is your label for Ash Brook");
    }

    [TestMethod]
    public void AUsageWordIsNotALabel() => Stands(AddToGameState("- Auntie is here."));

    [TestMethod]
    public void APossessiveIsStillTheName() =>
        Refused(AddToGameState("- Mossa's lamp is lit."), "dmc labels: game-state.md: \"Mossa\"");

    [TestMethod]
    public void CanonSummaryAndSessionLogsAreWatched()
    {
        foreach (string file in new[] { "story/canon.md", "story/summary.md", "story/sessions/session-001.md" })
        {
            string path = Path.Combine(Root, file);
            Refused(Check(LabelFixtures.Edit(_folder, path, "x", "Mossa Venn")), $"dmc labels: {file}: \"Mossa Venn\"");
        }
    }

    [TestMethod]
    public void OtherFilesAreNotWatched()
    {
        foreach (string file in new[] { "story/dm-notes.md", "records/mossa-venn.json", "character-sheets/pc-wren-talloway.md", "story/canon-archive.md", "story/sessions/old/session-000.md" })
            Stands(Check(LabelFixtures.Edit(_folder, Path.Combine(Root, file), "x", "Mossa Venn")));
    }

    [TestMethod]
    public void ACampaignWithNoRecordsIsNeverChecked()
    {
        DmcFolders.Delete(_folder);
        _folder = LabelFixtures.NewFolder(withRecords: false);
        Stands(AddToGameState("- Mossa Venn is at the foot of the hill."));
    }

    [TestMethod]
    public void AClosedCampaignIsNeverChecked()
    {
        File.WriteAllText(Path.Combine(Root, ".closed"), "closed\n");
        Stands(AddToGameState("- Mossa Venn is at the foot of the hill."));
    }

    [TestMethod]
    public void BadInputAndOtherToolsPassSilently()
    {
        Stands(Check(""));
        Stands(Check("not json"));
        Stands(Check("""{ "tool_name": "Edit" }"""));
        Stands(Check($$"""{ "tool_name": "Read", "cwd": "{{_folder.Replace("\\", "\\\\")}}", "tool_input": { "file_path": "{{GameState.Replace("\\", "\\\\")}}" } }"""));
        Stands(Check(LabelFixtures.Edit(DmcFolders.NewTemp(), GameState, "x", "Mossa Venn")));
    }
}

/// <summary>The label check in this process.</summary>
[TestClass]
public sealed class LabelsCheckInProcessTests : LabelsCheckContract
{
    /// <summary>Runs <c>dmc labels check</c> in this process.</summary>
    protected override ProcessResult Check(string stdin) => DmcRunner.InProcess(["labels", "check"], stdin);
}

/// <summary>The label check against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class LabelsCheckBlackBoxTests : LabelsCheckContract
{
    /// <summary>Runs <c>dmc labels check</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Check(string stdin) => DmcRunner.BlackBox(["labels", "check"], stdin);
}
