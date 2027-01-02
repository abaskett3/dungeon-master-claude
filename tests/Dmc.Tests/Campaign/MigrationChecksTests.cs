using Dmc.Campaign;

namespace Dmc.Tests.Campaign;

/// <summary>The built-in shape checks a migration names (spec 005 research R7), as unit tests over hand-made campaign files.</summary>
[TestClass]
public sealed class MigrationChecksTests
{
    /// <summary>The header and separator of the template's Opposition table.</summary>
    const string Table = "| Who | How many (alive / started) | Where now | Stat block (AC, HP, attacks) | The party knows |\n|---|---|---|---|---|\n";

    /// <summary>Runs one check over an old and a new campaign.</summary>
    static string[] Run(string check, Dictionary<string, string>? old = null, Dictionary<string, string>? now = null) =>
        [.. MigrationChecks.Run(check, new CheckInput(old ?? [], now ?? [], AccountingFile.Empty))];

    // ---------- sheets-end-with-history ----------

    [TestMethod]
    [DataRow("character-sheets/pc-wren.md")]
    [DataRow("character-sheets/npc-mara.md")]
    public void ASheetWhoseHistoryIsInTheMiddleFails(string path)
    {
        var failures = Run("sheets-end-with-history", now: new() { [path] = "# X\n\n## Story\n\n## History\n\n- s1\n\n## Secrets\n\n- x\n" });
        CollectionAssert.AreEqual(new[] { $"sheets-end-with-history: {path}: ## History is not the last section (## Secrets follows it)" }, failures);
    }

    [TestMethod]
    [DataRow("# X\n\n## Story\n\n## History\n\n- s1\n")]
    [DataRow("# X\n\n## Story\n\n## Notes\n\n- s1\n")]
    [DataRow("# X\n\n## Story\n\n## History with the PC\n\n- s1\n")]
    [DataRow("# X\n\n## Story\n\n## Notes\n\n## History\n")]
    [DataRow("# X\n\n## Story\n\n- no history at all\n")]
    [DataRow("# X\n\n## History\n\n<!--\n## Not a heading\n-->\n")]
    public void ASheetEndingInHistoryOrWithoutOnePasses(string text) =>
        Assert.IsEmpty(Run("sheets-end-with-history", now: new() { ["character-sheets/pc-wren.md"] = text }));

    [TestMethod]
    public void HistoryFilesAndMinorNpcsAreNotSheets() =>
        Assert.IsEmpty(Run("sheets-end-with-history", now: new()
        {
            ["character-sheets/pc-wren-history.md"] = "## History\n\n## Later\n",
            ["character-sheets/minor-npcs.md"] = "## History\n\n## Later\n",
            ["story/canon.md"] = "## History and lore\n\n## Timeline\n",
        }));

    // ---------- npc-sheets-have-names-line ----------

    [TestMethod]
    public void AnNpcSheetWithoutTheNamesLineFailsAndOneWithItPasses()
    {
        var failures = Run("npc-sheets-have-names-line", now: new()
        {
            ["character-sheets/npc-mara.md"] = "# Mara\n\n## Playing them\n\n- **Voice**: dry\n",
            ["character-sheets/npc-vex.md"] = "# Vex\n\n## Playing them\n\n- **Names they use**: calls Wren \"the ferry rat\"\n",
            ["character-sheets/pc-wren.md"] = "# Wren\n",
        });
        CollectionAssert.AreEqual(new[] { "npc-sheets-have-names-line: character-sheets/npc-mara.md has no Names they use line" }, failures);
    }

    [TestMethod]
    public void OnceRecordsExistTheNamesForPlacesLinePassesMigration003sCheck()
    {
        var failures = Run("npc-sheets-have-names-line", now: new()
        {
            ["character-sheets/npc-mara.md"] = "# Mara\n\n## Play card\n\n- **Names for places and things**: the ford is \"the crossing\"\n",
            ["records/mara.json"] = "{ \"person\": \"Mara\", \"rows\": [], \"limits\": [] }\n",
        });
        CollectionAssert.AreEqual(Array.Empty<string>(), failures);
    }

    // ---------- records-in-place (migration 010) ----------

    [TestMethod]
    public void RecordsInPlacePassesAMigratedCampaign() =>
        CollectionAssert.AreEqual(Array.Empty<string>(), Run("records-in-place", now: new()
        {
            ["character-sheets/npc-mara.md"] = "# Mara\n\n## Play card\n\n- **Names for places and things**: none\n",
            ["records/mara.json"] = "{ \"person\": \"Mara\", \"rows\": [ { \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Mara\", \"source\": \"setup\" } ], \"limits\": [] }\n",
            ["character-sheets/npc-quill.md"] = "# Quill (Quillamere)\n\n## Play card\n\n- **Names for places and things**: none\n",
            ["records/quill.json"] = "{ \"person\": \"Quill\", \"rows\": [], \"limits\": [] }\n",
            ["story/canon.md"] = "# Canon\n\n## People\n\n- **Mara**: keeps the ferry (s1)\n",
        }));

    // ---------- sheets-in-records (migration 011, spec 036) ----------

    /// <summary>Mara's record holding her sheet's facts and lists, printing <c>npc-mara.md</c>.</summary>
    const string MaraRecord = "{ \"person\": \"Mara\", \"sheet\": \"npc-mara.md\", \"rows\": [], \"limits\": [], \"facts\": [ { \"key\": \"Status\", \"value\": \"alive\", \"source\": \"setup\" } ], \"lists\": [ { \"list\": \"Looks\", \"text\": \"Tall.\", \"card\": true, \"source\": \"s1\" } ] }\n";

    [TestMethod]
    public void SheetsInRecordsPassesAMigratedCampaign() =>
        CollectionAssert.AreEqual(Array.Empty<string>(), Run("sheets-in-records",
            old: new()
            {
                ["character-sheets/npc-mara.md"] = "# Mara\n\n- **Status**: alive\n",
                ["character-sheets/minor-npcs.md"] = "# Minor NPCs\n",
                ["character-sheets/npc-mara-history.md"] = "# Mara: older history\n\n- s1.1: met Wren.\n",
            },
            now: new()
            {
                ["records/mara.json"] = MaraRecord,
                ["records/minor-npcs.json"] = "{ \"minor\": [\n  { \"name\": \"Old Tob\", \"role\": \"ferryman\", \"met\": \"s1.1\", \"source\": \"s1.1\" }\n] }",
                ["records/mara-history.json"] = "{ \"person\": \"Mara\", \"archive\": \"npc-mara-history.md\", \"lists\": [\n  { \"list\": \"History\", \"text\": \"s1.1: met Wren.\", \"source\": \"s1.1\" }\n] }",
            }));

    [TestMethod]
    public void SheetsInRecordsNamesAnArchiveOrTheMinorTableLeftAsMarkdown() =>
        CollectionAssert.AreEqual(new[]
        {
            "sheets-in-records: character-sheets/npc-mara-history.md is still Markdown: move its lines into records/ as an archive",
            "sheets-in-records: character-sheets/npc-mara-history.md: no archive in records/ prints it (\"archive\": \"npc-mara-history.md\")",
            "sheets-in-records: character-sheets/minor-npcs.md is still Markdown: move its rows into records/minor-npcs.json",
        }, Run("sheets-in-records",
            old: new()
            {
                ["character-sheets/npc-mara.md"] = "# Mara\n",
                ["character-sheets/minor-npcs.md"] = "# Minor NPCs\n",
                ["character-sheets/npc-mara-history.md"] = "# Mara: older history\n",
            },
            now: new()
            {
                ["records/mara.json"] = MaraRecord,
                ["character-sheets/minor-npcs.md"] = "# Minor NPCs\n",
                ["character-sheets/npc-mara-history.md"] = "# Mara: older history\n",
            }));

    [TestMethod]
    public void SheetsInRecordsNamesWhatIsLeftInTheOldShape()
    {
        var failures = Run("sheets-in-records",
            old: new() { ["character-sheets/npc-mara.md"] = "# Mara\n", ["character-sheets/pc-wren.md"] = "# Wren\n" },
            now: new()
            {
                ["records/mara.json"] = MaraRecord.Replace("\"sheet\": \"npc-mara.md\", ", ""),
                ["character-sheets/pc-wren.md"] = "# Wren\n",
            });
        CollectionAssert.AreEqual(new[]
        {
            "sheets-in-records: records/mara.json: a record with combat, facts or lists names its sheet (\"sheet\": \"npc-mara.md\")",
            "sheets-in-records: character-sheets/pc-wren.md is still a Markdown sheet: move its lines into its person's record",
            "sheets-in-records: character-sheets/npc-mara.md: no record prints it (\"sheet\": \"npc-mara.md\", with its facts and lists)",
            "sheets-in-records: character-sheets/pc-wren.md: no record prints it (\"sheet\": \"pc-wren.md\", with its facts and lists)",
        }, failures);
    }

    [TestMethod]
    public void ASheetTitlesEndBracketIsNotPartOfThePerson()
    {
        Assert.AreEqual("Quill", Dmc.PersonRecords.RecordFiles.SheetPerson("Quill (Quillamere) "));
        Assert.AreEqual("Captain Emmajeen Kole", Dmc.PersonRecords.RecordFiles.SheetPerson("Captain Emmajeen Kole"));
        Assert.AreEqual("(Quillamere)", Dmc.PersonRecords.RecordFiles.SheetPerson("(Quillamere)"));
    }

    /// <summary>
    /// T080: records-in-place takes a speaker it cannot see only when the campaign continues another, as dmc reads the
    /// Continues line; the template's <c>none</c> and a side or world link are not one.
    /// </summary>
    /// <param name="links">The Continuity section's three values.</param>
    /// <param name="takes">Whether the unseen speaker passes.</param>
    [TestMethod]
    [DataRow("none|none|none", false)]
    [DataRow("none|main-campaign|none", false)]
    [DataRow("none|none|other-campaign", false)]
    [DataRow("kettle-before|none|none", true)]
    public void RecordsInPlaceTakesAnUnseenSpeakerOnlyInASequel(string links, bool takes)
    {
        string[] value = links.Split('|');
        var failures = Run("records-in-place", now: new()
        {
            ["player-options.md"] = $"# Player options\n\n## Continuity\n\n- **Continues**: {value[0]} <!-- a sequel -->\n- **Side campaign of**: {value[1]} <!-- a side campaign -->\n- **Shares a world with**: {value[2]} <!-- other campaigns -->\n",
            ["records/mara.json"] = "{ \"person\": \"Mara\", \"rows\": [ { \"kind\": \"usage\", \"from\": \"Old Wik\", \"word\": \"Mar\", \"source\": \"setup\" } ], \"limits\": [] }\n",
        });
        if (takes)
            CollectionAssert.AreEqual(Array.Empty<string>(), failures);
        else
            StringAssert.StartsWith(failures.Single(), "records-in-place: records/mara.json row 1 (\"Mar\"): speaker \"Old Wik\" is not a person of the records");
    }

    [TestMethod]
    public void RecordsInPlaceNamesWhatIsLeftInTheOldShape()
    {
        var failures = Run("records-in-place", now: new()
        {
            ["character-sheets/npc-mara.md"] = "# Mara\n\n## Play card\n\n- **Names they use**: calls Wren \"the ferry rat\"\n",
            ["character-sheets/npc-vex.md"] = "# Vex\n",
            ["records/mara.json"] = "{ \"person\": \"Mara\", \"rows\": [ { \"kind\": \"usage\", \"word\": \"Mar\", \"source\": \"setup\" } ], \"limits\": [] }\n",
            ["story/canon.md"] = "# Canon\n\n## People\n\n- **Mara** (also: the ferrywoman): keeps the ferry (s1)\n",
        });
        CollectionAssert.AreEqual(new[]
        {
            "records-in-place: records/mara.json row 1 (\"Mar\"): no speaker (from): say who uses the word, or anyone for a name",
            "records-in-place: character-sheets/npc-mara.md still has a Names they use line",
            "records-in-place: character-sheets/npc-vex.md: Vex has no record in records/",
            "records-in-place: story/canon.md People: an entry still has (also: …): - **Mara** (also: the ferrywoman): keeps the ferry (s1)",
        }, failures);
    }

    // ---------- no-dead-opposition-rows ----------

    [TestMethod]
    [DataRow("0 / 4")]
    [DataRow("0/3")]
    public void ADeadRowFails(string count)
    {
        var failures = Run("no-dead-opposition-rows", now: new() { ["story/dm-notes.md"] = $"# DM notes\n\n## Opposition\n\n{Table}| Goblins | {count} | the ford | AC 13 | met |\n| Trolls | 2 / 2 | marsh | AC 15 | rumours |\n" });
        CollectionAssert.AreEqual(new[] { "no-dead-opposition-rows: story/dm-notes.md Opposition still has Goblins, with none left alive: move the row to story/dm-notes-archive.md" }, failures);
    }

    [TestMethod]
    public void LiveRowsAndAnEmptyTablePass()
    {
        Assert.IsEmpty(Run("no-dead-opposition-rows", now: new() { ["story/dm-notes.md"] = $"## Opposition\n\n{Table}| Trolls | 2 / 2 | marsh | AC 15 | rumours |\n| Cult | 10 / 12 | city | AC 12 | name only |\n" }));
        Assert.IsEmpty(Run("no-dead-opposition-rows", now: new() { ["story/dm-notes.md"] = $"## Opposition\n\n<!-- comment -->\n\n{Table}\n## Secrets\n" }));
    }

    [TestMethod]
    public void NoOppositionTableFails()
    {
        string message = "no-dead-opposition-rows: no Opposition table found in story/dm-notes.md";
        CollectionAssert.AreEqual(new[] { message }, Run("no-dead-opposition-rows", now: new() { ["story/dm-notes.md"] = "# DM notes\n\n## Secrets\n" }));
        CollectionAssert.AreEqual(new[] { message }, Run("no-dead-opposition-rows", now: new() { ["story/dm-notes.md"] = "## Opposition\n\nGoblins: 4, all dead\n" }));
        CollectionAssert.AreEqual(new[] { message }, Run("no-dead-opposition-rows", now: new()));
    }

    // ---------- fights-have-timeline ----------

    /// <summary>An old <c>dm-notes.md</c> with one finished fight and one live group.</summary>
    static readonly Dictionary<string, string> OldNotes = new()
    {
        ["story/dm-notes.md"] = $"## Opposition\n\n{Table}| **Goblins of the ford** | 0 / 4 | dead | AC 13 | met |\n| Trolls | 2 / 2 | marsh | AC 15 | rumours |\n",
    };

    [TestMethod]
    public void AFinishedFightArchivedWithATimelineLinePasses() =>
        Assert.IsEmpty(Run("fights-have-timeline", OldNotes, new()
        {
            ["story/dm-notes-archive.md"] = $"# DM notes archive\n\n## Opposition\n\n{Table}| **Goblins of the ford** | 0 / 4 | dead | AC 13 | met |\n",
            ["story/canon.md"] = "## Timeline\n\n- Wren broke the goblins of the ford with one arrow. (s2.3)\n",
        }));

    [TestMethod]
    public void AFinishedFightNotArchivedOrWithoutATimelineLineFails()
    {
        var failures = Run("fights-have-timeline", OldNotes, new()
        {
            ["story/canon.md"] = "## Timeline\n\n- Wren broke the goblins of the ford with one arrow.\n\n## People\n\n- Goblins of the ford: gone. (s2)\n",
        });
        CollectionAssert.AreEqual(new[]
        {
            "fights-have-timeline: Goblins of the ford: the finished row is not in story/dm-notes-archive.md",
            "fights-have-timeline: Goblins of the ford: no line under ## Timeline in story/canon.md names it with a session reference (sN.M)",
        }, failures);
    }

    [TestMethod]
    public void NoFinishedFightInTheBackupPasses() =>
        Assert.IsEmpty(Run("fights-have-timeline", new() { ["story/dm-notes.md"] = $"## Opposition\n\n{Table}| Trolls | 2 / 2 | marsh | AC 15 | rumours |\n" }, new()));

    // ---------- one-last-played-line ----------

    [TestMethod]
    [DataRow("## Arc plan\n\nLast played (as of s12): fight s10.3, check s12.1\n")]
    [DataRow("## Arc plan\n\n- stage 1 done\n")]
    public void OneLastPlayedLineOrNonePasses(string text) =>
        Assert.IsEmpty(Run("one-last-played-line", now: new() { ["story/dm-notes.md"] = text }));

    /// <summary>
    /// A log of Last played lines, or a Mix tracker section left over, fails <c>one-last-played-line</c>.
    /// </summary>
    [TestMethod]
    public void ALogOfSessionsFails()
    {
        CollectionAssert.AreEqual(new[] { "one-last-played-line: story/dm-notes.md has 2 Last played lines, where one belongs" },
            Run("one-last-played-line", now: new() { ["story/dm-notes.md"] = "- **Last played** s11: fight\n- Last played s12: puzzle\n" }));
        CollectionAssert.AreEqual(new[] { "one-last-played-line: story/dm-notes.md still has a Mix tracker section: one Last played line replaces it" },
            Run("one-last-played-line", now: new() { ["story/dm-notes.md"] = "## Mix tracker\n\n| s | fight |\n" }));
    }

    // ---------- continuity-section (spec 011, migration 005) ----------

    /// <summary>A campaign's player options with a Rules section and then <paramref name="body"/>.</summary>
    /// <param name="body">The text after the Rules section.</param>
    static Dictionary<string, string> Options(string body) =>
        new() { ["player-options.md"] = "# Player options (this campaign)\n\n## Rules\n\n- **Edition**: 5e 2014\n- **House rules**: none\n\n" + body };

    /// <summary>
    /// A Continuity section with its three lines passes <c>continuity-section</c>, whether they say none, one name or
    /// several, with or without a comment.
    /// </summary>
    [TestMethod]
    [DataRow("old-tale", "none", "none")]
    [DataRow("none", "none", "none")]
    [DataRow("none <!-- a sequel -->", "main-tale", "far-tale, near-tale")]
    public void AContinuitySectionWithItsThreeLinesPasses(string continues, string side, string shares) =>
        Assert.IsEmpty(Run("continuity-section", now: Options(
            $"## Continuity\n\n- **Continues**: {continues}\n- **Side campaign of**: {side}\n- **Shares a world with**: {shares}\n\n## Difficulty\n\n- **Lethality**: balanced\n")));

    /// <summary>A Predecessor line left beside the Continuity section fails.</summary>
    [TestMethod]
    public void ALeftoverPredecessorLineFails()
    {
        CollectionAssert.AreEqual(new[] { "continuity-section: player-options.md still has a Predecessor line: the Continuity section replaces it" },
            Run("continuity-section", now: Options("- **Predecessor**: old-tale\n\n## Continuity\n\n- **Continues**: old-tale\n- **Side campaign of**: none\n- **Shares a world with**: none\n")));
    }

    /// <summary>A file with no Continuity section fails, and its Predecessor line fails too.</summary>
    [TestMethod]
    public void AFileWithNoContinuitySectionFails()
    {
        CollectionAssert.AreEqual(new[]
        {
            "continuity-section: player-options.md still has a Predecessor line: the Continuity section replaces it",
            "continuity-section: player-options.md has no ## Continuity section",
        }, Run("continuity-section", now: Options("- **Predecessor**: none\n")));
    }

    /// <summary>
    /// A section missing a line fails once per missing line; a line under a later heading is not in the section.
    /// </summary>
    [TestMethod]
    public void AContinuitySectionMissingALineFails()
    {
        CollectionAssert.AreEqual(new[]
        {
            "continuity-section: player-options.md's Continuity section has no Side campaign of line",
            "continuity-section: player-options.md's Continuity section has no Shares a world with line",
        }, Run("continuity-section", now: Options("## Continuity\n\n- **Continues**: old-tale\n\n## Difficulty\n\n- **Shares a world with**: far-tale\n")));
    }

    /// <summary>A campaign with no <c>player-options.md</c> is not checked.</summary>
    [TestMethod]
    public void ACampaignWithNoPlayerOptionsIsNotChecked() =>
        Assert.IsEmpty(Run("continuity-section", now: new() { ["story/canon.md"] = "# Canon\n" }));

    /// <summary>
    /// The check reads the lines as <c>dmc</c> does when it follows links: a line name in another case passes, and a
    /// Predecessor line inside a comment over several lines is not a leftover.
    /// </summary>
    [TestMethod]
    public void TheCheckReadsTheLinesAsTheLinksAreRead() =>
        Assert.IsEmpty(Run("continuity-section", now: Options(
            "<!--\n- **Predecessor**: old-tale\n-->\n\n## Continuity\n\n- **continues**: old-tale\n- **Side Campaign Of**: none\n- **Shares a world with**: none\n")));

    /// <summary>A Continuity section inside a comment is no section.</summary>
    [TestMethod]
    public void AContinuitySectionInsideACommentFails() =>
        CollectionAssert.AreEqual(new[] { "continuity-section: player-options.md has no ## Continuity section" },
            Run("continuity-section", now: Options("<!--\n## Continuity\n\n- **Continues**: none\n- **Side campaign of**: none\n- **Shares a world with**: none\n-->\n")));

    [TestMethod]
    public void AnUnknownCheckIsAnError() =>
        Assert.ThrowsExactly<DmcException>(() => Run("no-such-check"));

    // ---------- companions-have-play-card and people-entries-named (spec 013, migration 006) ----------

    /// <summary>A game state whose Party status has the PC, two companions, a block with no sheet and the not-companions block.</summary>
    const string PartyState = "# Game state\n\n## Party status\n\n### Wren\n\n- **HP**: 9\n\n### Mara Quill\n\n- **HP**: 9\n\n### Vex\n\n- **HP**: 9\n\n"
        + "### The chest (s4.2)\n\n- locked\n\n### With the party, not companions\n\n- Tobin\n\n## Pending\n\n- none\n";

    /// <summary>A companion's sheet, with or without a play card as its first section.</summary>
    static string Companion(string name, bool card) =>
        $"# {name}\n\n- **Status**: alive\n\n" + (card ? "## Play card\n\n- **Who**: x\n\n" : "") + "## Playing them\n\n- **Voice**: y\n\n## History\n\n- s1\n";

    [TestMethod]
    public void CompanionsWithAPlayCardFirstPassAndThePcAndABlockWithNoSheetAreNotChecked() =>
        Assert.IsEmpty(Run("companions-have-play-card", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/pc-wren.md"] = "# Wren\n\n## Combat\n\n## History\n",
            ["character-sheets/npc-mara.md"] = Companion("Mara Quill", card: true),
            ["character-sheets/npc-vex.md"] = Companion("Vex", card: true),
            ["character-sheets/npc-tobin.md"] = Companion("Tobin", card: false),
        }));

    [TestMethod]
    public void ACompanionWithNoPlayCardOrOneNotFirstFails()
    {
        string late = "# Vex\n\n## Playing them\n\n- y\n\n## Play card\n\n- x\n";
        CollectionAssert.AreEqual(new[]
        {
            "companions-have-play-card: character-sheets/npc-mara.md: the companion Mara Quill has no ## Play card as the sheet's first section",
            "companions-have-play-card: character-sheets/npc-vex.md: the companion Vex has no ## Play card as the sheet's first section",
        }, Run("companions-have-play-card", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/npc-mara.md"] = Companion("Mara Quill", card: false),
            ["character-sheets/npc-vex.md"] = late,
        }));
    }

    /// <summary>The check finds companions in the same sheets <c>dmc size</c> does, so a sheet not named npc- is still checked.</summary>
    [TestMethod]
    public void ACompanionSheetNotNamedNpcIsCheckedAsDmcSizeFindsIt() =>
        CollectionAssert.AreEqual(new[]
        {
            "companions-have-play-card: character-sheets/mara.md: the companion Mara Quill has no ## Play card as the sheet's first section",
        }, Run("companions-have-play-card", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/mara.md"] = Companion("Mara Quill", card: false),
            ["character-sheets/npc-vex.md"] = Companion("Vex", card: true),
        }));

    /// <summary>An indented line under People is a detail of the entry above it, not an entry with no bold name.</summary>
    [TestMethod]
    public void AnIndentedPeopleLineIsNotAnEntry() =>
        Assert.IsEmpty(Run("people-entries-named", now: new()
        {
            ["story/canon.md"] = "# Canon\n\n## People\n\n- **Oswin Reed**: the ferry (s3).\n  - lives by the mill (s4).\n",
        }));

    [TestMethod]
    public void PeopleEntriesThatStartWithABoldNamePassAndOthersFail()
    {
        string canon = "# Canon\n\n## People\n\n<!-- Who exists. -->\n\n- **Oswin Reed** (also: the ferryman): the ferry (s3).\n"
            + "- Brenna runs the mill (s1).\n\n## Places\n\n- the mill on the hill (s1).\n";
        CollectionAssert.AreEqual(new[] { "people-entries-named: story/canon.md People: an entry with no bold name first: - Brenna runs the mill (s1)." },
            Run("people-entries-named", now: new() { ["story/canon.md"] = canon }), "Places is not checked");
        Assert.IsEmpty(Run("people-entries-named", now: new() { ["story/canon.md"] = "# Canon\n\n## Rulings\n" }), "no People section");
    }

    // ---------- dm-notes-have-arc-plan (migration 007, spec 014) ----------

    /// <summary>The template's Arc plan comment, whose own Character arcs line is guidance, not a plan.</summary>
    const string ArcPlanComment = "<!--\nThe current arc of a homebrew campaign.\n\n- Character arcs: for the PC and each companion, what they want.\n-->\n";

    /// <summary>Runs <c>dm-notes-have-arc-plan</c> over one <c>story/dm-notes.md</c>.</summary>
    /// <param name="notes">The file's text.</param>
    static string[] RunArcPlan(string notes) =>
        Run("dm-notes-have-arc-plan", now: new() { ["story/dm-notes.md"] = notes });

    /// <summary>A campaign with no <c>story/dm-notes.md</c> is not checked.</summary>
    [TestMethod]
    public void ACampaignWithoutDmNotesIsNotCheckedForAnArcPlan() =>
        Assert.IsEmpty(Run("dm-notes-have-arc-plan", now: new() { ["game-state.md"] = "# Game state\n" }));

    /// <summary>DM notes with no <c>## Arc plan</c> section fail, an arc under another heading included.</summary>
    [TestMethod]
    public void DmNotesWithoutAnArcPlanSectionFail() =>
        CollectionAssert.AreEqual(new[] { "dm-notes-have-arc-plan: story/dm-notes.md has no ## Arc plan section" },
            RunArcPlan("# DM notes\n\n## The central conflict\n\n## The three acts\n\n### Act 1\n\n- Character arcs: Wren: a boat.\n"));

    /// <summary>An Arc plan whose only Character arcs line is the one inside the template's comment fails.</summary>
    [TestMethod]
    public void AnArcPlanWithOnlyTheCommentsCharacterArcsLineFails() =>
        CollectionAssert.AreEqual(new[] { "dm-notes-have-arc-plan: story/dm-notes.md's Arc plan has no Character arcs line" },
            RunArcPlan($"# DM notes\n\n## Arc plan\n\n{ArcPlanComment}\n## Antagonists\n\n- Character arcs: not in the Arc plan.\n"));

    /// <summary>
    /// An Arc plan with a Character arcs line passes, plain or bold, in any case, or as a subheading (one step 2 of
    /// migration 007 may have demoted), and after a <c>### </c> subsection, which does not end the section.
    /// </summary>
    /// <param name="line">The Character arcs line.</param>
    [TestMethod]
    [DataRow("- Character arcs: Wren: a boat of her own; the ferry war is how she earns it.")]
    [DataRow("- **Character arcs**: Wren: a boat of her own.")]
    [DataRow("- character arcs: none yet")]
    [DataRow("### Character arcs\n\n- Wren: a boat of her own.")]
    [DataRow("#### Character arcs\n\n- Wren: a boat of her own.")]
    public void AnArcPlanWithACharacterArcsLinePasses(string line)
    {
        Assert.IsEmpty(RunArcPlan($"# DM notes\n\n## arc plan\n\n{ArcPlanComment}\n{line}\n\n## Antagonists\n"));
        Assert.IsEmpty(RunArcPlan($"# DM notes\n\n## Arc plan\n\n{ArcPlanComment}\n### The three acts\n\n#### Act 1\n\n{line}\n\n## Antagonists\n"),
            "a ### subsection stays inside the Arc plan");
    }

    // ---------- arc-plan-guidance-current (migration 008, spec 015) ----------

    /// <summary>The Arc plan comment of standard 8, as far as the check reads it.</summary>
    const string CurrentArcComment = "<!--\nThe current arc of a homebrew campaign.\n\n- Shape: the structure (Five Commandments: inciting incident; …).\n-->\n";

    /// <summary>The Antagonists comment of standard 8, as far as the check reads it.</summary>
    const string CurrentAntagonistsComment = "<!-- For each: what they want, their next move and the session by which it happens (`by s14`). -->\n";

    /// <summary>Runs <c>arc-plan-guidance-current</c> over one <c>story/dm-notes.md</c>.</summary>
    /// <param name="notes">The file's text.</param>
    static string[] RunGuidance(string notes) =>
        Run("arc-plan-guidance-current", now: new() { ["story/dm-notes.md"] = notes });

    /// <summary>A campaign with no <c>story/dm-notes.md</c> is not checked.</summary>
    [TestMethod]
    public void ACampaignWithoutDmNotesIsNotCheckedForTheArcGuidance() =>
        Assert.IsEmpty(Run("arc-plan-guidance-current", now: new() { ["game-state.md"] = "# Game state\n" }));

    /// <summary>DM notes with no Arc plan pass this check: <c>dm-notes-have-arc-plan</c> reports that.</summary>
    [TestMethod]
    public void DmNotesWithoutAnArcPlanPassTheGuidanceCheck() =>
        Assert.IsEmpty(RunGuidance($"# DM notes\n\n## The central conflict\n\n## Antagonists\n\n{CurrentAntagonistsComment}"));

    /// <summary>An Arc plan whose comment does not name the Five Commandments holds an older template comment.</summary>
    [TestMethod]
    public void AnArcPlanWithAnOlderCommentFails() =>
        CollectionAssert.AreEqual(new[] { "arc-plan-guidance-current: story/dm-notes.md's Arc plan has an older template comment" },
            RunGuidance($"# DM notes\n\n## Arc plan\n\n{ArcPlanComment}\n- Character arcs: none yet\n\n## Antagonists\n\n{CurrentAntagonistsComment}"));

    /// <summary>
    /// "Five Commandments" outside a comment does not count: the check looks for the template's guidance, not for an arc
    /// that names its structure.
    /// </summary>
    [TestMethod]
    public void TheFiveCommandmentsOutsideACommentDoNotCount() =>
        CollectionAssert.AreEqual(new[] { "arc-plan-guidance-current: story/dm-notes.md's Arc plan has an older template comment" },
            RunGuidance($"# DM notes\n\n## Arc plan\n\nStructure: the Five Commandments.\n\n## Antagonists\n\n{CurrentAntagonistsComment}"));

    /// <summary>DM notes with an Arc plan and no <c>## Antagonists</c> section fail.</summary>
    [TestMethod]
    public void DmNotesWithoutAnAntagonistsSectionFail() =>
        CollectionAssert.AreEqual(new[] { "arc-plan-guidance-current: story/dm-notes.md has no ## Antagonists section" },
            RunGuidance($"# DM notes\n\n## Arc plan\n\n{CurrentArcComment}\n## Opposition\n"));

    /// <summary>An Antagonists comment that does not ask for the next move is an older template comment.</summary>
    [TestMethod]
    public void AnAntagonistsSectionWithAnOlderCommentFails() =>
        CollectionAssert.AreEqual(new[] { "arc-plan-guidance-current: story/dm-notes.md's Antagonists has an older template comment" },
            RunGuidance($"# DM notes\n\n## Arc plan\n\n{CurrentArcComment}\n## Antagonists\n\n<!-- For each: what they want, what they know about the PC. -->\n\n- Mara: next move, the bell, by s7.\n"));

    /// <summary>Both comments current pass, the headings compared ignoring case, a <c>### </c> subsection kept inside.</summary>
    [TestMethod]
    public void DmNotesWithBothCommentsCurrentPass() =>
        Assert.IsEmpty(RunGuidance($"# DM notes\n\n## arc plan\n\n### Stages\n\n{CurrentArcComment}\n## ANTAGONISTS\n\n{CurrentAntagonistsComment}\n- Mara.\n"));

    /// <summary>
    /// An older template comment left beside the current one fails (the code review of PR #228): migration 008 replaces
    /// the old comment, never adds the new one beside it.
    /// </summary>
    [TestMethod]
    public void AnOlderCommentBesideTheCurrentOneFails() =>
        CollectionAssert.AreEqual(new[]
        {
            "arc-plan-guidance-current: story/dm-notes.md's Arc plan has an older template comment",
            "arc-plan-guidance-current: story/dm-notes.md's Antagonists has an older template comment",
        }, RunGuidance($"# DM notes\n\n## Arc plan\n\n{CurrentArcComment}{ArcPlanComment}\n## Antagonists\n\n{CurrentAntagonistsComment}<!-- For each: what they want, what they know about the PC. -->\n"));

    /// <summary>A comment of the DM's own beside the current template comment passes: only the template's openings count.</summary>
    [TestMethod]
    public void TheDmsOwnCommentBesideTheCurrentOnePasses() =>
        Assert.IsEmpty(RunGuidance($"# DM notes\n\n## Arc plan\n\n{CurrentArcComment}<!-- My note: acts 2 and 3 can swap. -->\n\n## Antagonists\n\n{CurrentAntagonistsComment}<!-- Mara lies about the bell. -->\n"));

    // ---------- fronts-and-clues-guidance-current (migration 013, plan 053) ----------

    /// <summary>The Antagonists comment of standard 13, as far as the check reads it.</summary>
    const string FrontsAntagonistsComment = "<!-- For each: what they want (its impulse), their next move (`by s14`), the grim portents after it and the impending doom. -->\n";

    /// <summary>The Secrets comment of standard 13, as far as the check reads it.</summary>
    const string CluesSecretsComment = "<!-- Things the player has not discovered. For each the main plot needs, at least three clues and where each is planted. -->\n";

    /// <summary>Runs <c>fronts-and-clues-guidance-current</c> over one <c>story/dm-notes.md</c>.</summary>
    /// <param name="notes">The file's text.</param>
    static string[] RunFronts(string notes) =>
        Run("fronts-and-clues-guidance-current", now: new() { ["story/dm-notes.md"] = notes });

    /// <summary>A campaign with no <c>story/dm-notes.md</c> is not checked for fronts and clues.</summary>
    [TestMethod]
    public void ACampaignWithoutDmNotesIsNotCheckedForFronts() =>
        Assert.IsEmpty(Run("fronts-and-clues-guidance-current", now: new() { ["game-state.md"] = "# Game state\n" }));

    /// <summary>Both comments current pass, with the antagonists' and secrets' own lines kept.</summary>
    [TestMethod]
    public void DmNotesWithFrontsAndCluesCommentsPass() =>
        Assert.IsEmpty(RunFronts($"# DM notes\n\n## Antagonists\n\n{FrontsAntagonistsComment}\n- Mara: next move, the bell, by s7.\n\n## Secrets\n\n{CluesSecretsComment}\n- The brother rows the boat.\n"));

    /// <summary>
    /// Standard 12's comments fail: the Antagonists one asks for the next move but not portents, and the Secrets one
    /// does not ask for three clues.
    /// </summary>
    [TestMethod]
    public void OlderAntagonistsAndSecretsCommentsFail() =>
        CollectionAssert.AreEqual(new[]
        {
            "fronts-and-clues-guidance-current: story/dm-notes.md's Antagonists comment does not ask for portents",
            "fronts-and-clues-guidance-current: story/dm-notes.md's Secrets comment does not ask for three clues",
        }, RunFronts($"# DM notes\n\n## Antagonists\n\n{CurrentAntagonistsComment}\n## Secrets\n\n<!-- Things the player has not discovered. Note any clues already planted and where. -->\n"));

    /// <summary>A Secrets section with no comment at all fails, since the template's comment was never added.</summary>
    [TestMethod]
    public void ASecretsSectionWithoutACommentFails() =>
        CollectionAssert.AreEqual(new[] { "fronts-and-clues-guidance-current: story/dm-notes.md's Secrets comment does not ask for three clues" },
            RunFronts($"# DM notes\n\n## Antagonists\n\n{FrontsAntagonistsComment}\n## Secrets\n\n- The brother rows the boat.\n"));

    /// <summary>DM notes without the two sections fail on each.</summary>
    [TestMethod]
    public void DmNotesWithoutAntagonistsOrSecretsFail() =>
        CollectionAssert.AreEqual(new[]
        {
            "fronts-and-clues-guidance-current: story/dm-notes.md has no ## Antagonists section",
            "fronts-and-clues-guidance-current: story/dm-notes.md has no ## Secrets section",
        }, RunFronts("# DM notes\n\n## The central conflict\n"));

    // ---------- dated-plan-guidance-current (migration 022, plan 403) ----------

    /// <summary>The Arc plan comment of standard 22, as far as the check reads it.</summary>
    const string DatedArcComment = "<!-- The current arc of a homebrew campaign.\n- Shape: Five Commandments; what changes, the in-world date its danger comes, and a rough budget. -->\n";

    /// <summary>The Antagonists comment of standard 22, as far as the check reads it.</summary>
    const string DatedAntagonistsComment = "<!-- For each: what they want, their next move and its in-world date (`due: the 14th of Nightal`), three to five grim portents. -->\n";

    /// <summary>Runs <c>dated-plan-guidance-current</c> over one <c>story/dm-notes.md</c>.</summary>
    /// <param name="notes">The file's text.</param>
    static string[] RunDated(string notes) =>
        Run("dated-plan-guidance-current", now: new() { ["story/dm-notes.md"] = notes });

    /// <summary>A campaign with neither file is not checked for dates.</summary>
    [TestMethod]
    public void ACampaignWithoutTheFilesIsNotCheckedForDates() =>
        Assert.IsEmpty(Run("dated-plan-guidance-current", now: new() { ["game-state.md"] = "# Game state\n" }));

    /// <summary>Both comments current pass, beside the DM's own notes and an antagonist still timed by a session, which the next full save restates.</summary>
    [TestMethod]
    public void DmNotesThatAskForDatesPass() =>
        Assert.IsEmpty(RunDated($"# DM notes\n\n## Arc plan\n\n{DatedArcComment}<!-- My note: acts 2 and 3 can swap. -->\n\n## Antagonists\n\n{DatedAntagonistsComment}\n- Mara: next move, the bell, by s7.\n"));

    /// <summary>Standard 21's comments fail, and so does one left beside the current one.</summary>
    [TestMethod]
    public void CommentsThatAskForSessionsFail()
    {
        string[] both =
        [
            "dated-plan-guidance-current: story/dm-notes.md's Arc plan comment does not ask for the date each danger comes",
            "dated-plan-guidance-current: story/dm-notes.md's Antagonists comment does not ask for a due: date",
        ];
        CollectionAssert.AreEqual(both, RunDated($"# DM notes\n\n## Arc plan\n\n{CurrentArcComment}\n## Antagonists\n\n{FrontsAntagonistsComment}"));
        CollectionAssert.AreEqual(both, RunDated($"# DM notes\n\n## Arc plan\n\n{DatedArcComment}{CurrentArcComment}\n## Antagonists\n\n{DatedAntagonistsComment}{FrontsAntagonistsComment}"),
            "the older comment beside the current one");
    }

    /// <summary>Sections with no comment fail, since the step adds the template's; no Antagonists section fails too.</summary>
    [TestMethod]
    public void SectionsWithoutTheDatedCommentsFail()
    {
        Assert.HasCount(2, RunDated("# DM notes\n\n## Arc plan\n\n- Character arcs: Wren: a ferry.\n\n## Antagonists\n\n- Mara\n"));
        CollectionAssert.AreEqual(new[] { "dated-plan-guidance-current: story/dm-notes.md has no ## Antagonists section" },
            RunDated($"# DM notes\n\n## Arc plan\n\n{DatedArcComment}"));
    }

    /// <summary>The player options' older Story timeline comment fails; the current one, a removed one and a timeline the player set pass.</summary>
    [TestMethod]
    [DataRow("none set <!-- for example \"the campaign ends in-world on Day 7\". Size quests and scenes to it, as guidance and not a hard rule. -->", false)]
    [DataRow("none set <!-- for example \"the campaign ends in-world by Midwinter\". The end date, not the pace. -->", true)]
    [DataRow("two weeks, to the 21st. Size quests and scenes to it.", true)]
    public void TheStoryTimelineCommentIsTheEndDate(string line, bool passes) =>
        Assert.HasCount(passes ? 0 : 1, Run("dated-plan-guidance-current", now: new() { ["player-options.md"] = $"# Player options\n\n- **Story timeline**: {line}\n" }));

    // ---------- party-words-in-place (migration 014, spec 055) ----------

    /// <summary>The Arc plan comment of standard 14, as far as the check reads it.</summary>
    const string PartyArcComment = "<!-- The current arc of a homebrew campaign. Five Commandments.\n- Character arcs: for the PC and each companion. An ally gets one when the player builds it or asks for it. -->\n";

    /// <summary>A campaign in the new words passes: the renamed block and placeholder, a <c>party</c> token, the new comment.</summary>
    [TestMethod]
    public void ACampaignInThePartyWordsPasses() =>
        Assert.IsEmpty(Run("party-words-in-place", now: new()
        {
            ["game-state.md"] = "# Game state\n\n## Party status\n\n### With the party, not in it\n\n- Tobin\n\n## Combat\n\nNo combat in progress.\n",
            ["maps/live.json"] = "{ \"tokens\": [ { \"id\": \"M\", \"kind\": \"party\", \"at\": \"C2\" } ] }",
            ["story/dm-notes.md"] = $"# DM notes\n\n## Arc plan\n\n{PartyArcComment}\n- Character arcs: Wren: a ferry.\n",
        }));

    /// <summary>Each of the older words fails on its own line, a map in any spacing included; files a campaign lacks are not checked.</summary>
    [TestMethod]
    public void EachOlderWordFails() =>
        CollectionAssert.AreEqual(new[]
        {
            "party-words-in-place: game-state.md still has the block \"With the party, not companions\"",
            "party-words-in-place: game-state.md still says \"No fight in progress.\"",
            "party-words-in-place: maps/ford.json has a token of kind \"ally\", now \"party\"",
            "party-words-in-place: story/dm-notes.md's Arc plan comment still has the earlier Character arcs line, which does not say when an ally gets a character arc",
        }, Run("party-words-in-place", now: new()
        {
            ["game-state.md"] = "# Game state\n\n## Party status\n\n### With the party, not companions\n\n- Tobin\n\n## Combat\n\nNo fight in progress.\n",
            ["maps/ford.json"] = "{ \"tokens\": [ { \"id\": \"M\", \"kind\" :\"ally\", \"at\": \"C2\" } ] }",
            ["maps/live.json"] = "{ \"tokens\": [] }",
            ["story/dm-notes.md"] = "# DM notes\n\n## Arc plan\n\n<!-- The current arc of a homebrew campaign. Five Commandments.\n- Character arcs: for the PC and each companion, what they want or must face in this arc, how the main plot meets it, and a moment that tests it.\n-->\n",
        }));

    /// <summary>
    /// An Arc plan comment that opens with the template's words but whose Character arcs line was reworded passes: step 4
    /// replaces only the earlier template's line and keeps any other comment word for word.
    /// </summary>
    [TestMethod]
    public void ARewordedArcPlanCommentPasses() =>
        Assert.IsEmpty(Run("party-words-in-place", now: new()
        {
            ["story/dm-notes.md"] = "# DM notes\n\n## Arc plan\n\n<!-- The current arc of a homebrew campaign. Five Commandments.\n- Character arcs: for the PC and each companion, and whatever the player adds.\n-->\n",
        }));

    // ---------- wardrobe-sections-in-place (migration 009, spec 030) ----------

    /// <summary>A sheet with or without the wardrobe section before its history.</summary>
    /// <param name="name">The sheet's title.</param>
    /// <param name="heading">The wardrobe section's heading, or null for none.</param>
    static string Dressed(string name, string? heading) =>
        $"# {name}\n\n## Play card\n\n- **Looks** (worn now): a cloak\n\n" + (heading is null ? "" : $"## {heading}\n\n- a hat: at home; feast days\n\n") + "## History\n\n- s1\n";

    /// <summary>The PC and both companions have the section; an NPC who is not a companion needs none.</summary>
    [TestMethod]
    public void ThePcAndCompanionsWithTheWardrobeSectionPassAndOtherNpcsNeedNone() =>
        Assert.IsEmpty(Run("wardrobe-sections-in-place", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/pc-wren.md"] = Dressed("Wren", "Wardrobe and keepsakes"),
            ["character-sheets/npc-mara.md"] = Dressed("Mara Quill", "Wardrobe and keepsakes"),
            ["character-sheets/npc-vex.md"] = Dressed("Vex", "Wardrobe and keepsakes"),
            ["character-sheets/npc-tobin.md"] = Dressed("Tobin", null),
            ["character-sheets/minor-npcs.md"] = "# Minor NPCs\n\n## Wardrobe notes\n",
            ["character-sheets/npc-mara-history.md"] = "# Mara Quill: history\n\n## Wardrobe\n",
        }));

    /// <summary>A PC or companion without the section fails, and a hand-made heading fails on any sheet.</summary>
    [TestMethod]
    public void AMissingSectionOrAHandMadeHeadingFails() =>
        CollectionAssert.AreEqual(new[]
        {
            "wardrobe-sections-in-place: character-sheets/npc-mara.md has no ## Wardrobe and keepsakes section",
            "wardrobe-sections-in-place: character-sheets/npc-mara.md has ## Wardrobe and keepsakes (kept, not worn now), not ## Wardrobe and keepsakes",
            "wardrobe-sections-in-place: character-sheets/npc-tobin.md has ## Wardrobe, not ## Wardrobe and keepsakes",
            "wardrobe-sections-in-place: character-sheets/npc-vex.md has no ## Wardrobe and keepsakes section",
            "wardrobe-sections-in-place: character-sheets/npc-vex.md has ## wardrobe and keepsakes, not ## Wardrobe and keepsakes",
            "wardrobe-sections-in-place: character-sheets/pc-wren.md has no ## Wardrobe and keepsakes section",
        }, Run("wardrobe-sections-in-place", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/pc-wren.md"] = Dressed("Wren", null),
            ["character-sheets/npc-mara.md"] = Dressed("Mara Quill", "Wardrobe and keepsakes (kept, not worn now)"),
            ["character-sheets/npc-vex.md"] = Dressed("Vex", "wardrobe and keepsakes"),
            ["character-sheets/npc-tobin.md"] = Dressed("Tobin", "Wardrobe"),
        }));

    /// <summary>A <c>### Wardrobe</c> under another section, or the section twice, fails.</summary>
    [TestMethod]
    public void ASubsectionWardrobeOrTwoSectionsFail() =>
        CollectionAssert.AreEqual(new[]
        {
            "wardrobe-sections-in-place: character-sheets/npc-mara.md has ### Wardrobe, not ## Wardrobe and keepsakes",
            "wardrobe-sections-in-place: character-sheets/pc-wren.md has 2 ## Wardrobe and keepsakes sections, not one",
        }, Run("wardrobe-sections-in-place", now: new()
        {
            ["game-state.md"] = PartyState,
            ["character-sheets/pc-wren.md"] = Dressed("Wren", "Wardrobe and keepsakes").Replace("## History", "## Wardrobe and keepsakes\n\n- a hat\n\n## History"),
            ["character-sheets/npc-mara.md"] = Dressed("Mara Quill", "Wardrobe and keepsakes").Replace("## Play card\n\n", "## Play card\n\n### Wardrobe\n\n- a cloak\n\n"),
        }));

    /// <summary>With no game state, only the PCs' sheets need the section.</summary>
    [TestMethod]
    public void WithNoGameStateOnlyPcSheetsNeedTheSection() =>
        CollectionAssert.AreEqual(new[] { "wardrobe-sections-in-place: character-sheets/pc-wren.md has no ## Wardrobe and keepsakes section" },
            Run("wardrobe-sections-in-place", now: new()
            {
                ["character-sheets/pc-wren.md"] = Dressed("Wren", null),
                ["character-sheets/npc-mara.md"] = Dressed("Mara Quill", null),
            }));

    /// <summary>A person record in the shape a migrated campaign keeps: the person, the pronouns if any, one name row.</summary>
    /// <param name="person">The person's name.</param>
    /// <param name="pronouns">The pronouns line, or null for none.</param>
    static string PersonRecord(string person, string? pronouns) =>
        $"{{\n  \"person\": \"{person}\",\n" + (pronouns is null ? "" : $"  \"pronouns\": \"{pronouns}\",\n")
        + $"  \"rows\": [ {{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"{person}\", \"source\": \"setup\" }} ]\n}}\n";

    /// <summary>Records and minor rows that all give pronouns pass, and an archive, a nested file or no records at all need none.</summary>
    [TestMethod]
    public void RecordsAndRowsWithPronounsPass()
    {
        Assert.IsEmpty(Run("pronouns-filled", now: new()
        {
            ["records/wren.json"] = PersonRecord("Wren", "she/her"),
            ["records/mara-quill.json"] = PersonRecord("Mara Quill", "they/them"),
            ["records/mara-quill-history.json"] = "{ \"person\": \"Mara Quill\", \"archive\": \"npc-mara-history.md\", \"lists\": [] }\n",
            ["records/minor-npcs.json"] = "{ \"notes\": [], \"minor\": [ { \"name\": \"Old Tob\", \"pronouns\": \"he/him\", \"role\": \"Ferryman\" } ] }\n",
            ["records/old/tob.json"] = PersonRecord("Tob", null),
        }));
        Assert.IsEmpty(Run("pronouns-filled", now: new() { ["game-state.md"] = "# Game state\n" }));
    }

    /// <summary>A record or a named row without pronouns fails, naming the file and the person.</summary>
    [TestMethod]
    public void ARecordOrRowWithoutPronounsFailsNamingIt() =>
        CollectionAssert.AreEqual(new[]
        {
            "pronouns-filled: records/mara-quill.json has no pronouns",
            "pronouns-filled: records/minor-npcs.json: Old Tob has no pronouns",
        }, Run("pronouns-filled", now: new()
        {
            ["records/wren.json"] = PersonRecord("Wren", "she/her"),
            ["records/mara-quill.json"] = PersonRecord("Mara Quill", null),
            ["records/minor-npcs.json"] = "{ \"notes\": [], \"minor\": [ { \"name\": \"Old Tob\", \"role\": \"Ferryman\" }, { \"name\": \"Nell\", \"pronouns\": \"she/her\" } ] }\n",
        }));

    // ---------- canon-stays-whole ----------

    /// <summary>Migration 021's check: canon's opening no longer says that a full save moves lines out; the same words on a canon line are not its business.</summary>
    [TestMethod]
    public void CanonStaysWholeReadsCanonsOpening()
    {
        const string old = "The full save moves subjects that can no longer come up to `canon-archive.md`, which is searched, not read.";
        string[] Canon(string text) => Run("canon-stays-whole", now: new() { ["story/canon.md"] = text });
        CollectionAssert.AreEqual(new[] { "canon-stays-whole: story/canon.md's opening still says a full save moves lines out of it" }, Canon($"# Canon\n\n{old}\n\n## Rulings\n"));
        Assert.IsEmpty(Canon($"# Canon\n\n## Rulings\n\n- {old}\n"));
        Assert.IsEmpty(Canon(File.ReadAllText(Path.Combine(Support.TestEnv.Root, "kit", "templates", "campaign", "story", "canon.md"))));
        Assert.IsEmpty(Run("canon-stays-whole"));
    }

    // ---------- combat-in-place ----------

    /// <summary>The records and game state of the two members of <see cref="PersonRecords.CombatFixtures"/>, with Bram's record as given.</summary>
    static Dictionary<string, string> Party(string bram, string? state = null) => new()
    {
        ["game-state.md"] = state ?? PersonRecords.CombatFixtures.GameState,
        ["records/ana-reed.json"] = PersonRecords.CombatFixtures.Ana(),
        ["records/bram.json"] = bram,
    };

    /// <summary>Migration 023's check: every member's combat reads, replaces what it should, names its resources, and loses no number.</summary>
    [TestMethod]
    public void CombatInPlaceReadsEachPartyMember()
    {
        string bram = PersonRecords.CombatFixtures.Bram();
        Assert.IsEmpty(Run("combat-in-place", now: Party(bram)));
        Assert.AreEqual("combat-in-place: records/bram.json has no combat", Run("combat-in-place", now: Party(PersonRecords.CombatFixtures.Bram(combat: null))).Single());
        Assert.AreEqual("combat-in-place: records/bram.json still has \"AC\" beside combat",
            Run("combat-in-place", now: Party(bram.Replace("\"facts\": [", "\"facts\": [ { \"key\": \"AC\", \"value\": \"19\", \"section\": \"Stat block\", \"source\": \"setup\" },", StringComparison.Ordinal))).Single());
        StringAssert.Contains(Run("combat-in-place", now: Party(bram, PersonRecords.CombatFixtures.GameState.Replace("Second Wind 2 / 3", "Wind 2 / 3", StringComparison.Ordinal))).Single(), "uses \"Second Wind\"");
        var gone = Party(bram);
        gone.Remove("records/bram.json");
        StringAssert.Contains(Run("combat-in-place", now: gone).Single(), "Bram: 0 records print a sheet with this name");
    }

    [TestMethod]
    public void CombatInPlaceFailsOnANumberThatIsNowhere()
    {
        string Old(string card) => PersonRecords.CombatFixtures.Bram(combat: null).Replace("\"facts\": [",
            "\"facts\": [ { \"key\": \"AC, max HP, speed, saves, senses\", \"value\": \"" + card + "\", \"card\": true, \"source\": \"s13.1\" },", StringComparison.Ordinal);
        string now = PersonRecords.CombatFixtures.Bram();
        Assert.IsEmpty(Run("combat-in-place", Party(Old("AC 19, HP 68, speed 30 ft (since s13.1)")), Party(now)), "a session is not a number of the sheet");
        Assert.IsEmpty(Run("combat-in-place", Party(Old("AC 19; scores 18/10/14; Second Wind 2/3")), Party(now)), "numbers a rewrite parts are still there");
        Assert.AreEqual("combat-in-place: records/bram.json: \"AC, max HP, speed, saves, senses\" had 120, which the new record does not have: put it in combat, or with its words in Traits (Features and traits on a PC's)",
            Run("combat-in-place", Party(Old("AC 19, HP 68, darkvision 120 ft")), Party(now)).Single());
    }
}
