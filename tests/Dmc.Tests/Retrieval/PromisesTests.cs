using Dmc.Campaign;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// The ledger of open-ended promises, <c>story/promises.json</c> (plan 393, issue #387): its shape, which promises a
/// scene brings up, the rows part's promise lines, the edit hook, recall and the migration check.
/// </summary>
[TestClass]
public sealed class PromisesTests
{
    /// <summary>A ledger with a promise about Rorn, one about the PC alone, and one about a place.</summary>
    const string Ledger = """
        { "promises": [
          { "text": "Shale and Kibil may visit Rorn's lair whenever they wish.", "about": ["Rorn"], "source": "rorns-landing s9.2" },
          { "text": "Shale swore to keep the tower standing.", "about": ["Shale"], "source": "s1.1" },
          { "text": "Nothing flies over Riverhold's walls.", "about": ["Riverhold"], "source": "s3.1" }
        ] }
        """;

    /// <summary>The PC Shale (his record names a <c>pc-</c> sheet), Rorn and Kibil.</summary>
    static RecordIndex Index() => new([
        new PersonRecord("c", "shale.json", "Shale Stoutheart", null, [new Row("name", "anyone", "Shale", null, null, "setup", [])], [], []) { Sheet = "pc-shale-stoutheart.md" },
        new PersonRecord("c", "rorn.json", "Rorn", null, [new Row("name", "anyone", "Rorn", null, null, "setup", [])], [], []),
        new PersonRecord("c", "kibil.json", "Kibil Rornson", null, [new Row("name", "anyone", "Kibil", null, null, "setup", [])], [], []),
    ]);

    /// <summary>The entries of <see cref="Ledger"/>.</summary>
    static List<Promises.Entry> Entries()
    {
        Assert.IsNull(Promises.Parse(Ledger, out var entries));
        return entries;
    }

    [TestMethod]
    public void AGoodLedgerReads()
    {
        var entries = Entries();
        Assert.HasCount(3, entries);
        Assert.AreEqual(new Promises.Entry("Shale and Kibil may visit Rorn's lair whenever they wish.", ["Rorn"], "rorns-landing s9.2").Text, entries[0].Text);
        CollectionAssert.AreEqual(new[] { "Rorn" }, entries[0].About.ToList());
        Assert.IsNull(Promises.Parse("""{ "promises": [] }""", out var none));
        Assert.IsEmpty(none);
    }

    [TestMethod]
    [DataRow("{", "story/promises.json: not valid JSON (line 1)")]
    [DataRow("[]", "story/promises.json: must be an object with a \"promises\" list")]
    [DataRow("""{ "promises": [ 1 ] }""", "story/promises.json: promise 1 is not an object")]
    [DataRow("""{ "promises": [ { "text": "x", "about": ["A"], "source": "s1", "due": "soon" } ] }""", "story/promises.json: promise 1 has an unknown key \"due\" (a promise has text, about, source)")]
    [DataRow("""{ "promises": [ { "text": " ", "about": ["A"], "source": "s1" } ] }""", "story/promises.json: promise 1 has no text")]
    [DataRow("""{ "promises": [ { "text": "x", "about": ["A"] } ] }""", "story/promises.json: promise 1 has no source")]
    [DataRow("""{ "promises": [ { "text": "x", "about": [], "source": "s1" } ] }""", "story/promises.json: promise 1's \"about\" must be a list of at least one name")]
    [DataRow("""{ "promises": [ { "text": "x\ny", "about": ["A"], "source": "s1" } ] }""", "story/promises.json: promise 1 has a line break; keep its text and source on one line")]
    public void ABadLedgerIsRefusedInOneLine(string text, string refusal)
    {
        Assert.AreEqual(refusal, Promises.Parse(text, out var entries));
        Assert.IsEmpty(entries);
    }

    /// <summary>A person in the scene brings up their promise; the PC never does, being in every scene; a place does when the scene names it.</summary>
    [TestMethod]
    public void ASceneBringsUpAPromiseByWhoIsThereButNeverByThePc()
    {
        var entries = Entries();
        Assert.AreEqual("Shale and Kibil may visit Rorn's lair whenever they wish.", Promises.About(Index(), entries, ["Shale Stoutheart", "Rorn"], "").Single().Text);
        Assert.IsEmpty(Promises.About(Index(), entries, ["Shale Stoutheart", "Kibil Rornson"], "- **Location**: the north road"));
        Assert.AreEqual("Nothing flies over Riverhold's walls.", Promises.About(Index(), entries, ["Shale Stoutheart"], "- **Location**: Riverhold, the gate").Single().Text);
    }

    /// <summary>The code review of PR #394: a place named for a person ("Rorn's lair") is a place, brought up by the scene's text, not by the person.</summary>
    [TestMethod]
    public void APlaceNamedForAPersonIsAPlace()
    {
        var lair = new Promises.Entry("Anyone may shelter at Rorn's lair.", ["Rorn's lair"], "s2.1");
        Assert.HasCount(1, Promises.About(Index(), [lair], ["Shale Stoutheart"], "- **Location**: Rorn's lair, the ledge"));
        Assert.IsEmpty(Promises.About(Index(), [lair], ["Shale Stoutheart", "Rorn"], "- **Location**: the north road"));
    }

    /// <summary>The rows part prints a promise once a log part, with no word of it in the message, and not again at a scene change.</summary>
    [TestMethod]
    public void APromisePrintsOnceAPartWhenItsPersonIsPresent()
    {
        var entries = Entries();
        var first = RowsReminder.Lines(Index(), "We wave.", "Shale, Rorn", new HashSet<string>(), RowsReminder.CapBytes, promises: entries);
        const string line = "- Promise: Shale and Kibil may visit Rorn's lair whenever they wish. (rorns-landing s9.2)";
        CollectionAssert.Contains(first, line);
        Assert.HasCount(1, first.Where(l => l.StartsWith(RowsReminder.PromiseStart, StringComparison.Ordinal)), string.Join("\n", first));
        var later = RowsReminder.Lines(Index(), "We wave.", "Shale, Rorn, Kibil", new HashSet<string>(), RowsReminder.CapBytes, seen: new HashSet<string> { line }, promises: entries);
        CollectionAssert.DoesNotContain(later, line, "shown once a part, even in a new scene");
    }

    /// <summary>A promise the cap held back prints on a later message in the same scene, when no person's block is due.</summary>
    [TestMethod]
    public void APromiseHeldBackByTheCapPrintsOnALaterMessage()
    {
        var many = Enumerable.Range(0, 40).Select(i => new Promises.Entry($"Promise number {i} to Rorn, long enough to add up over the cap.", ["Rorn"], "s1.1")).ToList();
        var first = RowsReminder.Lines(Index(), "We wave.", "Shale, Rorn", new HashSet<string>(), RowsReminder.CapBytes, promises: many);
        Assert.IsLessThanOrEqualTo(RowsReminder.CapBytes, first.Sum(l => System.Text.Encoding.UTF8.GetByteCount(l) + 1));
        var printed = first.Where(l => l.StartsWith(RowsReminder.PromiseStart, StringComparison.Ordinal)).ToHashSet();
        Assert.IsTrue(printed.Count is > 0 and < 40, $"{printed.Count} printed");
        string key = RowsReminder.SceneKey(RowsReminder.Present(Index(), "Shale, Rorn"));
        var shown = new HashSet<string> { key + "|Shale Stoutheart", key + "|Rorn" };
        var next = RowsReminder.Lines(Index(), "We walk on.", "Shale, Rorn", shown, RowsReminder.CapBytes, seen: printed, promises: many);
        Assert.IsFalse(next.Any(l => l.StartsWith(RowsReminder.HeaderStart, StringComparison.Ordinal)), "no block is due");
        Assert.IsTrue(next.Any(l => l.StartsWith(RowsReminder.PromiseStart, StringComparison.Ordinal) && !printed.Contains(l)), string.Join("\n", next));
    }

    /// <summary>The log's promise lines count as shown, as word lines do.</summary>
    [TestMethod]
    public void TheLogsPromiseLinesAreShown()
    {
        string log = Path.Combine(Path.GetTempPath(), "dmc-promises-" + Guid.NewGuid().ToString("N") + ".jsonl");
        try
        {
            string line = "- Promise: Nothing flies over Riverhold's walls. (s3.1)";
            File.WriteAllText(log, System.Text.Json.JsonSerializer.Serialize(new { type = "attachment", attachment = new { hookEvent = "UserPromptSubmit", content = "\"Hala\" means Hala\n" + line } }) + "\n");
            var shown = RowsReminder.Shown(log);
            CollectionAssert.Contains(shown.WordLines.ToList(), line);
        }
        finally
        {
            File.Delete(log);
        }
    }

    /// <summary>The edit hook refuses a ledger that does not read.</summary>
    [TestMethod]
    public void TheEditHookRefusesABadLedger()
    {
        string folder = Path.Combine(Path.GetTempPath(), "dmc-promises-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "adventures", "rorn", "story"));
            Directory.CreateDirectory(Path.Combine(folder, ".dmc"));
            File.WriteAllText(Path.Combine(folder, ".dmc", "manifest.json"), "{}");
            File.WriteAllText(Path.Combine(folder, "adventures", ".active-campaign"), "rorn\n");
            string path = Path.Combine(folder, "adventures", "rorn", "story", "promises.json");
            const string bad = """{ "promises": [ { "text": "x", "source": "s1" } ] }""";
            File.WriteAllText(path, bad);
            string input = System.Text.Json.JsonSerializer.Serialize(new { cwd = folder, tool_name = "Write", tool_input = new { file_path = path, content = bad } });
            Assert.AreEqual("dmc records: story/promises.json: promise 1's \"about\" must be a list of at least one name. Fix it now, or put it back as it was.", RecordEdit.Decide(input, null).Refusal);
            File.WriteAllText(path, Ledger);
            Assert.IsNull(RecordEdit.Decide(input.Replace(bad.Replace("\"", "\\\""), "x"), null).Refusal);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Recall finds a promise in the start campaign's ledger, by its print.</summary>
    [TestMethod]
    public void RecallFindsAPromise()
    {
        string folder = Path.Combine(Path.GetTempPath(), "dmc-promises-" + Guid.NewGuid().ToString("N"));
        try
        {
            string campaign = Path.Combine(folder, "adventures", "rorn");
            Directory.CreateDirectory(Path.Combine(campaign, "story"));
            Directory.CreateDirectory(Path.Combine(folder, ".dmc"));
            File.WriteAllText(Path.Combine(folder, ".dmc", "manifest.json"), "{}");
            File.WriteAllText(Path.Combine(folder, "adventures", ".active-campaign"), "rorn\n");
            File.WriteAllText(Path.Combine(campaign, "game-state.md"), "# Game state\n");
            File.WriteAllText(Path.Combine(campaign, "story", "canon.md"), "# Canon\n\n## People\n\n- **Rorn**: a silver dragon (s1)\n");
            File.WriteAllText(Path.Combine(campaign, "story", "promises.json"), Ledger);
            var output = Recall.Run(folder, "rorn", "lair whenever");
            Assert.IsTrue(output.Any(l => l.Contains("may visit Rorn's lair whenever they wish", StringComparison.Ordinal)), string.Join("\n", output));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The migration check: the ledger is there and reads, and canon's section comment is the template's.</summary>
    [TestMethod]
    public void PromisesInPlaceChecksTheLedgerAndTheComment()
    {
        IEnumerable<string> Run(Dictionary<string, string> now) => MigrationChecks.Run("promises-in-place", new CheckInput(new Dictionary<string, string>(), now, AccountingFile.Empty));
        string template = File.ReadAllText(Path.Combine(Support.TestEnv.Root, "kit", "templates", "campaign", "story", "canon.md"));
        CollectionAssert.AreEqual(new[] { "promises-in-place: story/promises.json is missing" }, Run(new() { ["story/canon.md"] = template }).ToList());
        Assert.IsEmpty(Run(new() { ["story/canon.md"] = template, ["story/promises.json"] = "{ \"promises\": [] }" }).ToList());
        const string old = "# Canon\n\n## Prices, debts and promises\n\n<!-- Never archived. What things cost here, who owes what to whom. -->\n";
        CollectionAssert.AreEqual(new[] { "promises-in-place: story/canon.md's Prices, debts and promises has an older template comment" },
            Run(new() { ["story/canon.md"] = old, ["story/promises.json"] = "{ \"promises\": [] }" }).ToList());
    }

    /// <summary>The kit points at the ledger, and the sequel import no longer copies the section word for word (done line 4).</summary>
    [TestMethod]
    public void TheKitPointsAtTheLedgerAndTheImportSortsTheSection()
    {
        string Kit(params string[] path) => File.ReadAllText(Path.Combine([Support.TestEnv.Root, "kit", .. path]));
        StringAssert.Contains(Kit("templates", "campaign", "story", "canon.md"), "story/promises.json");
        Assert.AreEqual("{ \"promises\": [] }\n", Kit("templates", "campaign", "story", "promises.json").Replace("\r\n", "\n"));
        StringAssert.Contains(Kit("skills", "dmc-character-sheet-update", "records-format.md"), "## Promises");
        StringAssert.Contains(Kit("dm-rules.md"), "a promise with no end: `story/promises.json`");
        string import = Kit("skills", "dmc-new-campaign", "SKILL.md");
        Assert.DoesNotContain("copies its Rulings and its Prices, debts and promises", import);
        StringAssert.Contains(import, "sorts its Prices, debts and promises");
    }
}
