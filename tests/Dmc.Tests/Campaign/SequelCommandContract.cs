using System.Text.RegularExpressions;
using Dmc.Campaign;
using Dmc.Tests.Support;
using static Dmc.Tests.Campaign.CampaignFixtures;

namespace Dmc.Tests.Campaign;

/// <summary>
/// What <c>dmc campaign sequel</c> prints, returns and writes (spec 011 contracts/campaign-sequel.md), checked twice (see the
/// two subclasses below): against the library code in this process, and against the published <c>dmc</c> binary. The
/// fixture campaign is set up and closed in this process; only the runs under test go through <see cref="Campaign"/>.
/// </summary>
public abstract partial class SequelCommandContract
{
    /// <summary>Run <c>dmc campaign</c> with these arguments.</summary>
    protected abstract ProcessResult Campaign(params string[] args);

    /// <summary>Runs <c>dmc campaign sequel ember-gate</c> with a form.</summary>
    /// <param name="args">The form and its options.</param>
    ProcessResult Sequel(params string[] args) => Campaign(["sequel", SequelName, .. args]);

    /// <summary>The started line.</summary>
    [GeneratedRegex(@"^started digests/grey-tarn/ \(spine: \d+ sessions, \d+ scenes; chain: (none|[a-z0-9-]+(, [a-z0-9-]+)*)\)$")]
    private static partial Regex Started();

    /// <summary>A line of <c>--list</c>.</summary>
    [GeneratedRegex(@"^unaccounted: [0-9a-f]{12} [^ ]+:\d+ \| .+$")]
    private static partial Regex Unaccounted();

    /// <summary><c>--start</c> prints the started line and the parts, and writes only under the sequel's <c>digests/</c>.</summary>
    [TestMethod]
    public void StartPrintsThePlanAndWritesOnlyTheDigest()
    {
        using var root = new MigrationRoot();
        WriteSequel(root);
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.IsTrue(Started().IsMatch(result.StdoutLines[0]), result.Stdout);
        Assert.AreEqual("part 1: player-options.md, story/dm-notes.md (the brief)", result.StdoutLines[1]);
        StringAssert.StartsWith(result.StdoutLines[2], "part 2: ");
        string digests = $"adventures/{SequelName}/digests/";
        var changed = DmcFolders.SnapshotAll(root.Folder).Except(before).ToList();
        Assert.IsNotEmpty(changed);
        Assert.IsTrue(changed.All(c => c.StartsWith(digests, StringComparison.Ordinal)), string.Join("\n", changed));
        Assert.IsEmpty(before.Except(DmcFolders.SnapshotAll(root.Folder)), "nothing removed or changed outside the digest");
    }

    /// <summary>The minor table the closed campaign holds in the tests of <c>--start</c>'s copy (spec 055).</summary>
    static readonly string MinorFixture = Path.Combine(Dmc.Tests.Support.TestEnv.Root, "tests", "Dmc.Tests", "Fixtures", "migrations", "013", "after", "records", "minor-npcs.json");

    /// <summary>
    /// Spec 055: <c>--start</c> copies the closed campaign's <c>records/minor-npcs.json</c> over the sequel's empty template
    /// table (which <c>dmc-new-campaign</c> writes first), naming the closed campaign in each scene source, and says so after the plan.
    /// </summary>
    [TestMethod]
    public void StartCopiesTheClosedCampaignsMinorTable()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "records"));
            File.Copy(MinorFixture, Path.Combine(campaign, "records", "minor-npcs.json"));
        });
        string template = Path.Combine(root.Campaign(SequelName), "records", "minor-npcs.json");
        Directory.CreateDirectory(Path.GetDirectoryName(template)!);
        File.Copy(Path.Combine(Dmc.Tests.Support.TestEnv.Root, "kit", "templates", "campaign", "records", "minor-npcs.json"), template);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"copied {ClosedName}'s records/minor-npcs.json to {SequelName}", result.StdoutLines[^1], result.Stdout);
        string copied = File.ReadAllText(template);
        StringAssert.Contains(copied, "\"Old Tob\"");
        StringAssert.Contains(copied, $"\"source\": \"{ClosedName} s1.1\"", "a scene of the closed campaign names it, so the sequel's check finds it");
        StringAssert.Contains(copied, $"\"met\": \"{ClosedName} s1.1\"");
        Assert.IsNull(Dmc.PersonRecords.RecordArchives.ParseMinor(copied, out _));
    }

    /// <summary>A sequel's own minor table with a row, which <c>--start</c> keeps.</summary>
    const string OwnTable = "{ \"notes\": [], \"minor\": [ { \"name\": \"Pell\", \"role\": \"a guard\", \"where\": \"the gate\", \"trait\": \"yawns\", \"attitude\": \"bored\", \"met\": \"s1.1\", \"source\": \"s1.1\" } ] }\n";

    /// <summary>Spec 055: a sequel whose minor table has rows keeps it, and <c>--start</c> says it left it.</summary>
    [TestMethod]
    public void StartLeavesTheSequelsOwnMinorTable()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "records"));
            File.Copy(MinorFixture, Path.Combine(campaign, "records", "minor-npcs.json"));
        });
        string own = Path.Combine(root.Campaign(SequelName), "records", "minor-npcs.json");
        Directory.CreateDirectory(Path.GetDirectoryName(own)!);
        File.WriteAllText(own, OwnTable);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"records/minor-npcs.json exists in {SequelName}: left as it is", result.StdoutLines[^1], result.Stdout);
        Assert.AreEqual(OwnTable, File.ReadAllText(own));
    }

    /// <summary>The promises ledger the closed campaign holds in the tests of <c>--start</c>'s copy (plan 393).</summary>
    static readonly string PromisesFixture = Path.Combine(Dmc.Tests.Support.TestEnv.Root, "tests", "Dmc.Tests", "Fixtures", "migrations", "019", "after", "story", "promises.json");

    /// <summary>
    /// Plan 393: <c>--start</c> copies the closed campaign's <c>story/promises.json</c> over the sequel's empty template
    /// ledger, naming the closed campaign in each scene source, and says so.
    /// </summary>
    [TestMethod]
    public void StartCopiesTheClosedCampaignsPromises()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "story"));
            File.Copy(PromisesFixture, Path.Combine(campaign, "story", "promises.json"));
        });
        string template = Path.Combine(root.Campaign(SequelName), "story", "promises.json");
        Directory.CreateDirectory(Path.GetDirectoryName(template)!);
        File.Copy(Path.Combine(Dmc.Tests.Support.TestEnv.Root, "kit", "templates", "campaign", "story", "promises.json"), template, overwrite: true);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"copied {ClosedName}'s story/promises.json to {SequelName}", result.StdoutLines[^1], result.Stdout);
        string copied = File.ReadAllText(template);
        StringAssert.Contains(copied, "always come back for her");
        StringAssert.Contains(copied, $"\"source\": \"{ClosedName} s1.3\"");
        Assert.IsNull(Dmc.Retrieval.Promises.Parse(copied, out var entries));
        Assert.HasCount(2, entries);
    }

    /// <summary>
    /// Plan 393, the code review of PR #394: a sequel whose ledger has entries keeps them and gains the closed campaign's,
    /// once; a second <c>--start</c> adds nothing.
    /// </summary>
    [TestMethod]
    public void StartAddsTheClosedCampaignsPromisesToTheSequelsOwn()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "story"));
            File.Copy(PromisesFixture, Path.Combine(campaign, "story", "promises.json"));
        });
        const string own = "{ \"promises\": [ { \"text\": \"Pell owes Wren a drink.\", \"about\": [\"Pell\"], \"source\": \"s1.1\" } ] }\n";
        string path = Path.Combine(root.Campaign(SequelName), "story", "promises.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, own);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"added 2 of {ClosedName}'s promises to story/promises.json in {SequelName}", result.StdoutLines[^1], result.Stdout);
        Assert.IsNull(Dmc.Retrieval.Promises.Parse(File.ReadAllText(path), out var entries));
        CollectionAssert.AreEqual(new[] { "Pell owes Wren a drink.", "Mara swore to Wren that she will always come back for her, wherever Wren goes.", "The ferrymen owe Wren a free crossing on any day she asks, for the flood." },
            entries.Select(e => e.Text).ToList());
        Assert.AreEqual($"{ClosedName} s1.3", entries[1].Source);
        var again = Sequel("--start");
        Assert.AreEqual($"story/promises.json in {SequelName} holds {ClosedName}'s promises: left as it is", again.StdoutLines[^1], again.Stdout);
    }

    /// <summary>The code review of PR #394: a closed ledger that does not read is not copied, and the line says why.</summary>
    [TestMethod]
    public void StartDoesNotCopyAClosedLedgerThatDoesNotRead()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign =>
        {
            Directory.CreateDirectory(Path.Combine(campaign, "story"));
            File.WriteAllText(Path.Combine(campaign, "story", "promises.json"), "{ \"promises\": [ { \"text\": \"x\", \"about\": [], \"source\": \"s1\" } ] }");
        });
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.StdoutLines[^1], $"{ClosedName}'s story/promises.json does not read, not copied: ");
        Assert.IsFalse(File.Exists(Path.Combine(root.Campaign(SequelName), "story", "promises.json")));
    }

    /// <summary>A closed campaign's place record with the source shapes play writes: compound, a chained campaign's, setup, a noted change, and scenes inside a text, one of a session the campaign has and one it has not.</summary>
    const string ClosedPlace = """
        {
          "name": "Pinebrook",
          "aliases": ["the village"],
          "parent": null,
          "kind": { "text": "a village; older than the war (s84), its mill burned in s1.2, s2; Old Mill s1 says so; the barn at the Old Mill (s3)", "source": "setup (the player); s2" },
          "neighbours": [
            { "place": "Riverhold", "direction": "north", "travel": "three days by wagon", "source": "player, 2026-12-12 (the gate book, s1.3)" }
          ],
          "here": [
            { "text": "a north gate", "source": "s1.3 (the gate book); old-mill s43.1, s44" },
            { "text": "the green", "source": "s3 (was s0)" }
          ],
          "map": "maps/pinebrook.json"
        }
        """;

    /// <summary>Writes a closed campaign's place records.</summary>
    /// <param name="campaign">The campaign's folder.</param>
    /// <param name="files">Each record's file name and text.</param>
    static void WritePlaces(string campaign, params (string File, string Text)[] files)
    {
        Directory.CreateDirectory(Path.Combine(campaign, "places"));
        foreach (var (file, text) in files)
            File.WriteAllText(Path.Combine(campaign, "places", file), text);
    }

    /// <summary>
    /// Plan 397: <c>--start</c> copies the closed campaign's place records, the closed campaign named on its own scenes
    /// and its setup, another campaign's scenes left alone, without the map; a second <c>--start</c> changes nothing.
    /// </summary>
    [TestMethod]
    public void StartCopiesTheClosedCampaignsPlaces()
    {
        using var root = new MigrationRoot();
        Directory.CreateDirectory(root.Campaign("old-mill"));
        WriteSequel(root, beforeClose: campaign => WritePlaces(campaign, ("pinebrook.json", ClosedPlace), ("riverhold.json", """{ "name": "Riverhold" }""")));
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual($"copied 2 of {ClosedName}'s place records to {SequelName}", result.StdoutLines[^1], result.Stdout);
        string path = Path.Combine(root.Campaign(SequelName), "places", "pinebrook.json");
        string copy = File.ReadAllText(path);
        Assert.AreEqual($$"""
            {
              "name": "Pinebrook",
              "aliases": ["the village"],
              "kind": { "text": "a village; older than the war (s84), its mill burned in {{ClosedName}} s1.2, s2; Old Mill s1 says so; the barn at the Old Mill ({{ClosedName}} s3)", "source": "{{ClosedName}} setup (the player); {{ClosedName}} s2" },
              "neighbours": [
                { "place": "Riverhold", "direction": "north", "travel": "three days by wagon", "source": "player, 2026-12-12 (the gate book, {{ClosedName}} s1.3)" }
              ],
              "here": [
                { "text": "a north gate", "source": "{{ClosedName}} s1.3 (the gate book); old-mill s43.1, s44" },
                { "text": "the green", "source": "{{ClosedName}} s3 (was s0)" }
              ]
            }

            """.Replace("\r\n", "\n"), copy);
        var again = Sequel("--start");
        Assert.AreEqual($"{SequelName} has {ClosedName}'s place records: left as they are", again.StdoutLines[^1], again.Stdout);
        Assert.AreEqual(copy, File.ReadAllText(path));
    }

    /// <summary>Plan 397: a place the sequel has a record for, by the name of either, is kept; another place's file name is not taken for it; a closed record that does not read is not copied, and the line says why.</summary>
    [TestMethod]
    public void StartKeepsTheSequelsOwnPlaces()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign => WritePlaces(campaign, ("bad.json", "{}"), ("pinebrook.json", ClosedPlace), ("mill.json", """{ "name": "Old Mill" }"""), ("hall.json", """{ "name": "The Gilded Hall", "aliases": ["Guildhall"] }""")));
        const string own = """{ "name": "the pinebrook", "here": [{ "text": "ash and one chimney", "source": "setup" }] }""";
        WritePlaces(root.Campaign(SequelName), ("start.json", own), ("mill.json", """{ "name": "Tarn Mill" }"""), ("guildhall.json", """{ "name": "Guildhall" }"""));
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            $"{ClosedName}'s places/bad.json does not read, not copied: places/bad.json: has no name",
            $"copied 1 of {ClosedName}'s place records to {SequelName} (already there: The Gilded Hall, Pinebrook)",
        }, result.StdoutLines[^2..].ToList(), result.Stdout);
        CollectionAssert.AreEquivalent(new[] { "guildhall.json", "mill.json", "mill-2.json", "start.json" },
            Directory.EnumerateFiles(Path.Combine(root.Campaign(SequelName), "places")).Select(f => Path.GetFileName(f)).ToList());
        Assert.AreEqual(own, File.ReadAllText(Path.Combine(root.Campaign(SequelName), "places", "start.json")));
    }

    /// <summary>Plan 397: a closed campaign whose folder name starts with a digit is named whole on a setup fact.</summary>
    [TestMethod]
    public void ANameThatStartsWithADigitIsCopiedWhole()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, beforeClose: campaign => WritePlaces(campaign, ("pinebrook.json", """{ "name": "Pinebrook", "here": [{ "text": "a green", "source": "s2; setup" }] }""")));
        const string digits = "3-kingdoms";
        Directory.Move(root.Campaign(ClosedName), root.Campaign(digits));
        File.Delete(Path.Combine(root.Campaign(digits), ".closed"));
        Assert.AreEqual(0, MigrationRoot.Run("close", digits, "--yes").ExitCode);
        root.Write("player-options.md", SequelOptions.Replace(ClosedName, digits, StringComparison.Ordinal), SequelName);
        var result = Sequel("--start");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.Contains(File.ReadAllText(Path.Combine(root.Campaign(SequelName), "places", "pinebrook.json")), "\"source\": \"3-kingdoms s2; 3-kingdoms setup\"");
    }

    /// <summary><c>--list</c>, <c>--check</c>, <c>--sample</c> and <c>--gaps</c> write nothing.</summary>
    [TestMethod]
    [DataRow("--gaps")]
    [DataRow("--list")]
    [DataRow("--check")]
    [DataRow("--sample")]
    public void TheOtherFormsWriteNothing(string form)
    {
        using var root = new MigrationRoot();
        WriteSequel(root, digest: true);
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        Sequel(form);
        CollectionAssert.AreEqual(before, DmcFolders.SnapshotAll(root.Folder));
    }

    /// <summary><c>--list</c> says <c>nothing unaccounted</c> on a finished digest, and <c>--check</c> passes with its one line.</summary>
    [TestMethod]
    public void AFinishedDigestListsNothingAndPasses()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, digest: true);
        var list = Sequel("--list");
        Assert.AreEqual(0, list.ExitCode, list.ToString());
        Assert.AreEqual("nothing unaccounted\n", list.Stdout);
        var check = Sequel("--check");
        Assert.AreEqual(0, check.ExitCode, check.ToString());
        StringAssert.Matches(check.StdoutLines.Single(), new Regex(@"^checked digests/grey-tarn/: [\d,]+ units \([\d,]+ copied, [\d,]+ merged, [\d,]+ dropped\), \d+ files, largest [\d.]+k? tokens; nothing left behind$"));
    }

    /// <summary><c>--list</c> stops at 40 lines, then <c>(+N more: --all)</c>; <c>--all</c> prints them all.</summary>
    [TestMethod]
    public void TheListStopsAtFortyUnlessAll()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, digest: true);
        File.Delete(Path.Combine(DigestFolder(root), "people.md"));
        var list = Sequel("--list");
        Assert.AreEqual(0, list.ExitCode, list.ToString());
        Assert.HasCount(41, list.StdoutLines);
        Assert.IsTrue(list.StdoutLines.Take(40).All(l => Unaccounted().IsMatch(l)), list.Stdout);
        var more = Regex.Match(list.StdoutLines[40], @"^\(\+(\d+) more: --all\)$");
        Assert.IsTrue(more.Success, list.StdoutLines[40]);

        var all = Sequel("--list", "--all");
        Assert.AreEqual(0, all.ExitCode, all.ToString());
        Assert.HasCount(40 + int.Parse(more.Groups[1].Value), all.StdoutLines);
        Assert.IsTrue(all.StdoutLines.All(l => Unaccounted().IsMatch(l)));

        var check = Sequel("--check");
        Assert.AreEqual(1, check.ExitCode, check.ToString());
        Assert.AreEqual($"unaccounted: {all.StdoutLines.Length} units (dmc campaign sequel {SequelName} --list)", check.StdoutLines[0]);
        Assert.AreEqual("dmc campaign: check failed: " + (check.StdoutLines.Length == 1 ? "1 problem" : $"{check.StdoutLines.Length} problems"), check.Stderr.TrimEnd());
    }

    /// <summary><c>--sample</c> prints its header, 20 facts and 5 people.</summary>
    [TestMethod]
    public void TheSamplePrintsItsHeaderFactsAndPeople()
    {
        using var root = new MigrationRoot();
        WriteSequel(root, digest: true);
        var result = Sequel("--sample", "--round", "3");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.Matches(result.StdoutLines[0], new Regex(@"^sample round 3 of digests/grey-tarn/ \(seed [0-9a-f]{16}\+3\): \d+ copied facts, \d+ session-only facts, 5 people$"));
        Assert.AreEqual(20, result.StdoutLines.Count(l => Regex.IsMatch(l, @"^fact \d+: \S+:\d+ \| ")));
        Assert.AreEqual(5, result.StdoutLines.Count(l => Regex.IsMatch(l, @"^person \d+: character-sheets/\S+ \| ")));
    }

    /// <summary>The six refusals, word for word, each one line on standard error and exit 1, in the contract's order.</summary>
    [TestMethod]
    [DataRow("closed", "ember-gate is closed: start a sequel to continue its story")]
    [DataRow("none", "ember-gate continues nothing: its Continues line is none")]
    [DataRow("open", "ember-gate continues open-tale, which is not closed: close it first with dmc-close-campaign")]
    [DataRow("missing", "grey-tarn's closing backup is missing: exports/backups/grey-tarn/<file> (it cannot be digested without it)")]
    [DataRow("damaged", "grey-tarn's closing backup fails its check: ")]
    [DataRow("changed", "grey-tarn has changed since it closed: run dmc campaign verify grey-tarn")]
    public void EachRefusalIsOneLineAndExitOne(string refusal, string message)
    {
        using var root = new MigrationRoot();
        WriteSequel(root, digest: true);
        string backup = root.InBackups(ClosedCampaign.Read(root.Campaign(ClosedName))!.Backup, ClosedName);
        switch (refusal)
        {
            case "closed":
                ClosedCampaign.Write(root.Campaign(SequelName), DateTime.UtcNow, "ember-gate_closed_20261112000000.zip");
                break;
            case "none":
                root.Write("player-options.md", SequelOptions.Replace(ClosedName + " <!--", "none <!--"), SequelName);
                break;
            case "open":
                root.WriteCampaign("open-tale");
                root.Write("player-options.md", SequelOptions.Replace(ClosedName + " <!--", "open-tale <!--"), SequelName);
                break;
            case "missing":
                File.Delete(backup);
                break;
            case "damaged":
                File.WriteAllText(backup, "not a zip file");
                break;
            default:
                File.AppendAllText(Path.Combine(root.Campaign(ClosedName), "story", "canon.md"), "- Added after the close. (s3)\n");
                break;
        }
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        foreach (string form in new[] { "--start", "--list", "--check", "--sample" })
        {
            var result = Sequel(form);
            if (form == "--start" && message.Contains("is missing", StringComparison.Ordinal))
            {
                // Spec 062: --start asks the player where the closing backup is, and writes nothing.
                Assert.AreEqual(0, result.ExitCode, result.ToString());
                string file = Path.GetFileName(backup);
                CollectionAssert.AreEqual(new[] { $"ask: {message.Replace("<file>", file)}. Where is {file}? yes: --backup <its path>" }, result.StdoutLines);
                continue;
            }
            Assert.AreEqual(1, result.ExitCode, $"{form}: {result}");
            Assert.AreEqual("", result.Stdout, form);
            string line = result.Stderr.TrimEnd();
            Assert.DoesNotContain("\n", line, "one line");
            StringAssert.StartsWith(line, "dmc campaign: " + message.Replace("<file>", Path.GetFileName(backup)), form);
        }
        CollectionAssert.AreEqual(before, DmcFolders.SnapshotAll(root.Folder), "a refusal writes nothing");
    }

    /// <summary>A usage mistake is one line and exit 2.</summary>
    [TestMethod]
    [DataRow("sequel ember-gate", "give one of --start, --list, --check, --sample, --place, --gaps or --history")]
    [DataRow("sequel ember-gate --start --check", "give one of --start, --list, --check, --sample, --place, --gaps or --history")]
    [DataRow("sequel ember-gate --check --place import/part-2.tsv", "give one of --start, --list, --check, --sample, --place, --gaps or --history")]
    [DataRow("sequel ember-gate --place", "argument --place: expected one argument")]
    [DataRow("sequel ember-gate --place import/part-2.tsv --all", "argument --all: only with --list or --gaps")]
    [DataRow("sequel ember-gate --check --history 5", "give one of --start, --list, --check, --sample, --place, --gaps or --history")]
    [DataRow("sequel ember-gate --gaps --carry Rook", "argument --carry: only with --start")]
    [DataRow("sequel ember-gate --check --split", "argument --split: only with --start")]
    [DataRow("sequel ember-gate --start --split", "argument --split: give --carry too, with everyone the story goes on with")]
    [DataRow("sequel ember-gate --start --carry ;", "argument --carry: give the characters' names, separated by ;")]
    [DataRow("sequel ember-gate --history 0", "argument --history: must be all or a whole number of sessions, 1 or more, not '0'")]
    [DataRow("sequel ember-gate --history some", "argument --history: must be all or a whole number of sessions, 1 or more, not 'some'")]
    [DataRow("sequel ember-gate --check --all", "argument --all: only with --list or --gaps")]
    [DataRow("sequel ember-gate --list --text", "argument --text: only with --gaps, without --all")]
    [DataRow("sequel ember-gate --gaps --text --all", "argument --text: only with --gaps, without --all")]
    [DataRow("sequel ember-gate --list --round 2", "argument --round: only with --sample")]
    [DataRow("sequel ember-gate --sample --round 0", "argument --round: must be a whole number of 1 or more, not '0'")]
    [DataRow("sequel ember-gate --sample --round two", "argument --round: must be a whole number of 1 or more, not 'two'")]
    [DataRow("sequel ember-gate --sample --round", "argument --round: expected one argument")]
    [DataRow("sequel --start", "the following arguments are required: name")]
    [DataRow("sequel ember-gate --start --yes", "unrecognized arguments: --yes")]
    public void AMistakeIsOneLineAndExitTwo(string line, string message)
    {
        using var root = new MigrationRoot();
        var result = Campaign(line.Split(' '));
        Assert.AreEqual(2, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout);
        Assert.AreEqual($"dmc campaign: {message}", result.Stderr.TrimEnd());
    }

    /// <summary><c>dmc campaign sequel --help</c> shows its forms (plan 399 added two), and names the placement file's columns (plan 357).</summary>
    [TestMethod]
    public void HelpNamesTheForms()
    {
        var result = Campaign("sequel", "--help");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        foreach (string form in new[] { "sequel NAME --start", "sequel NAME --list [--all]", "sequel NAME --check", "sequel NAME --sample [--round N]", "sequel NAME --place FILE", "sequel NAME --gaps [--all | --text]", "sequel NAME --history all|N" })
            StringAssert.Contains(result.Stdout, "dmc campaign " + form);
        StringAssert.Contains(result.Stdout, "path:N or path:N-M");
        StringAssert.Contains(result.Stdout, "world, secrets); the subject's heading; for text, the line to write; for secrets, its outcome last");
    }

    /// <summary>Writes a placement file in the sequel's <c>import/</c>.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="text">What it holds.</param>
    static void WritePlacement(MigrationRoot root, string text)
    {
        string file = Path.Combine(root.Campaign(SequelName), "import", "part-2.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>
    /// <c>--place</c> prints its placed line and the new subjects, exit 0, and writes only the digest's subject and secrets
    /// files (plan 357).
    /// </summary>
    [TestMethod]
    public void PlacePrintsWhatItPlacedAndWritesOnlyTheDigest()
    {
        using var root = new MigrationRoot();
        WriteSequel(root);
        Assert.AreEqual(0, Sequel("--start").ExitCode);
        WritePlacement(root, "story/canon.md:11-12\tpeople\tBrannoc Ashby\ntext\tsecrets\tMarta Greel\tShe rows at night, alone. (s2)\tnever revealed\n");
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        var result = Sequel("--place", "import/part-2.tsv");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            "placed digests/grey-tarn/: 3 lines (2 copied, 1 written, 0 already there)",
            "new: people.md: Brannoc Ashby",
            "new: secrets.md: Marta Greel",
        }, result.StdoutLines);
        Assert.AreEqual("", result.Stderr);
        var changed = DmcFolders.SnapshotAll(root.Folder).Except(before).Select(c => c.Split(' ')[0]).ToList();
        CollectionAssert.AreEquivalent(new[] { $"adventures/{SequelName}/digests/grey-tarn/people.md", $"adventures/{SequelName}/digests/grey-tarn/secrets.md" }, changed);
    }

    /// <summary><c>--place</c> with a bad line prints <c>refused:</c> lines, exits 1 with <c>place refused: N lines</c>, and writes nothing.</summary>
    [TestMethod]
    public void APlacementWithABadLineIsRefusedWhole()
    {
        using var root = new MigrationRoot();
        WriteSequel(root);
        Assert.AreEqual(0, Sequel("--start").ExitCode);
        WritePlacement(root, "story/canon.md:11\tpeople\tBrannoc Ashby\nstory/canon.md:11\tnpcs\tBrannoc Ashby\n");
        string[] before = DmcFolders.SnapshotAll(root.Folder);
        var result = Sequel("--place", "import/part-2.tsv");
        Assert.AreEqual(1, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { "refused: line 2: npcs is not a kind (give people, places, factions, items, world, secrets, here, met, knows)" }, result.StdoutLines);
        Assert.AreEqual("dmc campaign: place refused: 1 line", result.Stderr.TrimEnd());
        CollectionAssert.AreEqual(before, DmcFolders.SnapshotAll(root.Folder));
    }
}

/// <summary>The sequel tests against the library code, in this process.</summary>
[TestClass]
public sealed class SequelInProcessTests : SequelCommandContract
{
    /// <summary>Runs <c>dmc campaign</c> in this process.</summary>
    protected override ProcessResult Campaign(params string[] args) => DmcRunner.InProcess(["campaign", .. args]);
}

/// <summary>The sequel tests against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class SequelBlackBoxTests : SequelCommandContract
{
    /// <summary>Runs <c>dmc campaign</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult Campaign(params string[] args) => DmcRunner.BlackBox(["campaign", .. args]);
}
