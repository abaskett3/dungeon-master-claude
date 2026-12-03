using System.Text.Json;
using Dmc.PersonRecords;
using Dmc.States;
using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.States;

/// <summary>
/// The quest log (spec 050 FR-012 to FR-018, research R15, tasks T038 and T039): a quest past its deadline prints as
/// missed with no edit, a closed quest is frozen, the time note, the quest history's rules and <c>dmc state archive</c>,
/// on the invented campaign of <see cref="StateFixtures"/>.
/// </summary>
[TestClass]
public sealed class QuestLogTests
{
    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>The fixture's campaign folder.</summary>
    string Root => StateFixtures.Root(_folder);

    /// <summary>A done quest under its heading, added after the fixture's two.</summary>
    const string DoneQuest = "\n\n### Closed this session\n\n- q3: Pim Kettering → Hessa Kettering: Mend the net; done s6.2 (s6.1)";

    /// <summary>The fixture's last quest line, after which <see cref="DoneQuest"/> goes.</summary>
    const string LastQuest = "- q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering (s1.3)";

    /// <summary>The fixture's state on the morning of the 5th, so q1 (due the 4th at noon) has passed, with <see cref="DoneQuest"/>.</summary>
    static string NextDay => StateFixtures.Good.Replace("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", "the 5th of Eleint, 1492 DR, morning (about 8 AM)")
        .Replace(LastQuest, LastQuest + DoneQuest);

    /// <summary>Makes the temporary DMC folder.</summary>
    [TestInitialize]
    public void Start() => _folder = StateFixtures.NewFolder();

    /// <summary>Deletes it.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>A state parsed from its text.</summary>
    /// <param name="text">The text.</param>
    static GameStateRecord State(string text)
    {
        Assert.IsNull(StateFile.Parse(text, out var state));
        return state!;
    }

    [TestMethod]
    public void AQuestPastItsDeadlinePrintsAsMissedWithNoEdit()
    {
        string text = string.Join("\n", StatePrint.Print(State(NextDay), sources: true));
        StringAssert.Contains(text, "### Active\n\n- q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering (s1.3)\n");
        StringAssert.Contains(text, "### Missed\n\n- q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM), passed (s5.4)\n");
        StringAssert.Contains(text, "### Closed this session\n\n- q3: Pim Kettering → Hessa Kettering: Mend the net; done s6.2 (s6.1)");
    }

    [TestMethod]
    public void ADeadlineHasPassedOnALaterDayOrLaterOnItsDay()
    {
        string due = "the 4th of Eleint, 1492 DR, noon (about 12 PM)";
        Assert.IsFalse(QuestClock.Passed(due, "the 4th of Eleint, 1492 DR, morning (about 11 AM)"));
        Assert.IsTrue(QuestClock.Passed(due, "the 4th of Eleint, 1492 DR, afternoon (about 3 PM)"));
        Assert.IsTrue(QuestClock.Passed(due, "the 5th of Eleint, 1492 DR, dawn (about 6:35 AM)"));
        Assert.IsFalse(QuestClock.Passed("the 4th of Eleint, 1492 DR", "the 4th of Eleint, 1492 DR, night (about 11 PM)"), "a deadline with no clock time runs to the end of its day");
        Assert.IsFalse(QuestClock.Passed(due, "the 4th of Eleint, 1492 DR, evening"), "a scene time with no clock time compares by day only");
        Assert.IsNull(QuestClock.Passed("tomorrow", "the 5th of Eleint, 1492 DR, dawn"));
        CollectionAssert.AreEqual(new[] { 17 * 60 + 5, 5 * 60 + 15, 0, 12 * 60 + 30 }, Daylight.Times("17:05, then 5.15 a.m., 12 AM and 12:30 pm"));
    }

    [TestMethod]
    public void TheSceneTimeNeedsOneClockTimeAndTheMonthsDaylightIsGiven()
    {
        Assert.AreEqual("write the clock time beside the words (dusk (about 7:35 PM)); in Flamerule, sunrise about 5:00 AM, sunset about 9:15 PM",
            StateRules.TimeError("the 14th of Flamerule, 1492 DR, dusk"));
        Assert.AreEqual("it holds 2 clock times; keep the one the scene is at now", StateRules.TimeError("the 14th of Flamerule, 1492 DR, 6:15 AM, now 5:05 PM"));
        Assert.IsNull(StateRules.TimeError("the 14th of Flamerule, 1492 DR, dusk (about 9:15 PM)"));
        StringAssert.Contains(string.Join("\n", StatePrint.Print(State(StateFixtures.Good), sources: true)),
            "- **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)\n- **Daylight**: in Eleint, sunrise about 6:35 AM, sunset about 7:35 PM\n");
    }

    [TestMethod]
    public void AClosedQuestIsFrozenAndNoQuestIsTakenOut()
    {
        var before = State(NextDay);
        Assert.AreEqual("game-state.md: quest q3 is done, so it is never edited; a late follow-up is a new quest",
            StateEdit.Frozen(before, State(NextDay.Replace("Mend the net", "Mend the big net"))));
        Assert.AreEqual("game-state.md: quest q3 is done and leaves game-state.md only through dmc state archive at the full save",
            StateEdit.Frozen(before, State(NextDay.Replace(DoneQuest, ""))));
        Assert.AreEqual("game-state.md: quest q2 was taken out; close it instead (\"; done sN.M\", \"; dropped sN.M\" or \"; missed sN.M\", and move it under its heading), so what happened stays known",
            StateEdit.Frozen(before, State(NextDay.Replace("- q2:", "- q4:"))));
        Assert.IsNull(StateEdit.Frozen(before, State(NextDay.Replace("; due the 4th of Eleint", "; due the 6th of Eleint"))),
            "an open quest may be rescheduled");
    }

    [TestMethod]
    public void MovingTheTimePastADeadlineOrACheckByTimeGivesANote()
    {
        var before = State(StateFixtures.Good);
        Assert.AreEqual("game-state.md: the in-world time moved. q1's time (the 4th of Eleint, 1492 DR, noon (about 12 PM)) has passed: it now prints as missed. Was it done in time (mark it done), or missed? Does anyone react?",
            StateEdit.Passed(before, State(NextDay.Replace(DoneQuest, ""))));
        string asking = StateFixtures.Good.Replace("; due the 4th of Eleint", "; ask the 4th of Eleint");
        StringAssert.Contains(StateEdit.Passed(State(asking), State(asking.Replace("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", "the 5th of Eleint, 1492 DR, dawn (about 6:35 AM)"))),
            "q1 waits on an event (Sell the eels at the quay and bring back the coin): has it happened? Close it, or set a new \"; ask …\".");
        Assert.IsNull(StateEdit.Passed(before, before));
    }

    [TestMethod]
    public void ArchiveMovesClosedAndMissedQuestsToTheHistoryInOrder()
    {
        StateFixtures.Put(_folder, NextDay);
        var lines = QuestHistory.Archive(_folder, RecordFixtures.Campaign);
        CollectionAssert.AreEqual(new[] { "q1: missed (due the 4th of Eleint, 1492 DR, noon (about 12 PM))", "q3: done" }, lines);

        var state = StateFile.Read(Root, out string? error);
        Assert.IsNull(error);
        CollectionAssert.AreEqual(new[] { "q2" }, state!.Quests.Select(q => q.Id).ToList());
        var scenes = SceneBook.For(_folder, RecordFixtures.Campaign);
        Assert.HasCount(0, StateRules.Check(scenes, state, StateRules.PersonsOf(Root)));

        var history = QuestHistory.Read(Root, out error);
        Assert.IsNull(error);
        CollectionAssert.AreEqual(new[] { "q1", "q3" }, history.Select(q => q.Id).ToList());
        Assert.AreEqual(QuestState.Missed, history[0].State);
        Assert.AreEqual("s6.2", history[0].Closed, "a quest missed by the clock closes with the scene time's source");
        Assert.HasCount(0, QuestHistory.Check(scenes, history, state, StateRules.PersonsOf(Root)));
        string file = File.ReadAllText(StateFixtures.StatePath(_folder));
        StringAssert.StartsWith(file, "# Game state\n\n- **Campaign**: Kettle Run (setup)\n", "the file stays Markdown");
        StringAssert.Contains(file, "### Active\n\n" + LastQuest + "\n\n### Closed this session\n\n- none\n", "an emptied group keeps - none");

        CollectionAssert.AreEqual(Array.Empty<string>(), QuestHistory.Archive(_folder, RecordFixtures.Campaign), "a second archive has nothing to move");
    }

    [TestMethod]
    public void AnIdTheHistoryHoldsIsNotUsedAgainAndTheHistoryHoldsClosedQuestsOnly()
    {
        StateFixtures.Put(_folder, NextDay);
        QuestHistory.Archive(_folder, RecordFixtures.Campaign);
        var scenes = SceneBook.For(_folder, RecordFixtures.Campaign);
        var history = QuestHistory.Read(Root, out _);
        var reused = State(StateFixtures.Good.Replace("- q2:", "- q3:"));
        CollectionAssert.Contains(QuestHistory.Check(scenes, history, reused, StateRules.Persons.None),
            "game-state.md line 36: id q3 is already in quest-history.json; a new quest takes the next free number");
        var open = QuestHistory.Parse("""{ "quests": [ { "id": "q9", "source": "s6.1", "by": "Pim Kettering", "to": "Pim Kettering", "text": "Row", "state": "open" } ] }""", out _)!;
        CollectionAssert.Contains(QuestHistory.Check(scenes, open, null, StateRules.Persons.None),
            "quest-history.json quest 1 (q9): the history holds closed quests only; an open one stays in game-state.md");
    }

    [TestMethod]
    public void TheHistoryIsOnlyAddedTo()
    {
        StateFixtures.Put(_folder, NextDay);
        QuestHistory.Archive(_folder, RecordFixtures.Campaign);
        string path = QuestHistory.PathIn(Root);
        string was = File.ReadAllText(path);
        RecordEdit.Outcome Write(string now)
        {
            File.WriteAllText(path, now);
            using var tool = JsonDocument.Parse(JsonSerializer.Serialize(new Dictionary<string, string> { ["file_path"] = path, ["content"] = now }));
            using var response = JsonDocument.Parse(JsonSerializer.Serialize(new Dictionary<string, string> { ["originalFile"] = was }));
            return QuestHistory.Decide(_folder, RecordFixtures.Campaign, Root, tool.RootElement, "Write", response.RootElement);
        }
        Assert.AreEqual("dmc records: quest-history.json: quest 2 (q3) was changed or removed; the history is never edited, only added to (a late follow-up is a new quest). Put quest-history.json back as it was.",
            Write(was.Replace("Mend the net", "Mend the big net")).Refusal);
        string added = was.Replace("\"closed\": \"s6.2\" }\n  ]", "\"closed\": \"s6.2\" },\n    { \"id\": \"q4\", \"source\": \"s6.2\", \"by\": \"Pim Kettering\", \"to\": \"Pim Kettering\", \"text\": \"Row\", \"state\": \"dropped\", \"closed\": \"s6.2\" }\n  ]");
        Assert.AreNotEqual(was, added);
        Assert.IsNull(Write(added).Refusal);
    }
}
