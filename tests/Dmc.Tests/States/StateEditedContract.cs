using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.States;

/// <summary>
/// <c>dmc records edited</c> on an edit of <c>game-state.json</c> (spec 050 FR-007, task T008), in this process and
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
    static string Refused(string error) => $"dmc records: {error}. Fix game-state.json now, or put it back as it was.";

    [TestMethod]
    public void AChangedValueWithTheSceneInPlayPassesSilently()
    {
        var result = Edit("\"source\": \"s6.1\", \"value\": \"14 / 22", "\"source\": \"s6.7\", \"value\": \"9 / 22");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    [TestMethod]
    public void ABrokenRuleIsRefusedInOneLineWithExitCode2()
    {
        var result = Edit("\"id\": \"q1\"", "\"id\": \"one\"");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.json quest 1: \"id\" must be q and a number (q1)") }, result.StderrLines);
    }

    [TestMethod]
    public void AChangedValueWithAnOldSourceIsRefused()
    {
        var result = Edit("\"source\": \"s6.1\", \"value\": \"14 / 22", "\"source\": \"s5.2\", \"value\": \"9 / 22");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.json fact 5 (HP): its value changed, so its source must be a scene of the session in play (s6.N), player: \"…\" or inference, not \"s5.2\"") }, result.StderrLines);

    }

    [TestMethod]
    public void AMovedPlaceWithAnOldSourceIsRefused()
    {
        var result = Edit("\"source\": \"s6.1\", \"place\": \"the quay, selling eels\"", "\"source\": \"s5.1\", \"place\": \"the mill\"");
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.json place 3 (Benno Kettering): its value changed, so its source must be a scene of the session in play (s6.N), player: \"…\" or inference, not \"s5.1\"") }, result.StderrLines);
    }

    [TestMethod]
    public void ANewDayWithThePlayerCharacterUnplacedIsRefused()
    {
        string old = "\"source\": \"s6.2\", \"value\": \"the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)\"";
        var result = Edit(old + "", "\"source\": \"s6.7\", \"value\": \"the 4th of Eleint, 1492 DR, dawn (about 6:35 AM)\"");
        Assert.AreEqual(0, result.ExitCode, "Benno has a place: " + result);

        // Benno's place gone, then the next day: refused.
        string path = StateFixtures.StatePath(_folder);
        string text = File.ReadAllText(path);
        const string place = ",\n    { \"person\": \"Benno Kettering\", \"source\": \"s6.1\", \"place\": \"the quay, selling eels\" }";
        Assert.Contains(place, text);
        File.WriteAllText(path, text.Replace(place, ""));
        var jump = Edit("\"value\": \"the 4th of Eleint, 1492 DR, dawn (about 6:35 AM)\"", "\"value\": \"the 5th of Eleint, 1492 DR, dawn (about 6:35 AM)\"");
        Assert.AreEqual(2, jump.ExitCode, jump.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.json: the in-world day changed and Benno Kettering has no place; set it in \"places\" in the same edit (a time jump moves the player character)") }, jump.StderrLines);
    }

    [TestMethod]
    public void ANewLocationWithNobodysPlaceThereIsRefusedAndPassesWithANoteOfWhoMoved()
    {
        // Those "here" move with the scene, and the note names who went and who did not (research R13).
        var followed = Edit("\"source\": \"s6.2\", \"value\": \"the barge, galley\"", "\"source\": \"s6.7\", \"value\": \"the mill\"");
        Assert.AreEqual(0, followed.ExitCode, followed.ToString());
        var note = System.Text.Json.Nodes.JsonNode.Parse(followed.Stdout)!["hookSpecificOutput"]!;
        Assert.AreEqual("dmc records: game-state.json: the scene moved to \"the mill\". Moving with it (\"here\"): Pim Kettering, Hessa Kettering (by the stove). " +
            "Not in it: Benno Kettering (the quay, selling eels). Check this against the story now: give anyone who stayed behind the place they stayed in, " +
            "anyone who is in the new scene \"here\", and a spot only inside the new scene.", (string?)note["additionalContext"]);

        // With nobody here, a new Location leaves the scene empty: refused.
        StateFixtures.Put(_folder, StateFixtures.Good.Replace("\"place\": \"here\"", "\"place\": \"the loft\"").Replace("\"place\": \"here, by the stove\"", "\"place\": \"the loft\""));
        var alone = Edit("\"source\": \"s6.2\", \"value\": \"the barge, galley\"", "\"source\": \"s6.7\", \"value\": \"the mill\"");
        Assert.AreEqual(2, alone.ExitCode, alone.ToString());
        CollectionAssert.AreEqual(new[] { Refused("game-state.json: the scene's Location changed to \"the mill\" and nobody's place is there; set the place of each person who goes with it to \"here\" in the same edit") }, alone.StderrLines);
    }

    /// <summary>A move of the scene during a fight names the fight's rows and cells, so the fight is not left at the old place (research R14).</summary>
    [TestMethod]
    public void AMoveDuringAFightNamesTheFightsRowsAndCells()
    {
        StateFixtures.Put(_folder, StateFixtures.Good.Replace("\"combat\": null",
            "\"combat\": { \"round\": \"2\", \"turn\": \"Pim Kettering\", \"rows\": [ { \"init\": \"17\", \"name\": \"Pim Kettering\", \"ac\": \"14\", \"hp\": \"9 / 12\", \"conditions\": \"none\", \"cell\": \"E4\", \"acted\": \"no\", \"readied\": \"\" } ], \"blocks\": [] }"));
        var moved = Edit("\"source\": \"s6.2\", \"value\": \"the barge, galley\"", "\"source\": \"s6.7\", \"value\": \"the mill\"");
        Assert.AreEqual(0, moved.ExitCode, moved.ToString());
        string note = (string)System.Text.Json.Nodes.JsonNode.Parse(moved.Stdout)!["hookSpecificOutput"]!["additionalContext"]!;
        StringAssert.Contains(note, " A fight is running: Pim Kettering at E4; if it moved with the scene, rewrite its cells, or end it. ");
    }

    [TestMethod]
    public void TheSameDayWithThePlayerCharacterUnplacedPasses()
    {
        var result = Edit("\"source\": \"s6.2\", \"value\": \"the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)\"", "\"source\": \"s6.7\", \"value\": \"the 3rd of Eleint, 1492 DR, night (about 10 PM)\"");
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
