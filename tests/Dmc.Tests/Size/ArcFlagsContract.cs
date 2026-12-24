using Dmc.Tests.Support;
using static Dmc.Tests.Size.SizeFixtures;

namespace Dmc.Tests.Size;

/// <summary>
/// The Arc plan flags of <c>dmc size NAME --arc</c> (spec 016 FR-026, contracts/size-arc-flags.md), in this process and
/// through the published binary: each fires and stays silent once fixed, none print for a plan that is only Character
/// arcs, and <c>--check</c>, which the resume runs, prints none of them.
/// </summary>
public abstract class ArcFlagsContract
{
    /// <summary>The test's temporary DMC folder, with a fixture campaign at session 3.</summary>
    string _root = "";

    /// <summary>Run <c>dmc size</c> with these arguments.</summary>
    protected abstract ProcessResult Size(params string[] args);

    /// <summary>A current stage that is well: begun at s2 with a budget of 4, at session 3.</summary>
    const string Current = "- Stage 2, rising action (current since s2, about 4 sessions): the tower goes up.";

    /// <summary>An antagonist whose next move has an in-world date.</summary>
    const string Gloam = "### Gloam\n\n- **Next move**: a lure at the north ridge. `due: the 14th of Nightal`\n";

    /// <summary>Makes the DMC folder with a campaign at session 3 whose plan is well, and Auntie Hush's sheet, dead.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _root = NewDmcFolderWithCampaign();
        Write(_root, "game-state.md", GameState([]));
        Write(_root, "character-sheets/npc-auntie-hush.md", "# Auntie Hush\n\n- **Status**: DEAD (s28.1, in the Cold Chamber)\n");
        Notes("- Stage 1: DONE (the raid; Hush unmasked)\n" + Current, Gloam);
    }

    /// <summary>Deletes the folder.</summary>
    [TestCleanup]
    public void RemoveFolder() => DmcFolders.Delete(_root);

    /// <summary>Writes <c>dm-notes.md</c> with this Arc plan after its comment and Character arcs, and these Antagonists.</summary>
    void Notes(string plan, string antagonists) =>
        Write(_root, "story/dm-notes.md",
            "# DM notes\n\n## Arc plan\n\n<!--\nThe template's comment: current since s9, about 4 sessions, Hush.\n-->\n\n"
            + "- Character arcs:\n  - Shale: keep Kibil home.\n\n" + plan + "\n\n## Antagonists\n\n" + antagonists + "\n## Opposition\n\n| Who |\n|---|\n");

    /// <summary>The lines <c>dmc size test-campaign --arc</c> prints.</summary>
    List<string> Arc()
    {
        var result = Size(Name, "--arc", "--folder", _root);
        Assert.AreEqual(0, result.ExitCode, result.Stderr);
        return [.. result.StdoutLines];
    }

    /// <summary>The fixture's plan, current and with a clock, prints nothing.</summary>
    [TestMethod]
    public void AWellKeptPlanPrintsNothing() => Assert.HasCount(0, Arc());

    /// <summary>A plan of only Character arcs and Last played, a module campaign's before its end, prints nothing.</summary>
    [TestMethod]
    public void APlanOfOnlyCharacterArcsPrintsNothing()
    {
        Write(_root, "story/dm-notes.md", "# DM notes\n\n## Arc plan\n\n- Character arcs:\n  - Shale: Auntie Hush wants Kibil.\n- Last played (as of s2): fight s2.1\n\n## Antagonists\n\n### Gloam\n\n- wants the valley\n");
        Assert.HasCount(0, Arc(), "a module campaign before its end: no file says it is finished");
        Write(_root, "story/dm-notes.md", File.ReadAllText(Path.Combine(KitTemplates, "story", "dm-notes.md")));
        Assert.HasCount(0, Arc(), "the template as it is");
    }

    /// <summary>A dead person named on a live line fires; a line that says dead or DONE does not.</summary>
    [TestMethod]
    public void ADeadPersonNamedAheadFiresAndALineSayingDeadOrDoneDoesNot()
    {
        Notes("- Stage 1: DONE (Hush unmasked)\n- Gloam's lures: Hush is dead (s28.1), so they need Gloam.\n" + Current, Gloam);
        Assert.HasCount(0, Arc());
        Notes(Current + "\n- The raising: Hush prepares the quench.", Gloam);
        CollectionAssert.AreEqual(new[] { "arc: the plan still names Auntie Hush, whose sheet says dead: revise the stages ahead (step 5, Revise)" }, Arc(),
            "named by her own name only");
        Notes(Current, Gloam + "### Auntie Hush (green hag)\n\n- **Next move**: sing Kibil away.\n");
        CollectionAssert.AreEqual(new[] { "arc: the plan still names Auntie Hush, whose sheet says dead: revise the stages ahead (step 5, Revise)" }, Arc(),
            "still in Antagonists, and a dead antagonist gets no clock line");
    }

    /// <summary>A plan with no current stage fires, then one whose current stage has no budget.</summary>
    [TestMethod]
    public void NoCurrentStageAndNoBudgetFire()
    {
        Notes("- Stage 2, rising action: the tower goes up.", Gloam);
        CollectionAssert.AreEqual(new[] { "arc: no current stage (current since sN): add it (step 5, Arc plan)" }, Arc());
        Notes("- Stage 2, rising action (current since s2): the tower goes up.", Gloam);
        CollectionAssert.AreEqual(new[] { "arc: the current stage has no budget in sessions: add one (step 5, Arc plan)" }, Arc());
    }

    /// <summary>A stage of N sessions from sK covers sK to sK+N-1: at sK+N it is past its budget.</summary>
    [TestMethod]
    public void AStagePastItsBudgetFires()
    {
        Notes("- Stage 2 (current since s1, about 2 sessions): the tower.", Gloam);
        CollectionAssert.AreEqual(new[] { "arc: the current stage began at s1 with a budget of 2 and this is s3: move it on and give it a new budget (step 5, Pace)" }, Arc(),
            "s1 and s2 were its two sessions");
        Notes("- Stage 2 (current since s1, about 3 sessions): the tower.", Gloam);
        Assert.HasCount(0, Arc(), "s3 is the budget's last session, not past it");
    }

    /// <summary>A dead person's surname or place name alone, or a living relative who shares it, does not fire; their own name does.</summary>
    [TestMethod]
    public void ASurnameOrPlaceAloneDoesNotNameTheDead()
    {
        Write(_root, "character-sheets/npc-brunna-kelderak.md", "# Warden Brunna Kelderak\n\n- **Status**: dead (a ghost, bound to her post)\n");
        Notes(Current + "\n- The climb: a coal from a Kelderak hearth lights the waystone; Hala Kelderak carries it.", Gloam);
        Assert.HasCount(0, Arc(), "Kelderak Deep and a living Kelderak are not Brunna");
        Notes(Current + "\n- The climb: Brunna's counsel on the 15th.", Gloam);
        CollectionAssert.AreEqual(new[] { "arc: the plan still names Warden Brunna Kelderak, whose sheet says dead: revise the stages ahead (step 5, Revise)" }, Arc());
    }

    /// <summary>A next move's date is read in any case, with or without the backticks, and in any calendar's words.</summary>
    [TestMethod]
    [DataRow("Due: Midwinter night")]
    [DataRow("`due: the 14th of Nightal, dusk`")]
    [DataRow("due: 3 Kythorn, unless the bridge holds")]
    [DataRow("due:2024-05-01")]
    public void ADueDateIsRead(string due)
    {
        Notes(Current, $"### Gloam\n\n- **Next move**: a lure at the north ridge. {due}\n");
        Assert.HasCount(0, Arc(), due);
    }

    /// <summary>
    /// A next move timed only by a session, as every plan was before plan 403, has no date, and neither has a <c>due:</c>
    /// left empty; a session named in the antagonist's history neither gives a date nor takes one away.
    /// </summary>
    [TestMethod]
    [DataRow("- **Next move**: a lure at the north ridge, by s5.", 1)]
    [DataRow("- **Next move**: a lure at the north ridge. `due: `", 1)]
    [DataRow("- **Next move**: a lure at the north ridge.\n- The party knew her name by s2.", 1)]
    [DataRow("- **Next move**: a lure at the north ridge. `due: the 14th of Nightal`\n- The party knew her name by s2.", 0)]
    public void ASessionIsNotADate(string lines, int flags)
    {
        Notes(Current, $"### Gloam\n\n{lines}\n");
        Assert.HasCount(flags, Arc(), lines);
    }

    /// <summary>An antagonist whose next move has no in-world date fires, in either form of the section.</summary>
    [TestMethod]
    public void AnAntagonistWithNoDateFires()
    {
        Notes(Current, "### Gloam\n\n- **Next move**: a lure at the north ridge, when the frost comes.\n");
        CollectionAssert.AreEqual(new[] { "arc: Gloam's next move has no in-world date (due: ...): add one (step 5, Clocks)" }, Arc());
        Notes(Current, "- **Gloam** (the eldest): a lure at the north ridge.\n- **The wyvern**: hunts. due: the full moon\n");
        CollectionAssert.AreEqual(new[] { "arc: Gloam's next move has no in-world date (due: ...): add one (step 5, Clocks)" }, Arc(), "entries as list items");
    }

    /// <summary>The Arc plan with this body under its current stage, and Gloam, whose move is dated.</summary>
    void Plan(string body) => Notes(Current + "\n" + body, Gloam);

    /// <summary>
    /// Two dangers a day or less apart fire once a pair, whatever the order, with or without a year and across the turn
    /// of the year (Harptos: the 30th of Nightal comes before the 1st of Hammer); two days apart, a danger that is done
    /// or played, and a pair one of whose lines says <c>close:</c> and why do not (plan 403).
    /// </summary>
    [TestMethod]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal, dusk`\n- Stage 4: the door. `due: the 17th of Nightal`", 1)]
    [DataRow("- Stage 3: the tower. `due: the 17th of Nightal`\n- Stage 4: the door. `due: the 16th of Nightal`", 1)]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 16th of Nightal, midnight`", 1)]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal, 1493 DR`\n- Stage 4: the door. `due: the 17th of Nightal, 1493 DR`", 1)]
    [DataRow("- Stage 3: the tower. `due: the 30th of Nightal`\n- Stage 4: the door. `due: the 1st of Hammer`", 1)]
    [DataRow("- Stage 3: the tower. `due: the 30th of Nightal, 1493 DR`\n- Stage 4: the door. `due: the 1st of Hammer, 1493 DR`", 0)]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 18th of Nightal`", 0)]
    [DataRow("- Stage 3: DONE (the tower). `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the tower, played s2. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal` `close: Shale struck first`", 0)]
    [DataRow("- Stage 3: the tower. `due: the 16th of Nightal`\n- Stage 4: the door, close to the river. `due: the 17th of Nightal`", 1)]
    public void DangersADayOrLessApartFire(string body, int flags)
    {
        Plan(body);
        var arc = Arc();
        Assert.HasCount(flags, arc, body);
        foreach (string line in arc)
            StringAssert.StartsWith(line, "arc: two dangers are a day or less apart (", body);
    }

    /// <summary>The line names both dates as written, and says what to do.</summary>
    [TestMethod]
    public void TheCloseLineNamesBothDates()
    {
        Plan("- Stage 3: the tower. `due: the 16th of Nightal, dusk`\n- Stage 4: the door. `due: the 17th of Nightal`");
        CollectionAssert.AreEqual(new[] { "arc: two dangers are a day or less apart (the 16th of Nightal, dusk; the 17th of Nightal): put ordinary life between them, or write close: and why on one (step 5, Revise)" }, Arc());
    }

    /// <summary>
    /// The dates are read a stage at a time (the code review of PR #414): a stage is done or played as a whole, wherever
    /// its line says so; one day on both its line and its Mix line is one danger; <c>close:</c> on either counts; and a
    /// date in another item of the plan, or in a list under a stage, is no other danger's.
    /// </summary>
    [TestMethod]
    [DataRow("- Stage 3: done (the raid). `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`", 0)]
    [DataRow("- **Shape**: Five Commandments.\n  3. **Done** (s5 to s7): the raid. `due: the 16th of Nightal`\n  4. The door. `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3, the raid: done\n  - It came `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n  - Mix: `crisis: chase, capture`, played s2\n- Stage 4: the door. `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n  - Mix: `crisis: chase, capture`, played s2; `crisis: elite team, escort`\n- Stage 4: the door. `due: the 17th of Nightal`", 1)]
    [DataRow("- Stage 3: a door done in oak, and the party played for fools. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`", 1)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n  - Mix: `crisis: chase, capture` `due: the 16th of Nightal, dusk`", 0)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n- Stage 4: the door. `due: the 17th of Nightal`\n- **Mix, stage 4:** a siege, `close: Shale struck first`", 0)]
    [DataRow("- Stage 3: two raids. `due: the 16th of Nightal`\n  - Then the river, `due: the 17th of Nightal`", 1)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n- Side quests: the wedding, `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n- Side quests:\n  1. the wedding, `due: the 17th of Nightal`", 0)]
    [DataRow("- Stage 3: the raid. `due: the 16th of Nightal`\n  1. the gate\n  2. the hall, `due: the 16th of Nightal`", 0)]
    [DataRow("#### Stage 3: the raid\n\nIt comes `due: the 16th of Nightal`.\n\n#### Stage 4: the door\n\nIt comes `due: the 17th of Nightal`.", 1)]
    public void DatesAreReadAStageAtATime(string body, int flags)
    {
        Plan(body);
        var arc = Arc();
        Assert.HasCount(flags, arc, body);
        foreach (string line in arc)
            StringAssert.StartsWith(line, "arc: two dangers are a day or less apart (", body);
    }

    /// <summary>
    /// A stage ahead that plans an encounter and has no date fires by its number, whatever another stage has; one with a
    /// date, one whose encounters are played, and prose with a colon and a comma between two marks do not.
    /// </summary>
    [TestMethod]
    [DataRow("- Stage 3: the door.\n  - Mix: `crisis: elite team, hold the fort`", "3")]
    [DataRow("- Stage 3: the feast. `due: the 10th of Nightal`\n- Stage 4: the tomb. Mix: `climax: boss battle, deathmatch`", "4")]
    [DataRow("- **Shape**: Five Commandments.\n  3. The feast. `due: the 10th of Nightal`\n  4. The tomb.\n- **Mix**:\n  3. A dance.\n  4. `climax: boss battle, deathmatch`", "4")]
    [DataRow("- Stage 3: the roofs.\n  - Mix: `complication: chase, capture`, played s2; `crisis: boss battle, deathmatch`", "3")]
    [DataRow("- Stage 3: the roofs.\n  - Mix: `complication: chase, capture, played s2; crisis: boss battle, deathmatch`", "3")]
    [DataRow("- Stage 3: the door. `due: the 18th of Nightal`\n  - Mix: `crisis: elite team, hold the fort`", null)]
    [DataRow("- **Shape**: Five Commandments.\n  4. The tomb. `due: the 18th of Nightal`\n- **Mix**:\n  4. `climax: boss battle, deathmatch`", null)]
    [DataRow("- Stage 3: the roofs.\n  - Mix: `complication: chase, capture`, played s2", null)]
    [DataRow("- Stage 3, crisis. `due: the 18th of Nightal` Why not sooner: four nights digging, a ship not yet in; `about 4 sessions`\n  - Mix: `crisis: elite team, hold the fort`", null)]
    [DataRow("- Stage 3: the feast. Why not sooner: four nights, a ship; `about 4 sessions`, then: snow, ice; `about 2 days`", null)]
    [DataRow("- Stage 3: the feast. `due: the 18th of Nightal`", null)]
    public void AStageWithAnEncounterAndNoDateFires(string body, string? stage)
    {
        Plan(body);
        CollectionAssert.AreEqual(stage is null ? [] : new[] { $"arc: stage {stage} plans an encounter and has no in-world date (due: ...): add the date its danger comes (step 5, Arc plan)" }, Arc(), body);
    }

    /// <summary>In a plan that numbers no stage, which date is whose cannot be told: an encounter fires only when no line has a date, and two close dates fire.</summary>
    [TestMethod]
    [DataRow("- The door.\n- Mix: `crisis: elite team, hold the fort`", "arc: the plan holds an encounter and no in-world date (due: ...): add the date each danger comes (step 5, Arc plan)")]
    [DataRow("- The door. `due: the 16th of Nightal`\n- Mix: `crisis: elite team, hold the fort`", null)]
    [DataRow("- The door. `due: the 16th of Nightal`\n- The tomb. `due: the 17th of Nightal`", "arc: two dangers are a day or less apart (the 16th of Nightal; the 17th of Nightal): put ordinary life between them, or write close: and why on one (step 5, Revise)")]
    public void APlanWithNoStageNumbersIsReadLineByLine(string body, string? flag)
    {
        Notes("- The tower goes up (current since s2, about 4 sessions).\n" + body, Gloam);
        CollectionAssert.AreEqual(flag is null ? [] : new[] { flag }, Arc(), body);
    }

    /// <summary>
    /// A date the calendar cannot place fires, since no gap can be counted from it: one with no month, one in no
    /// calendar's words, and one that only starts from a date ("ten days after"). A named day and a leading "The" read.
    /// </summary>
    [TestMethod]
    [DataRow("the 18th, midnight", 1)]
    [DataRow("the first frost", 1)]
    [DataRow("ten days after Highharvestide", 1)]
    [DataRow("the Feast of the Moon", 0)]
    [DataRow("The 18th of Nightal, dusk", 0)]
    public void ADateTheCalendarCannotReadFires(string date, int flags)
    {
        Plan($"- Stage 3: the door. `due: {date}`");
        CollectionAssert.AreEqual(flags == 0 ? [] : new[] { $"arc: the calendar cannot read the date \"{date}\": start it with its day and month, like \"the 1st of Nightal\" (step 5, Arc plan)" }, Arc());
    }

    /// <summary>
    /// A day the calendar does not have fires as such. A leap day with no year is read in the year of the game state,
    /// or the next, and fires when neither has it (Harptos has Shieldmeet every fourth year).
    /// </summary>
    [TestMethod]
    [DataRow("the 31st of Nightal", 1492, 1)]
    [DataRow("Shieldmeet", 1492, 0)]
    [DataRow("Shieldmeet", 1491, 0)]
    [DataRow("Shieldmeet", 1493, 1)]
    [DataRow("Shieldmeet, 1496 DR", 1493, 0)]
    public void ADateTheCalendarDoesNotHaveFires(string date, int year, int flags)
    {
        Write(_root, "game-state.md", GameState([]) + $"\n- **In-world date and time**: the 1st of Hammer, {year} DR, dawn\n");
        Plan($"- Stage 3: the door. `due: {date}`");
        CollectionAssert.AreEqual(flags == 0 ? [] : new[] { $"arc: the calendar has no such date as \"{date}\": correct it (step 5, Arc plan)" }, Arc());
    }

    /// <summary>
    /// The dates are read in the campaign's own calendar. A <c>calendar.json</c> that cannot be read is named itself, in
    /// one line, and no date is called wrong for it.
    /// </summary>
    [TestMethod]
    public void ABrokenCalendarFileIsNamedAndItsDatesAreNot()
    {
        Plan("- Stage 3: the door. `due: the 5th of Planting`\n- Stage 4: the tomb. `due: the 6th of Planting`");
        Write(_root, "calendar.json", "{ \"calendar\": \"greyhawk\" }");
        CollectionAssert.AreEqual(new[] { "arc: two dangers are a day or less apart (the 5th of Planting; the 6th of Planting): put ordinary life between them, or write close: and why on one (step 5, Revise)" }, Arc());
        Write(_root, "calendar.json", "{ \"calendar\": \"greyhawk\" ");
        var arc = Arc();
        Assert.HasCount(1, arc);
        StringAssert.StartsWith(arc[0], "arc: the plan's dates cannot be checked, calendar.json: not JSON (");
        StringAssert.EndsWith(arc[0], "): mend that file (step 5, Arc plan)");
    }

    /// <summary><c>--check</c> prints no arc line, and <c>--check</c> with <c>--arc</c> is refused.</summary>
    [TestMethod]
    public void CheckPrintsNoArcLineAndTheTwoFormsDoNotMix()
    {
        Notes("- Stage 2: Hush prepares the quench.", "### Gloam\n\n- wants the valley\n");
        Assert.HasCount(3, Arc(), "Hush named, no current stage, Gloam with no date");
        var check = Size(Name, "--check", "--folder", _root);
        Assert.AreEqual(0, check.ExitCode, check.Stderr);
        Assert.IsFalse(check.StdoutLines.Any(l => l.StartsWith("arc:", StringComparison.Ordinal)), check.Stdout);
        var both = Size(Name, "--check", "--arc", "--folder", _root);
        Assert.AreEqual(2, both.ExitCode);
        StringAssert.Contains(both.Stderr, "argument --arc: not allowed with argument --check");
    }

    /// <summary>The kit's campaign templates.</summary>
    static string KitTemplates => Path.Combine(TestEnv.Root, "kit", "templates", "campaign");
}

/// <summary>The arc flags' tests against the library code, in this process.</summary>
[TestClass]
public sealed class ArcFlagsInProcessTests : ArcFlagsContract
{
    /// <summary>Runs <c>dmc size</c> in this process.</summary>
    protected override ProcessResult Size(params string[] args) => DmcRunner.InProcess(["size", .. args]);
}

/// <summary>The arc flags' tests against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class ArcFlagsBlackBoxTests : ArcFlagsContract
{
    /// <summary>Runs <c>dmc size</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Size(params string[] args) => DmcRunner.BlackBox(["size", .. args]);
}
