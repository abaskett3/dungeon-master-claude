using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.States;

/// <summary>
/// <c>dmc records edited</c> on an edit of a checked <c>game-state.md</c> (spec 050 FR-007, FR-019, task T008), in this process and
/// through the published binary: a state that breaks a rule is refused with one line and exit code 2; a fact or place whose
/// value changed must carry a source of the session in play (plan R3); a change of the in-world day leaves no player
/// character without a place (FR-003); a move of the scene passes with a note naming who went with it (research R13);
/// anything else passes silently.
/// </summary>
public abstract class StateEditedContract
{
    /// <summary>Run <c>dmc records edited</c> with this on stdin.</summary>
    protected abstract ProcessResult Edited(string stdin);

    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>A fresh copy of the fixture for each test.</summary>
    [TestInitialize]
    public void Start() => _folder = StateFixtures.NewFolder();

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>Edits the state on disk as the Edit tool would, and runs the hook on that edit.</summary>
    /// <param name="oldText">The text replaced.</param>
    /// <param name="newText">The text it becomes.</param>
    ProcessResult Edit(string oldText, string newText)
    {
        string path = StateFixtures.StatePath(_folder);
        string text = File.ReadAllText(path);
        Assert.Contains(oldText, text);
        File.WriteAllText(path, text.Replace(oldText, newText));
        return Edited(RecordFixtures.Edited(_folder, "Edit", path, oldText, newText));
    }

    /// <summary>The refusal's whole line for an error.</summary>
    /// <param name="error">What is wrong.</param>
    static string Refused(string error) => $"dmc records: {error}. Fix game-state.md now, or put it back as it was.";

    [TestMethod]
    public void AChangedValueWithTheSceneInPlayPassesSilently()
    {
        var result = Edit("- **HP**: 14 / 22 (temp 0) (s6.1)", "- **HP**: 9 / 22 (temp 0) (s6.7)");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    [TestMethod]
    public void ABrokenRuleIsRefusedInOneLineWithExitCode2()
    {
        var result = Edit("- q1:", "- one:");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.md line 35: \"id\" must be q and a number (q1)") }, result.StderrLines);
    }

    [TestMethod]
    public void AChangedValueWithAnOldSourceIsRefused()
    {
        var result = Edit("- **HP**: 14 / 22 (temp 0) (s6.1)", "- **HP**: 9 / 22 (temp 0) (s5.2)");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.md line 25 (HP): its value changed, so its source must be a scene of the session in play (s6.N), player: \"…\" or inference, not \"s5.2\"; the latest scene in the logs is s6.6") }, result.StderrLines);

    }

    [TestMethod]
    public void AMovedPlaceWithAnOldSourceIsRefused()
    {
        var result = Edit("- Benno Kettering: the quay, selling eels (s6.1)", "- Benno Kettering: the mill (s5.1)");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.md line 19 (Benno Kettering): its value changed, so its source must be a scene of the session in play (s6.N), player: \"…\" or inference, not \"s5.1\"; the latest scene in the logs is s6.6") }, result.StderrLines);
    }

    [TestMethod]
    public void ANewDayWithThePlayerCharacterUnplacedIsRefused()
    {
        var result = Edit("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)", "the 4th of Eleint, 1492 DR, dawn (about 6:35 AM) (s6.7)");
        Assert.AreEqual(0, result.ExitCode, "Benno has a place: " + result);

        // Benno's place gone, then the next day: refused.
        string path = StateFixtures.StatePath(_folder);
        string text = File.ReadAllText(path);
        const string place = "- Benno Kettering: the quay, selling eels (s6.1)\n";
        Assert.Contains(place, text);
        File.WriteAllText(path, text.Replace(place, ""));
        var jump = Edit("the 4th of Eleint, 1492 DR, dawn (about 6:35 AM) (s6.7)", "the 5th of Eleint, 1492 DR, dawn (about 6:35 AM) (s6.7)");
        Assert.AreEqual(2, jump.ExitCode, jump.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.md: the in-world day changed and Benno Kettering has no place; set it under ## Places in the same edit (a time jump moves the player character)") }, jump.StderrLines);
    }

    [TestMethod]
    public void ANewLocationWithNobodysPlaceThereIsRefusedAndPassesWithANoteOfWhoMoved()
    {
        // Those "here" move with the scene, and the note names who went and who did not (research R13).
        var followed = Edit("- **Location**: the barge, galley (s6.2)", "- **Location**: the mill (s6.7)");
        Assert.AreEqual(0, followed.ExitCode, followed.ToString());
        var note = System.Text.Json.Nodes.JsonNode.Parse(followed.Stdout)!["hookSpecificOutput"]!;
        Assert.AreEqual("dmc records: game-state.md: the scene moved to \"the mill\". Moving with it (\"here\"): Pim Kettering, Hessa Kettering (by the stove). " +
            "Not in it: Benno Kettering (the quay, selling eels). Check this against the story now: give anyone who stayed behind the place they stayed in, " +
            "anyone who is in the new scene \"here\", and a spot only inside the new scene.", (string?)note["additionalContext"]);

        // With nobody here, a new Location leaves the scene empty: refused.
        StateFixtures.Put(_folder, StateFixtures.Good.Replace("- Pim Kettering: here", "- Pim Kettering: the loft").Replace("- Hessa Kettering: here, by the stove", "- Hessa Kettering: the loft"));
        var alone = Edit("- **Location**: the barge, galley (s6.2)", "- **Location**: the mill (s6.7)");
        Assert.AreEqual(2, alone.ExitCode, alone.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.md: the scene's Location changed to \"the mill\" and nobody's place is there; set the place of each person who goes with it to \"here\" in the same edit") }, alone.StderrLines);
    }

    /// <summary>A move of the scene during a fight names the fight's rows and cells, so the fight is not left at the old place (research R14).</summary>
    [TestMethod]
    public void AMoveDuringAFightNamesTheFightsRowsAndCells()
    {
        StateFixtures.Put(_folder, StateFixtures.Good.Replace("No fight in progress.",
            "- **Round**: 2\n- **Current turn**: Pim Kettering\n\n| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |\n|---|---|---|---|---|---|---|---|\n| 17 | Pim Kettering | 14 | 9 / 12 | none | E4 | no | |"));
        var moved = Edit("- **Location**: the barge, galley (s6.2)", "- **Location**: the mill (s6.7)");
        Assert.AreEqual(0, moved.ExitCode, moved.ToString());
        string note = (string)System.Text.Json.Nodes.JsonNode.Parse(moved.Stdout)!["hookSpecificOutput"]!["additionalContext"]!;
        StringAssert.Contains(note, " A fight is running: Pim Kettering at E4; if it moved with the scene, rewrite its cells, or end it. ");
    }

    /// <summary>FR-019: before the migration the file is free Markdown, so an edit of it is not checked here.</summary>
    [TestMethod]
    public void AnUncheckedFileIsNotChecked()
    {
        StateFixtures.Put(_folder, "# Game state\n\n## Scene\n\n- **Location**: the barge\n");
        var result = Edit("the barge", "the mill");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    [TestMethod]
    public void TheSameDayWithThePlayerCharacterUnplacedPasses()
    {
        var result = Edit("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)", "the 3rd of Eleint, 1492 DR, night (about 10 PM) (s6.7)");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
    }
}

/// <summary>The check after an edit of the state, in this process.</summary>
[TestClass]
public sealed class StateEditedInProcessTests : StateEditedContract
{
    /// <summary>Runs <c>dmc records edited</c> in this process.</summary>
    protected override ProcessResult Edited(string stdin) => DmcRunner.InProcess(["records", "edited"], stdin);
}

/// <summary>The check after an edit of the state, against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class StateEditedBlackBoxTests : StateEditedContract
{
    /// <summary>Runs <c>dmc records edited</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Edited(string stdin) => DmcRunner.BlackBox(["records", "edited"], stdin);
}
