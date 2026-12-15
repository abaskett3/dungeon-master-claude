using System.Text.Json.Nodes;
using Dmc.Campaign;
using Dmc.Commands;
using Dmc.Dice;
using Dmc.Tests.Support;

namespace Dmc.Tests.Roll;

/// <summary>
/// The roll guard (plan 382, issue #265): <c>dmc roll</c> refuses a labelled roll whose roller is someone the player
/// rolls for, in a DMC folder of the test's own, with Highharvestide's people: Shalefire Stoutheart, the PC, and
/// Kibil Rornson, whom the player rolls for only when the options say so.
/// </summary>
[TestClass]
public sealed class RollGuardTests
{
    /// <summary>The test's DMC folder, made fresh for each test.</summary>
    string _folder = "";

    /// <summary>The active campaign's folder.</summary>
    string Campaign => Path.Combine(_folder, "adventures", "highharvestide");

    /// <summary>
    /// Makes a DMC folder with an active campaign, <c>highharvestide</c>, whose records are the PC Shalefire Stoutheart
    /// (name rows Shale and Stoutheart, a usage row Sir), Kibil Rornson (name row Kibil, usage row Private, relationship
    /// row son) and Captain Emmajeen Kole (name row Kole), and a general options file with the template's Dice lines.
    /// </summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());
        Directory.CreateDirectory(Path.Combine(Campaign, "records"));
        File.WriteAllText(Path.Combine(_folder, "adventures", ".active-campaign"), "highharvestide\n");
        Record(Campaign, "shalefire-stoutheart.json", "Shalefire Stoutheart", "pc-shalefire-stoutheart.md",
            ("name", "Shale"), ("name", "Stoutheart"), ("usage", "Sir"));
        Record(Campaign, "kibil-rornson.json", "Kibil Rornson", "npc-kibil-rornson.md",
            ("name", "Kibil"), ("usage", "Private"), ("relationship", "son"));
        Record(Campaign, "captain-emmajeen-kole.json", "Captain Emmajeen Kole", "npc-captain-emmajeen-kole.md", ("name", "Kole"));
        General("- **Player's character and party checks**: the player rolls and reports the result <!-- or: DMC rolls and shows the result -->\n"
                + "- **The player also rolls for**: none <!-- companions whose dice the player rolls, by name -->\n");
    }

    /// <summary>Deletes the test's folder.</summary>
    [TestCleanup]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>Writes a record into a campaign's <c>records/</c>.</summary>
    /// <param name="campaign">The campaign folder.</param>
    /// <param name="file">The record's file name.</param>
    /// <param name="person">The person's full name.</param>
    /// <param name="sheet">The sheet file it prints as.</param>
    /// <param name="rows">Its rows: kind and word, from anyone.</param>
    static void Record(string campaign, string file, string person, string sheet, params (string Kind, string Word)[] rows)
    {
        var array = new JsonArray();
        foreach (var (kind, word) in rows)
            array.Add(new JsonObject { ["kind"] = kind, ["from"] = "anyone", ["word"] = word, ["source"] = "s1" });
        Directory.CreateDirectory(Path.Combine(campaign, "records"));
        File.WriteAllText(Path.Combine(campaign, "records", file),
            new JsonObject { ["person"] = person, ["sheet"] = sheet, ["rows"] = array }.ToJsonString());
    }

    /// <summary>Writes the general <c>adventures/player-options.md</c> under its Dice heading.</summary>
    void General(string lines) =>
        File.WriteAllText(Path.Combine(_folder, "adventures", "player-options.md"), "# Player options (all campaigns)\n\n## Dice\n\n" + lines);

    /// <summary>Writes the campaign's own <c>player-options.md</c>.</summary>
    void CampaignOptions(string text) => File.WriteAllText(Path.Combine(Campaign, "player-options.md"), text);

    /// <summary>Runs <c>dmc roll</c> in this process, guarded by the test's folder.</summary>
    ProcessResult Roll(params string[] args) => DmcRunner.InProcess(["roll", .. args], commands: [new RollCommand(_folder)]);

    /// <summary>Asserts that one output line is the refusal of this label for this person.</summary>
    static void Refused(string line, string label, string person) =>
        Assert.AreEqual($"{label}: not rolled: {person}'s dice are the player's. Ask them; if they asked you, roll that one alone with --asked. "
                        + $"A roll of someone else's that names {person} starts its label with its roller.", line);

    /// <summary>Asserts that one output line is a roll of this label (the label, then the dice).</summary>
    static void Rolled(string line, string label) => StringAssert.StartsWith(line, label + ": 1d20", line);

    /// <summary>The lines of a result's output.</summary>
    static string[] Lines(ProcessResult result) => result.Stdout.TrimEnd('\n').Split('\n');

    /// <summary>The PC is refused by full name and by a name row, in one line each with no dice; the exit code is 1.</summary>
    [TestMethod]
    public void ThePcIsRefusedByFullNameAndByANameRow()
    {
        var result = Roll("Shale, Dex save:1d20+4@DC13", "Shalefire Stoutheart, Con save:1d20+2@DC12", "Stoutheart: 1d20");
        Assert.AreEqual(1, result.ExitCode);
        var lines = Lines(result);
        Assert.HasCount(3, lines);
        Refused(lines[0], "Shale, Dex save", "Shalefire Stoutheart");
        Refused(lines[1], "Shalefire Stoutheart, Con save", "Shalefire Stoutheart");
        Refused(lines[2], "Stoutheart", "Shalefire Stoutheart");
    }

    /// <summary>
    /// The done line's other half, with Kibil on the "also rolls for" line: titles and kin words (usage and relationship
    /// rows), a possessive, a roller after the comma, a name later in the first segment, a longer word, another person
    /// and a bare expression all roll, and the exit code is 0.
    /// </summary>
    [TestMethod]
    public void OtherRollsAndRollsThatOnlyNameThePcRollAsBefore()
    {
        General("- **The player also rolls for**: Kibil\n");
        string[] labels =
        [
            "Sir Aldric, Wis save", "Private Holt, attack", "Farmer's son, Dex save", "Kibil's breath, spear-carrier Dex save",
            "Ogre, rock at Shale", "Ogre rock at Shale", "Warding Flare temp HP for Shale", "Kole, Dex save", "Shalebreaker, attack",
        ];
        var result = Roll([.. labels.Select(l => l + ":1d20+3"), "1d20+5"]);
        Assert.AreEqual(0, result.ExitCode, result.Stdout);
        var lines = Lines(result);
        for (int i = 0; i < labels.Length; i++)
            Rolled(lines[i], labels[i]);
        StringAssert.StartsWith(lines[^1], "1d20+5: [");
    }

    /// <summary>A batch with one of the player's rolls refuses that one alone; the rest roll, in order.</summary>
    [TestMethod]
    public void ABatchWithOneRefusalRollsTheRest()
    {
        var result = Roll("Ogre, rock at Shale:1d20+6@AC17", "Shale, Str save vs Constrict:1d20+5@DC14", "Ogre, damage:2d10+4");
        Assert.AreEqual(1, result.ExitCode);
        var lines = Lines(result);
        Assert.HasCount(3, lines);
        StringAssert.StartsWith(lines[0], "Ogre, rock at Shale: 1d20+6: [");
        Refused(lines[1], "Shale, Str save vs Constrict", "Shalefire Stoutheart");
        StringAssert.StartsWith(lines[2], "Ogre, damage: 2d10+4: [");
    }

    /// <summary>
    /// --asked rolls the one roll it comes with, wherever it stands; alone, it prints the usage line; with two rolls it
    /// rolls nothing, so a refused batch rerun with it cannot roll DMC's own rolls again (code review of PR #389).
    /// </summary>
    [TestMethod]
    public void AskedRollsTheOneRoll()
    {
        var result = Roll("--asked", "Shale, Dex save:1d20+4@DC13");
        Assert.AreEqual(0, result.ExitCode);
        Rolled(result.Stdout, "Shale, Dex save");
        Rolled(Roll("Shale, Dex save:1d20+4@DC13", "--asked").Stdout, "Shale, Dex save");

        var alone = Roll("--asked");
        Assert.AreEqual(1, alone.ExitCode);
        Assert.AreEqual(DiceRoller.Usage, alone.Stdout.Trim());

        var batch = Roll("--asked", "Ogre, rock:1d20+6@AC17", "Shale, Dex save:1d20+4@DC13");
        Assert.AreEqual(1, batch.ExitCode);
        Assert.AreEqual(RollCommand.AskedAlone, batch.Stdout.Trim());
    }

    /// <summary>
    /// The longest name of anyone decides (code review of PR #389): a full name in the possessive is someone else's roll
    /// though a shorter name row is followed by a space, and another person whose name starts with the PC's name row rolls.
    /// </summary>
    [TestMethod]
    public void TheLongestNameOfAnyoneDecides()
    {
        General("- **The player also rolls for**: Kibil\n");
        Record(Campaign, "shale-ironhand.json", "Shale Ironhand", "npc-shale-ironhand.md");
        var result = Roll("Kibil Rornson's breath, fire snake Con save:1d20+1", "Shale Ironhand, attack:1d20+4", "Kibil Rornson, bite:1d20+6");
        var lines = Lines(result);
        Rolled(lines[0], "Kibil Rornson's breath, fire snake Con save");
        Rolled(lines[1], "Shale Ironhand, attack");
        Refused(lines[2], "Kibil Rornson, bite", "Kibil Rornson");
    }

    /// <summary>
    /// A label with no comma that starts with a guarded person's possessive is their roll ("Shale's Dex save"); with a comma
    /// the possessive is the effect and the roller follows it (code review of PR #389).
    /// </summary>
    [TestMethod]
    public void APossessiveWithNoCommaIsThePersonsRoll()
    {
        General("- **The player also rolls for**: Kibil\n");
        Refused(Roll("Shale's Dex save:1d20+4@DC13").Stdout.Trim(), "Shale's Dex save", "Shalefire Stoutheart");
        Refused(Roll("Kibil's breath damage:4d6").Stdout.Trim(), "Kibil's breath damage", "Kibil Rornson");
        Rolled(Roll("Kibil's breath, spear-carrier Dex save:1d20+1").Stdout, "Kibil's breath, spear-carrier Dex save");
    }

    /// <summary>A records-only campaign (standard 10) names no sheet in its records, so the PC's Markdown sheet's title finds the record.</summary>
    [TestMethod]
    public void ARowsOnlyCampaignFindsThePcBySheetTitle()
    {
        File.WriteAllText(Path.Combine(Campaign, "records", "shalefire-stoutheart.json"),
            "{\"person\": \"Shalefire Stoutheart\", \"rows\": [{\"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Shale\", \"source\": \"s1\"}]}");
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");
        Directory.CreateDirectory(Path.Combine(Campaign, "character-sheets"));
        File.WriteAllText(Path.Combine(Campaign, "character-sheets", "pc-shalefire-stoutheart.md"), "# Shalefire Stoutheart\n\n- **Player character**\n");
        Refused(Roll("Shale, Dex save:1d20+4").Stdout.Trim(), "Shale, Dex save", "Shalefire Stoutheart");
    }

    /// <summary>A companion on the "also rolls for" line is refused by a name row; off the line, they roll.</summary>
    [TestMethod]
    public void ACompanionOnTheLineIsRefused()
    {
        Rolled(Roll("Kibil, bite:1d20+6@AC13").Stdout, "Kibil, bite");
        General("- **The player also rolls for**: Kibil\n");
        Refused(Roll("Kibil, bite:1d20+6@AC13").Stdout.Trim(), "Kibil, bite", "Kibil Rornson");
        Refused(Roll("Kibil Rornson, Dex save:1d20+3").Stdout.Trim(), "Kibil Rornson, Dex save", "Kibil Rornson");
        Rolled(Roll("Kibil's breath, fire snake Con save:1d20+1").Stdout, "Kibil's breath, fire snake Con save");

        // The player's own line in any case, several names, and a campaign's own line, which wins.
        General("- **The player also rolls for**: kibil\n");
        Refused(Roll("Kibil, bite:1d20+6@AC13").Stdout.Trim(), "Kibil, bite", "Kibil Rornson");
        General("- **The player also rolls for**: Kole and Kibil.\n");
        Refused(Roll("Kole, Dex save:1d20+3").Stdout.Trim(), "Kole, Dex save", "Captain Emmajeen Kole");
        CampaignOptions("## Overrides for this campaign\n\n- **The player also rolls for**: none\n");
        Rolled(Roll("Kibil, bite:1d20+6").Stdout, "Kibil, bite");
    }

    /// <summary>When the options give DMC the PC's checks, the PC rolls; the listed companions are still refused.</summary>
    [TestMethod]
    public void DmcRollsThePcWhenTheOptionsSaySo()
    {
        General("- **Player's character and party checks**: DMC rolls and shows the result\n- **The player also rolls for**: Kibil\n");
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");
        Refused(Roll("Kibil, bite:1d20+6").Stdout.Trim(), "Kibil, bite", "Kibil Rornson");
    }

    /// <summary>
    /// A campaign's overrides that give DMC every roll turn the guard off. Overrides that only mention rolls, as
    /// Highharvestide's and Candles under Riverhold's do ("Shale's attack rolls: no AC stated"; plan 382 corrected), or
    /// that give DMC one option's or one person's rolls (code review of PR #389), leave it on.
    /// </summary>
    [TestMethod]
    public void OverridesThatGiveDmcEveryRollTurnTheGuardOff()
    {
        CampaignOptions("## Overrides for this campaign\n\n<!-- for example \"DMC rolls everything in this one\" -->\n\n"
                        + "- **Shale's attack rolls: no AC stated** (2026-11-11): ask for his attack rolls without the target AC.\n"
                        + "- **Kibil's scout report is eyes and nose**: ask for both of Kibil's rolls at once.\n"
                        + "- **NPCs, monsters and the world**: DMC rolls, all hidden\n"
                        + "- DMC rolls Kibil's initiative\n");
        Refused(Roll("Shale, Dex save:1d20+4").Stdout.Trim(), "Shale, Dex save", "Shalefire Stoutheart");

        CampaignOptions("## Overrides for this campaign\n\n- DMC rolls everything in this one\n");
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");
    }

    /// <summary>No active campaign, a closed one, records that do not read, or a folder that is not there: every roll rolls.</summary>
    [TestMethod]
    public void AnythingTheGuardCannotTellRolls()
    {
        File.WriteAllText(ClosedCampaign.PathOf(Campaign), "{}");
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");
        File.Delete(ClosedCampaign.PathOf(Campaign));
        Refused(Roll("Shale, Dex save:1d20+4").Stdout.Trim(), "Shale, Dex save", "Shalefire Stoutheart");

        File.WriteAllText(Path.Combine(Campaign, "records", "shalefire-stoutheart.json"), "{ not json");
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");

        File.Delete(Path.Combine(_folder, "adventures", ".active-campaign"));
        Rolled(Roll("Shale, Dex save:1d20+4").Stdout, "Shale, Dex save");

        var nowhere = DmcRunner.InProcess(["roll", "Shale, Dex save:1d20+4"], commands: [new RollCommand(Path.Combine(_folder, "missing"))]);
        Assert.AreEqual(0, nowhere.ExitCode);
    }

    /// <summary>A continued campaign's PC is not guarded: only the active campaign's own records count.</summary>
    [TestMethod]
    public void AContinuedCampaignsPcIsNotGuarded()
    {
        string earlier = Path.Combine(_folder, "adventures", "rorns-landing");
        Record(earlier, "mira-vale.json", "Mira Vale", "pc-mira-vale.md", ("name", "Mira"));
        CampaignOptions("## Continuity\n\n- **Continues**: rorns-landing\n");
        Rolled(Roll("Mira, Dex save:1d20+4").Stdout, "Mira, Dex save");
        CollectionAssert.AreEqual(new[] { "Shalefire Stoutheart" }, RollGuard.Of(_folder).People.ToArray());
    }

    /// <summary>A roll with no label never reads the guard, and --asked never does either.</summary>
    [TestMethod]
    public void TheGuardIsReadOnlyForALabelledRoll()
    {
        int reads = 0;
        RollGuard Read()
        {
            reads++;
            return RollGuard.None;
        }
        using var output = new StringWriter { NewLine = "\n" };
        var io = new Io(new StringReader(""), output, new StringWriter());
        using var random = new OsRandomBytes();
        Assert.AreEqual(0, RollCommand.Run(["1d20+5", "2d20kh1+3"], io, random, Read));
        Assert.AreEqual(0, RollCommand.Run(["--asked", "Shale, Dex save:1d20+4"], io, random, Read));
        Assert.AreEqual(0, reads);
        Assert.AreEqual(0, RollCommand.Run(["Pip, shot:1d20+5"], io, random, Read));
        Assert.AreEqual(1, reads);
    }

    /// <summary>A label over two lines is the roller's one-line error, never a refusal of two lines.</summary>
    [TestMethod]
    public void ALabelOverTwoLinesIsTheRollersError()
    {
        var result = Roll("Shale,\nDex save:1d20+4");
        Assert.AreEqual(1, result.ExitCode);
        Assert.HasCount(1, Lines(result));
        StringAssert.Contains(result.Stdout, "a label must be on one line");
    }
}

/// <summary>The one reader of a player option (plan 382): a campaign's line over the general one, any case, outside comments.</summary>
[TestClass]
public sealed class PlayerOptionsTests
{
    /// <summary>A fresh DMC folder with a campaign, <c>c</c>, for each test.</summary>
    string _folder = "";

    /// <summary>Makes the test's folder.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());
        Directory.CreateDirectory(Path.Combine(_folder, "adventures", "c"));
    }

    /// <summary>Deletes the test's folder.</summary>
    [TestCleanup]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>Writes the general file, or the campaign's when <paramref name="campaign"/> is true.</summary>
    void Write(string text, bool campaign = false) =>
        File.WriteAllText(Path.Combine(_folder, "adventures", campaign ? "c" : "", PlayerOptions.FileName), text);

    /// <summary>The campaign's line wins; with none there, the general file's; with neither, null.</summary>
    [TestMethod]
    public void TheCampaignsLineWinsOverTheGeneralOne()
    {
        Assert.IsNull(PlayerOptions.Value(_folder, "c", "Narration length"));
        Write("- **Narration length**: one or two short paragraphs per reply\n");
        Assert.AreEqual("one or two short paragraphs per reply", PlayerOptions.Value(_folder, "c", "Narration length"));
        Write("## Overrides for this campaign\n\n- **Narration length**: longer\n", campaign: true);
        Assert.AreEqual("longer", PlayerOptions.Value(_folder, "c", "Narration length"));
        Assert.AreEqual("one or two short paragraphs per reply", PlayerOptions.Value(_folder, null, "Narration length"), "no campaign: the general file");
    }

    /// <summary>The label is matched in any case and with any spaces around the dash; a comment in the line is left out.</summary>
    [TestMethod]
    public void TheLabelIsMatchedInAnyCaseAndTheCommentIsLeftOut()
    {
        Write("  -   **player's CHARACTER and party checks**:  DMC rolls <!-- or: the player rolls -->  \n");
        Assert.AreEqual("DMC rolls", PlayerOptions.Value(_folder, "c", "Player's character and party checks"));
    }

    /// <summary>A line inside a comment is not read, and a line that only starts like the label is another option.</summary>
    [TestMethod]
    public void ALineInACommentOrWithALongerLabelIsNotRead()
    {
        Write("<!--\n- **Recap at session start**: none\n-->\n- **Recap at session start, long**: yes\n");
        Assert.IsNull(PlayerOptions.Value(_folder, "c", "Recap at session start"));
    }

    /// <summary>The section reader gives a section's lines outside comments, and none for a missing file or section.</summary>
    [TestMethod]
    public void TheSectionReaderLeavesCommentsOut()
    {
        string path = Path.Combine(_folder, "adventures", "c", PlayerOptions.FileName);
        Assert.IsEmpty(PlayerOptions.Section(path, PlayerOptions.OverridesHeading));
        Write("## Tone\n\n- x\n\n## Overrides for this campaign\n\n<!-- DMC rolls everything -->\n- none\n\n## Other requests\n\n- y\n", campaign: true);
        var lines = PlayerOptions.Section(path, PlayerOptions.OverridesHeading).Where(t => t.Trim().Length > 0).ToArray();
        CollectionAssert.AreEqual(new[] { "## Overrides for this campaign", "- none" }, lines);
    }
}
