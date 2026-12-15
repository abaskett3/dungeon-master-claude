using Dmc.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// A sheet's archive and the minor table held in <c>records/</c> (spec 036 T041, T042, the player's rulings of
/// 2026-11-28): read apart from the person records, checked, printed as the Markdown files they replace, and found by
/// recall, the sequel digest and the closing sample.
/// </summary>
[TestClass]
public sealed class RecordArchivesTests
{
    /// <summary>The DMC folder copy for one test.</summary>
    string _folder = "";

    /// <summary>The fixture campaign's folder.</summary>
    string Root => Path.Combine(_folder, "adventures", RecordFixtures.Campaign);

    /// <summary>Benno's archive: two lines moved from two sections.</summary>
    const string BennoArchive = """
        {
          "person": "Benno Kettering",
          "archive": "pc-benno-kettering-history.md",
          "lists": [
            { "list": "History", "text": "s2.1: rowed the eel-boat through the fog alone.", "source": "s2.1" },
            { "list": "What they know", "text": "The old weir has a gap at its north end.", "source": "s3.2" }
          ]
        }
        """;

    /// <summary>The minor table: two people.</summary>
    const string Minor = """
        {
          "notes": [ "Carried over from the river towns." ],
          "minor": [
            { "name": "Old Tob", "role": "ferryman", "where": "the south landing", "trait": "hums sea songs", "attitude": "wary", "met": "s1.1", "source": "s1.1" },
            { "name": "Wenna Reed", "role": "basket-maker", "where": "the market", "trait": "a laugh like a goose", "attitude": "friendly", "met": "s2.3", "source": "s2.3" }
          ]
        }
        """;

    /// <summary>A fresh copy of the fixture with Hessa's and Benno's sheets in records, Benno's archive and the minor table.</summary>
    [TestInitialize]
    public void Start()
    {
        _folder = RecordFixtures.NewFolder(present: "Pim Kettering, Hessa Kettering");
        SheetFixtures.Put(_folder, "hessa-kettering.json", SheetFixtures.Hessa);
        SheetFixtures.Put(_folder, "benno-kettering.json", SheetFixtures.Benno);
        SheetFixtures.Put(_folder, "benno-kettering-history.json", BennoArchive);
        SheetFixtures.Put(_folder, RecordArchives.MinorFile, Minor);
    }

    /// <summary>Deletes the copy.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>The check's findings for the fixture campaign.</summary>
    List<string> Findings() => RecordCheck.Records(_folder, RecordFixtures.Campaign).Where(f => f.StartsWith("invalid: ", StringComparison.Ordinal)).ToList();

    [TestMethod]
    public void TheyAreReadApartFromThePersonRecordsAndPass()
    {
        var loaded = RecordFiles.Read(Root);
        Assert.IsFalse(loaded.Records.Any(r => RecordArchives.IsOther(r.FileName)), "an archive or the table is not a person record");
        Assert.HasCount(1, loaded.Archives);
        Assert.HasCount(2, loaded.Minor!.Rows);
        Assert.HasCount(0, loaded.Errors);
        CollectionAssert.AreEqual(Array.Empty<string>(), Findings());
    }

    [TestMethod]
    public void TheArchivePrintsAsItsMarkdownFile()
    {
        var archive = RecordFiles.Read(Root).Archives.Single();
        CollectionAssert.AreEqual(new[]
        {
            "# Benno Kettering: older history",
            "",
            "Older entries of `pc-benno-kettering.md`, moved at full saves to keep the sheet within budget. Resume does not read this file; search it when a past detail comes up.",
            "",
            "## History",
            "",
            "- s2.1: rowed the eel-boat through the fog alone. (s2.1)",
            "",
            "## What they know",
            "",
            "- The old weir has a gap at its north end. (s3.2)",
        }, RecordArchives.Print(archive, sources: true));
    }

    [TestMethod]
    public void TheMinorTablePrintsInTheTemplatesColumns()
    {
        var lines = RecordArchives.Print(RecordFiles.Read(Root).Minor!, sources: false);
        Assert.AreEqual("# Minor NPCs", lines[0]);
        CollectionAssert.Contains(lines, "Carried over from the river towns.");
        CollectionAssert.Contains(lines, "| Name | Role | Where | Distinguishing trait or voice | Attitude to the PC | First met |");
        CollectionAssert.Contains(lines, "| Old Tob | ferryman | the south landing | hums sea songs | wary | s1.1 |");
    }

    /// <summary>
    /// An entry's pronouns (plan 384) add a Pronouns column after the name, once any entry has them; the prompt hook's
    /// line gives them in brackets after the name.
    /// </summary>
    [TestMethod]
    public void PronounsPrintAfterTheName()
    {
        SheetFixtures.Put(_folder, RecordArchives.MinorFile, Minor.Replace("\"name\": \"Old Tob\",", "\"name\": \"Old Tob\", \"pronouns\": \"he/him\","));
        var lines = RecordArchives.Print(RecordFiles.Read(Root).Minor!, sources: false);
        CollectionAssert.Contains(lines, "| Name | Pronouns | Role | Where | Distinguishing trait or voice | Attitude to the PC | First met |");
        CollectionAssert.Contains(lines, "| Old Tob | he/him | ferryman | the south landing | hums sea songs | wary | s1.1 |");
        var hook = global::Dmc.Retrieval.SheetReminder.MinorRows(Root);
        StringAssert.StartsWith(hook.Single(r => r.Name == "Old Tob").Line, "- **Old Tob** (he/him): ferryman");
    }

    [TestMethod]
    public void TheirBreaksAreRefused()
    {
        SheetFixtures.Put(_folder, "benno-kettering-history.json", BennoArchive.Replace("pc-benno-kettering-history.md", "benno.md").Replace("\"source\": \"s3.2\"", "\"source\": \"\""));
        SheetFixtures.Put(_folder, RecordArchives.MinorFile, Minor.Replace("Wenna Reed", "Old Tob").Replace("\"met\": \"s1.1\"", "\"met\": \"on the 3rd of Mirtul\""));
        CollectionAssert.AreEqual(new[]
        {
            "invalid: records/benno-kettering-history.json: archive \"benno.md\" must be the archive's file name, npc-<name>-history.md or pc-<name>-history.md",
            "invalid: records/benno-kettering-history.json list 2 (\"What they know\"): no source (a scene such as s4.2, player: \"…\", setup, or inference)",
            "invalid: records/minor-npcs.json entry 1 (\"Old Tob\"): \"the 3rd of Mirtul\" has no year: write the full in-world date with its year (<year> DR)",
            "invalid: records/minor-npcs.json entry 2 (\"Old Tob\"): Old Tob has entry 1 already: change that one, or put this one back",
        }, Findings());
    }

    [TestMethod]
    public void AMinorEntryForAPersonWhoseRecordHoldsTheirSheetIsRefused()
    {
        SheetFixtures.Put(_folder, RecordArchives.MinorFile, Minor.Replace("Wenna Reed", "Hessa Kettering"));
        CollectionAssert.AreEqual(new[] { "invalid: records/minor-npcs.json entry 2 (\"Hessa Kettering\"): Hessa Kettering's record holds their sheet: move what this entry says into it and remove the entry" },
            Findings());
    }

    [TestMethod]
    public void RecallFindsAnArchivedLineAndAMinorPerson()
    {
        var weir = Dmc.Retrieval.Recall.Run(_folder, RecordFixtures.Campaign, "old weir gap north end");
        Assert.IsTrue(weir.Any(h => h.Contains("character-sheets/pc-benno-kettering-history.md:", StringComparison.Ordinal)), string.Join("\n", weir));
        var tob = Dmc.Retrieval.Recall.Run(_folder, RecordFixtures.Campaign, "Old Tob ferryman");
        Assert.IsTrue(tob.Any(h => h.Contains("character-sheets/minor-npcs.md:", StringComparison.Ordinal)), string.Join("\n", tob));
    }

    [TestMethod]
    public void TheSequelDigestAndTheClosingSampleReadThem()
    {
        var files = Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(
            p => Path.GetRelativePath(Root, p).Replace('\\', '/'), File.ReadAllBytes);
        var units = Dmc.Campaign.SequelDigest.Units(files);
        CollectionAssert.Contains(units.Where(u => u.Path == "records/benno-kettering-history.json").Select(u => u.Text).ToList(), "The old weir has a gap at its north end.");
        CollectionAssert.Contains(units.Where(u => u.Path == "records/minor-npcs.json").Select(u => u.Text).ToList(), "| Old Tob | ferryman | the south landing | hums sea songs | wary | s1.1 |");
        var people = Dmc.Campaign.SampleDraw.PeopleOf(files, []);
        Assert.IsTrue(people.Any(p => p.Text == "Wenna Reed" && p.Where == "records/minor-npcs.json"), string.Join(", ", people.Select(p => p.Text)));
    }

    [TestMethod]
    public void ShowPrintsAnArchiveAndTheMinorTable()
    {
        var history = DmcRunner.InProcess(["records", "show", RecordFixtures.Campaign, "Benno", "--history", "--folder", _folder]);
        Assert.AreEqual(0, history.ExitCode, history.ToString());
        StringAssert.StartsWith(history.Stdout, "# Benno Kettering: older history");
        var minor = DmcRunner.InProcess(["records", "show", RecordFixtures.Campaign, "--minor", "--folder", _folder]);
        Assert.AreEqual(0, minor.ExitCode, minor.ToString());
        StringAssert.Contains(minor.Stdout, "| Old Tob | ferryman | the south landing | hums sea songs | wary | s1.1 | s1.1 |");
        Assert.AreEqual(1, DmcRunner.InProcess(["records", "show", RecordFixtures.Campaign, "Hessa", "--history", "--folder", _folder]).ExitCode, "Hessa has no archive");
    }

    [TestMethod]
    public void LookupFindsAnArchivesSectionAndTheMinorTable()
    {
        var lines = Dmc.Retrieval.Lookup.Run(_folder, RecordFixtures.Campaign, "What they know");
        Assert.IsTrue(lines.Any(l => l.Contains("pc-benno-kettering-history.md", StringComparison.Ordinal)), string.Join("\n", lines));
        var minor = Dmc.Retrieval.Lookup.Run(_folder, RecordFixtures.Campaign, "Minor NPCs");
        Assert.IsTrue(minor.Any(l => l.Contains("Old Tob", StringComparison.Ordinal)), string.Join("\n", minor));
    }

    [TestMethod]
    public void TheHookRefusesABrokenArchive()
    {
        SheetFixtures.Put(_folder, "benno-kettering-history.json", BennoArchive.Replace("\"list\": \"History\", ", ""));
        string path = Path.Combine(Root, "records", "benno-kettering-history.json");
        var result = DmcRunner.InProcess(["records", "edited"], RecordFixtures.Edited(_folder, "Write", path, null, File.ReadAllText(path)));
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        StringAssert.Contains(result.Stderr, "records/benno-kettering-history.json list 1: no list");
    }
}
