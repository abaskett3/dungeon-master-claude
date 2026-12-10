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

    [TestMethod]
    public void APersonInTheSceneWhoDoesNotKnowASecretAboutSomeoneThereGetsItsLine()
    {
        var block = RowsReminder.Block(Index(), "Kibil Rornson", ["Kibil Rornson", "Hala Rornsdottir", "Wren"], Entries());
        CollectionAssert.Contains(block, "- Kibil Rornson, does not know: Perrin made Hala's bracelet. (brief)");
    }

    [TestMethod]
    public void ThePcGetsTheLineAndSomeoneWhoKnowsDoesNot()
    {
        var scene = new[] { "Kibil Rornson", "Hala Rornsdottir", "Wren" };
        CollectionAssert.Contains(RowsReminder.Block(Index(), "Wren", scene, Entries()), "- Wren, does not know: Perrin made Hala's bracelet. (brief)");
        Assert.IsFalse(RowsReminder.Block(Index(), "Hala Rornsdottir", scene, Entries()).Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void NoLineWhenNoOneTheSecretIsAboutIsInTheScene()
    {
        var block = RowsReminder.Block(Index(), "Kibil Rornson", ["Kibil Rornson", "Wren"], Entries());
        Assert.IsFalse(block.Any(l => l.Contains("does not know", StringComparison.Ordinal)));
    }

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
}
