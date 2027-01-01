using Dmc.PersonRecords;
using Dmc.Sheets;
using Dmc.Size;
using Dmc.Tests.Support;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// A record printed as a sheet (spec 036 FR-008, FR-010, tasks T011 and T017): the print in its template's shape, the card
/// as a view, the ability and attack tables, the parts the resume reads, and the readers of a sheet (the read set, the
/// hook's sheet lines, the full save's check) reading the print where the Markdown sheet is gone.
/// </summary>
[TestClass]
public sealed class RecordSheetTests
{
    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>The campaign folder in it.</summary>
    string Root => Path.Combine(_folder, "adventures", RecordFixtures.Campaign);

    /// <summary>A fresh copy of the fixture, with Hessa's and Benno's records holding facts and lists.</summary>
    [TestInitialize]
    public void Start()
    {
        _folder = RecordFixtures.NewFolder(present: "Pim Kettering, Hessa Kettering");
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa);
        SheetFixtures.Put(_folder, "benno-kettering.json", SheetFixtures.Benno);
    }

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>A record of the fixture campaign, read.</summary>
    /// <param name="person">The person's full name.</param>
    PersonRecord Record(string person) => RecordFiles.Read(Root).Records.Single(r => r.Person == person);

    [TestMethod]
    public void TheRecordPrintsInItsTemplatesShapeWithItsSources()
    {
        CollectionAssert.AreEqual(new[]
        {
            "# Hessa Kettering",
            "",
            "- **Role in the story**: The harbour's net-mender (setup)",
            "- **Status**: alive (s5.1)",
            "",
            "## Play card",
            "",
            "- **AC, max HP, speed, saves, senses**: AC 11; HP 9; speed 30 ft (setup)",
            "- **Looks**: Grey shawl, a net needle behind one ear (s1.2).",
            "- **Voice**: Slow, dry; ends a sentence with \"so.\" \"Sit, Pim, so.\" (to Pim Kettering) (s1.2)",
            "",
            "## What they know",
            "",
            "- The smugglers land at the north stair on the 3rd of Mirtul, 1492 DR. (s4.1)",
            "",
            "## Stat block",
            "",
            "- **STR**: 10 (setup)",
            "",
            "## History",
            "",
            "- The 5th of Mirtul, 1492 DR: mended Pim's sail for nothing. (s5.1)",
        }, RecordSheet.Print(Record("Hessa Kettering"), sources: true));
    }

    [TestMethod]
    public void WithoutSourcesNoEntryEndsWithOne()
    {
        var print = RecordSheet.Print(Record("Hessa Kettering"), sources: false);
        Assert.Contains("- **Status**: alive", print);
        Assert.IsFalse(print.Any(l => l.EndsWith("(setup)", StringComparison.Ordinal) || l.EndsWith("(s1.2)", StringComparison.Ordinal)), string.Join("\n", print));
    }

    [TestMethod]
    public void TheCardAndTheSheetAreTheResumesParts()
    {
        var print = RecordSheet.Print(Record("Hessa Kettering"), sources: true);
        var card = RecordSheet.Part(print, PrintPart.Card);
        Assert.AreEqual("- **Voice**: Slow, dry; ends a sentence with \"so.\" \"Sit, Pim, so.\" (to Pim Kettering) (s1.2)", card[^1]);
        var sheet = RecordSheet.Part(print, PrintPart.Sheet);
        Assert.AreEqual("- **STR**: 10 (setup)", sheet[^1]);
        Assert.HasCount(print.Count, RecordSheet.Part(print, PrintPart.All));
        // A print with no card gives all of it for the card's part.
        var benno = RecordSheet.Print(Record("Benno Kettering"), sources: false);
        Assert.HasCount(benno.Count, RecordSheet.Part(benno, PrintPart.Card));
    }

    [TestMethod]
    public void TheAbilityAndAttackTablesPrintFromFactsAndAList()
    {
        var print = RecordSheet.Print(Record("Benno Kettering"), sources: true);
        var sections = Dmc.Sheets.SheetText.Sections(print);
        CollectionAssert.AreEqual(new[] { "", "Abilities", "Combat", "Story" }, sections.Select(s => s.Heading).ToList());
        var tables = new List<string>();
        var fields = Dmc.Sheets.SheetText.Fields(Dmc.Sheets.SheetText.Find(sections, "Abilities")!.Lines, tables: tables);
        var rows = SheetNumbers.AbilityRows(Dmc.Sheets.SheetText.TableCells(tables));
        CollectionAssert.AreEqual(new[] { "16", "12", "14", "8", "10", "13" }, rows["Score"]);
        CollectionAssert.AreEqual(new[] { "+3", "+1", "+2", "-1", "+0", "+1" }, rows["Modifier"]);
        CollectionAssert.AreEqual(new[] { "+5", "", "", "", "", "" }, rows["Save"]);
        Assert.AreEqual("+2 (setup)", fields.Single(f => f.Label == "Proficiency bonus").Value);
        Assert.Contains("| Boathook | +5 | 1d8+3 piercing | reach 10 ft |", print);
        Assert.Contains("### Attacks", print);
        Assert.Contains("- **Personality**: Laughs at his own jokes first (s1.4).", print);
    }

    [TestMethod]
    public void TheSheetsOfACampaignHoldThePrintOnlyWhereTheMarkdownSheetIsGone()
    {
        var sheets = RecordSheet.Sheets(Root);
        CollectionAssert.AreEqual(new[] { "npc-hessa-kettering.md", "npc-ilvane-vell.md", "npc-pim-kettering.md", "pc-benno-kettering.md" }, sheets.Select(s => s.File).ToList());
        Assert.IsNotNull(sheets[0].Record);
        Assert.IsNull(sheets[1].Record);

        File.WriteAllText(Path.Combine(Root, "character-sheets", "npc-hessa-kettering.md"), "# Hessa Kettering\n\n- **Status**: alive\n");
        Assert.IsNull(RecordSheet.Sheets(Root)[0].Record, "the Markdown sheet is read while it exists");
        CollectionAssert.Contains(RecordCheck.Records(_folder, RecordFixtures.Campaign),
            "sheet-and-record: character-sheets/npc-hessa-kettering.md: Hessa Kettering's record prints this sheet; remove the Markdown sheet once its lines are in the record");
    }

    /// <summary>A printed sheet's budget leaves out its source marks (#262), counted over the print's span, while the resume pays for the record's JSON (plan 381).</summary>
    [TestMethod]
    public void TheReadSetCountsTheSourceMarksButNotAgainstTheBudget()
    {
        var parts = ReadSet.Build(_folder, RecordFixtures.Campaign);
        var hessa = parts.Single(p => p.Path == "records/hessa-kettering.json");
        Assert.AreEqual(PartKind.ToHistory, hessa.Kind);
        Assert.IsTrue(hessa.Lines.Any(l => l.Text == "- The smugglers land at the north stair on the 3rd of Mirtul, 1492 DR. (s4.1)"), "the resume reads the marks");
        Assert.IsFalse(hessa.Lines.Any(l => l.Text.StartsWith("## History", StringComparison.Ordinal)));
        // T035: " (s4.1)" and the rest are counted in what the resume reads and left out of what the budget sees (#262).
        long marks = RecordSheet.Part(RecordSheet.Print(Record("Hessa Kettering"), sources: true), PrintPart.Sheet).Sum(l => l.Length)
                     - RecordSheet.Part(RecordSheet.Print(Record("Hessa Kettering"), sources: false), PrintPart.Sheet).Sum(l => l.Length);
        Assert.AreEqual(marks, hessa.MarkCharacters);
        Assert.AreEqual(Measurement.Tokens(hessa.LineCharacters - marks), hessa.BudgetTokens);
        Assert.IsGreaterThan(hessa.BudgetTokens, hessa.Tokens);
        Assert.IsTrue(parts.Any(p => p.Path == "records/benno-kettering.json"), "a PC's printed sheet is always read");
    }

    /// <summary>
    /// The resume reads every person whole (plan 381): each printed record's JSON, each Markdown sheet that remains, each
    /// record of rows alone beside it (a campaign at standard 10) and the minor table, the PC's first; never an archive.
    /// </summary>
    [TestMethod]
    public void TheReadSetReadsEveryRecordAndSheetWholeButNoArchive()
    {
        File.WriteAllText(Path.Combine(Root, "records", "minor-npcs.json"), "{\n  \"notes\": [],\n  \"minor\": []\n}\n");
        File.WriteAllText(Path.Combine(Root, "records", "hessa-kettering-history.json"), "{\n  \"person\": \"Hessa Kettering\"\n}\n");
        var parts = ReadSet.Build(_folder, RecordFixtures.Campaign);
        string[] people = [.. parts.Select(p => p.Path).Where(p => p.StartsWith("records/", StringComparison.Ordinal) || p.StartsWith("character-sheets/", StringComparison.Ordinal))];
        CollectionAssert.AreEqual(new[]
        {
            "records/benno-kettering.json", "records/hessa-kettering.json", "character-sheets/npc-ilvane-vell.md", "character-sheets/npc-pim-kettering.md",
            "records/grumbald.json", "records/ilvane-vell.json", "records/minor-npcs.json", "records/mother-gorse.json", "records/nettlebone.json",
            "records/pim-kettering.json",
        }, people, string.Join(", ", people));

        var hessa = parts.Single(p => p.Path == "records/hessa-kettering.json");
        long json = File.ReadAllText(Path.Combine(Root, "records", "hessa-kettering.json")).Replace("\r", "").Length;
        Assert.AreEqual(json, hessa.Characters, "the resume reads the record's JSON");
        Assert.AreEqual(PartKind.ToHistory, hessa.Kind, "its budget still counts the print down to its history");

        var rows = parts.Single(p => p.Path == "records/ilvane-vell.json");
        Assert.AreEqual(PartKind.Whole, rows.Kind);
        Assert.AreEqual(BudgetKind.None, rows.Budget, "a record of rows alone has no budget");
    }

    /// <summary>A companion's printed sheet is budgeted to its card, or marked as having none for the full save to write.</summary>
    [TestMethod]
    public void ACompanionsPrintedSheetIsReadToItsCardOrMarkedAsHavingNone()
    {
        File.AppendAllText(Path.Combine(Root, "game-state.md"), "\n## Party status\n\n### Hessa Kettering\n\n- **HP**: 9 / 9\n");
        var card = ReadSet.Build(_folder, RecordFixtures.Campaign).Single(p => p.Path == "records/hessa-kettering.json");
        Assert.AreEqual(PartKind.ToPlayCard, card.Kind);
        Assert.AreEqual(BudgetKind.PlayCard, card.Budget);
        Assert.IsFalse(card.NoPlayCard);

        // T033: with no card entry the print has no card, and the read set marks it for the full save to write one.
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace("\"card\": true, ", ""));
        var none = ReadSet.Build(_folder, RecordFixtures.Campaign).Single(p => p.Path == "records/hessa-kettering.json");
        Assert.IsTrue(none.NoPlayCard);
        Assert.AreEqual(PartKind.ToHistory, none.Kind);
    }

    [TestMethod]
    public void LookupFindsAPersonsSectionInARecordsPrint()
    {
        // T036: a sheet's heading is found in the print, as in a Markdown sheet.
        var lines = Dmc.Retrieval.Lookup.Run(_folder, RecordFixtures.Campaign, "What they know");
        Assert.IsTrue(lines.Any(l => l.Contains("north stair", StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [TestMethod]
    public void TheSequelDigestAndTheClosingSampleReadAClosedCampaignsRecords()
    {
        // T032: a closed campaign's files as its closing backup gives them.
        var files = Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(
            p => Path.GetRelativePath(Root, p).Replace('\\', '/'), File.ReadAllBytes);
        var units = Dmc.Campaign.SequelDigest.Units(files);
        CollectionAssert.Contains(units.Where(u => u.Path == "records/hessa-kettering.json").Select(u => u.Text).ToList(), "**Status**: alive");
        CollectionAssert.Contains(units.Select(u => u.Text).ToList(), "The smugglers land at the north stair on the 3rd of Mirtul, 1492 DR.");
        CollectionAssert.Contains(units.Select(u => u.Text).ToList(), "**Looks**: Grey shawl, a net needle behind one ear.");
        Assert.IsFalse(units.Any(u => u.Path == "records/pim-kettering.json"), "a record of rows and limits alone is not a source");
        var people = Dmc.Campaign.SampleDraw.PeopleOf(files, []);
        Assert.IsTrue(people.Any(p => p.Text == "Hessa Kettering" && p.Where == "records/hessa-kettering.json"), string.Join(", ", people.Select(p => p.Text)));
    }

    [TestMethod]
    public void TheHooksSheetLinesComeFromThePrint()
    {
        var people = Dmc.Retrieval.SheetReminder.Present(Root, "- **Present**: Hessa Kettering");
        // "Kettering" also names Pim's Markdown sheet, as the resume would match it.
        var hessa = people.Single(p => p.File == "npc-hessa-kettering.md");
        Assert.IsTrue(hessa.Lines.Any(l => l.Contains("Grey shawl", StringComparison.Ordinal)), string.Join("\n", hessa.Lines));
    }

    /// <summary>
    /// Spec 055: a minor NPC the Present line names gets one line from the minor table, their role, trait and attitude;
    /// one it does not name gets none.
    /// </summary>
    [TestMethod]
    public void TheHookPrintsAPresentMinorRowAndSkipsAnAbsentOne()
    {
        File.WriteAllText(Path.Combine(Root, "records", "minor-npcs.json"), """
            { "notes": [], "minor": [
              { "name": "Old Brena", "role": "ferry-keeper, she/her", "where": "the ford", "trait": "hums while she poles", "attitude": "wary", "met": "s2.1", "source": "s2.1" },
              { "name": "Tobb", "role": "a carter", "where": "the road", "trait": "", "attitude": "friendly", "met": "s3.1", "source": "s3.1" }
            ] }
            """);
        var people = Dmc.Retrieval.SheetReminder.Present(Root, "- **Present**: Old Brena, at the ford");
        var brena = people.Single(p => p.Title == "Old Brena");
        Assert.IsFalse(people.Any(p => p.Title == "Tobb"), "a minor NPC not present is not printed");
        var lines = Dmc.Retrieval.SheetReminder.Lines([brena]);
        CollectionAssert.AreEqual(new[]
        {
            Dmc.Retrieval.SheetReminder.HeaderStart + "Old Brena" + Dmc.Retrieval.SheetReminder.HeaderEnd,
            "records/minor-npcs.json | - **Old Brena**: ferry-keeper, she/her; hums while she poles; attitude: wary",
        }, lines);
    }

    /// <summary>Spec 055: a minor NPC is matched on their whole name only, so another person who shares a word of it is not taken for them.</summary>
    [TestMethod]
    public void TheHookMatchesAMinorNpcOnTheirWholeNameOnly()
    {
        File.WriteAllText(Path.Combine(Root, "records", "minor-npcs.json"), """
            { "notes": [], "minor": [
              { "name": "Tom Ferris", "role": "a carter", "where": "the road", "trait": "whistles", "attitude": "friendly", "met": "s3.1", "source": "s3.1" }
            ] }
            """);
        Assert.IsFalse(Dmc.Retrieval.SheetReminder.Present(Root, "- **Present**: Tom Baker, at the ford").Any(p => p.Title == "Tom Ferris"));
        Assert.IsTrue(Dmc.Retrieval.SheetReminder.Present(Root, "- **Present**: tom ferris, at the ford").Any(p => p.Title == "Tom Ferris"));
    }

    [TestMethod]
    public void RecallFindsAFactThatIsOnlyInARecordsPrint()
    {
        var hits = Dmc.Retrieval.Recall.Run(_folder, RecordFixtures.Campaign, "smugglers north stair");
        Assert.IsTrue(hits.Any(h => h.Contains("character-sheets/npc-hessa-kettering.md:", StringComparison.Ordinal) && h.Contains("north stair", StringComparison.Ordinal)),
            string.Join("\n", hits));
    }

    [TestMethod]
    public void ATitleWithABracketIsThePrintsTitle()
    {
        // T038: the print keeps the sheet's whole title, so dmc sheet and a Party status block still match it.
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace(
            "\"sheet\": \"npc-hessa-kettering.md\",", "\"sheet\": \"npc-hessa-kettering.md\", \"title\": \"Hessa Kettering (the Mender)\","));
        Assert.AreEqual("# Hessa Kettering (the Mender)", RecordSheet.Print(Record("Hessa Kettering"), sources: false)[0]);
        var result = DmcRunner.InProcess(["sheet", "Hessa Kettering (the Mender)", "--campaign", RecordFixtures.Campaign, "--folder", _folder]);
        Assert.IsFalse(result.Stderr.Contains("no sheet named", StringComparison.Ordinal), result.ToString());
    }

    [TestMethod]
    public void AListsEntriesOnOneLineAreJoinedAsTheSheetWroteThem()
    {
        // Code review of PR 304, item 2: two facts on one line stay two. An entry with no punctuation of its own is
        // followed by "; "; one that keeps the sheet's ";" or "." by a space, its ";" after its source mark.
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace(
            "{ \"list\": \"Looks\", \"text\": \"Grey shawl, a net needle behind one ear.\", \"card\": true, \"source\": \"s1.2\" },",
            "{ \"list\": \"Looks\", \"text\": \"Grey shawl\", \"card\": true, \"source\": \"s1.2\" },\n    { \"list\": \"Looks\", \"text\": \"a net needle;\", \"card\": true, \"source\": \"s1.3\" },\n    { \"list\": \"Looks\", \"text\": \"walks with a stick.\", \"card\": true, \"source\": \"s2.1\" },"));
        CollectionAssert.Contains(RecordSheet.Print(Record("Hessa Kettering"), sources: false), "- **Looks**: Grey shawl; a net needle; walks with a stick.");
        CollectionAssert.Contains(RecordSheet.Print(Record("Hessa Kettering"), sources: true), "- **Looks**: Grey shawl (s1.2); a net needle (s1.3); walks with a stick (s2.1).");
    }

    /// <summary>A fact and a list with one label in one section are one line, the fact first (plan 404).</summary>
    [TestMethod]
    public void AFactAndAListWithOneLabelPrintOneLine()
    {
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa
            .Replace("\"facts\": [", "\"facts\": [\n    { \"key\": \"Attacks\", \"value\": \"Net hook +3, 1d4.\", \"card\": true, \"source\": \"setup\" },\n    { \"key\": \"Gear\", \"value\": \"needles.\", \"section\": \"Stat block\", \"source\": \"s1.2\" },")
            .Replace("\"lists\": [", "\"lists\": [\n    { \"list\": \"attacks\", \"text\": \"Thrown net\", \"card\": true, \"source\": \"s2.1\" },\n    { \"list\": \"attacks\", \"text\": \"Oar +2\", \"card\": true, \"source\": \"s2.2\" },\n    { \"list\": \"Attacks\", \"text\": \"in another section\", \"section\": \"Stat block\", \"source\": \"s2.3\" },"));
        var plain = RecordSheet.Print(Record("Hessa Kettering"), sources: false);
        CollectionAssert.Contains(plain, "- **Attacks**: Net hook +3, 1d4. Thrown net; Oar +2");
        CollectionAssert.Contains(plain, "- **Attacks**: in another section", "another section's list keeps its own line");
        CollectionAssert.Contains(plain, "- **Gear**: needles.");
        Assert.AreEqual(2, plain.Count(l => l.StartsWith("- **Attacks**", StringComparison.OrdinalIgnoreCase)));
        var marked = RecordSheet.Print(Record("Hessa Kettering"), sources: true);
        CollectionAssert.Contains(marked, "- **Attacks**: Net hook +3, 1d4 (setup). Thrown net (s2.1); Oar +2 (s2.2)");
        CollectionAssert.Contains(marked, "- **Gear**: needles. (s1.2)", "a fact alone prints as before");
    }

    /// <summary>An NPC's six scores, kept as a fact each, print on the one line the template has (plan 404); fewer stay a line each.</summary>
    [TestMethod]
    public void SixScoresOfAStatBlockPrintOnTheTemplatesLine()
    {
        const string str = "{ \"key\": \"STR\", \"value\": 10, \"section\": \"Stat block\", \"source\": \"setup\" }";
        string With(params (string Key, int Value)[] more) => SheetFixtures.Hessa.Replace(str, str + string.Concat(more.Select(m =>
            $",\n    {{ \"key\": \"{m.Key}\", \"value\": {m.Value}, \"section\": \"Stat block\", \"source\": \"s1.2\" }}")));
        SheetFixtures.Put(_folder, "hessa-kettering.json", With(("DEX", 12), ("CON", 11), ("INT", 13), ("WIS", 14), ("CHA", 9)));
        CollectionAssert.Contains(RecordSheet.Print(Record("Hessa Kettering"), sources: false), "- **STR / DEX / CON / INT / WIS / CHA**: 10 / 12 / 11 / 13 / 14 / 9");
        CollectionAssert.Contains(RecordSheet.Print(Record("Hessa Kettering"), sources: true),
            "- **STR / DEX / CON / INT / WIS / CHA**: 10 (setup) / 12 (s1.2) / 11 (s1.2) / 13 (s1.2) / 14 (s1.2) / 9 (s1.2)");
        SheetFixtures.Put(_folder, "hessa-kettering.json", With(("DEX", 12)));
        CollectionAssert.IsSubsetOf(new[] { "- **STR**: 10", "- **DEX**: 12" }, RecordSheet.Print(Record("Hessa Kettering"), sources: false));
    }

    /// <summary>The hook finds a joined line whatever the case of the record's label (plan 404).</summary>
    [TestMethod]
    public void TheHookFindsALabelInAnyCase() =>
        CollectionAssert.AreEqual(new[] { "- **looks**: tall; grey shawl" },
            Dmc.Retrieval.SheetReminder.FieldLines(Dmc.Size.Measurement.Split("- **looks**: tall; grey shawl\n"u8.ToArray())));

    /// <summary>What prints in a shape of its own is never joined to a fact's line (plan 404): the attack table, a section's own bullets, and a list named as a score the ability table holds.</summary>
    [TestMethod]
    public void TheAttackTableASectionsBulletsAndAScoreAreNotJoined()
    {
        SheetFixtures.Put(_folder, "benno-kettering.json", SheetFixtures.Benno
            .Replace("\"facts\": [", "\"facts\": [\n    { \"key\": \"Attacks\", \"value\": \"two a turn\", \"section\": \"Combat\", \"source\": \"s6.1\" },\n    { \"key\": \"Relationships\", \"value\": \"few\", \"section\": \"Relationships\", \"source\": \"s6.1\" },")
            .Replace("\"lists\": [", "\"lists\": [\n    { \"list\": \"STR\", \"text\": \"weaker when wet\", \"section\": \"Abilities\", \"source\": \"s6.1\" },\n    { \"list\": \"Relationships\", \"text\": \"Pim, his sister\", \"section\": \"Relationships\", \"source\": \"s6.1\" },"));
        var print = RecordSheet.Print(Record("Benno Kettering"), sources: false);
        foreach (string line in new[] { "- **Attacks**: two a turn", "| Boathook | +5 | 1d8+3 piercing | reach 10 ft |", "- **Relationships**: few", "- Pim, his sister", "- **STR**: weaker when wet" })
            CollectionAssert.Contains(print, line);
    }

    /// <summary>Hessa's record with three Looks entries on the card in place of her one, with these texts and sources.</summary>
    /// <param name="sources">True to print with sources.</param>
    /// <param name="entries">Each entry's text and source.</param>
    List<string> LooksLine(bool sources, params (string Text, string Source)[] entries)
    {
        string list = string.Join(",\n    ", entries.Select(e => $"{{ \"list\": \"Looks\", \"text\": \"{e.Text}\", \"card\": true, \"source\": \"{e.Source}\" }}"));
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace(
            "{ \"list\": \"Looks\", \"text\": \"Grey shawl, a net needle behind one ear.\", \"card\": true, \"source\": \"s1.2\" },", list + ","));
        return RecordSheet.Print(Record("Hessa Kettering"), sources);
    }

    [TestMethod]
    public void AJoinedEntryEndingInItsOwnPunctuationIsFollowedByASpace()
    {
        // T053: the sheet's own ";", "," or "." stays the separator; nothing is doubled.
        CollectionAssert.Contains(LooksLine(false, ("grey shawl;", "s1.2"), ("net needle,", "s1.3"), ("old boots.", "s1.4"), ("a stick", "s2.1")),
            "- **Looks**: grey shawl; net needle, old boots. a stick");
        CollectionAssert.Contains(LooksLine(false, ("grey shawl", "s1.2"), ("a stick", "s2.1")), "- **Looks**: grey shawl; a stick");
    }

    [TestMethod]
    public void AJoinedEntrysSeparatorFollowsItsSourceMark()
    {
        // T053: "x;" with its source prints "x (s1.2);", not "x; (s1.2)"; a "," and a "." the same.
        CollectionAssert.Contains(LooksLine(true, ("grey shawl;", "s1.2"), ("net needle,", "s1.3"), ("old boots.", "s1.4")),
            "- **Looks**: grey shawl (s1.2); net needle (s1.3), old boots (s1.4).");
    }

    [TestMethod]
    public void AJoinedEntrysFullStopFollowsItsSourceMarkButAnEllipsisDoesNot()
    {
        // T054: Kibil's card printed "his flank. (setup); Mended"; the full stop goes after the mark, as ";" and "," do.
        CollectionAssert.Contains(LooksLine(true, ("a bite scar on his flank.", "setup"), ("Mended tabard.", "s1.3"), ("waits...", "s2.1")),
            "- **Looks**: a bite scar on his flank (setup). Mended tabard (s1.3). waits... (s2.1)");
        CollectionAssert.Contains(LooksLine(false, ("a bite scar on his flank.", "setup"), ("Mended tabard.", "s1.3")),
            "- **Looks**: a bite scar on his flank. Mended tabard.");
    }

    [TestMethod]
    public void AnEntryWhoseSectionIsThePlayCardPrintsOnTheCard()
    {
        // Code review item 3: "section": "Play card" without "card": true is not lost.
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace(
            "\"text\": \"Grey shawl, a net needle behind one ear.\", \"card\": true,", "\"text\": \"Grey shawl, a net needle behind one ear.\", \"section\": \"Play card\","));
        var card = RecordSheet.Part(RecordSheet.Print(Record("Hessa Kettering"), sources: false), PrintPart.Card);
        Assert.IsTrue(card.Any(l => l.Contains("Grey shawl", StringComparison.Ordinal)), string.Join("\n", card));
    }

    [TestMethod]
    public void SavesWithNoScoresStillPrint()
    {
        // Code review item 7: with no score facts there is no ability table, so the saves print as lines.
        string benno = SheetFixtures.Benno;
        foreach (string a in new[] { "STR", "DEX", "CON", "INT", "WIS", "CHA" })
            benno = string.Join("\n", benno.Split('\n').Where(l => !l.Contains($"\"key\": \"{a}\",", StringComparison.Ordinal)));
        SheetFixtures.Put(_folder, "benno-kettering.json", benno);
        CollectionAssert.Contains(RecordSheet.Print(Record("Benno Kettering"), sources: false), "- **STR save**: +5");
    }

    [TestMethod]
    public void AVoiceFactIsAVoiceLineForTheSampleCheck()
    {
        // Code review item 8: the migration makes a one-value Voice line a fact; the sample check reads it.
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa.Replace(
            "{ \"key\": \"Status\", \"value\": \"alive\", \"source\": \"s5.1\" },", "{ \"key\": \"Status\", \"value\": \"alive\", \"source\": \"s5.1\" },\n    { \"key\": \"Voice\", \"value\": \"Slow, dry.\", \"source\": \"s1.2\" },"));
        var voices = RecordCheck.VoiceLines(Root).ToList();
        Assert.IsTrue(voices.Any(v => v.Where.StartsWith("records/hessa-kettering.json fact ", StringComparison.Ordinal) && v.Text == "Slow, dry."), string.Join("\n", voices));
    }

    [TestMethod]
    public void DmcSheetFindsAndChecksASheetHeldInARecord()
    {
        // Benno's printed sheet is short of the PC template's fields, so the check names what it lacks: it was found and read.
        var result = DmcRunner.InProcess(["sheet", "Benno Kettering", "--campaign", RecordFixtures.Campaign, "--check", "--folder", _folder]);
        Assert.IsTrue(result.StdoutLines.Concat(result.StderrLines).Any(l => l.StartsWith("pc-benno-kettering.md: ", StringComparison.Ordinal)), result.ToString());
        Assert.IsFalse(result.Stderr.Contains("no sheet named", StringComparison.Ordinal), result.ToString());
    }

    [TestMethod]
    public void ShowPrintsTheFactsAndListsAfterPartAsLines()
    {
        var index = RecordIndex.Build(_folder, RecordFixtures.Campaign);
        var lines = RecordText.Of(index, Record("Hessa Kettering"));
        Assert.AreEqual("Facts: Role in the story: The harbour's net-mender (setup); Status: alive (s5.1); AC, max HP, speed, saves, senses: AC 11; HP 9; speed 30 ft (setup); STR: 10 (setup)",
            lines.Single(l => l.StartsWith("Facts: ", StringComparison.Ordinal)));
        Assert.AreEqual("Looks: Grey shawl, a net needle behind one ear. (s1.2)", lines.Single(l => l.StartsWith("Looks: ", StringComparison.Ordinal)));
    }
}
