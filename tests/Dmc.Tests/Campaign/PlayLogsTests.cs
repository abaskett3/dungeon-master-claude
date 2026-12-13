using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Dmc.Campaign;
using Dmc.Digest;
using Dmc.Tests.Support;

namespace Dmc.Tests.Campaign;

/// <summary>
/// Spec 062 (issue #353): a campaign's Claude Code play logs in its backups. Which sessions belong to a campaign; a backup
/// with <c>--play-logs</c> holds them, checked; a close holds them always and then removes the originals, except a session
/// that may still be running or that belongs to another open campaign too; a restore puts back what Claude Code's folder
/// lacks and removes nothing. Claude Code's folder is a temporary one, through <c>CLAUDE_CONFIG_DIR</c>.
/// </summary>
[TestClass]
public sealed class PlayLogsTests
{
    /// <summary>A moment well after every log is written, so no session counts as possibly running unless a test says so.</summary>
    static readonly DateTime Now = new(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>When the test logs were last written: a day before <see cref="Now"/>.</summary>
    static readonly DateTime Written = Now.AddDays(-1);

    /// <summary>A temporary DMC folder with the sample campaign and a temporary Claude Code folder beside it.</summary>
    sealed class Scene : IDisposable
    {
        /// <summary>The DMC folder.</summary>
        public MigrationRoot Root { get; } = new();

        /// <summary>The temporary Claude Code folder (<c>CLAUDE_CONFIG_DIR</c>).</summary>
        public string Config { get; } = DmcFolders.NewTemp();

        /// <summary>Makes the scene with the sample campaign written.</summary>
        public Scene()
        {
            Root.WriteCampaign();
            Directory.CreateDirectory(Projects);
        }

        /// <summary>Reads an environment variable: <c>CLAUDE_CONFIG_DIR</c> is <see cref="Config"/>, every other is unset.</summary>
        /// <param name="name">The variable.</param>
        public string? Environment(string name) => name == "CLAUDE_CONFIG_DIR" ? Config : null;

        /// <summary>The session log folder of the DMC folder.</summary>
        public string Projects => LogFolder.Of(Root.Folder, Environment);

        /// <summary>Writes a session log: one assistant line per tool call, with the DMC folder as its <c>cwd</c>.</summary>
        /// <param name="id">The session id.</param>
        /// <param name="calls">Each call's tool name and <c>file_path</c>.</param>
        /// <returns>The log's path.</returns>
        public string Log(string id, params (string Tool, string Path)[] calls) => LogAt(Path.Combine(Projects, id + ".jsonl"), calls);

        /// <summary>Writes a log at a path, as <see cref="Log"/> does.</summary>
        /// <param name="path">The log's path.</param>
        /// <param name="calls">Each call's tool name and <c>file_path</c>.</param>
        public string LogAt(string path, params (string Tool, string Path)[] calls)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var text = new StringBuilder();
            text.Append("{\"type\":\"user\",\"cwd\":").Append(JsonSerializer.Serialize(Root.Folder)).Append(",\"message\":{\"content\":\"hi\"}}\n");
            foreach (var (tool, file) in calls)
            {
                text.Append("{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":\"tool_use\",\"name\":").Append(JsonSerializer.Serialize(tool))
                    .Append(",\"input\":{\"file_path\":").Append(JsonSerializer.Serialize(file)).Append("}}]}}\n");
            }
            File.WriteAllText(path, text.ToString());
            File.SetLastWriteTimeUtc(path, Written);
            return path;
        }

        /// <summary>Writes a file of a session's file history.</summary>
        /// <param name="id">The session id.</param>
        /// <param name="name">The file's name.</param>
        /// <returns>The file's path.</returns>
        public string History(string id, string name)
        {
            string path = Path.Combine(Config, "file-history", id, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "an earlier copy");
            File.SetLastWriteTimeUtc(path, Written);
            return path;
        }

        /// <summary>A campaign file's full path, as a session would write it.</summary>
        /// <param name="relative">The path in the campaign.</param>
        /// <param name="name">The campaign.</param>
        public string In(string relative, string name = MigrationRoot.Name) => Path.Combine(Root.Campaign(name), relative);

        /// <inheritdoc />
        public void Dispose()
        {
            Root.Dispose();
            DmcFolders.Delete(Config);
        }
    }

    /// <summary>A session belongs to every campaign it wrote a file in; one that wrote to none belongs to the campaign it read at least 20 times and five times more than any other, and else to none.</summary>
    [TestMethod]
    public void ASessionBelongsToTheCampaignsItWroteToElseTheOneItReadFarMore()
    {
        using var s = new Scene();
        s.Root.WriteCampaign("other");
        s.Log("a-wrote", ("Read", s.In("story/canon.md")), ("Edit", s.In("story/canon.md")));
        s.Log("b-both", ("Write", s.In("game-state.md")), ("Write", s.In("game-state.md", "other")));
        s.Log("c-read", [.. Enumerable.Repeat(("Read", s.In("story/canon.md")), 20)]);
        s.Log("d-close", [.. Enumerable.Repeat(("Read", s.In("story/canon.md")), 20), .. Enumerable.Repeat(("Read", s.In("x.md", "other")), 5)]);
        s.Log("e-nothing", ("Read", Path.Combine(s.Root.Folder, "CLAUDE.md")));
        // A relative path is read against the session's cwd; on Windows, slashes either way and case do not matter.
        s.Log("f-relative", ("Write", "adventures/rorn/story/canon.md"));
        s.Log("g-case", ("Write", s.In("story/canon.md").ToUpperInvariant().Replace('\\', '/')));

        var sessions = PlayLogs.Sessions(s.Root.Folder, s.Environment, Now);
        var expected = new List<string> { "a-wrote: rorn", "b-both: other rorn", "c-read: rorn", "f-relative: rorn" };
        if (OperatingSystem.IsWindows())
            expected.Add("g-case: rorn");
        CollectionAssert.AreEqual(expected, sessions.Select(x => $"{x.Id}: {string.Join(' ', x.Campaigns)}").ToList());
    }

    /// <summary>A session's files are its log, its subagents' logs and its file history, and a subagent's write counts for the session.</summary>
    [TestMethod]
    public void ASessionTakesItsSubagentLogsAndFileHistory()
    {
        using var s = new Scene();
        s.Log("s1", ("Read", Path.Combine(s.Root.Folder, "CLAUDE.md")));
        // Only the subagent wrote to the campaign: the session is still the campaign's.
        s.LogAt(Path.Combine(s.Projects, "s1", "subagents", "agent-1.jsonl"), ("Write", s.In("story/canon.md")));
        File.WriteAllText(Path.Combine(s.Projects, "s1", "notes.json"), "{}");
        File.SetLastWriteTimeUtc(Path.Combine(s.Projects, "s1", "notes.json"), Written);
        s.History("s1", "abc@v1");

        var session = PlayLogs.Of(s.Root.Folder, MigrationRoot.Name, s.Environment, Now).Single();
        CollectionAssert.AreEqual(
            new[] { "projects/s1.jsonl", "projects/s1/notes.json", "projects/s1/subagents/agent-1.jsonl", "file-history/s1/abc@v1" },
            session.Files.Select(f => f.Path).ToArray());
        Assert.IsFalse(session.Recent);
        Assert.IsTrue(PlayLogs.Of(s.Root.Folder, MigrationRoot.Name, s.Environment, Written.AddMinutes(5)).Single().Recent);
    }

    /// <summary><c>backup --play-logs</c> writes a format 2 backup holding each of the campaign's session files under <c>play-logs/</c>, listed with size and SHA-256; a backup without them stays format 1.</summary>
    [TestMethod]
    public void ABackupWithPlayLogsHoldsThemCheckedAndIsFormatTwo()
    {
        using var s = new Scene();
        string log = s.Log("s1", ("Write", s.In("story/canon.md")));
        s.History("s1", "abc@v1");
        var result = CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now, playLogs: true, s.Environment);
        Assert.AreEqual(1, result.PlayLogs);

        var summary = ExportSummary.Open(s.Root.InBackups(result.FileName));
        Assert.AreEqual(2, summary.Manifest.FormatVersion);
        CollectionAssert.AreEqual(new[] { "projects/s1.jsonl", "file-history/s1/abc@v1" }, summary.Manifest.PlayLogs!.Select(f => f.Path).ToArray());
        PlayLogs.Check(summary);
        using (var zip = ZipFile.OpenRead(summary.Path))
        {
            using var reader = new StreamReader(zip.GetEntry("play-logs/projects/s1.jsonl")!.Open());
            Assert.AreEqual(File.ReadAllText(log), reader.ReadToEnd());
        }
        StringAssert.Contains(summary.ShowLines(s.Root.Folder).ToList()[1], "plus 2 play log files");
        Assert.IsTrue(File.Exists(log), "a backup removes nothing");

        // Without the option, the backup holds no logs and stays format 1, which every dmc reads.
        Assert.AreEqual(0, CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now.AddSeconds(1), environment: s.Environment).PlayLogs);
        var plain = ExportSummary.Open(s.Root.InBackups(BackupFolder.List(s.Root.Campaign(), MigrationRoot.Name)[^1].FileName));
        Assert.AreEqual(1, plain.Manifest.FormatVersion);
        Assert.IsNull(plain.Manifest.PlayLogs);
    }

    /// <summary>The command line takes <c>--play-logs</c> and its line counts the play logs it backed up.</summary>
    [TestMethod]
    public void TheCommandSaysHowManyPlayLogsItBackedUp()
    {
        using var s = new Scene();
        s.Log("s1", ("Write", s.In("story/canon.md")));
        s.Log("s2", ("Edit", s.In("game-state.md")));
        Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", s.Config);
        try
        {
            var result = MigrationRoot.Run("backup", MigrationRoot.Name, "--play-logs");
            Assert.AreEqual(0, result.ExitCode, result.ToString());
            StringAssert.Matches(result.StdoutLines.Single(), new System.Text.RegularExpressions.Regex(@"^backed up rorn: \d+ files and 2 play logs to exports/backups/rorn/rorn_backup_\d{14}\.zip$"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", null);
        }
    }

    /// <summary>A play log entry that does not match its manifest fails the check, naming it.</summary>
    [TestMethod]
    public void ADamagedPlayLogFailsTheCheck()
    {
        using var s = new Scene();
        s.Log("s1", ("Write", s.In("story/canon.md")));
        var result = CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now, playLogs: true, s.Environment);
        string path = s.Root.InBackups(result.FileName);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var entry = zip.GetEntry("play-logs/projects/s1.jsonl")!;
            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("play-logs/projects/s1.jsonl").Open());
            writer.Write("changed");
        }
        var e = Assert.ThrowsExactly<DmcException>(() => PlayLogs.Check(ExportSummary.Open(path)));
        Assert.AreEqual($"{path} is damaged: play-logs/projects/s1.jsonl does not match its manifest", e.Message);
    }

    /// <summary>The closing backup holds the campaign's play logs, and the close then removes them, except a session written in the last 10 minutes and one that also belongs to another open campaign.</summary>
    [TestMethod]
    public void ClosingHoldsTheLogsThenRemovesThemButNotARunningOrSharedSession()
    {
        using var s = new Scene();
        s.Root.WriteCampaign("other");
        string mine = s.Log("s1", ("Write", s.In("story/canon.md")));
        string sub = s.LogAt(Path.Combine(s.Projects, "s1", "subagents", "agent-1.jsonl"), ("Read", s.In("story/canon.md")));
        string history = s.History("s1", "abc@v1");
        string shared = s.Log("s2", ("Write", s.In("story/canon.md")), ("Write", s.In("x.md", "other")));
        string running = s.Log("s3", ("Write", s.In("game-state.md")));
        File.SetLastWriteTimeUtc(running, Now.AddMinutes(-2));
        string others = s.Log("s4", ("Write", s.In("x.md", "other")));

        var plan = CampaignCloser.Plan(s.Root.Folder, MigrationRoot.Name, Now, s.Environment);
        Assert.AreEqual((3, 1), (plan.PlayLogs, plan.ToRemove));
        var closed = CampaignCloser.Close(s.Root.Folder, MigrationRoot.Name, Now, s.Environment);
        Assert.AreEqual((3, 1, 0), (closed.PlayLogs, closed.Removed, closed.NotRemoved));

        var summary = ExportSummary.Open(s.Root.InBackups(closed.Backup));
        CollectionAssert.AreEquivalent(
            new[] { "projects/s1.jsonl", "projects/s1/subagents/agent-1.jsonl", "file-history/s1/abc@v1", "projects/s2.jsonl", "projects/s3.jsonl" },
            summary.Manifest.PlayLogs!.Select(f => f.Path).ToArray());
        foreach (string gone in new[] { mine, sub, history })
            Assert.IsFalse(File.Exists(gone), gone);
        Assert.IsFalse(Directory.Exists(Path.Combine(s.Projects, "s1")), "its emptied folder goes too");
        Assert.IsFalse(Directory.Exists(Path.Combine(s.Config, "file-history", "s1")));
        foreach (string kept in new[] { shared, running, others })
            Assert.IsTrue(File.Exists(kept), kept);

        // Once the other campaign closes too, its closing backup holds the shared session and removes it.
        var second = CampaignCloser.Close(s.Root.Folder, "other", Now.AddSeconds(1), s.Environment);
        Assert.AreEqual((2, 2), (second.PlayLogs, second.Removed));
        Assert.IsFalse(File.Exists(shared));
        Assert.IsTrue(File.Exists(running), "another campaign's close never removes a session it does not hold");
    }

    /// <summary>
    /// A session whose log grew after the close found it, as one left open in another terminal can, is kept, so nothing it
    /// wrote after the backup is lost; a session as it was found is removed.
    /// </summary>
    [TestMethod]
    public void ASessionThatGrewAfterItWasFoundIsKept()
    {
        using var s = new Scene();
        string grew = s.Log("s1", ("Write", s.In("story/canon.md")));
        string still = s.Log("s2", ("Write", s.In("game-state.md")));
        var sessions = PlayLogs.Of(s.Root.Folder, MigrationRoot.Name, s.Environment, Now);
        File.AppendAllText(grew, "{\"type\":\"user\"}\n");
        File.SetLastWriteTimeUtc(grew, Written);

        Assert.AreEqual((1, 1), PlayLogs.Remove(s.Root.Folder, sessions, MigrationRoot.Name, s.Environment));
        Assert.IsTrue(File.Exists(grew));
        Assert.IsFalse(File.Exists(still));
    }

    /// <summary>A log line whose block type or tool name is not a string is passed over, not a crash.</summary>
    [TestMethod]
    public void ALogLineOfAnOddShapeIsPassedOver()
    {
        using var s = new Scene();
        string log = s.Log("s1", ("Write", s.In("story/canon.md")));
        File.AppendAllText(log, "{\"type\":\"assistant\",\"message\":{\"content\":[{\"type\":1},{\"type\":\"tool_use\",\"name\":null,\"input\":{\"file_path\":\"x\"}}]}}\n");
        File.SetLastWriteTimeUtc(log, Written);

        Assert.AreEqual("s1", PlayLogs.Of(s.Root.Folder, MigrationRoot.Name, s.Environment, Now).Single().Id);
    }

    /// <summary>A campaign with no sessions closes with a format 1 closing backup and removes nothing.</summary>
    [TestMethod]
    public void ACampaignWithNoPlayLogsClosesAsBefore()
    {
        using var s = new Scene();
        var closed = CampaignCloser.Close(s.Root.Folder, MigrationRoot.Name, Now, s.Environment);
        Assert.AreEqual((0, 0), (closed.PlayLogs, closed.Removed));
        Assert.AreEqual(1, ExportSummary.Open(s.Root.InBackups(closed.Backup)).Manifest.FormatVersion);
    }

    /// <summary>A restore writes a session log that is missing or shorter on disk and any other missing file, and never removes or shortens one.</summary>
    [TestMethod]
    public void RestorePutsBackMissingAndShorterLogsAndRemovesNothing()
    {
        using var s = new Scene();
        string missing = s.Log("s1", ("Write", s.In("story/canon.md")));
        string grown = s.Log("s2", ("Write", s.In("story/canon.md")));
        string history = s.History("s1", "abc@v1");
        string shorter = s.Log("s3", ("Write", s.In("story/canon.md")), ("Write", s.In("game-state.md")));
        string text3 = File.ReadAllText(shorter);
        CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now, playLogs: true, s.Environment);

        File.Delete(missing);
        File.Delete(history);
        File.AppendAllText(grown, "{\"type\":\"user\"}\n");
        string text2 = File.ReadAllText(grown);
        File.WriteAllText(shorter, text3[..10]);
        string later = s.Log("s4", ("Write", s.In("story/canon.md")));

        var lines = CampaignRestorer.Run(s.Root.Folder, MigrationRoot.Name, null, yes: true, s.Environment);
        StringAssert.EndsWith(lines[^1], "; put back 3 play log files");
        Assert.IsTrue(File.Exists(missing));
        Assert.AreEqual("an earlier copy", File.ReadAllText(history));
        Assert.AreEqual(text2, File.ReadAllText(grown), "a longer log on disk is never replaced");
        Assert.AreEqual(text3, File.ReadAllText(shorter), "a shorter one is");
        Assert.IsTrue(File.Exists(later), "nothing is removed");
    }

    /// <summary>A play log path that is unsafe or outside <c>projects/</c> and <c>file-history/</c> is refused before anything is read.</summary>
    [TestMethod]
    [DataRow("../escape.jsonl", "contains ..")]
    [DataRow("other/s1.jsonl", "not under projects/ or file-history/")]
    public void APlayLogPathThatCouldEscapeIsRefused(string bad, string why)
    {
        using var s = new Scene();
        s.Log("s1", ("Write", s.In("story/canon.md")));
        var result = CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now, playLogs: true, s.Environment);
        string path = s.Root.InBackups(result.FileName);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var entry = zip.GetEntry("manifest.json")!;
            string manifest;
            using (var reader = new StreamReader(entry.Open()))
                manifest = reader.ReadToEnd();
            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry("manifest.json").Open());
            writer.Write(manifest.Replace("\"projects/s1.jsonl\"", JsonSerializer.Serialize(bad), StringComparison.Ordinal));
        }
        var e = Assert.ThrowsExactly<DmcException>(() => ExportSummary.Open(path));
        Assert.AreEqual($"{path} holds an entry that cannot be imported: play-logs/{bad} ({why})", e.Message);
    }

    /// <summary>An import of a backup with play logs writes the campaign only, and nothing to Claude Code's folder.</summary>
    [TestMethod]
    public void AnImportOfABackupWithPlayLogsTakesOnlyTheCampaign()
    {
        using var s = new Scene();
        s.Log("s1", ("Write", s.In("story/canon.md")));
        var result = CampaignBackup.Take(s.Root.Folder, MigrationRoot.Name, PruneMode.None, Now, playLogs: true, s.Environment);
        var import = MigrationRoot.Run("import", s.Root.InBackups(result.FileName), "--as", "rorn-copy");
        Assert.AreEqual(0, import.ExitCode, import.ToString());
        Assert.IsFalse(Directory.EnumerateFileSystemEntries(s.Root.Campaign("rorn-copy"), "*.jsonl", SearchOption.AllDirectories).Any());
    }
}
