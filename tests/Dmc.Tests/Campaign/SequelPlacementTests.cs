using System.Text;
using Dmc.Campaign;
using Dmc.Tests.Support;
using static Dmc.Tests.Campaign.CampaignFixtures;

namespace Dmc.Tests.Campaign;

/// <summary>
/// <c>dmc campaign sequel NAME --place FILE</c> (plan 357, issue #198): the lines a placement file names are copied word for
/// word from the closing backup under their subjects, a <c>text</c> line is written as given, secrets carry their outcome,
/// a rerun changes nothing, whole sections move to keep each file under the cap, and a bad line refuses the whole file. Run
/// in this process against a temporary DMC folder with the sequel fixture of spec 011; the output's shapes are checked
/// against the binary in <c>SequelCommandContract</c>.
/// </summary>
[TestClass]
public sealed class SequelPlacementTests
{
    /// <summary>Runs <c>dmc campaign sequel ember-gate</c> with a form.</summary>
    /// <param name="args">The form and its options.</param>
    static ProcessResult Sequel(params string[] args) => MigrationRoot.Run(["sequel", SequelName, .. args]);

    /// <summary>Sets up the fixture's sequel with its digest started and nothing placed.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="beforeClose">Changes the closed campaign's folder before it is closed, or null.</param>
    static void Started(MigrationRoot root, Action<string>? beforeClose = null)
    {
        WriteSequel(root, beforeClose: beforeClose);
        var start = Sequel("--start");
        Assert.AreEqual(0, start.ExitCode, start.ToString());
    }

    /// <summary>Writes <c>import/part-2.tsv</c> in the sequel and runs <c>--place</c> on it.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="lines">The placement file's lines.</param>
    static ProcessResult Place(MigrationRoot root, params string[] lines)
    {
        string file = Path.Combine(root.Campaign(SequelName), "import", "part-2.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, string.Join("\n", lines) + "\n");
        return Sequel("--place", "import/part-2.tsv");
    }

    /// <summary>A file of the digest's folder, as text.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="file">The file's name.</param>
    static string Digest(MigrationRoot root, string file) => File.ReadAllText(Path.Combine(DigestFolder(root), file));

    /// <summary>Writes a file of the digest's folder.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="file">The file's name.</param>
    /// <param name="text">What it holds.</param>
    static void WriteDigest(MigrationRoot root, string file, string text) =>
        File.WriteAllBytes(Path.Combine(DigestFolder(root), file), new UTF8Encoding(false).GetBytes(text));

    /// <summary>A line is copied word for word under its subject, in a new file of its kind that opens with its title.</summary>
    [TestMethod]
    public void ALineIsCopiedUnderItsSubjectInANewFile()
    {
        using var root = new MigrationRoot();
        Started(root);
        var result = Place(root, "story/canon.md:7\tworld\tRulings");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            $"placed digests/{ClosedName}/: 1 lines (1 copied, 0 written, 0 already there)",
            "new: world.md: Rulings",
        }, result.StdoutLines);
        Assert.AreEqual($"# World of {ClosedName}\n\n## Rulings\n\n- Grappling a creature on the ice gives the grappler disadvantage on the check. (s1.3)\n",
            Digest(root, "world.md"));
    }

    /// <summary>A range's heading is written <c>### </c> with its lines, so <c>--check</c> never counts it as a subject.</summary>
    [TestMethod]
    public void ARangesHeadingsAreWrittenBelowTheSubjectsLevel()
    {
        using var root = new MigrationRoot();
        Started(root);
        var result = Place(root, "character-sheets/npc-brannoc.md:8-14\tpeople\tBrannoc Ashby");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.StdoutLines[0], $"placed digests/{ClosedName}/: 5 lines (5 copied,");
        Assert.AreEqual($"# People of {ClosedName}\n\n## Brannoc Ashby\n\n### Playing them\n" +
            "- **Appearance**: bald, soot in his beard, forearms like hams\n" +
            "- **Voice** (speech pattern, mannerism, a sample line): slow, taps the anvil before he answers; \"Iron listens. People don't.\"\n" +
            "- **Names they use**: calls the tarn \"the Grey\", and Sela \"girl\"\n" +
            "- **Personality**: gruff, fair, proud of his work\n",
            Digest(root, "people.md"));
        var check = Sequel("--check");
        Assert.DoesNotContain("heading twice", check.Stdout, "a range's heading is no subject");
    }

    /// <summary>A record's line is copied as its fact or entry, worded as the record's print words it; a row is no line to copy.</summary>
    [TestMethod]
    public void ARecordsFactIsCopiedAsItsPrintWordsIt()
    {
        using var root = new MigrationRoot();
        string record = Path.Combine(TestEnv.Root, "tests", "Dmc.Tests", "Fixtures", "migrations", "013", "after", "records", "wren.json");
        Started(root, campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "records"));
            File.Copy(record, Path.Combine(campaign, "records", "wren.json"));
        });
        var result = Place(root, "records/wren.json:11-13\tpeople\tWren");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.Contains(Digest(root, "people.md"), "## Wren\n\n- **Species and background**: halfling, urchin\n- **Class and level**: rogue 5\n- **Max HP**: 31\n");
        var bad = Place(root, "records/wren.json:5\tpeople\tWren");
        Assert.AreEqual(1, bad.ExitCode, bad.ToString());
        Assert.AreEqual("refused: line 1: records/wren.json:5: no line to copy there", bad.StdoutLines.Single(), "a row is no unit");
    }

    /// <summary>A <c>text</c> line is written as given, and a secret ends with <c> Outcome: </c> and still counts as copied.</summary>
    [TestMethod]
    public void ATextLineAndASecretsOutcomeAreWritten()
    {
        using var root = new MigrationRoot();
        Started(root);
        var result = Place(root,
            "text\tpeople\tMarta Greel\tMarta keeps a lantern lit for her sister every night. (s2.4)",
            "story/dm-notes.md:25\tsecrets\tMarta Greel\tnever revealed",
            "text\tsecrets\tSela Frostborn\tShe lies.\tnever revealed");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.StdoutLines[0], $"placed digests/{ClosedName}/: 3 lines (1 copied, 2 written, 0 already there)");
        StringAssert.Contains(Digest(root, "people.md"), "## Marta Greel\n\n- Marta keeps a lantern lit for her sister every night. (s2.4)\n");
        Assert.AreEqual($"# Secrets of {ClosedName}\n\n## Marta Greel\n\n" +
            "- Marta the ferrywoman is the Ember Witch's sister, and she knows who killed her. Outcome: never revealed\n\n" +
            "## Sela Frostborn\n\n- She lies. Outcome: never revealed\n",
            Digest(root, "secrets.md"));
        var list = Sequel("--list");
        Assert.DoesNotContain("Marta the ferrywoman", list.Stdout, "a secret with its outcome is copied");
    }

    /// <summary>A subject's heading is found ignoring case, and keeps the spelling it was first written with.</summary>
    [TestMethod]
    public void AHeadingIsFoundIgnoringCaseAndKeepsItsFirstSpelling()
    {
        using var root = new MigrationRoot();
        Started(root);
        Assert.AreEqual(0, Place(root, "story/canon.md:11\tpeople\tBrannoc Ashby").ExitCode);
        var result = Place(root, "story/canon.md:33\tpeople\tbrannoc ashby");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { $"placed digests/{ClosedName}/: 1 lines (1 copied, 0 written, 0 already there)" }, result.StdoutLines, "no new subject");
        Assert.AreEqual($"# People of {ClosedName}\n\n## Brannoc Ashby\n\n- Brannoc Ashby is the smith of Tarnhold and Sela's old teacher. (s1.1)\n" +
            "- Rook owes Brannoc 40 gp for the silvered spear. (s1.1)\n", Digest(root, "people.md"));
    }

    /// <summary>A fact two subjects share goes under both: the skip looks only at the subject's own section.</summary>
    [TestMethod]
    public void AFactTwoSubjectsShareGoesUnderBoth()
    {
        using var root = new MigrationRoot();
        Started(root);
        var result = Place(root, "story/canon.md:11\tpeople\tBrannoc Ashby", "story/canon.md:11\tpeople\tSela Frostborn");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.StdoutLines[0], $"placed digests/{ClosedName}/: 2 lines (2 copied, 0 written, 0 already there)");
        string people = Digest(root, "people.md");
        Assert.AreEqual(2, people.Split("- Brannoc Ashby is the smith").Length - 1, people);
    }

    /// <summary>A hand-written file keeps what is above its first heading, CRLF and all, and a heading inside a comment is no subject.</summary>
    [TestMethod]
    public void AHandWrittenFileKeepsItsTopAndAHeadingInACommentIsNoSubject()
    {
        using var root = new MigrationRoot();
        Started(root);
        WriteDigest(root, "people.md", $"# People of {ClosedName}\r\n\r\nWritten by hand.\r\n<!--\r\n## Rook\r\n-->\r\n\r\n## Sela Frostborn\r\n\r\n- two\r\n<!-- the end -->");
        var result = Place(root, "story/canon.md:33\tpeople\tRook");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("new: people.md: Rook", result.StdoutLines[1]);
        Assert.AreEqual($"# People of {ClosedName}\n\nWritten by hand.\n<!--\n## Rook\n-->\n\n## Sela Frostborn\n\n- two\n<!-- the end -->\n\n" +
            "## Rook\n\n- Rook owes Brannoc 40 gp for the silvered spear. (s1.1)\n", Digest(root, "people.md"));
    }

    /// <summary>A new subject goes in the kind's last file by number, not by name; a known subject's line goes at the end of its section.</summary>
    [TestMethod]
    public void ANewSubjectGoesInTheKindsLastFileByNumber()
    {
        using var root = new MigrationRoot();
        Started(root);
        WriteDigest(root, "people.md", $"# People of {ClosedName}\n\n## Rook\n\n- one\n");
        WriteDigest(root, "people-2.md", $"# People of {ClosedName}\n\n## Sela Frostborn\n\n- two\n");
        WriteDigest(root, "people-10.md", $"# People of {ClosedName}\n\n## Brannoc Ashby\n\n- ten\n");
        var result = Place(root, "story/canon.md:12\tpeople\tMarta Greel", "story/canon.md:33\tpeople\tRook");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("new: people-10.md: Marta Greel", result.StdoutLines[1]);
        StringAssert.EndsWith(Digest(root, "people-10.md"), "## Marta Greel\n\n- Marta Greel runs the ferry across Grey Tarn. (s1.2)\n");
        Assert.AreEqual($"# People of {ClosedName}\n\n## Rook\n\n- one\n- Rook owes Brannoc 40 gp for the silvered spear. (s1.1)\n", Digest(root, "people.md"),
            "a known subject's line goes at the end of its section, where it is");
        Assert.AreEqual($"# People of {ClosedName}\n\n## Sela Frostborn\n\n- two\n", Digest(root, "people-2.md"), "an untouched file is left as it was");
    }

    /// <summary>A section of so many lines of about 100 characters, its heading first.</summary>
    /// <param name="heading">The heading.</param>
    /// <param name="lines">How many lines.</param>
    static string Filler(string heading, int lines) =>
        $"## {heading}\n\n" + string.Concat(Enumerable.Range(0, lines).Select(i => $"- {heading} filler line {i}: {new string('x', 80)}\n"));

    /// <summary>A section that a line takes past the Read cap mark moves, whole, to a new file, and <c>--check</c> passes its size and headings.</summary>
    [TestMethod]
    public void ASectionThatWouldPassTheCapMovesWhole()
    {
        using var root = new MigrationRoot();
        Started(root);
        // About 17.9k tokens of Read cost: under the 18,000 mark, with no room for one more long line.
        WriteDigest(root, "people.md", $"# People of {ClosedName}\n\n" + Filler("Rook", 423) + "\n## Brannoc Ashby\n\n- one\n");
        long before = Dmc.Size.Measurement.ReadCost(Digest(root, "people.md").Length, 1);
        Assert.IsTrue(before is > 17_800 and <= 18_000, before.ToString());
        var result = Place(root, "character-sheets/npc-brannoc.md:11-17\tpeople\tBrannoc Ashby");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("moved: people.md to people-2.md: Brannoc Ashby", result.StdoutLines[1]);
        Assert.DoesNotContain("Brannoc", Digest(root, "people.md"));
        StringAssert.StartsWith(Digest(root, "people-2.md"), $"# People of {ClosedName}\n\n## Brannoc Ashby\n\n- one\n- **Appearance**:");
        var check = Sequel("--check");
        Assert.DoesNotContain("too large", check.Stdout, check.Stdout);
        Assert.DoesNotContain("heading twice", check.Stdout, check.Stdout);
    }

    /// <summary>A subject over the cap alone keeps a file to itself, a later new subject goes to the next file, and <c>--check</c> names it <c>too large:</c>.</summary>
    [TestMethod]
    public void ASubjectOverTheCapAloneGetsItsOwnFileAndCheckNamesIt()
    {
        using var root = new MigrationRoot();
        Started(root);
        WriteDigest(root, "people.md", $"# People of {ClosedName}\n\n## Brannoc Ashby\n\n- one\n");
        var lines = Enumerable.Range(0, 500).Select(i => $"text\tpeople\tRook\tRook walked the tarn road again, time {i}: {new string('y', 80)}").ToList();
        lines.Add("story/canon.md:12\tpeople\tMarta Greel");
        var result = Place(root, [.. lines]);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"# People of {ClosedName}\n\n## Brannoc Ashby\n\n- one\n", Digest(root, "people.md"), "the oversize subject left the shared file");
        StringAssert.StartsWith(Digest(root, "people-2.md"), $"# People of {ClosedName}\n\n## Rook\n");
        Assert.DoesNotContain("## Marta Greel", Digest(root, "people-2.md"), "the oversize subject keeps its file to itself");
        StringAssert.Contains(Digest(root, "people-3.md"), "## Marta Greel");
        var check = Sequel("--check");
        StringAssert.Contains(check.Stdout, $"too large: digests/{ClosedName}/people-2.md");
    }

    /// <summary>Placing the same file again skips every line and changes no file.</summary>
    [TestMethod]
    public void ARerunChangesNothing()
    {
        using var root = new MigrationRoot();
        Started(root);
        string[] lines = ["story/canon.md:9-13\tpeople\tBrannoc Ashby", "story/dm-notes.md:26\tsecrets\tThe Ember Key\trevealed s2", "text\tsecrets\tSela\tShe lies.\tabandoned"];
        Assert.AreEqual(0, Place(root, lines).ExitCode);
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        var again = Place(root, lines);
        Assert.AreEqual(0, again.ExitCode, again.ToString());
        CollectionAssert.AreEqual(new[] { $"placed digests/{ClosedName}/: 5 lines (0 copied, 0 written, 5 already there)" }, again.StdoutLines);
        CollectionAssert.AreEqual(before, DmcFolders.SnapshotAll(root.Folder));
    }

    /// <summary>Every bad line is refused with its reason, all in one run, and nothing is written.</summary>
    [TestMethod]
    public void EachBadLineIsRefusedAndNothingIsWritten()
    {
        using var root = new MigrationRoot();
        Started(root);
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        var result = Place(root,
            "story/canon.md:7\tworld\tRulings",
            "story/canon.md:7\tworld",
            "story/canon.md\tworld\tRulings",
            "story/sessions/session-001.md:3\tworld\tRulings",
            "story/canon.md:400\tworld\tRulings",
            "story/canon.md:9-7\tworld\tRulings",
            "story/canon.md:2\tworld\tRulings",
            "story/canon.md:5\tworld\tRulings",
            "story/canon.md:7\tlore\tRulings",
            "story/canon.md:7\tworld\t ",
            "story/canon.md:7\tworld\t## Rulings",
            "story/dm-notes.md:25\tsecrets\tMarta Greel",
            "story/canon.md:7\tworld\tRulings\trevealed s1",
            "character-sheets/pc-sela.md:3\tsecrets\tSela Frostborn\tnever revealed",
            "text\tpeople\tRook",
            "text\tpeople\tRook\tA line.\textra",
            "story/canon.md:7\tworld\tRulings\textra\tmore");
        Assert.AreEqual(1, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            "refused: line 2: give an address or text, a kind and a heading, separated by tabs",
            "refused: line 3: not an address: story/canon.md (give path:N, path:N-M or text)",
            $"refused: line 4: story/sessions/session-001.md is not an accounted file of {ClosedName}",
            "refused: line 5: story/canon.md:400: past the end of story/canon.md (39 lines)",
            "refused: line 6: story/canon.md:9-7: the range runs backwards",
            "refused: line 7: story/canon.md:2: no line to copy there",
            "refused: line 8: story/canon.md:5 is a heading: copy it in a range with its lines, or account it",
            "refused: line 9: lore is not a kind (give people, places, factions, items, world, secrets, here, met, knows)",
            "refused: line 10: no heading",
            "refused: line 11: give the heading without its #",
            "refused: line 12: a secret needs its outcome in the last column (revealed sN, never revealed, abandoned)",
            "refused: line 13: only a secret takes an outcome",
            "refused: line 14: character-sheets/pc-sela.md:3: a secret under 20 characters is not found once its outcome follows (\"**Companion**\"): place it as text and account it merged",
            "refused: line 15: no text to write",
            "refused: line 16: only a secret takes an outcome",
            "refused: line 17: too many columns",
        }, result.StdoutLines);
        Assert.AreEqual("dmc campaign: place refused: 16 lines", result.Stderr.TrimEnd());
        string[] after = DmcFolders.SnapshotAll(root.Folder).Where(f => !f.StartsWith($"adventures/{SequelName}/import/", StringComparison.Ordinal)).ToArray();
        CollectionAssert.AreEqual(before, after, "a refused file writes nothing");
    }

    /// <summary>
    /// A range's heading that its section already holds is written again when lines under it are new, so they never land
    /// under the sub-heading that happens to come last (the code review's finding); when its lines are held too, it is skipped.
    /// </summary>
    [TestMethod]
    public void ARangesHeadingIsSkippedOnlyWithItsLines()
    {
        using var root = new MigrationRoot();
        Started(root);
        var result = Place(root, "story/canon.md:9-11\tpeople\tTarnhold folk", "story/canon.md:31-33\tpeople\tTarnhold folk",
            "character-sheets/npc-brannoc.md:9-11\tpeople\tTarnhold folk");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.EndsWith(Digest(root, "people.md"), "### Prices, debts and promises\n- Rook owes Brannoc 40 gp for the silvered spear. (s1.1)\n" +
            "### Playing them\n- **Appearance**: bald, soot in his beard, forearms like hams\n");
        WriteDigest(root, "people.md", Digest(root, "people.md") + "### Elsewhere\n- a later line\n");
        var again = Place(root, "story/canon.md:9-12\tpeople\tTarnhold folk", "story/canon.md:14-17\tpeople\tTarnhold folk");
        Assert.AreEqual(0, again.ExitCode, again.ToString());
        StringAssert.StartsWith(again.StdoutLines[0], $"placed digests/{ClosedName}/: 6 lines (5 copied, 0 written, 1 already there)");
        StringAssert.EndsWith(Digest(root, "people.md"), "### Elsewhere\n- a later line\n### People\n- Marta Greel runs the ferry across Grey Tarn. (s1.2)\n### Places\n" +
            "- Tarnhold is a walled village on the north shore of Grey Tarn. (s1.1)\n- The Ember Wood lies a day's walk south of the tarn. (s2.1)\n");
    }

    /// <summary>Empty columns at the end of a line, as a spreadsheet's trailing tab leaves, are ignored; line 0 is refused for what it is.</summary>
    [TestMethod]
    public void TrailingEmptyColumnsAreIgnoredAndLinesStartAtOne()
    {
        using var root = new MigrationRoot();
        Started(root);
        var bad = Place(root, "story/canon.md:7\tworld\tRulings\t\t", "story/canon.md:0-3\tworld\tRulings");
        Assert.AreEqual(1, bad.ExitCode, bad.ToString());
        CollectionAssert.AreEqual(new[] { "refused: line 2: story/canon.md:0-3: lines start at 1" }, bad.StdoutLines);
        var good = Place(root, "story/canon.md:7\tworld\tRulings\t");
        Assert.AreEqual(0, good.ExitCode, good.ToString());
    }

    /// <summary><c>--place</c> refuses a digest that was never started and a placement file that is missing.</summary>
    [TestMethod]
    public void AMissingFileOrIndexIsRefused()
    {
        using var root = new MigrationRoot();
        WriteSequel(root);
        var noIndex = Place(root, "story/canon.md:7\tworld\tRulings");
        Assert.AreEqual(1, noIndex.ExitCode, noIndex.ToString());
        Assert.AreEqual($"dmc campaign: digests/{ClosedName}/index.md is missing (dmc campaign sequel {SequelName} --start writes it)", noIndex.Stderr.TrimEnd());
        Assert.AreEqual(0, Sequel("--start").ExitCode);
        var noFile = Sequel("--place", "import/part-9.tsv");
        Assert.AreEqual(1, noFile.ExitCode, noFile.ToString());
        Assert.AreEqual($"dmc campaign: no placement file import/part-9.tsv in adventures/{SequelName}/", noFile.Stderr.TrimEnd());
    }

    /// <summary>
    /// Placing every accounted source whole, a source a subject, with the fixture's accounting, gives a digest that passes
    /// <c>--check</c>: every line copied word for word, each file under the cap, no heading twice.
    /// </summary>
    [TestMethod]
    public void ADigestPlacedWholePassesTheCheck()
    {
        using var root = new MigrationRoot();
        Started(root);
        File.Copy(Path.Combine(SequelFixture, "digest", "accounting.tsv"), Path.Combine(DigestFolder(root), "accounting.tsv"));
        var files = SequelDigest.Open(root.Folder, SequelName).Files;
        var lines = SequelDigest.Units(files).Select(u => u.Path).Distinct()
            .Select(p => $"{p}:1-{SequelDigest.Text(files[p]).TrimEnd('\n').Split('\n').Length}\tworld\t{p}").ToArray();
        var result = Place(root, lines);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CopyTree(Path.Combine(SequelFixture, "records"), Path.Combine(root.Campaign(SequelName), "records"));
        var check = Sequel("--check");
        Assert.AreEqual(0, check.ExitCode, check.ToString());
        StringAssert.Contains(check.Stdout, "(109 copied, 0 merged, 0 dropped)");
    }
}
