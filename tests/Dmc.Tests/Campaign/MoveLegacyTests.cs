using Dmc.Campaign;
using Dmc.Tests.Support;

namespace Dmc.Tests.Campaign;

/// <summary>
/// Spec 062: a campaign's <c>backups/</c> from before it moves to <c>exports/backups/&lt;campaign&gt;/</c> the first time a
/// <c>dmc campaign</c>, <c>dmc calendar</c> or <c>dmc records</c> command runs, open and closed campaigns alike, never over a
/// file already there; and a sequel whose closed campaign's closing backup is nowhere dmc looks asks where it is.
/// </summary>
[TestClass]
public sealed class MoveLegacyTests
{
    /// <summary>Writes a file in a campaign's old <c>backups/</c>.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="file">The file's name.</param>
    /// <param name="text">What it holds.</param>
    /// <param name="name">The campaign.</param>
    static void Legacy(MigrationRoot root, string file, string text, string name = MigrationRoot.Name)
    {
        Directory.CreateDirectory(root.LegacyBackups(name));
        File.WriteAllText(Path.Combine(root.LegacyBackups(name), file), text);
    }

    /// <summary>Every campaign's old <c>backups/</c>, open or closed, moves to <c>exports/backups/&lt;campaign&gt;/</c>, and the emptied folder is removed.</summary>
    [TestMethod]
    public void EveryCampaignsBackupsMoveOpenOrClosedAndTheOldFolderGoes()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        root.WriteCampaign("shut");
        root.Write(".closed", "closed: 2026-11-11T18:00:00Z\nbackup: shut_closed_20261111180000.zip\n", "shut");
        Legacy(root, "rorn_backup_20261101120000.zip", "one");
        Legacy(root, "rorn_backup_20261101120000.zip.accounting.tsv", "# accounting");
        Legacy(root, "shut_closed_20261111180000.zip", "closing", "shut");

        CollectionAssert.AreEqual(
            new[] { "moved rorn's backups to exports/backups/rorn/", "moved shut's backups to exports/backups/shut/" },
            BackupFolder.MoveLegacy(root.Folder).Order(StringComparer.Ordinal).ToArray());
        Assert.AreEqual("one", File.ReadAllText(root.InBackups("rorn_backup_20261101120000.zip")));
        Assert.AreEqual("# accounting", File.ReadAllText(root.InBackups("rorn_backup_20261101120000.zip.accounting.tsv")));
        Assert.AreEqual("closing", File.ReadAllText(root.InBackups("shut_closed_20261111180000.zip", "shut")));
        Assert.IsFalse(Directory.Exists(root.LegacyBackups()));
        Assert.IsFalse(Directory.Exists(root.LegacyBackups("shut")), "a closed campaign's backups/ is not a campaign file");
        Assert.IsEmpty(BackupFolder.MoveLegacy(root.Folder), "a second run has nothing to move");
    }

    /// <summary>A file of the same name already in the new folder is never replaced; its twin stays in the old folder and is named.</summary>
    [TestMethod]
    public void AFileAlreadyThereIsNeverReplacedAndItsTwinStays()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        Directory.CreateDirectory(root.Backups());
        File.WriteAllText(root.InBackups("rorn_backup_20261101120000.zip"), "new");
        Legacy(root, "rorn_backup_20261101120000.zip", "old");
        Legacy(root, "rorn_backup_20261102120000.zip", "other");

        CollectionAssert.AreEqual(
            new[]
            {
                "moved rorn's backups to exports/backups/rorn/",
                "backups/rorn_backup_20261101120000.zip stays in adventures/rorn/: exports/backups/rorn/ has a file of that name",
            },
            BackupFolder.MoveLegacy(root.Folder).ToArray());
        Assert.AreEqual("new", File.ReadAllText(root.InBackups("rorn_backup_20261101120000.zip")));
        Assert.AreEqual("old", File.ReadAllText(Path.Combine(root.LegacyBackups(), "rorn_backup_20261101120000.zip")));
        Assert.AreEqual("other", File.ReadAllText(root.InBackups("rorn_backup_20261102120000.zip")));
    }

    /// <summary>A <c>dmc campaign</c> command moves old backups before its own work and says so on standard error.</summary>
    [TestMethod]
    public void ACampaignCommandMovesThemFirstAndSaysSo()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        string backup = root.Backup();
        Directory.Move(root.Backups(), root.LegacyBackups());

        var result = MigrationRoot.Run("backups", MigrationRoot.Name);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { "1 backups", backup }, result.StdoutLines, "standard output stays the verb's own");
        CollectionAssert.AreEqual(new[] { "moved rorn's backups to exports/backups/rorn/" }, result.StderrLines);
    }

    /// <summary>
    /// A restore refuses while the campaign's old <c>backups/</c> still holds a file that could not move, since the old
    /// campaign folder, and that file with it, is deleted once the restore is in place.
    /// </summary>
    [TestMethod]
    public void ARestoreRefusesWhileAnOldBackupStaysInTheCampaign()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        root.Backup();
        Legacy(root, "rorn.calendar-draft.md", "kept");

        var e = Assert.ThrowsExactly<DmcException>(() => CampaignRestorer.Run(root.Folder, MigrationRoot.Name, null, yes: true));
        Assert.AreEqual(
            "rorn cannot be restored: adventures/rorn/backups/ still holds files that could not move to exports/backups/rorn/: move them by hand first",
            e.Message);
        Assert.AreEqual("kept", File.ReadAllText(Path.Combine(root.LegacyBackups(), "rorn.calendar-draft.md")));
    }

    /// <summary>An export leaves out an old <c>backups/</c> folder that could not move.</summary>
    [TestMethod]
    public void AnExportNeverHoldsAnOldBackupsFolderThatCouldNotMove()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        Legacy(root, "stuck.zip", "x");
        var result = CampaignExporter.Export(root.Folder, new ExportRequest(MigrationRoot.Name, null, Force: false));
        Assert.IsFalse(ExportSummary.Open(result.Archive).Manifest.Files.Any(f => f.Path.StartsWith("backups/", StringComparison.Ordinal)));
    }

    /// <summary><c>sequel --start</c> asks where a missing closing backup is, and <c>--backup FILE</c> checks it, copies it in and goes on.</summary>
    [TestMethod]
    public void ASequelAsksWhereAMissingClosingBackupIsAndTakesItsAnswer()
    {
        using var root = new MigrationRoot();
        CampaignFixtures.WriteSequel(root);
        string file = ClosedCampaign.Read(root.Campaign(CampaignFixtures.ClosedName))!.Backup;
        string elsewhere = Path.Combine(root.Folder, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        File.Move(root.InBackups(file, CampaignFixtures.ClosedName), Path.Combine(elsewhere, file));

        var ask = MigrationRoot.Run("sequel", CampaignFixtures.SequelName, "--start");
        Assert.AreEqual(0, ask.ExitCode, ask.ToString());
        StringAssert.StartsWith(ask.StdoutLines.Single(), $"ask: {CampaignFixtures.ClosedName}'s closing backup is missing: ");
        Assert.IsFalse(Directory.Exists(Path.Combine(root.Campaign(CampaignFixtures.SequelName), "digests")), "asking writes nothing");

        File.Copy(Path.Combine(elsewhere, file), Path.Combine(elsewhere, "renamed.zip"));
        var wrong = MigrationRoot.Run("sequel", CampaignFixtures.SequelName, "--start", "--backup", Path.Combine(elsewhere, "renamed.zip"));
        Assert.AreEqual(1, wrong.ExitCode);
        Assert.AreEqual($"dmc campaign: renamed.zip is not {CampaignFixtures.ClosedName}'s closing backup: its mark names {file}", wrong.Stderr.TrimEnd());

        var start = MigrationRoot.Run("sequel", CampaignFixtures.SequelName, "--start", "--backup", Path.Combine(elsewhere, file));
        Assert.AreEqual(0, start.ExitCode, start.ToString());
        StringAssert.StartsWith(start.StdoutLines[0], "started ");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(elsewhere, file)), File.ReadAllBytes(root.InBackups(file, CampaignFixtures.ClosedName)), "copied in");
    }

    /// <summary><c>--backup</c> is a usage error with any sequel form but <c>--start</c>.</summary>
    [TestMethod]
    public void BackupIsOnlyForStart()
    {
        var result = MigrationRoot.Run("sequel", "x", "--list", "--backup", "f.zip");
        Assert.AreEqual(2, result.ExitCode);
        Assert.AreEqual("dmc campaign: argument --backup: only with --start", result.Stderr.TrimEnd());
    }
}
