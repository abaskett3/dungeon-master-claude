using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// The ledger of who knows each secret, <c>story/secrets.json</c> (plan 058, issue #253): its check, and the rows
/// part's "does not know" line.
/// </summary>
[TestClass]
public sealed class SecretsTests
{
    /// <summary>A ledger with one secret about Hala that Hala and Perrin know.</summary>
    const string Ledger = """
        { "secrets": [
          { "text": "Perrin made Hala's bracelet.", "about": ["Hala"], "knownBy": ["Hala", "Perrin Dace"], "source": "brief" }
        ] }
        """;

    /// <summary>Hala, Kibil and the PC Wren, each with a record whose name row is their short name.</summary>
    static RecordIndex Index() => new([
        new PersonRecord("c", "hala.json", "Hala Rornsdottir", null, [new Row("name", "anyone", "Hala", null, null, "setup", [])], [], []),
        new PersonRecord("c", "kibil.json", "Kibil Rornson", null, [new Row("name", "anyone", "Kibil", null, null, "setup", [])], [], []),
        new PersonRecord("c", "wren.json", "Wren", null, [new Row("name", "anyone", "Wren", null, null, "setup", [])], [], []),
    ]);

    /// <summary>The entries of <see cref="Ledger"/>.</summary>
    static List<Secrets.Entry> Entries()
    {
        Assert.IsNull(Secrets.Parse(Ledger, out var entries));
        return entries;
    }

    /// <summary>A ledger with its four keys reads, and the template's empty one does too.</summary>
    [TestMethod]
    public void AGoodLedgerReads()
    {
        var entry = Entries().Single();
        Assert.AreEqual("Perrin made Hala's bracelet.", entry.Text);
        CollectionAssert.AreEqual(new[] { "Hala" }, entry.About.ToList());
        CollectionAssert.AreEqual(new[] { "Hala", "Perrin Dace" }, entry.KnownBy.ToList());
        Assert.AreEqual("brief", entry.Source);
        Assert.IsNull(Secrets.Parse("""{ "secrets": [] }""", out _), "the template's empty ledger reads");
    }

    /// <summary>Each kind of bad ledger is refused in one line that names the secret and the problem.</summary>
    [TestMethod]
    public void ABadLedgerIsRefusedInOneLine()
    {
        Assert.AreEqual("story/secrets.json: must be an object with a \"secrets\" list", Secrets.Parse("[]", out _));
        Assert.AreEqual("story/secrets.json: not valid JSON (line 1)", Secrets.Parse("{", out _));
        Assert.AreEqual("story/secrets.json: secret 1 has no text",
            Secrets.Parse("""{ "secrets": [ { "text": " ", "about": ["Hala"], "knownBy": [], "source": "s1.1" } ] }""", out _));
        Assert.AreEqual("story/secrets.json: secret 1 has no source",
            Secrets.Parse("""{ "secrets": [ { "text": "x", "about": ["Hala"], "knownBy": [] } ] }""", out _));
        Assert.AreEqual("story/secrets.json: secret 1's \"about\" must be a list of names",
            Secrets.Parse("""{ "secrets": [ { "text": "x", "about": "Hala", "knownBy": [], "source": "s1.1" } ] }""", out _));
        Assert.AreEqual("story/secrets.json: secret 1's \"knownBy\" must be a list of names",
            Secrets.Parse("""{ "secrets": [ { "text": "x", "about": ["Hala"], "source": "s1.1" } ] }""", out _));
        Assert.AreEqual("story/secrets.json: secret 1 has an unknown key \"who\" (a secret has text, about, knownBy, source)",
            Secrets.Parse("""{ "secrets": [ { "text": "x", "about": ["Hala"], "knownBy": [], "source": "s1.1", "who": 1 } ] }""", out _));
    }

    /// <summary>An edit may add a knower but not drop one; without the file as it was, only the new file is checked.</summary>
    [TestMethod]
    public void NoOneLeavesASecretsKnownBy()
    {
        string dropped = Ledger.Replace("[\"Hala\", \"Perrin Dace\"]", "[\"Hala\"]");
        Assert.AreEqual("story/secrets.json: \"Perrin Dace\" left the knownBy of \"Perrin made Hala's bracelet.\"; a person who learned a secret keeps it",
            Secrets.CheckEdit(dropped, Ledger));
        string added = Ledger.Replace("[\"Hala\", \"Perrin Dace\"]", "[\"Hala\", \"Perrin Dace\", \"Kibil\"]");
        Assert.IsNull(Secrets.CheckEdit(added, Ledger), "a person may learn it");
        Assert.IsNull(Secrets.CheckEdit(dropped, null), "without the file as it was, only the new file is checked");
        Assert.IsNull(Secrets.CheckEdit(dropped, ""), "a new file");
    }

    /// <summary>
    /// Whole entries may be deleted, wherever they stand; a person dropped from one that stays is refused, and so is an edit
    /// that deletes one and rewords another, which could hide a dropped name (plan 407).
    /// </summary>
    [TestMethod]
    public void WholeEntriesMayBeDeletedButNotInAnEditThatRewords()
    {
        static string File(params (string Text, string[] KnownBy)[] entries) => System.Text.Json.JsonSerializer.Serialize(new
        {
            secrets = entries.Select(e => new { text = e.Text, about = new[] { "Hala" }, knownBy = e.KnownBy, source = "s1.1" }),
        });
        (string, string[]) a = ("A", ["Hala"]), b = ("B", ["Hala", "Perrin"]), c = ("C", ["Kibil"]);
        string all = File(a, b, c);
        foreach (string left in new[] { File(b, c), File(a, c), File(a, b), File(c), File() })
            Assert.IsNull(Secrets.CheckEdit(left, all), left);
        StringAssert.Contains(Secrets.CheckEdit(File(("B", ["Hala"]), c), all), "\"Perrin\" left the knownBy of \"B\"");
        StringAssert.Contains(Secrets.CheckEdit(File(a, ("B, reworded", ["Hala"]), c), all), "\"Perrin\" left the knownBy of \"B\"");
        foreach (string mixed in new[] { File(("B, reworded", ["Hala"]), c), File(("B, reworded", ["Hala", "Perrin"]), c) })
            StringAssert.Contains(Secrets.CheckEdit(mixed, all), "delete in one edit, reword or add in a second", mixed);
    }

    /// <summary>A person in the scene who is not in a secret's knownBy gets its line when someone it is about is there.</summary>
    [TestMethod]
    public void APersonInTheSceneWhoDoesNotKnowASecretAboutSomeoneThereGetsItsLine()
    {
        var block = RowsReminder.Block(Index(), "Kibil Rornson", ["Kibil Rornson", "Hala Rornsdottir", "Wren"], Entries());
        CollectionAssert.Contains(block, "- Kibil Rornson, does not know: Perrin made Hala's bracelet. (brief)");
    }

    /// <summary>The PC gets the line too (kit/dm-rules.md); someone in knownBy does not.</summary>
    [TestMethod]
    public void ThePcGetsTheLineAndSomeoneWhoKnowsDoesNot()
    {
        var scene = new[] { "Kibil Rornson", "Hala Rornsdottir", "Wren" };
        CollectionAssert.Contains(RowsReminder.Block(Index(), "Wren", scene, Entries()), "- Wren, does not know: Perrin made Hala's bracelet. (brief)");
        Assert.IsFalse(RowsReminder.Block(Index(), "Hala Rornsdottir", scene, Entries()).Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }

    /// <summary>A secret about someone not in the scene prints nothing.</summary>
    [TestMethod]
    public void NoLineWhenNoOneTheSecretIsAboutIsInTheScene()
    {
        var block = RowsReminder.Block(Index(), "Kibil Rornson", ["Kibil Rornson", "Wren"], Entries());
        Assert.IsFalse(block.Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }

    /// <summary>Many secrets stay within the part's cap, and the line prints once a scene, with the block.</summary>
    [TestMethod]
    public void TheLineStaysWithinThePartsCapAndPrintsOnceAScene()
    {
        var many = Enumerable.Range(0, 60).Select(i => new Secrets.Entry($"Secret number {i} about Hala, long enough to add up.", ["Hala"], ["Hala"], "s1.1")).ToList();
        var lines = RowsReminder.Lines(Index(), "They wave.", "Hala, Kibil, Wren", new HashSet<string>(), 9_500, many);
        Assert.IsLessThanOrEqualTo(RowsReminder.CapBytes, lines.Sum(l => System.Text.Encoding.UTF8.GetByteCount(l) + 1), "the line prints in the rest, within the cap");

        var few = Entries();
        var first = RowsReminder.Lines(Index(), "They wave.", "Hala, Kibil", new HashSet<string>(), RowsReminder.CapBytes, few);
        CollectionAssert.Contains(first, "- Kibil Rornson, does not know: Perrin made Hala's bracelet. (brief)");
        string key = RowsReminder.SceneKey(RowsReminder.Present(Index(), "Hala, Kibil"));
        var shown = new HashSet<string> { key + "|Hala Rornsdottir", key + "|Kibil Rornson" };
        Assert.IsFalse(RowsReminder.Lines(Index(), "They wave.", "Hala, Kibil", shown, RowsReminder.CapBytes, few).Any(l => l.Contains("does not know", StringComparison.Ordinal)),
            "shown once a scene, with the block");
    }

    /// <summary>The edit hook refuses a write that drops a knower, with the file as it was from the tool's response.</summary>
    [TestMethod]
    public void AnEditThatDropsAKnowerIsRefusedByTheEditHook()
    {
        string folder = Path.Combine(Path.GetTempPath(), "dmc-secrets-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "adventures", "rorn", "story"));
            Directory.CreateDirectory(Path.Combine(folder, ".dmc"));
            File.WriteAllText(Path.Combine(folder, ".dmc", "manifest.json"), "{}");
            File.WriteAllText(Path.Combine(folder, "adventures", ".active-campaign"), "rorn\n");
            string path = Path.Combine(folder, "adventures", "rorn", "story", "secrets.json");
            string dropped = Ledger.Replace("[\"Hala\", \"Perrin Dace\"]", "[\"Hala\"]");
            File.WriteAllText(path, dropped);
            string input = System.Text.Json.JsonSerializer.Serialize(new
            {
                cwd = folder,
                tool_name = "Write",
                tool_input = new { file_path = path, content = dropped },
                tool_response = new { originalFile = Ledger },
            });
            var outcome = RecordEdit.Decide(input, null);
            StringAssert.StartsWith(outcome.Refusal, "dmc records: story/secrets.json: \"Perrin Dace\" left the knownBy");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>The maintainer's ruling of 2026-12-10: a secret may be about no one, or about a place or thing.</summary>
    [TestMethod]
    public void ASecretAboutAPlaceShowsWhenTheSceneNamesItAndOneAboutNothingNever()
    {
        Assert.IsNull(Secrets.Parse("""{ "secrets": [ { "text": "x", "knownBy": [], "source": "s1.1" }, { "text": "y", "about": null, "knownBy": [], "source": "s1.1" } ] }""", out var none));
        Assert.IsTrue(none.All(e => e.About.Count == 0), "about may be missing or null");
        var vault = new Secrets.Entry("The vault's third step is a pit.", ["Sunken Vault"], ["Wren"], "s2.1");
        var scene = new[] { "Kibil Rornson", "Wren" };
        CollectionAssert.Contains(RowsReminder.Block(Index(), "Kibil Rornson", scene, [vault], "- **Location**: the Sunken Vault, its stair"),
            "- Kibil Rornson, does not know: The vault's third step is a pit. (s2.1)");
        Assert.IsFalse(RowsReminder.Block(Index(), "Kibil Rornson", scene, [vault], "- **Location**: the ferry").Any(l => l.Contains("does not know", StringComparison.Ordinal)));
        Assert.IsFalse(RowsReminder.Block(Index(), "Kibil Rornson", scene, none, "- **Location**: anywhere x y").Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }

    /// <summary>The code review of PR #342: rewording a secret in the same edit does not hide a dropped knower.</summary>
    [TestMethod]
    public void RewordingASecretDoesNotHideADroppedKnower()
    {
        string both = Ledger.Replace("bracelet.\"", "bracelet\"").Replace("[\"Hala\", \"Perrin Dace\"]", "[\"Hala\"]");
        StringAssert.StartsWith(Secrets.CheckEdit(both, Ledger), "story/secrets.json: \"Perrin Dace\" left the knownBy");
    }

    /// <summary>The code review of PR #342: a person named only in a bracketed note (away) does not trigger a secret about them.</summary>
    [TestMethod]
    public void APersonAwayInABracketedNoteDoesNotTriggerTheirSecret()
    {
        var lines = RowsReminder.Lines(Index(), "They wave.", "- **Present**: Kibil, Wren (Hala is at the market)", new HashSet<string>(), RowsReminder.CapBytes, Entries(),
            "- **Present**: Kibil, Wren (Hala is at the market)");
        Assert.IsFalse(lines.Any(l => l.Contains("does not know", StringComparison.Ordinal)), string.Join("\n", lines));
    }

    /// <summary>The code review of PR #342: a long "does not know" line never keeps out the rest of a block.</summary>
    [TestMethod]
    public void ALongUnknownLineNeverKeepsOutTheRestOfABlock()
    {
        var index = new RecordIndex([
            new PersonRecord("c", "hala.json", "Hala Rornsdottir", null, [new Row("name", "anyone", "Hala", null, null, "setup", [])], [], []),
            new PersonRecord("c", "kibil.json", "Kibil Rornson", null, [new Row("name", "anyone", "Kibil", null, null, "setup", []), new Row("relationship", "Hala Rornsdottir", "brother", null, null, "setup", [])], [], []),
        ]);
        var long1 = new Secrets.Entry(new string('s', 2_300), ["Hala"], ["Hala"], "s1.1");
        var lines = RowsReminder.Lines(index, "They wave.", "Hala, Kibil", new HashSet<string>(), RowsReminder.CapBytes, [long1]);
        Assert.IsTrue(lines.Any(l => l.StartsWith("- Kibil Rornson: ", StringComparison.Ordinal)), "the relationship line still prints: " + string.Join("\n", lines));
    }

    /// <summary>The code review of PR #342: a knower named by a record's own name row counts.</summary>
    [TestMethod]
    public void AKnowerNamedByANameRowCounts()
    {
        var secret = new Secrets.Entry("x", ["Hala"], ["kibil"], "s1.1");
        Assert.IsFalse(RowsReminder.Block(Index(), "Kibil Rornson", ["Kibil Rornson", "Hala Rornsdottir"], [secret]).Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }
}
