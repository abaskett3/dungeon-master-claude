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

    [TestMethod]
    public void EachBreakIsOneLineNamingTheEntry()
    {
        var cases = new (string Old, string New, string Expected)[]
        {
            ("""{ "key": "Campaign", "source": "setup", "value": "Kettle Run" }""", """{ "key": "Campaign", "value": "Kettle Run" }""",
                "game-state.json fact 1 (Campaign): no source (a scene such as s4.2, player: \"…\", setup, or inference)"),
            ("\"source\": \"s6.1\", \"value\": \"14", "\"source\": \"s9.1\", \"value\": \"14", "game-state.json fact 5 (HP): scene s9.1 is not in the session logs"),
            ("""{ "key": "Campaign", "source": "setup", "value": "Kettle Run" }""",
                """{ "key": "Campaign", "source": "setup", "value": "Kettle Run" }, { "key": "campaign ", "source": "setup", "value": "Other" }""",
                "game-state.json fact 2 (campaign ): a second value for a key that fact 1 already holds; change fact 1 instead"),
            ("\"value\": \"the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)\"", "\"value\": \"the 3rd of Eleint, dusk (about 7:35 PM)\"",
                "game-state.json fact 4 (In-world date and time): \"the 3rd of Eleint\" has no year: write the full in-world date with its year (<year> DR)"),
            ("""{ "person": "Pim Kettering", "source": "s6.2", "place": "here" },""",
                """{ "person": "Pim Kettering", "source": "s6.2", "place": "here" }, { "person": "pim kettering", "source": "s6.2", "place": "the quay" },""",
                "game-state.json place 2 (pim kettering): a second place for a person that place 1 already holds; change place 1 instead"),
            ("\"place\": \"here\"", "\"place\": \"here, until the 4th of Eleint\"",
                "game-state.json place 1 (Pim Kettering): \"the 4th of Eleint\" has no year: write the full in-world date with its year (<year> DR)"),
            ("\"place\": \"here\"", "\"place\": \"The barge, galley, at the oars\"",
                "game-state.json place 1 (Pim Kettering): the place is the scene's Location in its words; write \"here\" (or \"here, <spot>\"), so the place moves with the scene"),
            ("\"person\": \"Pim Kettering\", \"source\": \"s6.2\"", "\"person\": \"Pim Ketterin\", \"source\": \"s6.2\"",
                "game-state.json place 1: \"Pim Ketterin\" is not a person of the records, the minor table or the sheets"),
            ("\"id\": \"q1\"", "\"id\": \"quest1\"", "game-state.json quest 1: \"id\" must be q and a number (q1)"),
            ("\"id\": \"q2\"", "\"id\": \"q1\"", "game-state.json quest 2: id q1 is quest 1's too; take the next free number"),
            ("\"state\": \"open\" },", "\"state\": \"done\" },",
                "game-state.json quest 1 (q1): a done quest needs \"closed\", the source of its closing: no source (a scene such as s4.2, player: \"…\", setup, or inference)"),
            ("\"state\": \"open\" },", "\"state\": \"finished\" },", "game-state.json quest 1 (q1): \"state\" must be one of open, done, dropped, missed"),
            ("\"state\": \"open\" },", "\"state\": \"open\", \"closed\": \"s6.1\" },", "game-state.json quest 1 (q1): an open quest has no \"closed\""),
            ("\"due\": \"the 4th of Eleint, 1492 DR, noon (about 12 PM)\"", "\"due\": \"tomorrow at noon\"",
                "game-state.json quest 1 (q1): \"due\" must be a full in-world date with a clock time, the words said beside it (the 14th of Flamerule, 1492 DR, after lunch (about 1 PM))"),
            ("\"due\": \"the 4th of Eleint, 1492 DR, noon (about 12 PM)\"", "\"due\": \"the 4th of Eleint, 1492 DR, noon (about 12 PM)\", \"ask\": \"the 4th of Eleint, 1492 DR, dusk (about 7:35 PM)\"",
                "game-state.json quest 1 (q1): a quest has a \"due\" (a deadline) or an \"ask\" (a time to ask whether its event came), not both"),
            ("\"with\": [\"Pim Kettering\"]", "\"with\": [\"Pim Ketterin\"]",
                "game-state.json quest 2 (q2): with: \"Pim Ketterin\" is not a person of the records, the minor table or the sheets"),
            ("\"with\": [\"Pim Kettering\"]", "\"with\": \"Pim Kettering\"", "game-state.json quest 2: \"with\" must be a list of names"),
            ("\"by\": \"Benno Kettering\", ", "", "game-state.json quest 2 (q2): needs \"by\" (who gave or made it) and \"to\" (who carries it out)"),
            ("""{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }""",
                """{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }, { "list": "Active", "source": "s1.3", "text": "Mend the net", "section": "Quests" }""",
                "game-state.json list entry 2 (Active): a quest goes in \"quests\", with its state (open, done, dropped or missed), not in a list"),
            ("""{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }""",
                """{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }, { "list": "Standing orders", "source": "s6.1", "text": "Lamps out", "section": "Plan and standing orders" }""",
                "game-state.json list entry 2: a plan or errand is a quest (\"quests\"); a rule with nothing to carry out is the list \"Standing rules\", \"section\": \"Standing rules\""),
            ("""{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }""",
                """{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }, { "key": "Present", "source": "s6.2", "value": "Pim", "section": "Scene" }""",
                "game-state.json list entry 2: unknown key \"key\" (a list entry has list, source, text, section)"),
        };
        foreach (var (old, @new, expected) in cases)
            CollectionAssert.Contains(Errors(old, @new), expected, $"{@new}\n{string.Join("\n", Errors(old, @new))}");
    }

    /// <summary>Review of PR 327: a fact with a person outside Party status is refused, since no block would print it.</summary>
    [TestMethod]
    public void AFactWithAPersonBelongsInPartyStatus()
    {
        string json = StateFixtures.Good.Replace("{ \"key\": \"HP\", \"person\": \"Benno Kettering\", \"source\": \"s6.1\", \"value\": \"14 / 22 (temp 0)\", \"section\": \"Party status\" }",
            "{ \"key\": \"Mood\", \"person\": \"Benno Kettering\", \"source\": \"s6.1\", \"value\": \"sour\", \"section\": \"Scene\" }");
        StateFile.Parse(json, out var state);
        CollectionAssert.Contains(StateRules.Check(SceneBook.For(_folder, RecordFixtures.Campaign), state!, StateRules.PersonsOf(Root)),
            "game-state.json fact 5 (Mood): a fact with a \"person\" belongs in \"section\": \"Party status\", where that person's block prints it");
    }

    /// <summary>Review of PR 327: a fact with no key or an entry with no list is refused by the rules and never stops the print.</summary>
    [TestMethod]
    public void ThePrintSkipsAFactWithNoKeyAndAnEntryWithNoList()
    {
        string json = StateFixtures.Good.Replace("\"list\": \"What is happening\", ", "").Replace("{ \"key\": \"In-world date and time\", ", "{ ");
        Assert.IsNull(StateFile.Parse(json, out var state));
        var print = string.Join("\n", StatePrint.Print(state!, sources: false));
        StringAssert.Contains(print, "## Quests");
        StringAssert.Contains(print, "- **Present**: Pim Kettering, Hessa Kettering");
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
        var errors = Errors("\"place\": \"here, by the stove\"", "\"place\": \"here (by the stove)\"");
        CollectionAssert.Contains(errors, "game-state.json place 2 (Hessa Kettering): write \"here\" alone or \"here, <spot>\", with a comma, so the person is in the scene");
    }

    [TestMethod]
    public void PresentIsNotStoredAsAFact()
    {
        var errors = Errors("""{ "key": "Campaign", "source": "setup", "value": "Kettle Run" },""",
            """{ "key": "Campaign", "source": "setup", "value": "Kettle Run" }, { "key": "Present", "source": "s6.2", "value": "Pim", "section": "Scene" },""");
        CollectionAssert.Contains(errors, "game-state.json fact 2: Present is not stored; it prints from \"places\" (one place a person)");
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
    /// T012: the Markdown the Good state stands for, written in the template's shape as a campaign before the migration
    /// holds it, and the JSON give the readers the same scene words and Present line.
    /// </summary>
    [TestMethod]
    public void TheJsonAndItsMarkdownGiveTheReadersTheSameScene()
    {
        var fromJson = GameStateText.Lines(Root);
        File.Delete(StateFixtures.StatePath(_folder));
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
        var fromMarkdown = GameStateText.Lines(Root);
        Assert.AreEqual(Dmc.Size.ReadSet.PresentText(fromMarkdown).Split('\n')[0], Dmc.Size.ReadSet.PresentText(fromJson).Split('\n')[0]);
        Assert.AreEqual(Dmc.Retrieval.SceneRead.Text(fromMarkdown), Dmc.Retrieval.SceneRead.Text(fromJson));
    }

    [TestMethod]
    public void TheReadersReadThePrintWhereTheJsonIsAndTheMarkdownElsewhere()
    {
        var lines = GameStateText.Lines(Root);
        Assert.AreEqual("# Game state", lines[0].Text);
        Assert.AreEqual("game-state.json", GameStateText.FileRead(Root));
        StringAssert.StartsWith(Dmc.Size.ReadSet.PresentText(lines), "- **Present**: Pim Kettering, Hessa Kettering\n");

        File.Delete(StateFixtures.StatePath(_folder));
        File.WriteAllText(Path.Combine(Root, "game-state.md"), "# Game state\n\n## Scene\n\n- **Present**: Pim Kettering\n");
        Assert.AreEqual("game-state.md", GameStateText.FileRead(Root));
        Assert.AreEqual("- **Present**: Pim Kettering", Dmc.Size.ReadSet.PresentText(GameStateText.Lines(Root)));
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
        string moved = StateFixtures.Good.Replace("\"value\": \"the barge, galley\"", "\"value\": \"the mill\"")
            .Replace("\"place\": \"the quay, selling eels\"", "\"place\": \"here, at the door\"");
        StateFile.Parse(moved, out var state);
        string text = string.Join("\n", StatePrint.Print(state!, sources: false));
        StringAssert.Contains(text, "- **Present**: Pim Kettering, Hessa Kettering, Benno Kettering");
        StringAssert.Contains(text, "### Benno Kettering\n\n- **Place**: the mill, at the door\n");
    }

    /// <summary>The slip test of 2026-11-30: a present-moment line from an earlier session is listed at the full save.</summary>
    [TestMethod]
    public void TheFullSavesCheckAsksAboutPresentMomentLinesFromAnEarlierSession()
    {
        string state = StateFixtures.Good
            .Replace("""{ "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }""",
                """{ "list": "What is happening", "source": "s5.2", "text": "Hessa is boiling eels.", "section": "Scene" }, { "list": "Pending", "source": "s6.1", "text": "Benno's haggling roll", "section": "Pending" }, { "list": "Standing rules", "source": "s5.3", "text": "Lamps out by the second bell", "section": "Standing rules" }""")
            .Replace("""{ "key": "Current session", "source": "s6", "value": "6" },""",
                """{ "key": "Current session", "source": "s6", "value": "6" }, { "key": "The player was about to", "source": "s4.1", "value": "ask about the bell", "section": "Scene" },""");
        StateFixtures.Put(_folder, state);
        var findings = StateCheck.Findings(_folder, RecordFixtures.Campaign).Where(f => f.Contains("before this session", StringComparison.Ordinal)).ToList();
        CollectionAssert.AreEqual(new[]
        {
            "game-state.json fact 3 (The player was about to): from s4.1, before this session: still so now? Write it again with a scene of this session, or take it off",
            "game-state.json list entry 1 (What is happening): from s5.2, before this session: still so now? Write it again with a scene of this session, or take it off",
            "game-state.json list entry 3 (Standing rules): from s5.3, before this session: still a rule in force here? A plan or errand is a quest (qN); a rule no longer in play goes; one that holds, write it again with a scene of this session",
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
    public void TheShapeCheckFailsOnMarkdownLeftAndPassesOnAGoodState()
    {
        var accounting = Dmc.Campaign.AccountingFile.Parse("", "accounting.tsv");
        var old = new Dictionary<string, string> { ["game-state.md"] = "# Game state\n" };
        var left = new Dictionary<string, string> { ["game-state.md"] = "# Game state\n" };
        CollectionAssert.AreEqual(new[] { "state-in-json: game-state.md is still Markdown: move its lines into game-state.json", "state-in-json: no game-state.json" },
            Dmc.Campaign.MigrationChecks.Run("state-in-json", new(old, left, accounting)).ToList());
        var done = new Dictionary<string, string> { ["game-state.json"] = StateFixtures.Good };
        Assert.HasCount(0, Dmc.Campaign.MigrationChecks.Run("state-in-json", new(old, done, accounting)).ToList());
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
