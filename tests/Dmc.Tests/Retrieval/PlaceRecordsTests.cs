using Dmc.Campaign;
using Dmc.Commands;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// Place records, <c>places/&lt;name&gt;.json</c> (plan 182, issue #182): their shape, their print, the full save's
/// findings, the prompt hook's place part, the edit hook, recall, the sequel digest and migration 017's check.
/// </summary>
[TestClass]
public sealed class PlaceRecordsTests
{
    /// <summary>Pinebrook, inside the Dales, a day north of Riverhold, with an enchanter and no rune work.</summary>
    const string Pinebrook = """
        {
          "name": "Pinebrook",
          "aliases": ["the village"],
          "parent": "the Dales",
          "kind": { "text": "a farming village of about 300", "source": "s1" },
          "neighbours": [{ "place": "Riverhold", "direction": "north", "travel": "a day on foot", "source": "s3" }],
          "here": [{ "text": "Old Wenna's enchanting: cantrip trinkets only", "source": "s12" }],
          "notHere": [{ "text": "rune work; Riverhold's guild does it", "source": "s12" }],
          "map": "maps/pinebrook.json"
        }
        """;

    /// <summary>The Dales, a region with only a kind.</summary>
    const string Dales = """{ "name": "the Dales", "kind": { "text": "a region of small farms", "source": "setup" } }""";

    /// <summary>Riverhold, which holds no way to Pinebrook: Pinebrook's record holds it.</summary>
    const string Riverhold = """{ "name": "Riverhold", "aliases": null, "neighbours": null, "here": null, "notHere": null }""";

    /// <summary>A temporary DMC folder with an active campaign, <c>rorn</c>, deleted after each test.</summary>
    string _folder = "";

    /// <summary>The campaign folder in <see cref="_folder"/>.</summary>
    string Campaign => Path.Combine(_folder, "adventures", "rorn");

    /// <summary>Makes the DMC folder, its active campaign, and the two place records.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "dmc-places-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Campaign, "places"));
        Directory.CreateDirectory(Path.Combine(Campaign, "story"));
        Directory.CreateDirectory(Path.Combine(_folder, ".dmc"));
        File.WriteAllText(Path.Combine(_folder, ".dmc", "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(_folder, "adventures", ".active-campaign"), "rorn\n");
        File.WriteAllText(Path.Combine(Campaign, "places", "pinebrook.json"), Pinebrook);
        File.WriteAllText(Path.Combine(Campaign, "places", "the-dales.json"), Dales);
        File.WriteAllText(Path.Combine(Campaign, "places", "riverhold.json"), Riverhold);
        File.WriteAllText(Path.Combine(Campaign, "game-state.md"), "# Game state\n\n## Scene\n\n- **Location**: Pinebrook, the green\n- **Present**: Wren\n");
        File.WriteAllText(Path.Combine(Campaign, "story", "canon.md"), "# Canon\n\n## Places\n\n<!-- a comment naming Pinebrook -->\n- The ferry to Marrowgate costs 2 sp. (s3)\n- Millbrook, two hours east of Pinebrook. (s5)\n- Pinebrook's mill burned in the spring. (s4)\n");
    }

    /// <summary>Deletes the DMC folder.</summary>
    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Pinebrook's record, parsed.</summary>
    static PlaceRecords.Record Record()
    {
        Assert.IsNull(PlaceRecords.Parse("pinebrook.json", Pinebrook, out var record));
        return record!;
    }

    /// <summary>A full record reads, and one with only a name does too.</summary>
    [TestMethod]
    public void AGoodRecordReads()
    {
        var record = Record();
        Assert.AreEqual("Pinebrook", record.Name);
        Assert.AreEqual("the Dales", record.Parent);
        Assert.AreEqual(new PlaceRecords.Neighbour("Riverhold", "north", "a day on foot", "s3"), record.Neighbours.Single());
        Assert.AreEqual("s12", record.NotHere.Single().Source);
        Assert.IsNull(PlaceRecords.Parse("x.json", """{ "name": "Crow's Bend" }""", out var bare));
        Assert.IsEmpty(bare!.Here);
    }

    /// <summary>Each kind of bad record is refused in one line that names the file and the problem.</summary>
    [TestMethod]
    public void ABadRecordIsRefusedInOneLine()
    {
        Assert.AreEqual("places/x.json: not valid JSON (line 1)", PlaceRecords.Parse("x.json", "{", out _));
        Assert.AreEqual("places/x.json: must be an object", PlaceRecords.Parse("x.json", "[]", out _));
        Assert.AreEqual("places/x.json: has no name", PlaceRecords.Parse("x.json", """{ "name": " " }""", out _));
        StringAssert.StartsWith(PlaceRecords.Parse("x.json", """{ "name": "a", "shops": [] }""", out _), "places/x.json: unknown key \"shops\"");
        Assert.AreEqual("places/x.json: here 1 (\"an inn\") has no source", PlaceRecords.Parse("x.json", """{ "name": "a", "here": [{ "text": "an inn" }] }""", out _));
        Assert.AreEqual("places/x.json: neighbour 1 (b) has neither a direction nor a travel",
            PlaceRecords.Parse("x.json", """{ "name": "a", "neighbours": [{ "place": "b", "source": "s1" }] }""", out _));
        Assert.AreEqual("places/x.json: \"parent\" must be a name or null", PlaceRecords.Parse("x.json", """{ "name": "a", "parent": 3 }""", out _));
        Assert.AreEqual("places/x.json: \"kind\" has no text", PlaceRecords.Parse("x.json", """{ "name": "a", "kind": { "source": "s1" } }""", out _));
    }

    /// <summary>The print is one fact a line, each with its source.</summary>
    [TestMethod]
    public void ThePrintIsOneFactALineWithItsSource()
    {
        CollectionAssert.AreEqual(new[]
        {
            "Pinebrook (also: the village), in the Dales: a farming village of about 300 (s1)",
            "- to Riverhold: north, a day on foot (s3)",
            "- here: Old Wenna's enchanting: cantrip trinkets only (s12)",
            "- not here: rune work; Riverhold's guild does it (s12)",
            "- map: maps/pinebrook.json",
        }, PlaceRecords.Print(Record()));
    }

    /// <summary>The place named by the Location, then by the message, prints once, with its parent's first line.</summary>
    [TestMethod]
    public void TheHookPrintsThePlaceTheSceneOrTheMessageNamesOnce()
    {
        var places = PlaceRecords.Read(Campaign).Select(p => p.Record).ToList();
        var lines = PlaceReminder.Lines(places, "- **Location**: Pinebrook, the green", "we walk on", new HashSet<string>());
        Assert.AreEqual(PlaceReminder.HeaderStart + "Pinebrook" + PlaceReminder.HeaderEnd, lines[0]);
        CollectionAssert.Contains(lines, "- inside: the Dales: a region of small farms (setup)");
        Assert.IsEmpty(PlaceReminder.Lines(places, "- **Location**: Pinebrook", "", new HashSet<string> { "Pinebrook" }), "printed already in this part");
        var named = PlaceReminder.Lines(places, "- **Location**: the road", "how far is it to the village?", new HashSet<string>());
        Assert.AreEqual(PlaceReminder.HeaderStart + "Pinebrook" + PlaceReminder.HeaderEnd, named[0], "an alias in the message names it");
        Assert.IsEmpty(PlaceReminder.Lines(places, "- **Location**: Pinebrookshire", "", new HashSet<string>()), "a whole word only");
        Assert.IsEmpty(PlaceReminder.Lines(places, "- **Location**: Pinebrook", "", new HashSet<string>(), cap: 100), "a place that does not fit waits");
    }

    /// <summary>A way written on another record prints with the place it leads to; a list may be null.</summary>
    [TestMethod]
    public void AWayOnTheOtherRecordPrintsToo()
    {
        var places = PlaceRecords.Read(Campaign).Select(p => p.Record).ToList();
        var lines = PlaceReminder.Lines(places, "- **Location**: Riverhold", "", new HashSet<string>());
        CollectionAssert.Contains(lines, "- Pinebrook's record: Riverhold is north, a day on foot from Pinebrook (s3)");
    }

    /// <summary>A record larger than the cap still prints, with as many here lines as fit and a count of the rest.</summary>
    [TestMethod]
    public void ARecordPastTheCapPrintsItsHereLinesAsFit()
    {
        var here = Enumerable.Range(1, 30).Select(i => new PlaceRecords.Sourced($"stall {i}, selling something of note to anyone passing", "s9")).ToList();
        var big = new PlaceRecords.Record("Riverhold", [], null, null, [], here, [new PlaceRecords.Sourced("a wizards' college", "s9")], null);
        var lines = PlaceReminder.Lines([big], "- **Location**: Riverhold", "", new HashSet<string>());
        Assert.IsLessThanOrEqualTo(PlaceReminder.CapBytes, lines.Sum(l => System.Text.Encoding.UTF8.GetByteCount(l) + 1));
        CollectionAssert.Contains(lines, "- not here: a wizards' college (s9)");
        Assert.IsTrue(lines.Any(l => l.StartsWith("- here: stall 1,", StringComparison.Ordinal)));
        StringAssert.EndsWith(lines[^1], " more here: dmc recall Riverhold");
    }

    /// <summary>The prompt hook prints the place part in its output, and not for a command.</summary>
    [TestMethod]
    public void ContextCheckPrintsThePlacePart()
    {
        string input = System.Text.Json.JsonSerializer.Serialize(new { cwd = _folder, prompt = "I look around" });
        var output = new StringWriter();
        Assert.AreEqual(0, new ContextCheckCommand().Run([], new Io(new StringReader(input), output, new StringWriter())));
        StringAssert.Contains(output.ToString(), PlaceReminder.HeaderStart + "Pinebrook" + PlaceReminder.HeaderEnd);
        StringAssert.Contains(output.ToString(), "- not here: rune work; Riverhold's guild does it (s12)");
        Assert.IsEmpty(PlaceReminder.For(System.Text.Json.JsonSerializer.Serialize(new { cwd = _folder, prompt = "/dmc-save" }), null));
    }

    /// <summary>A place already printed in the log's current part is not printed again, and is after a compaction.</summary>
    [TestMethod]
    public void APlacePrintedInThisPartWaitsForTheNextPart()
    {
        string header = PlaceReminder.HeaderStart + "Pinebrook" + PlaceReminder.HeaderEnd;
        string printed = System.Text.Json.JsonSerializer.Serialize(new { type = "attachment", attachment = new { hookEvent = "UserPromptSubmit", content = header + "\nPinebrook" } });
        string log = Path.Combine(_folder, "log.jsonl");
        File.WriteAllText(log, printed + "\n");
        CollectionAssert.AreEquivalent(new[] { "Pinebrook" }, PlaceReminder.Printed(log).ToList());
        File.AppendAllText(log, """{"type":"system","subtype":"compact_boundary"}""" + "\n");
        Assert.IsEmpty(PlaceReminder.Printed(log));
    }

    /// <summary>The edit hook refuses a place record that does not read, and lets a good one stand.</summary>
    [TestMethod]
    public void TheEditHookRefusesABadRecord()
    {
        string path = Path.Combine(Campaign, "places", "crows-bend.json");
        string Decide(string content)
        {
            File.WriteAllText(path, content);
            string input = System.Text.Json.JsonSerializer.Serialize(new { cwd = _folder, tool_name = "Write", tool_input = new { file_path = path, content } });
            return RecordEdit.Decide(input, null).Refusal ?? "";
        }
        Assert.AreEqual("dmc records: places/crows-bend.json: has no name. Fix it now, or put it back as it was.", Decide("""{ "kind": null }"""));
        Assert.AreEqual("", Decide("""{ "name": "Crow's Bend" }"""));
    }

    /// <summary>
    /// The edit hook refuses an edit that moves a place, whether it is given the file as it was or must undo the edit, and
    /// a second copy of a way; the noted change stands, and so does putting the old direction back once the hook's refusal
    /// is in the session's log, and only that (plan 397).
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheEditHookRefusesAMovedPlace(bool given)
    {
        string path = Path.Combine(Campaign, "places", "pinebrook.json");
        string log = Path.Combine(_folder, "session.jsonl");
        string Edit(string file, string old, string @new)
        {
            string was = File.ReadAllText(file);
            StringAssert.Contains(was, old);
            File.WriteAllText(file, was.Replace(old, @new, StringComparison.Ordinal));
            var input = new Dictionary<string, object> { ["cwd"] = _folder, ["transcript_path"] = log, ["tool_name"] = "Edit", ["tool_input"] = new { file_path = file, old_string = old, new_string = @new } };
            if (given)
                input["tool_response"] = new { originalFile = was };
            string refusal = RecordEdit.Decide(System.Text.Json.JsonSerializer.Serialize(input), null).Refusal ?? "";
            if (refusal.Length > 0)
                File.AppendAllText(log, System.Text.Json.JsonSerializer.Serialize(new { type = "attachment", attachment = new { type = "hook_blocking_error", blockingError = new { blockingError = "[command hook]: " + refusal + "\n" } } }) + "\n");
            return refusal;
        }
        Assert.AreEqual("dmc records: places/pinebrook.json: Riverhold was north (s3) and is now south (s3): a place stays where play put it, and a change the player agreed to notes the old one in its source, \"s15 (was s3)\". Fix it now, or put it back as it was.",
            Edit(path, "\"direction\": \"north\"", "\"direction\": \"south\""));
        Assert.AreEqual("", Edit(path, "\"direction\": \"south\"", "\"direction\": \"north\""), "putting it back as the refusal says");
        Assert.AreNotEqual("", Edit(path, "\"direction\": \"north\"", "\"direction\": \"south\""), "moving it again");
        Assert.AreEqual("", Edit(path, "\"direction\": \"south\"", "\"direction\": \"north\""));
        Assert.AreEqual("", Edit(path, "\"direction\": \"north\", \"travel\": \"a day on foot\", \"source\": \"s3\"", "\"direction\": \"south\", \"travel\": \"a day on foot\", \"source\": \"s15 (was s3)\""));
        StringAssert.StartsWith(Edit(Path.Combine(Campaign, "places", "riverhold.json"), "\"neighbours\": null", "\"neighbours\": [{ \"place\": \"the village\", \"direction\": \"north\", \"source\": \"s16\" }]"),
            "dmc records: way-twice: the way between Pinebrook and Riverhold is in places/pinebrook.json (\"south\", s15 (was s3)) and in places/riverhold.json (\"north\", s16)");
    }

    /// <summary>Mending a record that did not read is never refused for a way that was written twice before it broke (plan 397).</summary>
    [TestMethod]
    public void MendingABrokenRecordIsNotRefusedForAnOldFinding()
    {
        string path = Path.Combine(Campaign, "places", "riverhold.json");
        const string twice = """{ "name": "Riverhold", "neighbours": [{ "place": "Pinebrook", "direction": "south", "source": "s9" }] }""";
        string Decide(string was, string now)
        {
            File.WriteAllText(path, now);
            return RecordEdit.Decide(System.Text.Json.JsonSerializer.Serialize(new { cwd = _folder, tool_name = "Write", tool_input = new { file_path = path, content = now }, tool_response = new { originalFile = was } }), null).Refusal ?? "";
        }
        StringAssert.Contains(Decide(twice, twice[..^1]), "not valid JSON");
        Assert.AreEqual("", Decide(twice[..^1], twice));
        StringAssert.Contains(Decide("", twice), "way-twice: ", "a new record is checked");
    }

    /// <summary>The hook prints a way from the other record, and the parent, when one of them leaves out the "the" of a name (plan 397).</summary>
    [TestMethod]
    public void AWayAndAParentAreFoundWithoutTheLeadingThe()
    {
        PlaceRecords.Record Place(string name, string? parent, params PlaceRecords.Neighbour[] ways) => new(name, [], parent, null, ways, [], [], null);
        var lines = PlaceReminder.Lines([Place("The crypts", "Dales"), Place("Undercroft", null, new PlaceRecords.Neighbour("crypts", "south", "", "s10")), Place("the Dales", null)], "The crypts", "", new HashSet<string>());
        CollectionAssert.Contains(lines, "- Undercroft's record: The crypts is south from Undercroft (s10)");
        CollectionAssert.Contains(lines, "- inside: the Dales");
    }

    /// <summary>The full save's check names the ways that disagree (plan 397).</summary>
    [TestMethod]
    public void TheRecordsCheckNamesWaysThatDisagree()
    {
        File.WriteAllText(Path.Combine(Campaign, "places", "riverhold.json"), """{ "name": "Riverhold", "neighbours": [{ "place": "Pinebrook", "direction": "north", "source": "s9" }] }""");
        var findings = PlaceRecords.Findings(Campaign);
        Assert.HasCount(1, findings.Where(f => f.StartsWith("way-conflict: ", StringComparison.Ordinal)));
        Assert.HasCount(1, findings.Where(f => f.StartsWith("way-twice: ", StringComparison.Ordinal)));
    }

    /// <summary>A record written as JSON reads back the same, in the layout the skill's example has.</summary>
    [TestMethod]
    public void ARecordsJsonReadsBack()
    {
        string json = PlaceRecords.Json(Record() with { Here = [new("Wenna's \"trinkets\" — cantrips only\nno more", "s12")] });
        Assert.IsNull(PlaceRecords.Parse("pinebrook.json", json, out var again));
        CollectionAssert.AreEqual(PlaceRecords.Print(Record()).Where(l => !l.StartsWith("- here", StringComparison.Ordinal)).ToList(),
            PlaceRecords.Print(again!).Where(l => !l.StartsWith("- here", StringComparison.Ordinal)).ToList());
        Assert.AreEqual("Wenna's \"trinkets\" — cantrips only\nno more", again!.Here[0].Text);
        StringAssert.Contains(json, "\n    { \"place\": \"Riverhold\", \"direction\": \"north\", \"travel\": \"a day on foot\", \"source\": \"s3\" }\n");
        Assert.AreEqual("{\n  \"name\": \"Riverhold\"\n}\n", PlaceRecords.Json(new PlaceRecords.Record("Riverhold", [], null, null, [], [], [], null)));
    }

    /// <summary>The full save's check names a bad record and a canon § Places line about a place with a record.</summary>
    [TestMethod]
    public void TheRecordsCheckNamesABadRecordAndACanonLineToMove()
    {
        File.WriteAllText(Path.Combine(Campaign, "places", "bad.json"), "{}");
        var findings = PlaceRecords.Findings(Campaign);
        CollectionAssert.Contains(findings, "invalid: places/bad.json: has no name");
        CollectionAssert.Contains(findings, "place-in-canon: story/canon.md § Places: \"- Pinebrook's mill burned in the spring. (s4)\" names Pinebrook, which has a record: move it into places/pinebrook.json");
        Assert.HasCount(2, findings, "the comment, the ferry line and a line about Millbrook that only names Pinebrook are not findings");
    }

    /// <summary>Recall finds a place record's line, by its print.</summary>
    [TestMethod]
    public void RecallFindsAPlaceRecordsLine()
    {
        var output = Recall.Run(_folder, "rorn", "rune work");
        Assert.IsTrue(output.Any(l => l.Contains("rune work; Riverhold's guild does it", StringComparison.Ordinal)), string.Join("\n", output));
    }

    /// <summary>A closed campaign's place records are sources of its sequel digest, one unit a print line, its bullet removed as a sheet line's is, on the file's line that holds its fact.</summary>
    [TestMethod]
    public void ThePlaceRecordsAreSequelDigestSources()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["places/pinebrook.json"] = System.Text.Encoding.UTF8.GetBytes(Pinebrook),
            ["places/notes/x.json"] = System.Text.Encoding.UTF8.GetBytes(Dales),
        };
        var units = SequelDigest.Units(files);
        Assert.IsTrue(units.Any(u => u.Text == "to Riverhold: north, a day on foot (s3)" && u.Path == "places/pinebrook.json" && u.Line == 6),
            string.Join("\n", units.Select(u => u.Text)));
        Assert.IsFalse(units.Any(u => u.Path == "places/notes/x.json"), "only files directly in places/");
    }

    /// <summary>Migration 017's check: every place record reads, canon's comment is current and no canon place line has a record; a campaign with none passes.</summary>
    [TestMethod]
    public void PlacesInPlaceChecksEveryRecord()
    {
        IEnumerable<string> Run(Dictionary<string, string> now) => MigrationChecks.Run("places-in-place", new CheckInput(new Dictionary<string, string>(), now, AccountingFile.Empty));
        Assert.IsEmpty(Run([]));
        Assert.IsEmpty(Run(new() { ["places/pinebrook.json"] = Pinebrook }));
        CollectionAssert.AreEqual(new[] { "places-in-place: places/bad.json: has no name" }, Run(new() { ["places/bad.json"] = "{}" }).ToList());
        CollectionAssert.AreEqual(new[] { "places-in-place: story/canon.md's Places has an older template comment" },
            Run(new() { ["story/canon.md"] = "# Canon\n\n## Places\n\n<!-- Locations, what is there, distances and travel times between them. -->\n" }).ToList());
        CollectionAssert.AreEqual(new[] { "places-in-place: place-in-canon: story/canon.md § Places: \"- Pinebrook has a mill. (s2)\" names Pinebrook, which has a record: move it into places/pinebrook.json" },
            Run(new() { ["places/pinebrook.json"] = Pinebrook, ["story/canon.md"] = "## Places\n\n<!-- Locations, what is there. A place with a record: see `places/`. -->\n- Pinebrook has a mill. (s2)\n" }).ToList());
    }
}
