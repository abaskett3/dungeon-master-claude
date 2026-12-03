using Dmc.States;
using Dmc.PersonRecords;
using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.States;

/// <summary>
/// The rules of the game state's shape (spec 050 FR-001 to FR-004, task T006), its print (T012), the full save's check
/// (T015), the migration's draft (T016) and its shape check (T017), on the invented campaign of <see cref="StateFixtures"/>.
/// </summary>
[TestClass]
public sealed class StateRulesTests
{
    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>The campaign folder in it.</summary>
    string Root => StateFixtures.Root(_folder);

    /// <summary>A fresh copy of the fixture for each test.</summary>
    [TestInitialize]
    public void Start() => _folder = StateFixtures.NewFolder();

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>The breaks of the state with one change to <see cref="StateFixtures.Good"/>.</summary>
    /// <param name="old">The text replaced; null for the state as it is.</param>
    /// <param name="new">The text it becomes.</param>
    List<string> Errors(string? old = null, string @new = "")
    {
        string text = StateFixtures.Good.Replace("\r\n", "\n");
        if (old is not null)
        {
            Assert.Contains(old, text);
            text = text.Replace(old, @new);
        }
        if (StateFile.Parse(text, out var state) is { } error)
            return [error];
        return StateRules.Check(SceneBook.For(_folder, RecordFixtures.Campaign), state!, StateRules.PersonsOf(Root));
    }

    [TestMethod]
    public void TheGoodStatePasses()
    {
        var errors = Errors();
        Assert.HasCount(0, errors, string.Join("\n", errors));
    }

    /// <summary>A refusal names up to three breaks, so one edit can fix them all (the cost check of T047).</summary>
    [TestMethod]
    public void ARefusalNamesUpToThreeBreaks()
    {
        Assert.AreEqual("a; b; c; and 2 more", StateEdit.Several(["a", "b", "c", "d", "e"]));
        Assert.AreEqual("a", StateEdit.Several(["a"]));
    }

    /// <summary>A quest closes in one edit: its line's "; done sN.M" says so under any heading, and the print and the archive sort it (the cost check of T047).</summary>
    [TestMethod]
    public void ADoneQuestPassesUnderAnyHeading()
    {
        const string q1 = "noon (about 12 PM) (s5.4)";
        var errors = Errors(q1, "noon (about 12 PM); done s6.1 (s5.4)");
        Assert.HasCount(0, errors, string.Join("\n", errors));
    }

    [TestMethod]
    public void EachBreakIsOneLineNamingTheEntry()
    {
        const string q1 = "- q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM)";
        var cases = new (string Old, string New, string Expected)[]
        {
            ("- **Campaign**: Kettle Run (setup)", "- **Campaign**: Kettle Run",
                "game-state.md line 3 (Campaign): no source (a scene such as s4.2, player: \"…\", setup, or inference); the latest scene in the logs is s6.6"),
            ("(temp 0) (s6.1)", "(temp 0) (s9.1)", "game-state.md line 25 (HP): scene s9.1 is not in the session logs; the latest scene in the logs is s6.6"),
            ("- **Campaign**: Kettle Run (setup)", "- **Campaign**: Kettle Run (setup)\n- **campaign** : Other (setup)",
                "game-state.md line 4 (campaign): a second value for a key that line 3 already holds; change that line instead"),
            ("the 3rd of Eleint, 1492 DR, dusk", "the 3rd of Eleint, dusk",
                "game-state.md line 9 (In-world date and time): \"the 3rd of Eleint\" has no year: write the full in-world date with its year (<year> DR)"),
            ("- Pim Kettering: here (s6.2)", "- Pim Kettering: here (s6.2)\n- pim kettering: the quay (s6.2)",
                "game-state.md line 18 (pim kettering): a second place for a person that line 17 already holds; change that line instead"),
            ("- Pim Kettering: here (s6.2)", "- Pim Kettering: here, until the 4th of Eleint (s6.2)",
                "game-state.md line 17 (Pim Kettering): \"the 4th of Eleint\" has no year: write the full in-world date with its year (<year> DR); the scene is in 1492 DR"),
            ("- Pim Kettering: here (s6.2)", "- Pim Kettering: The barge, galley, at the oars (s6.2)",
                "game-state.md line 17 (Pim Kettering): the place is the scene's Location in its words; write \"here\" (or \"here, <spot>\"), so the place moves with the scene"),
            ("- Pim Kettering: here (s6.2)", "- Pim Ketterin: here (s6.2)",
                "game-state.md line 17: \"Pim Ketterin\" is not a person of the records, the minor table or the sheets"),
            ("- Pim Kettering: here (s6.2)", "- Pim: here (s6.2)",
                "game-state.md line 17: \"Pim\" is not a person of the records, the minor table or the sheets; write their full name, \"Pim Kettering\""),
            ("- q1:", "- quest1:", "game-state.md line 35: \"id\" must be q and a number (q1)"),
            ("- q2:", "- q1:", "game-state.md line 36: id q1 is line 35's too; take the next free number"),
            (q1 + " (s5.4)", q1 + "; done (s5.4)",
                "game-state.md line 35 (q1): a done quest needs \"closed\", the source of its closing: no source (a scene such as s4.2, player: \"…\", setup, or inference); the latest scene in the logs is s6.6"),
            (q1 + " (s5.4)", q1 + "; open s6.1 (s5.4)", "game-state.md line 35 (q1): an open quest has no \"closed\""),
            ("due the 4th of Eleint, 1492 DR, noon (about 12 PM)", "due tomorrow at noon",
                "game-state.md line 35 (q1): \"due\" must be a full in-world date with a clock time, the words said beside it (the 14th of Flamerule, 1492 DR, after lunch (about 1 PM))"),
            ("noon (about 12 PM) (s5.4)", "noon (about 12 PM); ask the 4th of Eleint, 1492 DR, dusk (about 7:35 PM) (s5.4)",
                "game-state.md line 35 (q1): a quest has a \"due\" (a deadline) or an \"ask\" (a time to ask whether its event came), not both"),
            ("with Pim Kettering", "with Pim Ketterin",
                "game-state.md line 36 (q2): with: \"Pim Ketterin\" is not a person of the records, the minor table or the sheets"),
            ("- q2: Benno Kettering → Benno Kettering: Find", "- q2: Find",
                "game-state.md line 36: a quest is \"- q3: by → to: what is to be done[; with names][; due or ask a date and clock time][; done, dropped or missed and the closing scene] (source)\""),
            ("- Hessa is boiling eels. (s6.2)", "- Hessa is boiling eels. (s6.2)\n\n## Quests of old\n\n### Completed\n\n- Mend the net (s1.3)",
                "game-state.md line 19 (Completed): a quest is \"- q3: by → to: text (source)\" under ## Quests, with its state, not a list entry"),
            ("- Hessa is boiling eels. (s6.2)", "- Hessa is boiling eels. (s6.2)\n\n## Plan and standing orders\n\n- Lamps out (s6.1)",
                "game-state.md line 17: a plan or errand is a quest under ## Quests; a rule with nothing to carry out goes under ## Standing rules"),
            ("- Hessa is boiling eels. (s6.2)", "Hessa is boiling eels.",
                "game-state.md: line 13: dmc cannot read \"Hessa is boiling eels.\": write a fact as \"- **Key**: value (source)\", a list entry as \"- text (source)\", a quest as \"- q3: by → to: text (source)\" under ## Quests, a place as \"- Name: place (source)\" under ## Places"),
            ("## Places", "## Where they are", "game-state.md: no \"## Places\" section: where each person is goes there, one line a person (\"- Name: place (source)\")"),
        };
        foreach (var (old, @new, expected) in cases)
            CollectionAssert.Contains(Errors(old, @new), expected, $"{@new}\n{string.Join("\n", Errors(old, @new))}");
    }

    /// <summary>FR-019: a person's place is held under Places only; a place line in their block is refused.</summary>
    [TestMethod]
    public void APlaceInAPartyBlockIsRefused()
    {
        var errors = Errors("### Benno Kettering\n", "### Benno Kettering\n\n- **Place**: the quay (s6.1)\n");
        CollectionAssert.Contains(errors, "game-state.md line 25 (Place): a person's place goes under ## Places, one line a person, not in their block");
    }

    /// <summary>A line dmc cannot read is refused by the rules and never stops the print.</summary>
    [TestMethod]
    public void ThePrintSkipsALineItCannotRead()
    {
        string text = StateFixtures.Good.Replace("- Hessa is boiling eels. (s6.2)", "Hessa is boiling eels.");
        Assert.IsNull(StateFile.Parse(text, out var state));
        Assert.HasCount(1, state!.Problems);
        var print = string.Join("\n", StatePrint.Print(state, sources: false));
        StringAssert.Contains(print, "## Quests");
        StringAssert.Contains(print, "- **Present**: Pim Kettering, Hessa Kettering");
    }

    /// <summary>FR-019: the shapes read back as the model the rules check, the source split off the last bracket only when it is one.</summary>
    [TestMethod]
    public void EachLineShapeReadsIntoTheModel()
    {
        Assert.IsNull(StateFile.Parse(StateFixtures.Good, out var state));
        Assert.HasCount(0, state!.Problems, string.Join("\n", state.Problems));
        Assert.AreEqual("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", state.Date);
        Assert.AreEqual("s6.2", state.Fact("In-world date and time", "Scene")!.Source);
        var benno = state.Facts.Single(f => f.Person == "Benno Kettering");
        Assert.AreEqual(("HP", "14 / 22 (temp 0)", "s6.1", "Party status", 25), (benno.Key, benno.Value, benno.Source, benno.Section, benno.Line));
        Assert.AreEqual(("What is happening", "Hessa is boiling eels.", "Scene"), (state.Lists[0].List, state.Lists[0].Text, state.Lists[0].Section));
        Assert.AreEqual(("Hessa Kettering", "here, by the stove", "s6.2"), (state.Places[1].Person, state.Places[1].Where, state.Places[1].Source));
        var q1 = state.Quests[0];
        Assert.AreEqual(("q1", "Hessa Kettering", "Benno Kettering", "Sell the eels at the quay and bring back the coin", "the 4th of Eleint, 1492 DR, noon (about 12 PM)", "open", "s5.4"),
            (q1.Id, q1.By, q1.To, q1.Text, q1.Due, q1.State, q1.Source));
        CollectionAssert.AreEqual(new[] { "Pim Kettering" }, state.Quests[1].With.ToList());
        Assert.IsNull(state.Combat);

        Assert.AreEqual(("dusk (about 7:35 PM)", (string?)null), StateMarkdown.SplitSource("dusk (about 7:35 PM)"));
        Assert.AreEqual(("a note", "player: \"it was me\""), StateMarkdown.SplitSource("a note (player: \"it was me\")"));
        Assert.AreEqual(("HP 9", "s6.1, s5.2"), StateMarkdown.SplitSource("HP 9 (s6.1, s5.2)"));

        string closed = StateFixtures.Good.Replace("### Active", "### Closed this session")
            .Replace("noon (about 12 PM) (s5.4)", "noon (about 12 PM); done s6.2 (s5.4)").Replace("with Pim Kettering (s1.3)", "with Pim Kettering; dropped s6.1 (s1.3)");
        StateFile.Parse(closed, out var after);
        Assert.AreEqual(("done", "s6.2"), (after!.Quests[0].State, after.Quests[0].Closed));
        Assert.AreEqual(("dropped", "s6.1"), (after.Quests[1].State, after.Quests[1].Closed));
        Assert.HasCount(0, after.Problems, string.Join("\n", after.Problems));
    }

    /// <summary>FR-019: the tracker reads from its lines, table and stat blocks, and prints back the same.</summary>
    [TestMethod]
    public void TheCombatTrackerReadsFromItsTable()
    {
        string fight = StateFixtures.Good.Replace("No fight in progress.", """
            - **Round**: 2
            - **Current turn**: Pim Kettering

            | Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |
            |---|---|---|---|---|---|---|---|
            | 17 | Pim Kettering | 14 | 9 / 12 | none | E4 | no | |

            - Eel: AC 12, HP 9
              - bite: +3, 1d4 piercing
            """.Replace("\r\n", "\n"));
        StateFile.Parse(fight, out var state);
        Assert.HasCount(0, state!.Problems, string.Join("\n", state.Problems));
        Assert.AreEqual(("2", "Pim Kettering"), (state.Combat!.Round, state.Combat.Turn));
        Assert.AreEqual("E4", state.Combat.Rows[0].Single(c => c.Column == "cell").Text);
        Assert.AreEqual("Eel: AC 12, HP 9\n  - bite: +3, 1d4 piercing", state.Combat.Blocks.Single());
        StringAssert.Contains(string.Join("\n", StatePrint.Print(state, sources: false)), "| 17 | Pim Kettering | 14 | 9 / 12 | none | E4 | no |  |");
    }

    [TestMethod]
    public void APlaceWithMoreWordsAfterACommaIsAtTheLocation()
    {
        Assert.IsTrue(StatePrint.AtLocation("the Marrow ford, east bank", "the Marrow ford"));
        Assert.IsTrue(StatePrint.AtLocation(" The Marrow Ford ", "the marrow ford"));
        Assert.IsFalse(StatePrint.AtLocation("the Marrow fordway", "the Marrow ford"));
        Assert.IsFalse(StatePrint.AtLocation("Yawning Portal", "The Yawning Portal, Waterdeep"));
        Assert.IsFalse(StatePrint.AtLocation(null, "the ford"));
    }

    /// <summary>The quick check of 2026-12-01: "here (on the perch)" dropped people off Present; the rules refuse it (research R15).</summary>
    [TestMethod]
    public void AHerePlaceWithoutItsCommaIsRefused()
    {
        Assert.IsTrue(StatePrint.LooksHere("here (on the perch)"));
        Assert.IsTrue(StatePrint.LooksHere("Here: asleep"));
        Assert.IsFalse(StatePrint.LooksHere("here, on the perch"));
        Assert.IsFalse(StatePrint.LooksHere("here"));
        Assert.IsFalse(StatePrint.LooksHere("Hereford market"));
        var errors = Errors("here, by the stove", "here (by the stove)");
        CollectionAssert.Contains(errors, "game-state.md line 18 (Hessa Kettering): write \"here\" alone or \"here, <spot>\", with a comma, so the person is in the scene");
    }

    [TestMethod]
    public void PresentIsNotStoredAsAFact()
    {
        var errors = Errors("- **Location**: the barge, galley (s6.2)", "- **Location**: the barge, galley (s6.2)\n- **Present**: Pim (s6.2)");
        CollectionAssert.Contains(errors, "game-state.md line 9: delete the Present line, and change nothing else for it: who is present prints from ## Places (everyone whose place is \"here\")");
    }

    [TestMethod]
    public void ThePrintHasTheTemplatesShapeWithPresentAndQuestsFromTheirOneHome()
    {
        StateFile.Parse(StateFixtures.Good, out var state);
        var print = StatePrint.Print(state!, sources: false);
        string text = string.Join("\n", print);
        StringAssert.StartsWith(text, "# Game state\n\n- **Campaign**: Kettle Run\n- **Current session**: 6\n\n## Scene\n\n- **Location**: the barge, galley\n- **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)\n- **Present**: Pim Kettering, Hessa Kettering\n- **What is happening**: Hessa is boiling eels.");
        StringAssert.Contains(text, "### Benno Kettering\n\n- **Place**: the quay, selling eels\n- **HP**: 14 / 22 (temp 0)");
        StringAssert.Contains(text, "## Combat tracker\n\nNo fight in progress.");
        StringAssert.Contains(text, "## Standing rules\n\n- none");
        StringAssert.Contains(text, "## Quests\n\n### Active\n\n- q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM)\n"
            + "- q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering\n\n### Missed\n\n- none\n\n### Closed this session\n\n- none");
        StringAssert.Contains(string.Join("\n", StatePrint.Print(state!, sources: true)), "- **Present**: Pim Kettering, Hessa Kettering (s6.2)");
    }

    /// <summary>
    /// T012: the Markdown the Good state stands for, in the template's shape as a campaign before the migration holds it,
    /// and the checked file give the readers the same scene words and Present line.
    /// </summary>
    [TestMethod]
    public void TheCheckedFileAndTheOldMarkdownGiveTheReadersTheSameScene()
    {
        var fromChecked = GameStateText.Lines(Root);
        File.WriteAllText(Path.Combine(Root, "game-state.md"), """
            # Game state

            The present moment only. History goes in `story/sessions/`.

            - **Campaign**: Kettle Run
            - **Current session**: 6

            ## Scene

            - **Location**: the barge, galley
            - **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)
            - **Present**: Pim Kettering, Hessa Kettering
            - **What is happening**: Hessa is boiling eels.

            ## Party status

            ### Benno Kettering

            - **HP**: 14 / 22 (temp 0)

            ## Standing rules

            - none

            ## Quests

            ### Active

            - q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM)
            - q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering

            ## Pending

            - none
            """.Replace("\r\n", "\n"));
        Assert.IsFalse(StateFile.Has(Root));
        var fromMarkdown = GameStateText.Lines(Root);
        Assert.AreEqual(Dmc.Size.ReadSet.PresentText(fromMarkdown).Split('\n')[0], Dmc.Size.ReadSet.PresentText(fromChecked).Split('\n')[0]);
        Assert.AreEqual(Dmc.Retrieval.SceneRead.Text(fromMarkdown), Dmc.Retrieval.SceneRead.Text(fromChecked));
    }

    [TestMethod]
    public void TheReadersReadThePrintOfACheckedFileAndAnOldFileAsItIs()
    {
        Assert.IsTrue(StateFile.Has(Root));
        var lines = GameStateText.Lines(Root);
        Assert.AreEqual("# Game state", lines[0].Text);
        Assert.AreEqual("game-state.md", GameStateText.FileRead(Root));
        StringAssert.StartsWith(Dmc.Size.ReadSet.PresentText(lines), "- **Present**: Pim Kettering, Hessa Kettering\n");

        File.WriteAllText(Path.Combine(Root, "game-state.md"), "# Game state\n\n## Scene\n\n- **Present**: Pim Kettering\n");
        Assert.IsFalse(StateFile.Has(Root));
        Assert.AreEqual("- **Present**: Pim Kettering", Dmc.Size.ReadSet.PresentText(GameStateText.Lines(Root)));

        // At standard 12 the file is checked even without its Places section, so the rules say it is missing.
        File.WriteAllText(Path.Combine(Root, ".standard"), "12\n");
        Assert.IsTrue(StateFile.Has(Root));
    }

    [TestMethod]
    public void TheFullSavesCheckListsQuestsPastDueOpenGoalsWornItemsAndRestatements()
    {
        string state = StateFixtures.Good.Replace("the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", "the 5th of Eleint, 1492 DR, dusk (about 7:35 PM)");
        StateFixtures.Put(_folder, state);
        File.AppendAllText(Path.Combine(Root, "story", "sessions", "session-006.md"), "\n- **Loose ends from this session**: sell the eels at the quay and bring back the coin\n");
        string records = Path.Combine(Root, "records");
        File.WriteAllText(Path.Combine(records, "pim-kettering.json"), """
            {
              "person": "Pim Kettering",
              "sheet": "npc-pim-kettering.md",
              "rows": [ { "kind": "name", "from": "anyone", "word": "Pim", "source": "setup" } ],
              "lists": [
                { "list": "Looks", "text": "a borrowed oilskin", "source": "s6.1", "until": "the 4th of Eleint, 1492 DR" },
                { "list": "Looks", "text": "a paper crown", "source": "s6.1", "until": "the end of the fair" }
              ]
            }
            """);
        var findings = StateCheck.Findings(_folder, RecordFixtures.Campaign);
        CollectionAssert.AreEqual(new[]
        {
            "quest q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM), passed (s5.4): its time has passed; dmc state archive moves it to the history as missed. If it was done in time, mark it done (with the scene) first",
            "open goal q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering (s1.3): did this session finish it or drop it? Then close it (done or dropped, with the scene); if not, it stays open",
            "records/pim-kettering.json list 1 (Pim Kettering's Looks, until the 4th of Eleint, 1492 DR): its date has passed: take it off, or set a new end",
            "records/pim-kettering.json list 2 (Pim Kettering's Looks, until the end of the fair): temporary: keep it on, or take it off",
            $"story/sessions/session-006.md:{File.ReadAllLines(Path.Combine(Root, "story", "sessions", "session-006.md")).Length} restates quest q1: name it by its id instead",
        }, findings, string.Join("\n", findings));
    }

    /// <summary>The slip test of 2026-11-30: a person "here" moves with the scene, and prints at its Location.</summary>
    [TestMethod]
    public void APersonHereMovesWithTheSceneAndPrintsAtItsLocation()
    {
        Assert.IsTrue(StatePrint.IsHere(" Here "));
        Assert.IsTrue(StatePrint.IsHere("here, by the stove"));
        Assert.IsFalse(StatePrint.IsHere("hereford"));
        Assert.IsFalse(StatePrint.IsHere("the hall, here"));
        string moved = StateFixtures.Good.Replace("- **Location**: the barge, galley", "- **Location**: the mill")
            .Replace("- Benno Kettering: the quay, selling eels", "- Benno Kettering: here, at the door");
        StateFile.Parse(moved, out var state);
        string text = string.Join("\n", StatePrint.Print(state!, sources: false));
        StringAssert.Contains(text, "- **Present**: Pim Kettering, Hessa Kettering, Benno Kettering");
        StringAssert.Contains(text, "### Benno Kettering\n\n- **Place**: the mill, at the door\n");
    }

    /// <summary>
    /// The slip test of 2026-11-30: a present-moment line from an earlier session is listed at the full save; what the
    /// player was about to do is only taken off, never written again from an earlier session (stage A's quick check).
    /// </summary>
    [TestMethod]
    public void TheFullSavesCheckAsksAboutPresentMomentLinesFromAnEarlierSession()
    {
        string state = StateFixtures.Good
            .Replace("- Hessa is boiling eels. (s6.2)", "- Hessa is boiling eels. (s5.2)")
            .Replace("- **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)",
                "- **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)\n- **The player was about to**: ask about the bell (s4.1)")
            + "\n## Standing rules\n\n- Lamps out by the second bell (s5.3)\n\n## Pending\n\n- Benno's haggling roll (s6.1)";
        StateFixtures.Put(_folder, state);
        var findings = StateCheck.Findings(_folder, RecordFixtures.Campaign).Where(f => f.Contains("before this session", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "game-state.md line 10 (The player was about to): from s4.1, before this session: what the player means to do is theirs to say: take it off, and write a new one only from what they said this session",
            "game-state.md line 14 (What is happening): from s5.2, before this session: still so now? Write it again with a scene of this session, or take it off",
            "game-state.md line 40 (Standing rules): from s5.3, before this session: still a rule in force here? A plan or errand is a quest (qN); a rule no longer in play goes; one that holds, write it again with a scene of this session",
        }, findings, string.Join("\n", findings));
    }

    [TestMethod]
    public void UntilIsOnlyForALooksEntry()
    {
        File.WriteAllText(Path.Combine(Root, "records", "pim-kettering.json"), """
            {
              "person": "Pim Kettering",
              "sheet": "npc-pim-kettering.md",
              "rows": [ { "kind": "name", "from": "anyone", "word": "Pim", "source": "setup" } ],
              "lists": [ { "list": "History", "text": "fell in the river", "source": "s2.5", "until": "the 4th of Eleint" } ]
            }
            """);
        var loaded = RecordFiles.Read(Root);
        var errors = RecordRules.Check(SceneBook.For(_folder, RecordFixtures.Campaign), loaded.Records).Errors;
        CollectionAssert.Contains(errors, "records/pim-kettering.json list 1 (\"History\"): \"until\" is only for a Looks entry, a temporary worn item");
    }

    [TestMethod]
    public void TheDraftHasOneEntryForEachLineOfContent()
    {
        File.WriteAllText(Path.Combine(Root, "game-state.md"), """
            # Game state

            The present moment only. <!-- a comment -->

            - **Campaign**: Kettle Run
            - **Current session** (s6.1): 6

            ## Scene

            - **Location**: the barge (s6.2)
            - **Present**: Pim Kettering, Hessa Kettering

            ## Party status

            ### Benno Kettering

            - **HP**: 14 / 22 (s6.1, s5.2)

            ### With the party, not companions

            - none

            ## Combat tracker

            No fight in progress.

            ## Quests

            ### Active

            - Find the lost bell (s1.3)
            """.Replace("\r\n", "\n"));
        var entries = StateDraft.FromMarkdown(Root);
        var shown = entries.Select(e => $"{e.Kind}|{e.Section}|{e.Person}|{e.Key}|{e.Text}|{e.Source}").ToList();
        CollectionAssert.AreEqual(new[]
        {
            "list||||The present moment only.|",
            "fact|||Campaign|Kettle Run|",
            "fact|||Current session|6|s6.1",
            "fact|Scene||Location|the barge (s6.2)|s6.2",
            "present|Scene||Present|Pim Kettering, Hessa Kettering|",
            "fact|Party status|Benno Kettering|HP|14 / 22 (s6.1, s5.2)|s6.1",
            "list|Quests||Active|Find the lost bell (s1.3)|s1.3",
        }, shown, string.Join("\n", shown));
    }

    [TestMethod]
    public void TheShapeCheckFailsOnAnUncheckedFileAndPassesOnAGoodState()
    {
        var accounting = Dmc.Campaign.AccountingFile.Parse("", "accounting.tsv");
        var old = new Dictionary<string, string> { ["game-state.md"] = "# Game state\n" };
        var left = new Dictionary<string, string> { ["game-state.md"] = "# Game state\n" };
        CollectionAssert.AreEqual(new[] { "state-checked: game-state.md has no ## Places section: give each person one place there" },
            Dmc.Campaign.MigrationChecks.Run("state-checked", new(old, left, accounting)).ToList());
        var done = new Dictionary<string, string> { ["game-state.md"] = StateFixtures.Good };
        Assert.HasCount(0, Dmc.Campaign.MigrationChecks.Run("state-checked", new(old, done, accounting)).ToList());
    }
}

/// <summary>
/// Task T002: every reader of the game state in <c>dmc</c> goes through <see cref="GameStateText"/>, so a campaign on
/// either side of the game-state migration reads the same way. A literal <c>"game-state.md"</c> in <c>src/Dmc.Cli</c>
/// is allowed only where the Markdown file itself is meant: <c>States/</c>, the label check's watched files, the shape
/// checks of migrations before this one, and the transcript digest, which counts edits of either file.
/// </summary>
[TestClass]
public sealed class StateReadersTests
{
    /// <summary>The files that may name <c>game-state.md</c> as a literal, relative to <c>src/Dmc.Cli</c>.</summary>
    static readonly string[] Allowed = ["Labels/LabelCheck.cs", "Campaign/MigrationChecks.cs", "Digest/Session.cs"];

    [TestMethod]
    public void NoReaderOutsideStatesNamesTheMarkdownFile()
    {
        string src = Path.Combine(TestEnv.Root, "src", "Dmc.Cli");
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(src, p).Replace('\\', '/'))
            .Where(p => !p.StartsWith("States/", StringComparison.Ordinal) && !p.StartsWith("bin/", StringComparison.Ordinal)
                        && !p.StartsWith("obj/", StringComparison.Ordinal) && !Allowed.Contains(p))
            .Where(p => File.ReadLines(Path.Combine(src, p)).Any(l => !l.TrimStart().StartsWith("///", StringComparison.Ordinal) && l.Contains("\"game-state.md\"", StringComparison.Ordinal)))
            .ToList();
        Assert.HasCount(0, found, "read the state through GameStateText: " + string.Join(", ", found));
    }
}
