using Dmc.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// The findings of the migration's draft (spec 032 FR-007, data-model.md § Finding, task T037), on a planted draft of the
/// invented fixture: two Names lines that give one speaker different words for one person, a <c>never</c> against a
/// usage, a row with no source; and a word for different persons to different speakers, all known, is no finding.
/// </summary>
[TestClass]
public sealed class RecordCheckTests
{
    /// <summary>The temporary DMC folder of the test.</summary>
    string _folder = "";

    /// <summary>A fresh copy of the fixture for each test.</summary>
    [TestInitialize]
    public void Start() => _folder = RecordFixtures.NewFolder();

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>The findings of a draft with these rows.</summary>
    /// <param name="rows">The draft's rows, as JSON objects.</param>
    List<string> Draft(params string[] rows)
    {
        string path = Path.Combine(_folder, "draft.json");
        File.WriteAllText(path, "{ \"rows\": [\n" + string.Join(",\n", rows) + "\n] }\n");
        return RecordCheck.Draft(_folder, RecordFixtures.Campaign, path);
    }

    /// <summary>Gives Pim's sheet a second Names line, at line 10 (the play card's is line 6).</summary>
    void SecondNamesLine()
    {
        string sheet = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "character-sheets", "npc-pim-kettering.md");
        File.AppendAllText(sheet, "\n\n## Playing them\n\n- **Names they use** (for people): Hessa is Ma\n");
    }

    [TestMethod]
    public void TwoNamesLinesThatDisagreeAreFound()
    {
        SecondNamesLine();
        var findings = Draft(
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Mam", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:10", "kind": "usage", "from": "Pim Kettering", "word": "Ma", "source": "s5.1" }""");
        CollectionAssert.Contains(findings, "names-lines-differ: character-sheets/npc-pim-kettering.md:6 and character-sheets/npc-pim-kettering.md:10 give Pim Kettering different words for Hessa Kettering (mam against ma)", string.Join("\n", findings));
    }

    /// <summary>A speaker and person only one Names line gives is a difference (#237: Kole's second line alone had Vaelorn's "Auntie Em").</summary>
    [TestMethod]
    public void ARowOnlyOneNamesLineGivesIsFound()
    {
        SecondNamesLine();
        var findings = Draft(
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Mam", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:10", "kind": "usage", "from": "Pim Kettering", "word": "Mam", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:10", "kind": "usage", "from": "Ilvane Vell", "word": "Skipper", "source": "s5.1" }""");
        CollectionAssert.Contains(findings, "names-lines-differ: character-sheets/npc-pim-kettering.md:6 and character-sheets/npc-pim-kettering.md:10 give Ilvane Vell different words for Hessa Kettering (nothing against skipper)", string.Join("\n", findings));
        Assert.AreEqual(1, findings.Count(f => f.StartsWith("names-lines-differ", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>A Voice line is not a Names line: its rows are never compared with the Names line's.</summary>
    [TestMethod]
    public void AVoiceLineIsNotComparedWithTheNamesLine()
    {
        var findings = Draft(
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:5", "kind": "usage", "from": "Pim Kettering", "word": "Mama", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Mam", "source": "s5.1" }""");
        Assert.IsFalse(findings.Any(f => f.StartsWith("names-lines-differ", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    [TestMethod]
    public void ANeverAgainstAUsageAndARowWithNoSourceAreFound()
    {
        var findings = Draft(
            """{ "to": "Nettlebone", "line": "character-sheets/npc-nettlebone.md:4", "kind": "usage", "from": "Nettlebone", "word": "Nan", "never": ["Pim Kettering"], "source": "s4.3" }""",
            """{ "to": "Nettlebone", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Nan", "source": null }""");
        CollectionAssert.Contains(findings, "rows-disagree: character-sheets/npc-pim-kettering.md:6 has Pim Kettering say \"Nan\" for Nettlebone, and character-sheets/npc-nettlebone.md:4 says Pim Kettering never does", string.Join("\n", findings));
        CollectionAssert.Contains(findings, "no-source: character-sheets/npc-pim-kettering.md:6 (\"Nan\" for Nettlebone): the line gives no scene, no words of the player, and is not the setup", string.Join("\n", findings));
    }

    [TestMethod]
    public void AWordForTwoPersonsToTwoKnownSpeakersIsNoFinding()
    {
        var findings = Draft(
            """{ "to": "Grumbald", "line": "character-sheets/npc-benno.md:4", "kind": "usage", "from": "Benno Kettering", "word": "Pa", "source": "s1.4" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:5", "kind": "usage", "from": "Pim Kettering", "word": "Pa", "source": "s1.2" }""");
        Assert.IsFalse(findings.Any(f => f.Contains("\"Pa\"", StringComparison.Ordinal) && !f.StartsWith("sample", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>
    /// A pronoun is never a row (spec 047, #303 item 2): a draft row whose word is one is a finding of its own, and it is
    /// not a word the Names lines are compared on, so Callan's "Kole is 'she'" is not also a difference between his lines.
    /// </summary>
    [TestMethod]
    public void APronounRowIsAFindingAndNotAWordTheNamesLinesDifferOn()
    {
        SecondNamesLine();
        var findings = Draft(
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Ma", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": " She ", "source": "s5.1" }""",
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:10", "kind": "usage", "from": "Pim Kettering", "word": "Ma", "source": "s5.1" }""");
        CollectionAssert.Contains(findings, "pronoun-row: character-sheets/npc-pim-kettering.md:6 (\" She \" for Hessa Kettering): \"She\" is a pronoun, not a name: remove the row", string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("names-lines-differ", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(Draft("""{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "Shelly", "source": "s5.1" }""")
            .Any(f => f.StartsWith("pronoun-row", StringComparison.Ordinal)), "a word that starts like a pronoun is a word");
    }

    /// <summary>
    /// A pronoun row already in a record names no one in a sample (#303 item 2: Callan's "she", to Shale, was read as a
    /// word for Kole): a sample to Nettlebone that says "she" is no finding.
    /// </summary>
    [TestMethod]
    public void APronounInASampleIsNoOnesName()
    {
        string root = Path.Combine(_folder, "adventures", RecordFixtures.Campaign);
        string record = Path.Combine(root, "records", "hessa-kettering.json");
        const string mam = "{ \"kind\": \"usage\", \"from\": \"Pim Kettering\", \"word\": \"Mam\", \"when\": \"when she is frightened\", \"source\": \"s5.1\" },";
        Assert.IsTrue(File.ReadAllText(record).Contains(mam, StringComparison.Ordinal));
        File.WriteAllText(record, File.ReadAllText(record).Replace(mam, mam + "\n    { \"kind\": \"usage\", \"from\": \"Pim Kettering\", \"word\": \"she\", \"source\": \"s5.1\" },", StringComparison.Ordinal));
        string sheet = Path.Combine(root, "character-sheets", "npc-pim-kettering.md");
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace("\"Nan, look at the fish!\"", "\"Nan, she says look at the fish!\"", StringComparison.Ordinal));
        var findings = RecordCheck.Records(_folder, RecordFixtures.Campaign);
        Assert.IsFalse(findings.Any(f => f.StartsWith("sample", StringComparison.Ordinal) && f.Contains("\"she\"", StringComparison.OrdinalIgnoreCase)), string.Join("\n", findings));
        Assert.AreEqual(1, findings.Count(f => f.StartsWith("pronoun-row: records/hessa-kettering.json row ", StringComparison.Ordinal) && f.EndsWith(": \"she\" is a pronoun, not a name: remove the row", StringComparison.Ordinal)), string.Join("\n", findings));
        var index = RecordIndex.Build(_folder, RecordFixtures.Campaign);
        Assert.IsFalse(index.WordsIn("she says look").Any(f => f.Word.Equals("she", StringComparison.OrdinalIgnoreCase)));
        CollectionAssert.AreEqual(Array.Empty<string>(), index.Named("Is she here?"));
        Assert.IsFalse(index.BySpeaker("Pim Kettering").Any(e => e.Row.Word == "she"));
        var block = Dmc.Retrieval.RowsReminder.Block(index, "Hessa Kettering", ["Hessa Kettering", "Pim Kettering"]);
        Assert.IsFalse(block.Any(l => l.Contains("\"she\"", StringComparison.Ordinal)), string.Join("\n", block));
    }

    /// <summary>
    /// A pronoun row is not ambiguous with no speaker, nor a never against a usage: its one finding is <c>pronoun-row</c>,
    /// so the player is never asked for a speaker of a row they are told to remove.
    /// </summary>
    [TestMethod]
    public void APronounRowGivesNoOtherDraftFinding()
    {
        var findings = Draft(
            """{ "to": "Hessa Kettering", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": null, "word": "thee", "source": "s5.1" }""",
            """{ "to": "Nettlebone", "line": "character-sheets/npc-pim-kettering.md:6", "kind": "usage", "from": "Pim Kettering", "word": "thee", "source": "s5.1" }""",
            """{ "to": "Nettlebone", "line": "character-sheets/npc-nettlebone.md:4", "kind": "usage", "from": "Nettlebone", "word": "thee", "never": ["Pim Kettering"], "source": "s4.3" }""");
        Assert.AreEqual(3, findings.Count(f => f.StartsWith("pronoun-row", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("ambiguous-no-speaker", StringComparison.Ordinal) || f.StartsWith("rows-disagree", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>
    /// The layout of the party's sheets is reported, at most twelve lines of it, and an NPC's outside the party is not
    /// (plan 404).
    /// </summary>
    [TestMethod]
    public void ThePartysSheetLayoutIsReported()
    {
        List<string> Layout() => [.. RecordCheck.Records(_folder, RecordFixtures.Campaign).Where(f => f.StartsWith("sheet-layout: ", StringComparison.Ordinal))];
        Assert.IsEmpty(Layout(), "nobody is in the party");
        SheetFixtures.Put(_folder, "benno-kettering.json", SheetFixtures.Benno.Replace(
            "\"facts\": [", "\"facts\": [\n    { \"key\": \"Growth\", \"value\": \"slow\", \"section\": \"Combat\", \"source\": \"s6.1\" },"));
        File.AppendAllText(Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "game-state.md"), "\n## Party status\n\n### Benno Kettering\n\n- **HP**: 20 / 28\n");
        var found = Layout();
        Assert.HasCount(12, found, "a thin sheet's findings are capped");
        Assert.IsTrue(found.Take(11).All(f => f.StartsWith("sheet-layout: pc-benno-kettering.md: ", StringComparison.Ordinal)), string.Join("\n", found));
        Assert.IsTrue(found.Any(f => f.Contains("\"- **Growth**: slow\" has no label", StringComparison.Ordinal)), string.Join("\n", found));
        Assert.EndsWith("more: fix these and run it again", found[11]);
        Assert.IsFalse(found.Any(f => f.Contains("warning", StringComparison.Ordinal)));
    }

    /// <summary>A sample that says a longer word is not taken for a never-word inside it: "Nan Nettle" is not "Nan".</summary>
    [TestMethod]
    public void ANeverWordInsideALongerWordOfTheSampleIsNoFinding()
    {
        string sheet = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "character-sheets", "npc-pim-kettering.md");
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace("\"Nan, look at the fish!\"", "\"Nan Nettle, look at the fish!\"", StringComparison.Ordinal));
        var findings = RecordCheck.Records(_folder, RecordFixtures.Campaign);
        Assert.IsFalse(findings.Any(f => f.Contains("never says \"Nan\"", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>
    /// A never word the speaker uses for someone else is that person in a sample, not a break: Kibil's "Auntie" is Kole,
    /// though he never says it for Hush (the planted-error test of SC-002 found this false finding).
    /// </summary>
    [TestMethod]
    public void ANeverWordTheSpeakerUsesForSomeoneElseIsNoFinding()
    {
        string root = Path.Combine(_folder, "adventures", RecordFixtures.Campaign);
        string record = Path.Combine(root, "records", "hessa-kettering.json");
        const string mam = "{ \"kind\": \"usage\", \"from\": \"Pim Kettering\", \"word\": \"Mam\", \"when\": \"when she is frightened\", \"source\": \"s5.1\" },";
        Assert.IsTrue(File.ReadAllText(record).Contains(mam, StringComparison.Ordinal));
        File.WriteAllText(record, File.ReadAllText(record).Replace(mam, mam + "\n    { \"kind\": \"usage\", \"from\": \"Pim Kettering\", \"word\": \"Nan\", \"source\": \"s1.1\" },", StringComparison.Ordinal));
        string sheet = Path.Combine(root, "character-sheets", "npc-pim-kettering.md");
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace("\"Nan, look at the fish!\" (to Nettlebone)", "\"Nan, look at the fish!\"", StringComparison.Ordinal));
        var findings = RecordCheck.Records(_folder, RecordFixtures.Campaign);
        Assert.IsFalse(findings.Any(f => f.Contains("never says \"Nan\"", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("invalid", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>A limit's key word is found in a sample said with a child's lisp, r and l as w ("wead" for "read").</summary>
    [TestMethod]
    public void ALispedSampleStillBreaksALimit()
    {
        string sheet = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "character-sheets", "npc-ilvane-vell.md");
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace("\"I'll read the river, not your letters.\"", "\"I'll wead the wiver, not your wettews.\"", StringComparison.Ordinal));
        var findings = RecordCheck.Records(_folder, RecordFixtures.Campaign);
        Assert.IsTrue(findings.Any(f => f.StartsWith("sample-stale: character-sheets/npc-ilvane-vell.md:5: \"read\"", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.AreEqual("fwy", RecordCheck.Lisped("fly"));
        Assert.IsNull(RecordCheck.Lisped("swim"));
    }

    /// <summary>A speaker's word for themselves in a sample to someone else ("Pim-Pim sees a fish, Mam!") is no finding.</summary>
    [TestMethod]
    public void ASpeakersWordForThemselvesInASampleIsNoFinding()
    {
        string root = Path.Combine(_folder, "adventures", RecordFixtures.Campaign);
        string record = Path.Combine(root, "records", "pim-kettering.json");
        const string name = "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Pim\", \"source\": \"setup\" }";
        Assert.IsTrue(File.ReadAllText(record).Contains(name, StringComparison.Ordinal));
        File.WriteAllText(record, File.ReadAllText(record).Replace(name, name + ",\n    { \"kind\": \"usage\", \"from\": \"Pim Kettering\", \"word\": \"Pim-Pim\", \"source\": \"s1.1\" }", StringComparison.Ordinal));
        string sheet = Path.Combine(root, "character-sheets", "npc-pim-kettering.md");
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace("\"Nan, look at the fish!\" (to Nettlebone)", "\"Pim-Pim sees a fish, Mam!\" (to Hessa Kettering)", StringComparison.Ordinal));
        var findings = RecordCheck.Records(_folder, RecordFixtures.Campaign);
        Assert.IsFalse(findings.Any(f => f.Contains("Pim-Pim", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("invalid", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>
    /// A sample that calls its listener by the speaker's word for them may speak of someone else (#371, plan 069: Hala's
    /// "Unca Shawe! … Nytha say no high." to Shale): "Mam, Cap says look at the fish!" to Hessa is no finding.
    /// </summary>
    [TestMethod]
    public void ASampleAboutSomeoneElseThatNamesItsListenerIsNoFinding()
    {
        var findings = WithPimsSample("\"Mam, Cap says look at the fish!\" (to Hessa Kettering)");
        Assert.IsFalse(findings.Any(f => f.StartsWith("sample-breaks-rows", StringComparison.Ordinal) && f.Contains("\"Cap\"", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("invalid", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>
    /// A sample with no word for its listener that calls them by the speaker's word for someone else is a finding, and the
    /// finding names the speaker as the speaker (plan 069): "Cap, look at the fish!" to Hessa.
    /// </summary>
    [TestMethod]
    public void ASampleThatCallsItsListenerBySomeoneElsesWordIsAFinding()
    {
        var findings = WithPimsSample("\"Cap, look at the fish!\" (to Hessa Kettering)");
        CollectionAssert.Contains(findings, "sample-breaks-rows: character-sheets/npc-pim-kettering.md:5: in Pim Kettering's words, \"Cap\" means Ilvane Vell, not Hessa Kettering, whom the line is to", string.Join("\n", findings));
    }

    /// <summary>A name row the speaker is not barred from calls the listener too (plan 069): "Hessa, Cap says look!" to Hessa.</summary>
    [TestMethod]
    public void ANameTheSpeakerMayUseClearsASample()
    {
        var findings = WithPimsSample("\"Hessa, Cap says look!\" (to Hessa Kettering)");
        Assert.IsFalse(findings.Any(f => f.StartsWith("sample-breaks-rows", StringComparison.Ordinal) && f.Contains("\"Cap\"", StringComparison.Ordinal)), string.Join("\n", findings));
        Assert.IsFalse(findings.Any(f => f.StartsWith("invalid", StringComparison.Ordinal)), string.Join("\n", findings));
    }

    /// <summary>A name row whose <c>never</c> lists the speaker does not call the listener: the line is still checked.</summary>
    [TestMethod]
    public void ANameTheSpeakerNeverSaysDoesNotClearASample()
    {
        string record = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "records", "hessa-kettering.json");
        const string name = "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Hessa\", \"source\": \"setup\" }";
        Assert.IsTrue(File.ReadAllText(record).Contains(name, StringComparison.Ordinal));
        File.WriteAllText(record, File.ReadAllText(record).Replace(name, "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Hessa\", \"never\": [\"Pim Kettering\"], \"source\": \"setup\" }", StringComparison.Ordinal));
        var findings = WithPimsSample("\"Hessa, Cap says look!\" (to Hessa Kettering)");
        CollectionAssert.Contains(findings, "sample-breaks-rows: character-sheets/npc-pim-kettering.md:5: in Pim Kettering's words, \"Cap\" means Ilvane Vell, not Hessa Kettering, whom the line is to", string.Join("\n", findings));
    }

    /// <summary>
    /// A word that is the listener's name and the speaker's word for someone else is the slip, not the call (the code
    /// review of PR 375): with a name row "Cap" for Hessa, "Cap, look at the fish!" to Hessa is still a finding.
    /// </summary>
    [TestMethod]
    public void TheSpeakersWordForSomeoneElseDoesNotClearASampleAsTheListenersName()
    {
        string record = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "records", "hessa-kettering.json");
        const string name = "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Hessa\", \"source\": \"setup\" }";
        Assert.IsTrue(File.ReadAllText(record).Contains(name, StringComparison.Ordinal));
        File.WriteAllText(record, File.ReadAllText(record).Replace(name, name + ",\n    { \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Cap\", \"source\": \"setup\" }", StringComparison.Ordinal));
        var findings = WithPimsSample("\"Cap, look at the fish!\" (to Hessa Kettering)");
        CollectionAssert.Contains(findings, "sample-breaks-rows: character-sheets/npc-pim-kettering.md:5: in Pim Kettering's words, \"Cap\" means Ilvane Vell, not Hessa Kettering, whom the line is to", string.Join("\n", findings));
    }

    /// <summary>The findings of the fixture's check with Pim's sample line replaced.</summary>
    /// <param name="sample">The new sample, with its <c>(to X)</c>.</param>
    List<string> WithPimsSample(string sample)
    {
        string sheet = Path.Combine(_folder, "adventures", RecordFixtures.Campaign, "character-sheets", "npc-pim-kettering.md");
        const string old = "\"Nan, look at the fish!\" (to Nettlebone)";
        Assert.IsTrue(File.ReadAllText(sheet).Contains(old, StringComparison.Ordinal));
        File.WriteAllText(sheet, File.ReadAllText(sheet).Replace(old, sample, StringComparison.Ordinal));
        return RecordCheck.Records(_folder, RecordFixtures.Campaign);
    }

    /// <summary>Canon's bracket keeps notes after a semicolon: they are never names, and their scene is the rows' source.</summary>
    [TestMethod]
    public void ACanonBracketsNoteIsNoNameAndGivesItsScene()
    {
        var (names, source) = RecordDraft.SplitBracket("Old Wren, \"the Tallow\"; nineteen at the fair, sheet audit 2026-11-11, s7.3");
        CollectionAssert.AreEqual(new[] { "Old Wren", "the Tallow" }, names);
        Assert.AreEqual("s7.3", source);
        Assert.IsNull(RecordDraft.SplitBracket("Wren, Old Wren").Source);
        var rows = RecordDraft.FromCanon(Path.Combine(_folder, "adventures", RecordFixtures.Campaign));
        CollectionAssert.AreEqual(new[] { "Nan", "Nan Nettle" }, rows.Where(r => r.To == "Nettlebone").Select(r => r.Row.Word).ToArray());
        Assert.IsTrue(rows.Where(r => r.To == "Nettlebone").All(r => r.Row.Source == "s4.2"));
    }
}
