using System.Text;
using Dmc.Campaign;
using Dmc.PersonRecords;
using Dmc.Tests.Support;
using static Dmc.Tests.Campaign.CampaignFixtures;

namespace Dmc.Tests.Campaign;

/// <summary>
/// What plan 399 (issue #405) adds to <c>dmc campaign sequel</c>: <c>--gaps</c> and its line in <c>--check</c>; the kinds of
/// <c>--place</c> that write to the sequel's own files; what <c>--start</c> copies with <c>--carry</c>; and
/// <c>--history</c>, out and back. Run in this process on the sequel fixture of spec 011.
/// </summary>
[TestClass]
public sealed class WorldCarriedTests
{
    /// <summary>The temporary DMC folder.</summary>
    MigrationRoot _root = null!;

    /// <summary>Makes the DMC folder.</summary>
    [TestInitialize]
    public void MakeFolder() => _root = new MigrationRoot();

    /// <summary>Deletes it.</summary>
    [TestCleanup]
    public void RemoveFolder() => _root.Dispose();

    /// <summary>Runs <c>dmc campaign sequel ember-gate</c> with a form.</summary>
    /// <param name="args">The form and its options.</param>
    static ProcessResult Sequel(params string[] args) => MigrationRoot.Run(["sequel", SequelName, .. args]);

    /// <summary>Runs a form that must pass, and returns its lines.</summary>
    /// <param name="args">The form and its options.</param>
    static string[] Passes(params string[] args)
    {
        var result = Sequel(args);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        return [.. result.StdoutLines];
    }

    /// <summary>Runs <c>--place</c> on lines written to <c>import/carry.tsv</c>.</summary>
    /// <param name="lines">The placement file's lines.</param>
    ProcessResult Place(params string[] lines)
    {
        _root.Write("import/carry.tsv", string.Join("\n", lines) + "\n", SequelName);
        return Sequel("--place", "import/carry.tsv");
    }

    /// <summary>The sequel's files, but the placement file.</summary>
    string[] Snapshot() => [.. DmcFolders.SnapshotAll(_root.Campaign(SequelName)).Where(f => !f.Contains("import/", StringComparison.Ordinal))];

    /// <summary>A record of a person with a sheet, one entry a line.</summary>
    /// <param name="person">Their name.</param>
    /// <param name="sheet">Their sheet's file.</param>
    /// <param name="lists">Each list entry's list, text and source; its section is its list.</param>
    static string Record(string person, string sheet, params (string List, string Text, string Source)[] lists) =>
        $$"""
        {
          "person": "{{person}}",
          "pronouns": "she/her",
          "sheet": "{{sheet}}",
          "rows": [
            { "kind": "name", "from": "anyone", "word": "{{person}}", "source": "s1" }
          ],
          "limits": [],
          "facts": [
            { "key": "Status", "value": "alive (s2.1)", "source": "s2.1" }
          ],
          "lists": [
            {{string.Join(",\n    ", lists.Select(l => $$"""{ "list": "{{l.List}}", "text": "{{l.Text}}", "section": "{{l.List}}", "source": "{{l.Source}}" }"""))}}
          ]
        }

        """.ReplaceLineEndings("\n");

    // ---------- --gaps and --check ----------

    /// <summary><c>--gaps</c> lists a thin row with the lines that say more, <c>--check</c> fails with their count, and a settled one passes and is counted.</summary>
    [TestMethod]
    public void CheckFailsUntilNothingIsLeftBehind()
    {
        WriteSequel(_root, digest: true);
        CollectionAssert.AreEqual(new[] { "nothing left behind" }, Passes("--gaps"));
        StringAssert.EndsWith(Passes("--check")[^1], "; nothing left behind");
        string rows = _root.Read("records/minor-npcs.json", SequelName);
        _root.Write("records/minor-npcs.json", rows.Replace("grey-tarn s1; “s2: killed the Ember Witch; took the Ember Key.” (grey-tarn s2)", "grey-tarn s1", StringComparison.Ordinal), SequelName);
        CollectionAssert.AreEqual(new[] { "thin-row: Rook (met: grey-tarn s1): digests/grey-tarn/people.md:5-14" }, Passes("--gaps"));
        var check = Sequel("--check");
        Assert.AreEqual(1, check.ExitCode, check.ToString());
        CollectionAssert.AreEqual(new[] { "left behind: 1 places, people and links (dmc campaign sequel ember-gate --gaps)" }, check.StdoutLines);
        _root.Write("digests/settled.tsv", "thin-row\tRook\tdead\n", SequelName);
        CollectionAssert.AreEqual(new[] { "nothing left behind (1 settled)" }, Passes("--gaps"));
        StringAssert.EndsWith(Passes("--check")[^1], "; nothing left behind (1 settled)");
    }

    // ---------- --place, here, met and knows ----------

    /// <summary>
    /// Lines of a digest go word for word into a new place record, a minor row and a carried person's record, each with its
    /// scene and campaign, in an open campaign whose closing backup is gone; a rerun changes nothing.
    /// </summary>
    [TestMethod]
    public void DigestLinesGoIntoTheSequelsOwnFiles()
    {
        WriteSequel(_root, digest: true);
        foreach (string backup in Directory.EnumerateFiles(_root.Backups(ClosedName)))
            File.Delete(backup);
        _root.Write("records/isolde.json", Record("Isolde Vane", "npc-isolde.md", ("Who", "A bell-ringer.", "setup"), ("History", "s1: rang.", "setup")), SequelName);
        string[] lines =
        [
            "digests/grey-tarn/places.md:9\there\tThe Grey Tarn",
            "digests/grey-tarn/people.md:58\tmet\tthe ember witch",
            "digests/grey-tarn/people.md:68\tknows\tIsolde Vane\tOld Hesketh warned them that the ferry stops running",
        ];
        var placed = Place(lines);
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        StringAssert.StartsWith(placed.StdoutLines[0], "placed in ember-gate's own files: 3 facts (1 here, 1 met, 1 knows, 0 already there), ");
        CollectionAssert.AreEqual(new[] { "new: places/the-grey-tarn.json" }, placed.StdoutLines.Skip(1).ToArray());
        var places = Dmc.Retrieval.PlaceRecords.Read(_root.Campaign(SequelName));
        Assert.AreEqual("“The tarn froze solid for the first time in living memory forty winters ago. (grey-tarn s1.1)”", places[0].Record.Here[0].Text);
        Assert.AreEqual("grey-tarn s1.1", places[0].Record.Here[0].Source);
        var records = RecordFiles.Read(_root.Campaign(SequelName));
        var witch = records.Minor!.Rows.Single(r => r.Name == "The Ember Witch");
        StringAssert.Contains(witch.Met, "killed by Rook and Sela in her hut”; “grey-tarn s2: died in her hut; her curse struck Sela as she fell.”");
        Assert.AreEqual("grey-tarn s1", witch.Source, "the row's source stays");
        var isolde = records.Records.Single(r => r.Person == "Isolde Vane");
        CollectionAssert.AreEqual(new[] { "Who", "Relationships", "History" }, isolde.Lists.Select(l => l.List).ToArray(), "history stays last");
        Assert.AreEqual("Old Hesketh: “Old Hesketh warned them that the ferry stops running after the first deep snow.”", isolde.Lists[1].Text, "the whole sentence, and whose line it is");
        Assert.AreEqual("grey-tarn s2.1", isolde.Lists[1].Source, "the scene is the whole line's");
        string[] before = Snapshot();
        StringAssert.Contains(Place(lines).StdoutLines[0], "3 facts (0 here, 0 met, 0 knows, 3 already there), 0 tokens more");
        CollectionAssert.AreEqual(before, Snapshot());
    }

    /// <summary>Each line that cannot go into the sequel's own files is refused with its reason, and nothing is written, not even the good ones.</summary>
    [TestMethod]
    public void EachBadLineForTheSequelsOwnFilesIsRefused()
    {
        WriteSequel(_root, digest: true);
        _root.Write("digests/grey-tarn/world.md", "# World of grey-tarn\n\n## Lore\n\n- " + new string('x', 401) + " (s1)\n- No scene is given for this one.\n", SequelName);
        string[] before = Snapshot();
        var result = Place(
            "digests/grey-tarn/places.md:9\there\tThe Grey Tarn",
            "text\tmet\tRook",
            "digests/grey-tarn/secrets.md:5\tmet\tRook",
            "digests/other/places.md:5\there\tTarnhold",
            "digests/grey-tarn/places.md:8\there\tTarnhold",
            "digests/grey-tarn/world.md:5\there\tTarnhold",
            "digests/grey-tarn/places.md:9\there\tTarnhold\tThe tarn melted all at once",
            "digests/grey-tarn/world.md:6\tknows\tRook",
            "story/sessions/session-001.md:3\tmet\tRook");
        Assert.AreEqual(1, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            "refused: line 2: not an address: text (give path:N or path:N-M; a fact in met is copied, never written)",
            "refused: line 3: digests/grey-tarn/secrets.md is no subject's file of a digest (people, places, factions, items or world; a secret goes in story/secrets.json)",
            "refused: line 4: no file digests/other/places.md in ember-gate",
            "refused: line 5: digests/grey-tarn/places.md:8: no line to copy there",
            "refused: line 6: digests/grey-tarn/world.md:5 is 416 characters: name the words to copy in a fourth column, 400 at most",
            "refused: line 7: digests/grey-tarn/places.md:9 does not say \"The tarn melted all at once\": copy its words as they are",
            "refused: line 8: digests/grey-tarn/world.md:6: no scene is known for it, and an entry of a record needs one: place it as met on the other person's row, or choose another line",
            "refused: line 9: story/sessions/session-001.md is not a digest's file or an accounted file of grey-tarn",
        }, result.StdoutLines);
        CollectionAssert.AreEqual(before, Snapshot());
        result = Place("digests/grey-tarn/places.md:9\there\tThe Grey Tarn", "digests/grey-tarn/people.md:58\tmet\tNobody", "digests/grey-tarn/people.md:58\tknows\tRook");
        CollectionAssert.AreEqual(new[]
        {
            "refused: line 2: no row for Nobody in records/minor-npcs.json: add one first, as records-format.md says",
            "refused: line 3: Rook has a row, not a record: use met",
        }, result.StdoutLines);
        CollectionAssert.AreEqual(before, Snapshot());
    }

    /// <summary>
    /// A record's entry copied from the closed campaign keeps the scene of its own source, which may be of a campaign before
    /// it, and so does the digest's copy of that line, whose words do not say which campaign <c>s2.1</c> is of.
    /// </summary>
    [TestMethod]
    public void AnEntryKeepsTheSceneOfItsOwnSource()
    {
        WriteSequel(_root, beforeClose: closed => File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(closed, "records")).FullName, "isolde.json"),
            Record("Isolde Vane", "npc-isolde.md", ("History", "s2.1: hid Hesketh from the watch.", "old-bell s2.1"))));
        Passes("--start");
        int line = Array.FindIndex(File.ReadAllLines(Path.Combine(_root.Campaign(ClosedName), "records", "isolde.json")), l => l.Contains("hid Hesketh", StringComparison.Ordinal)) + 1;
        _root.Write("records/minor-npcs.json", """{ "minor": [{ "name": "Isolde Vane", "pronouns": "she/her", "met": "grey-tarn s1", "source": "setup" }] }""", SequelName);
        _root.Write("digests/grey-tarn/people.md", "# People\n\n## Isolde Vane\n\n- s2.1: hid Hesketh from the watch.\n", SequelName);
        var placed = Place($"records/isolde.json:{line}\tmet\tIsolde Vane", "digests/grey-tarn/people.md:5\there\tThe watch-house");
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        StringAssert.Contains(_root.Read("records/minor-npcs.json", SequelName), "“s2.1: hid Hesketh from the watch.” (old-bell s2.1)");
        Assert.AreEqual("old-bell s2.1", Dmc.Retrieval.PlaceRecords.Read(_root.Campaign(SequelName))[0].Record.Here[0].Source);
    }

    /// <summary>
    /// A part of a line is copied as the whole sentences around it, with what the line opens with and whose heading it is
    /// under before it, so a fact on another person's row still says whom it is about; the scene is the nearest before it.
    /// Sentences too long for a line give way to the clause between two semicolons, and that to the words alone, their cuts marked.
    /// </summary>
    [TestMethod]
    [DataRow("- **At the well** (s1.1): kept watch; broke the rope with one pull; Rook laughed. Then rain.", "broke the rope with one", "Marta Greel, At the well: “kept watch; broke the rope with one pull; Rook laughed.” (grey-tarn s1.1)")]
    [DataRow("- **At the well** (s1.1): LONG; broke the rope with one pull; Rook laughed.", "broke the rope with one", "Marta Greel, At the well: “broke the rope with one pull” (grey-tarn s1.1)")]
    [DataRow("- s1.2: lit the lamp. s2.1: sold the boat to Mr. Crane for \"a song. And a hat\" (cheap). Slept.", "sold the boat to Mr. Crane", "Marta Greel: “grey-tarn s2.1: sold the boat to Mr. Crane for \"a song. And a hat\" (cheap).”")]
    [DataRow("- **Rook** owes her 40 gp for the crossing (s1.2).", "40 gp for the crossing", "Marta Greel: “**Rook** owes her 40 gp for the crossing (grey-tarn s1.2).”")]
    [DataRow("| Marta Greel | ferrywoman; counts twice | the ferry | s1.2 |", "ferrywoman; counts twice", "Marta Greel: “ferrywoman; counts twice” (grey-tarn s1.2)")]
    [DataRow("- s1.2: LONG kept the ferry running all winter LONG.", "kept the ferry running all winter", "Marta Greel: “…kept the ferry running all winter…” (grey-tarn s1.2)")]
    [DataRow("- s1.2: lit the lamp. s2.1: sold the boat. She wept for a whole week afterwards. End.", "She wept for a whole week", "Marta Greel: “She wept for a whole week afterwards.” (grey-tarn s2.1)")]
    [DataRow("- s1.1: She said “I will go. Come with me to the old mill at dawn.” and left. Then rain.", "Come with me to the old mill", "Marta Greel: “grey-tarn s1.1: She said \"I will go. Come with me to the old mill at dawn.\" and left.”")]
    public void APartIsCopiedAsWholeSentencesThatSayWhomTheyAreAbout(string line, string words, string expected)
    {
        WriteSequel(_root, digest: true);
        _root.Write("digests/grey-tarn/people.md", $"# People\n\n## Marta Greel (the ferry)\n\n{line.Replace("LONG", string.Join(' ', Enumerable.Repeat("snow", 90)), StringComparison.Ordinal)}\n", SequelName);
        var placed = Place($"digests/grey-tarn/people.md:5\tmet\tThe Ember Witch\t{words}");
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        string met = RecordFiles.Read(_root.Campaign(SequelName)).Minor!.Rows.Single(r => r.Name == "The Ember Witch").Met!;
        StringAssert.EndsWith(met, "; " + expected);
    }

    /// <summary>A line under the heading of someone whose name only holds the other's says whose it is; one under the person's own heading, a place after a comma, does not.</summary>
    [TestMethod]
    [DataRow("The Ember Witch's mother", "The Ember Witch's mother: “Broke the rope with one pull (grey-tarn s1.1).”")]
    [DataRow("Ember Witch, the hut", "“Broke the rope with one pull (grey-tarn s1.1).”")]
    public void ANameInsideAnotherIsAnotherPerson(string heading, string expected)
    {
        WriteSequel(_root, digest: true);
        _root.Write("digests/grey-tarn/people.md", $"# People\n\n## {heading}\n\n- Broke the rope with one pull (s1.1).\n", SequelName);
        var placed = Place("digests/grey-tarn/people.md:5\tmet\tThe Ember Witch");
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        StringAssert.EndsWith(RecordFiles.Read(_root.Campaign(SequelName)).Minor!.Rows.Single(r => r.Name == "The Ember Witch").Met, "; " + expected);
    }

    /// <summary>A mistake already in a person's history does not refuse a fact that goes in before it, and stays the full save's to mend.</summary>
    [TestMethod]
    public void AnOldMistakeOnARecordDoesNotRefuseANewFact()
    {
        WriteSequel(_root, digest: true);
        _root.Write("records/isolde.json", Record("Isolde Vane", "npc-isolde.md", ("Who", "A bell-ringer.", "setup"), ("History", "s99.9: rang.", "s99.9")), SequelName);
        var placed = Place("digests/grey-tarn/people.md:68\tknows\tIsolde Vane");
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        Assert.AreEqual("Relationships", RecordFiles.Read(_root.Campaign(SequelName)).Records.Single(r => r.Person == "Isolde Vane").Lists[1].List);
    }

    /// <summary>A placement file with nothing to place places nothing.</summary>
    [TestMethod]
    public void AFileOfCommentsPlacesNothing()
    {
        WriteSequel(_root, digest: true);
        string[] before = Snapshot();
        var placed = Place("# nothing yet", "");
        Assert.AreEqual(0, placed.ExitCode, placed.ToString());
        StringAssert.StartsWith(placed.StdoutLines[0], "placed digests/grey-tarn/: 0 lines");
        CollectionAssert.AreEqual(before, Snapshot());
    }

    // ---------- --gaps --text ----------

    /// <summary>
    /// <c>--gaps --text</c> prints the first gaps with their digest lines whole, as many as fit in one answer, and says how
    /// many are left; a gap longer than an answer is alone in it, cut between two lines, and says where to read on. It
    /// writes nothing, and says <c>nothing left behind</c> when the list is empty.
    /// </summary>
    [TestMethod]
    public void GapsPrintTheirLinesAPageAtATime()
    {
        WriteSequel(_root, digest: true);
        CollectionAssert.AreEqual(new[] { "nothing left behind" }, Passes("--gaps", "--text"));
        static string Row(string name) => $$"""{ "name": "{{name}}", "pronouns": "she/her", "met": "grey-tarn s1", "source": "setup" }""";
        _root.Write("records/minor-npcs.json", $$"""{ "minor": [{{Row("Ada Fenn")}}, {{Row("Bess Oake")}}, {{Row("Cora Pell")}}] }""", SequelName);
        string filler = new('x', 9_000);
        _root.Write("digests/grey-tarn/people.md", "# People\n\n## Ada Fenn\n\n- s1: one.\n\n- s2: two.\n\n## Bess Oake\n\n"
            + string.Concat(Enumerable.Range(1, 4).Select(i => $"- s{i}: {filler}\n")) + "\n## Cora Pell\n\n- s1: three.\n", SequelName);
        string[] before = Snapshot();
        CollectionAssert.AreEqual(new[]
        {
            "thin-row: Ada Fenn (met: grey-tarn s1)", "digests/grey-tarn/people.md:5: - s1: one.", "digests/grey-tarn/people.md:7: - s2: two.",
            "(2 more: place or settle these, then run it again)",
        }, Passes("--gaps", "--text"));
        CollectionAssert.AreEqual(before, Snapshot());
        _root.Write("digests/settled.tsv", "thin-row\tAda Fenn\tgone\n", SequelName);
        var page = Passes("--gaps", "--text");
        Assert.HasCount(5, page);
        Assert.AreEqual($"digests/grey-tarn/people.md:12: - s2: {filler}", page[2]);
        Assert.AreEqual("(the rest does not fit here: read digests/grey-tarn/people.md:13-14 with the Read tool)", page[3]);
        Assert.AreEqual("(1 more: place or settle these, then run it again)", page[4]);
        _root.Write("digests/settled.tsv", "no-such\tAda Fenn\tgone\n", SequelName);
        StringAssert.StartsWith(Passes("--gaps", "--text").Single(), "digests/settled.tsv line 1: give a kind");
    }

    // ---------- --start --carry ----------

    /// <summary>Gives the closed campaign records for Rook, with an archive, two secrets and a settled gap, in place of Rook's Markdown sheet.</summary>
    /// <param name="closed">The closed campaign's folder.</param>
    static void Recorded(string closed)
    {
        string records = Directory.CreateDirectory(Path.Combine(closed, "records")).FullName;
        File.Delete(Path.Combine(closed, "character-sheets", "pc-rook.md"));
        File.WriteAllText(Path.Combine(records, "rook.json"), Record("Rook", "pc-rook.md",
            ("Who", "A deserter.", "setup"), ("History", "s1: bought a spear (s1.2).", "s1.2"), ("History", "Kept from before.", "player: \\\"s1 was fun\\\""), ("History", "s3: slept.", "s3")));
        File.WriteAllText(Path.Combine(records, "rook-history.json"),
            "{\n  \"person\": \"Rook\",\n  \"archive\": \"pc-rook-history.md\",\n  \"lists\": [\n    { \"list\": \"History\", \"text\": \"s1.1: came in from the rain.\", \"source\": \"s1.1\" }\n  ]\n}\n");
        File.WriteAllText(Path.Combine(closed, "story", "secrets.json"), """{ "secrets": [{ "text": "Marta is her sister (s2.1).", "about": ["Marta Greel"], "knownBy": [], "source": "s2.1" }] }""");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(closed, "digests")).FullName, "settled.tsv"), "no-place\tThe attic\tgone\n");
    }

    /// <summary>
    /// <c>--start --carry</c> writes the Carried line, copies the person's record with every scene linked and its archive, and
    /// the secrets and settled gaps; a person whose sheet is Markdown is named to carry by hand; and a rerun changes nothing.
    /// </summary>
    [TestMethod]
    public void CarryCopiesTheRecordsTheSecretsAndTheSettledGaps()
    {
        WriteSequel(_root, beforeClose: Recorded);
        string[] lines = Passes("--start", "--carry", "rook; Sela Frostborn", "--history", "all");
        CollectionAssert.IsSubsetOf(new[]
        {
            "carry by hand: Sela Frostborn (their sheet is Markdown: the part that holds it writes their record)",
            "copied 1 records to ember-gate: rook.json",
            "copied grey-tarn's story/secrets.json to ember-gate (1 secrets)",
            "copied grey-tarn's digests/settled.tsv to ember-gate",
        }, lines, string.Join("\n", lines));
        StringAssert.Contains(_root.Read("digests/grey-tarn/index.md", SequelName), "- **Carried**: Rook, Sela Frostborn <!--");
        string record = _root.Read("records/rook.json", SequelName);
        StringAssert.Contains(record, "  \"person\": \"Rook\",\n  \"of\": \"grey-tarn\",\n");
        StringAssert.Contains(record, "{ \"key\": \"Status\", \"value\": \"alive (grey-tarn s2.1)\", \"source\": \"grey-tarn s2.1\" }");
        StringAssert.Contains(record, "\"text\": \"grey-tarn s1.1: came in from the rain.\", \"source\": \"grey-tarn s1.1\", \"section\": \"History\" }", "--history all brings the archive's entries too");
        StringAssert.Contains(record, "\"source\": \"player: \\\"s1 was fun\\\"\"", "the player's words are theirs");
        Assert.IsFalse(_root.Has("records/rook-history.json", SequelName), "nothing is left in the archive");
        StringAssert.Contains(_root.Read("story/secrets.json", SequelName), "\"Marta is her sister (grey-tarn s2.1).\"");
        Assert.AreEqual(0, DmcRunner.InProcess(["records", "check", SequelName]).ExitCode);
        string[] before = Snapshot();
        CollectionAssert.Contains(Passes("--start", "--carry", "Rook; Sela Frostborn"), "records/rook.json exists in ember-gate: left as it is");
        CollectionAssert.AreEqual(before, Snapshot());
    }

    /// <summary>An archive of the closed campaign with a comma too many still has each of its entries accounted for.</summary>
    [TestMethod]
    public void AnArchiveThatDoesNotReadIsStillAccounted()
    {
        WriteSequel(_root, beforeClose: closed =>
        {
            Recorded(closed);
            string archive = Path.Combine(closed, "records", "rook-history.json");
            File.WriteAllText(archive, File.ReadAllText(archive).Replace("\"s1.1\" }", "\"s1.1\" },", StringComparison.Ordinal));
        });
        Passes("--start");
        Assert.IsTrue(Passes("--list", "--all").Any(l => l.EndsWith("records/rook-history.json:5 | s1.1: came in from the rain.", StringComparison.Ordinal)));
    }

    /// <summary>A name no sheet has is refused with the names there are, before anything is written.</summary>
    [TestMethod]
    public void CarryRefusesANameThatHasNoSheet()
    {
        WriteSequel(_root);
        string[] before = Snapshot();
        var result = Sequel("--start", "--carry", "Rook; Marta Greel");
        Assert.AreEqual(1, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.Stderr, "dmc campaign: grey-tarn has no sheet titled Marta Greel: --carry takes ");
        CollectionAssert.AreEqual(before, Snapshot());
    }

    // ---------- --history ----------

    /// <summary>
    /// The history older than the last sessions of the whole story moves to the archive and comes back byte for byte: the last
    /// two sessions are the sequel's own and the closed campaign's third; an entry with no scene goes with the old ones around
    /// it, and an old entry written after a recent one stays.
    /// </summary>
    [TestMethod]
    public void OldHistoryGoesToTheArchiveAndComesBackTheSame()
    {
        WriteSequel(_root, digest: true);
        _root.Write("story/sessions/session-001.md", "# Session 1\n", SequelName);
        string written = Record("Isolde Vane", "npc-isolde.md", ("Who", "A bell-ringer.", "setup"), ("History", "Rang the bell; \\\"once\\\".", "grey-tarn s1"), ("History", "Undated.", "setup"),
            ("History", "Rested.", "grey-tarn s2.1"), ("History", "Undated too.", "inference"), ("History", "Woke.", "grey-tarn s3"), ("History", "Told of the flood.", "grey-tarn s1"), ("History", "Sang.", "s1.1"));
        _root.Write("records/isolde.json", written, SequelName);
        string[] moved = Passes("--history", "2");
        Assert.HasCount(1, moved);
        StringAssert.StartsWith(moved[0], "moved 3 history entries older than the last 2 sessions to records/<name>-history.json: Isolde Vane 3 (");
        StringAssert.EndsWith(moved[0], "undo: dmc campaign sequel ember-gate --history all)");
        var records = RecordFiles.Read(_root.Campaign(SequelName));
        CollectionAssert.AreEqual(new[] { "A bell-ringer.", "Undated too.", "Woke.", "Told of the flood.", "Sang." }, records.Records.Single(r => r.Person == "Isolde Vane").Lists.Select(l => l.Text).ToArray());
        CollectionAssert.AreEqual(new[] { "Rang the bell; \"once\".", "Undated.", "Rested." }, records.Archives.Single().Entries.Select(l => l.Text).ToArray());
        Assert.AreEqual("npc-isolde-history.md", records.Archives.Single().Archive);
        CollectionAssert.AreEqual(new[] { "no history older than the last 2 sessions in ember-gate" }, Passes("--history", "2"));
        StringAssert.StartsWith(Passes("--history", "all")[0], "put back 3 archived entries in ember-gate: Isolde Vane 3 (");
        Assert.AreEqual(written, _root.Read("records/isolde.json", SequelName));
        Assert.IsFalse(_root.Has("records/isolde-history.json", SequelName));
        CollectionAssert.AreEqual(new[] { "no archived history to put back in ember-gate" }, Passes("--history", "all"));
    }

    /// <summary>
    /// <c>--history all</c> puts back every entry of an archive, under its own section, and finds an archive by the person it
    /// names when its file is named otherwise (plan 402, the code review of PR #410). One that does not read, or that is of
    /// no one with a sheet, is named and left alone.
    /// </summary>
    [TestMethod]
    public void EveryArchivedEntryGoesBackAndWhatIsLeftIsNamed()
    {
        WriteSequel(_root, digest: true);
        _root.Write("records/isolde.json", Record("Isolde Vane", "npc-isolde.md", ("Who", "A bell-ringer.", "setup")), SequelName);
        _root.Write("records/isolde-vane-history.json", """{ "person": "Isolde Vane", "archive": "npc-isolde-history.md", "lists": [{ "list": "What has happened", "text": "Is a ghost.", "source": "setup" }, { "list": "History", "text": "Rang.", "source": "setup" }] }""", SequelName);
        _root.Write("records/odo.json", Record("Odo", "npc-odo.md", ("History", "Rowed.", "grey-tarn s1")), SequelName);
        _root.Write("records/odo-history.json", "{", SequelName);
        _root.Write("records/perrin-history.json", """{ "person": "Perrin", "archive": "npc-perrin-history.md", "lists": [{ "list": "History", "text": "Baked.", "source": "setup" }] }""", SequelName);
        string[] lines = Passes("--history", "all");
        Assert.HasCount(3, lines, string.Join("\n", lines));
        StringAssert.StartsWith(lines[0], "records/odo-history.json: not valid JSON");
        Assert.AreEqual("left: records/perrin-history.json, 1 entries: no sheet in records/ is Perrin's", lines[1]);
        StringAssert.StartsWith(lines[2], "put back 2 archived entries in ember-gate: Isolde Vane 2 (");
        string sheet = _root.Read("records/isolde.json", SequelName);
        StringAssert.Contains(sheet, "\"text\": \"Is a ghost.\", \"source\": \"setup\", \"section\": \"What has happened\"");
        StringAssert.Contains(sheet, "\"text\": \"Rang.\", \"source\": \"setup\", \"section\": \"History\"");
        Assert.IsFalse(_root.Has("records/isolde-vane-history.json", SequelName));
        Assert.IsTrue(_root.Has("records/perrin-history.json", SequelName));
    }

    /// <summary>
    /// <c>--history all</c> leaves an archive whose shape is wrong and says why, puts back both archives of one person, the
    /// one the sheet's file names last, and gives an archive to one record only: of the person it names, whatever its file's
    /// name, and of two such the one it is named for. No case stops it, so the people after it get theirs.
    /// </summary>
    [TestMethod]
    public void AnOddArchiveStopsNoOneElsesFromGoingBack()
    {
        static string Archive(string person, string entries) => $$"""{ "person": "{{person}}", "archive": "npc-x-history.md"{{entries}} }""";
        static string Entry(string text) => $$""", "lists": [{ "list": "History", "text": "{{text}}", "source": "setup" }]""";
        WriteSequel(_root, digest: true);
        foreach (string name in new[] { "Abe", "Bea", "Cal", "Dot", "Zed" })
            _root.Write($"records/{name.ToLowerInvariant()}.json", Record(name, $"npc-{name.ToLowerInvariant()}.md", ("History", "Now.", "setup")), SequelName);
        _root.Write("records/dot-younger.json", Record("Dot", "npc-dot-younger.md", ("History", "Now.", "setup")), SequelName);
        _root.Write("records/abe-history.json", Archive("Abe", ", \"lists\": [{ \"text\": \"Lost its list.\", \"source\": \"setup\" }]"), SequelName);
        _root.Write("records/bea-history.json", Archive("Bea", ""), SequelName);
        _root.Write("records/a-cal-history.json", Archive("Cal", Entry("First.")), SequelName);
        _root.Write("records/cal-history.json", Archive("Cal", Entry("Second.")), SequelName);
        _root.Write("records/dot-younger-history.json", Archive("Dot", Entry("The younger.")), SequelName);
        _root.Write("records/zed-history.json", Archive("Zed", Entry("Last.")), SequelName);
        _root.Write("records/zed-ash.json", Record("Zed Ash", "npc-zed-ash.md", ("History", "Now.", "setup")), SequelName);
        _root.Write("records/bea-ash.json", Record("Bea Ash", "npc-bea-ash.md", ("History", "Now.", "setup")), SequelName);
        _root.Write("records/bea-ash-history.json", Archive("Zed Ash", Entry("Not Bea's.")), SequelName);
        string[] lines = Passes("--history", "all");
        Assert.HasCount(2, lines, string.Join("\n", lines));
        Assert.AreEqual("left: records/abe-history.json, 1 entries: list 1: no list (the section it was moved from, such as History)", lines[0]);
        StringAssert.StartsWith(lines[1], "put back 5 archived entries in ember-gate: Cal 2, Dot 1, Zed Ash 1, Zed 1 (");
        StringAssert.Contains(_root.Read("records/zed-ash.json", SequelName), "Not Bea's.");
        string cal = _root.Read("records/cal.json", SequelName);
        int[] places = [.. new[] { "First.", "Second.", "Now." }.Select(text => cal.IndexOf($"\"{text}\"", StringComparison.Ordinal))];
        Assert.IsTrue(places[0] > 0 && places[0] < places[1] && places[1] < places[2], cal);
        StringAssert.Contains(_root.Read("records/dot-younger.json", SequelName), "The younger.");
        Assert.DoesNotContain("The younger.", _root.Read("records/dot.json", SequelName));
        Assert.IsFalse(_root.Has("records/a-cal-history.json", SequelName) || _root.Has("records/cal-history.json", SequelName));
    }

    /// <summary><c>--history N</c> moves nothing into an archive whose shape is wrong, since <c>all</c> could not bring it back, and says so; a sequel's start says so too.</summary>
    [TestMethod]
    public void NoHistoryGoesIntoAnArchiveThatCannotGiveItBack()
    {
        const string Broken = """{ "person": "Isolde Vane", "archive": "npc-isolde-history.md", "lists": [{ "list": "History", "source": "setup" }] }""";
        const string Left = "left: records/isolde-history.json, 1 entries: list 1: no text";
        WriteSequel(_root, digest: true);
        string sheet = Record("Isolde Vane", "npc-isolde.md", ("History", "Rang.", "grey-tarn s1"));
        _root.Write("records/isolde.json", sheet, SequelName);
        _root.Write("records/isolde-history.json", Broken, SequelName);
        string[] lines = Passes("--history", "1");
        CollectionAssert.Contains(lines, Left, string.Join("\n", lines));
        Assert.AreEqual(sheet, _root.Read("records/isolde.json", SequelName));
        Assert.AreEqual(Broken, _root.Read("records/isolde-history.json", SequelName));
        CollectionAssert.Contains(SequelHistory.Apply(_root.Campaign(SequelName), SequelName, SequelHistory.All, ["isolde.json"]), Left);
    }

    /// <summary>A closed campaign's history is never moved, nor is that of a campaign whose sheets are Markdown.</summary>
    [TestMethod]
    public void HistoryRefusesAClosedCampaignAndOneWithoutRecords()
    {
        WriteSequel(_root);
        var result = Sequel("--history", "all");
        Assert.AreEqual(1, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.Stderr, "dmc campaign: ember-gate has no records/: ");
        string[] before = DmcFolders.SnapshotAll(_root.Campaign(ClosedName));
        Assert.AreEqual(1, MigrationRoot.Run("sequel", ClosedName, "--history", "all").ExitCode);
        CollectionAssert.AreEqual(before, DmcFolders.SnapshotAll(_root.Campaign(ClosedName)));
    }

    // ---------- the JSON under them ----------

    /// <summary>An entry written over several lines is a unit as one on its own line is, on the line it opens (plan 399: 34 of a real campaign's 90 rows were not counted).</summary>
    [TestMethod]
    public void AnEntryOverSeveralLinesIsCounted()
    {
        const string Table = "{\n  \"minor\": [\n    {\n      \"name\": \"Tob\",\n      \"role\": \"ferryman\",\n      \"met\": \"s1\",\n      \"source\": \"s1\"\n    },\n    { \"name\": \"Nan\", \"role\": \"innkeeper\", \"source\": \"s2\" }\n  ]\n}\n";
        CollectionAssert.AreEqual(new (int, string, string?)[] { (3, "| Tob | ferryman | | | | s1 |", "s1"), (9, "| Nan | innkeeper | | | | |", "s2") }, SequelDigest.RecordUnits(Table));
    }

    /// <summary>An edit touches its entry and leaves the rest of the text as it was, in a list with entries, an empty one and a missing one.</summary>
    [TestMethod]
    public void ASpliceLeavesTheRestAsItWas()
    {
        const string Json = "{\n  \"person\": \"Éla “Bell” Vane\",\n  \"lists\": [\n    { \"text\": \"one\" },\n    { \"text\": \"two\",\n      \"source\": \"s1\" }\n  ],\n  \"rows\": []\n}\n";
        Assert.AreEqual(Json.Replace("\"two\"", "\"2 “é” \\\"x\\\"\"", StringComparison.Ordinal), RecordSplice.Set(Json, "lists", 1, "text", "2 “é” \"x\""));
        Assert.AreEqual(Json.Replace("\"one\" }", "\"one\", \"source\": \"s2\" }", StringComparison.Ordinal), RecordSplice.Set(Json, "lists", 0, "source", "s2"));
        string entry = RecordSplice.Entry(("text", "new"), ("source", ""));
        Assert.AreEqual("{ \"text\": \"new\" }", entry);
        foreach (int at in new[] { 0, 1, 2 })
            Assert.AreEqual(Json, RecordSplice.Remove(RecordSplice.Insert(Json, "lists", at, [entry, entry]), "lists", at, 2), $"at {at}");
        Assert.AreEqual(Json.Replace("[]", "[\n    { \"text\": \"new\" }\n  ]", StringComparison.Ordinal), RecordSplice.Insert(Json, "rows", 0, [entry]));
        Assert.AreEqual(Json.Replace("[]\n}", "[],\n  \"facts\": [\n    { \"text\": \"new\" }\n  ]\n}", StringComparison.Ordinal), RecordSplice.Insert(Json, "facts", 0, [entry]));
        Assert.AreEqual(Json, RecordSplice.Insert(RecordSplice.Remove(Json, "lists", 0, 2), "lists", 0, ["{ \"text\": \"one\" }", "{ \"text\": \"two\",\n      \"source\": \"s1\" }"]));
        Assert.IsNull(RecordSplice.Entries("{ \"lists\": [", "lists", out _));
    }
}
