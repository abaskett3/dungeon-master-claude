using Dmc.Campaign;
using Dmc.Tests.Support;
using static Dmc.Tests.Campaign.CampaignFixtures;

namespace Dmc.Tests.Campaign;

/// <summary>
/// <c>dmc campaign restore NAME [--from FILE] [--yes]</c> (contracts/campaign-commands.md § restore; research R9; spec FR-005g,
/// SC-009): a plan by default, the warning about changes since the migration was verified, a restore that makes the
/// campaign equal the backup file for file with the backups untouched, and recovery from an interrupted restore.
/// </summary>
[TestClass]
public sealed class RestoreTests
{
    /// <summary>A campaign at standard 1, the kit at 2, a backup taken; the campaign then changed as a migration would change it.</summary>
    static (MigrationRoot Root, string Backup) Migrated()
    {
        var root = new MigrationRoot();
        root.WriteCampaign();
        root.SetStandard("1\n");
        root.WriteMigrations(2, ["mix-tracker"]);
        string backup = root.Backup();
        root.Write("story/canon.md", root.Read("story/canon.md") + "- A new fact. (s3)\n");
        root.Write("story/dm-notes-archive.md", "# DM notes archive\n");
        return (root, backup);
    }

    /// <summary>Runs restore on the sample campaign.</summary>
    static ProcessResult Restore(params string[] extra) => MigrationRoot.Run(["restore", MigrationRoot.Name, .. extra]);

    /// <summary>The folders of <c>adventures/</c> whose names start with a dot: staging and aside folders.</summary>
    static string[] Dotted(MigrationRoot root) =>
        [.. Directory.GetDirectories(root.Adventures).Where(d => Path.GetFileName(d).StartsWith('.'))];

    /// <summary>The backups folder of the sample campaign as path and SHA-256 of each file, for "byte-identical" checks.</summary>
    static string[] BackupsSnapshot(MigrationRoot root) => DmcFolders.Snapshot(Path.Combine(root.Folder, "exports"), "backups");

    /// <summary>
    /// Leaves what a restore by a dmc before spec 062 left when killed after moving the campaign's <c>backups/</c> into its
    /// staging folder: the staging folder holding every file of the backups folder, which is then gone.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <returns>The staging folder.</returns>
    static string LegacyStaging(MigrationRoot root)
    {
        string staging = Path.Combine(root.Adventures, ".restore-rorn-0123abcd");
        Directory.CreateDirectory(staging);
        Directory.Move(root.Backups(), Path.Combine(staging, "backups"));
        return staging;
    }

    [TestMethod]
    public void WithoutYesItPrintsThePlanAndChangesNothing()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        string[] before = Snapshot(root.Adventures);
        var result = Restore();
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[]
        {
            $"restore rorn from {backup}: 1 files replaced, 1 removed, 0 added",
            "warning: rorn has changed since the backup (2 files): those changes will be lost",
            "confirm with --yes",
        }, result.StdoutLines);
        CollectionAssert.AreEqual(before, Snapshot(root.Adventures));
    }

    [TestMethod]
    public void AfterAPassingVerifyAndNoMorePlayThereIsNoWarning()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        CollectionAssert.AreEqual(new[] { $"restore rorn from {backup}: 1 files replaced, 1 removed, 0 added", "confirm with --yes" }, Restore().StdoutLines);
    }

    [TestMethod]
    public void PlayAfterTheVerifyIsWarnedAbout()
    {
        var (root, _) = Migrated();
        using var __ = root;
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        root.Write("game-state.md", root.Read("game-state.md") + "- **Gold**: 12 gp\n");
        CollectionAssert.Contains(Restore().StdoutLines, "warning: rorn has changed since the migration was verified (1 files): those changes will be lost");
    }

    /// <summary>
    /// After a passing verify, turning every file to CRLF (or a git checkout turning them back to LF) is not play since
    /// the migration: no warning (spec 018 FR-005).
    /// </summary>
    /// <param name="verifiedAsCrlf">Whether the files were CRLF when verified (and LF after), or the reverse.</param>
    [TestMethod]
    [DataRow(false, DisplayName = "verified as LF, now CRLF")]
    [DataRow(true, DisplayName = "verified as CRLF, now LF")]
    public void LineEndingsAloneAfterTheVerifyAreNotWarnedAbout(bool verifiedAsCrlf)
    {
        var (root, _) = Migrated();
        using var __ = root;
        if (verifiedAsCrlf)
            SetLineEndings(root.Campaign(), crlf: true);
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        Assert.IsGreaterThan(0, SetLineEndings(root.Campaign(), crlf: !verifiedAsCrlf));
        var lines = Restore().StdoutLines;
        Assert.IsFalse(lines.Any(l => l.StartsWith("warning:", StringComparison.Ordinal)), string.Join("\n", lines));
    }

    /// <summary>Among line-ending changes, one real edit after the verify is still warned about, as one file.</summary>
    [TestMethod]
    public void AnEditAmongLineEndingChangesIsStillWarnedAbout()
    {
        var (root, _) = Migrated();
        using var __ = root;
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        SetLineEndings(root.Campaign(), crlf: true);
        root.Write("game-state.md", root.Read("game-state.md") + "- **Gold**: 12 gp\r\n");
        CollectionAssert.Contains(Restore().StdoutLines, "warning: rorn has changed since the migration was verified (1 files): those changes will be lost");
    }

    /// <summary>With no verified record, the warning counts the files that differ from the backup, line endings aside.</summary>
    [TestMethod]
    public void WithoutAVerifiedRecordLineEndingsAloneAreNotCounted()
    {
        var (root, _) = Migrated();
        using var __ = root;
        SetLineEndings(root.Campaign(), crlf: true);
        CollectionAssert.Contains(Restore().StdoutLines, "warning: rorn has changed since the backup (2 files): those changes will be lost");
    }

    /// <summary>A binary file (it holds a NUL) that loses a CR after the verify is a change.</summary>
    [TestMethod]
    public void ABinaryFileDifferingByACrIsStillWarnedAbout()
    {
        var (root, _) = Migrated();
        using var __ = root;
        string bin = Path.Combine(root.Campaign(), "maps", "picture.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(bin)!);
        File.WriteAllBytes(bin, [0x00, 0x41, 0x0D, 0x0A, 0x42]);
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        File.WriteAllBytes(bin, [0x00, 0x41, 0x0A, 0x42]);
        CollectionAssert.Contains(Restore().StdoutLines, "warning: rorn has changed since the migration was verified (1 files): those changes will be lost");
    }

    /// <summary>
    /// The map page is derived: after a passing verify, a missing or redrawn page is not play since the migration, so it
    /// is not warned about (spec 018 FR-005); with no verified record it is not counted against the backup either.
    /// </summary>
    /// <param name="verify">Whether the migration was verified, so the warning compares with the verified record.</param>
    [TestMethod]
    [DataRow(true, DisplayName = "against the verified record")]
    [DataRow(false, DisplayName = "against the backup")]
    public void TheMapPageIsNotWarnedAbout(bool verify)
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        foreach (string path in CampaignFiles.DerivedFiles)
            root.Write(path, "drawn before the backup\n");
        root.SetStandard("1\n");
        root.WriteMigrations(2, ["mix-tracker"]);
        root.Backup();
        if (verify)
            Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        File.Delete(Path.Combine(root.Campaign(), "maps", "live.png"));
        root.Write("maps/live-data.js", "drawn again\n");
        var lines = Restore().StdoutLines;
        Assert.IsFalse(lines.Any(l => l.StartsWith("warning:", StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [TestMethod]
    public void WithYesTheCampaignEqualsTheBackupAndBackupsIsKept()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        // The original, as the backup holds it, for comparison.
        string original = Path.Combine(root.Folder, "original");
        CampaignImporter.ExtractCampaign(ExportSummary.Open(root.InBackups(backup)), original);
        root.Account(backup, "# accounting");
        string[] backupsBefore = BackupsSnapshot(root).Where(l => !l.Contains(".migrating", StringComparison.Ordinal)).ToArray();

        var result = Restore("--yes");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        int files = ExportSummary.Open(root.InBackups(backup)).Manifest.Files.Count;
        CollectionAssert.AreEqual(new[] { $"restored rorn from {backup}: {files} files" }, result.StdoutLines);

        var restored = ReadFiles(root.Campaign()).Where(f => !f.Key.StartsWith("backups/", StringComparison.Ordinal)).ToDictionary();
        var want = ReadFiles(original);
        CollectionAssert.AreEquivalent(want.Keys.ToArray(), restored.Keys.ToArray(), "files added since are gone");
        foreach (var (path, bytes) in want)
            CollectionAssert.AreEqual(bytes, restored[path], path);
        Assert.AreEqual("1\n", root.Read(".standard"), "the backup's standard");
        CollectionAssert.AreEqual(backupsBefore, BackupsSnapshot(root), "backups/ is byte-identical, but for the marks");
        Assert.IsEmpty(Directory.GetFiles(root.Backups(), "*.migrating"));
        Assert.IsEmpty(Dotted(root), "no staging or aside folder is left");
        CollectionAssert.AreEqual(new[] { "behind: standard 1, kit 2: 002-test-2.md" }, MigrationRoot.Run("standard", MigrationRoot.Name).StdoutLines);
    }

    [TestMethod]
    public void FromDefaultsToTheMarkedBackupElseTheLatest()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        string later = "rorn_backup_29991231235959.zip";
        File.Copy(root.InBackups(backup), root.InBackups(later));
        StringAssert.StartsWith(Restore().StdoutLines[0], $"restore rorn from {backup}:");
        root.Unmark(backup);
        StringAssert.StartsWith(Restore().StdoutLines[0], $"restore rorn from {later}:");
        StringAssert.StartsWith(Restore("--from", backup).StdoutLines[0], $"restore rorn from {backup}:");
    }

    [TestMethod]
    public void FromABackupOfAnotherCampaignIsRefused()
    {
        var (root, _) = Migrated();
        using var __ = root;
        root.WriteCampaign("other");
        string theirs = root.Backup("other");
        string[] before = Snapshot(root.Campaign());
        var result = Restore("--from", root.InBackups(theirs, "other"), "--yes");
        Assert.AreEqual(1, result.ExitCode);
        Assert.AreEqual($"dmc campaign: {theirs} is a backup of other, not rorn", result.Stderr.TrimEnd());
        CollectionAssert.AreEqual(before, Snapshot(root.Campaign()));
    }

    [TestMethod]
    public void ADamagedBackupChangesNothing()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        byte[] bytes = File.ReadAllBytes(root.InBackups(backup));
        bytes[bytes.Length / 2] ^= 0xFF;
        File.WriteAllBytes(root.InBackups(backup), bytes);
        string[] before = Snapshot(root.Adventures);
        var result = Restore("--yes");
        Assert.AreEqual(1, result.ExitCode);
        Assert.HasCount(1, result.StderrLines);
        CollectionAssert.AreEqual(before, Snapshot(root.Adventures));
    }

    [TestMethod]
    [DataRow("staged")]
    [DataRow("aside")]
    public void AFailureBeforeTheRenameIntoPlaceLeavesTheCampaignAsItWas(string step)
    {
        var (root, backup) = Migrated();
        using var _ = root;
        var before = ReadFiles(root.Campaign());
        CampaignRestorer.Hook = s =>
        {
            if (s == step)
                throw new IOException("the disk is full");
        };
        try
        {
            var result = Restore("--yes");
            Assert.AreEqual(1, result.ExitCode);
            Assert.AreEqual("dmc campaign: could not restore rorn: the disk is full; the campaign is as it was", result.Stderr.TrimEnd());
        }
        finally
        {
            CampaignRestorer.Hook = null;
        }
        var after = ReadFiles(root.Campaign());
        CollectionAssert.AreEqual(before.Keys.ToArray(), after.Keys.ToArray());
        foreach (var (path, bytes) in before)
            CollectionAssert.AreEqual(bytes, after[path], path);
        Assert.IsEmpty(Dotted(root));
        Assert.IsTrue(File.Exists(root.InBackups(backup + ".migrating")), "the mark stays when nothing was restored");
    }

    [TestMethod]
    public void AnInterruptedRestoreIsRecoveredByTheNextRun()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        var before = ReadFiles(root.Campaign());
        CampaignRestorer.Hook = s =>
        {
            if (s == "aside")
                throw new InvalidOperationException("killed");
        };
        try
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => CampaignRestorer.Run(root.Folder, MigrationRoot.Name, null, yes: true));
        }
        finally
        {
            CampaignRestorer.Hook = null;
        }
        Assert.IsFalse(Directory.Exists(root.Campaign()), "the campaign was renamed aside");
        Assert.HasCount(1, Directory.GetDirectories(root.Adventures, ".replaced-rorn-*"));

        var plan = Restore();
        Assert.AreEqual(0, plan.ExitCode, plan.ToString());
        Assert.AreEqual("recovered rorn from an interrupted restore", plan.StdoutLines[0]);
        var after = ReadFiles(root.Campaign());
        CollectionAssert.AreEqual(before.Keys.ToArray(), after.Keys.ToArray(), "the campaign, with its backups, is back as it was");
        Assert.IsEmpty(Dotted(root));
        Assert.IsTrue(File.Exists(root.InBackups(backup)));
    }

    /// <summary>Runs a restore with <c>--yes</c> that is killed (an exception no step catches) at a step, leaving what it left.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="step">The step it is killed after.</param>
    static void KilledAt(MigrationRoot root, string step)
    {
        CampaignRestorer.Hook = s =>
        {
            if (s == step)
                throw new InvalidOperationException("killed");
        };
        try
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => CampaignRestorer.Run(root.Folder, MigrationRoot.Name, null, yes: true));
        }
        finally
        {
            CampaignRestorer.Hook = null;
        }
    }

    [TestMethod]
    public void ARestoreKilledAfterMovingBackupsIsPutBackByStandardWithItsMark()
    {
        // A restore before spec 062 moved backups/, with the mark, into the staging folder: it goes to the backups folder.
        var (root, backup) = Migrated();
        using var _ = root;
        LegacyStaging(root);
        Assert.IsFalse(Directory.Exists(root.Backups()));
        var result = MigrationRoot.Run("standard", MigrationRoot.Name);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        CollectionAssert.AreEqual(new[] { "recovered rorn from an interrupted restore", $"unfinished: {backup}" }, result.StdoutLines);
        Assert.IsEmpty(Dotted(root));
    }

    [TestMethod]
    public void RecoveryMovesStagedBackupsIntoABackupsFolderMadeSinceAndDeletesNone()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        root.Account(backup, "# accounting");
        LegacyStaging(root);
        Directory.CreateDirectory(root.Backups());
        File.WriteAllText(root.InBackups("notes.txt"), "made since");
        File.WriteAllText(root.InBackups(backup + ".accounting.tsv"), "clashes");
        var result = Restore();
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        StringAssert.StartsWith(result.StdoutLines[0], "recovered rorn from an interrupted restore; adventures/.restore-rorn-");
        StringAssert.Contains(result.StdoutLines[0], "still holds backups that could not go into exports/backups/rorn/");
        Assert.IsTrue(File.Exists(root.InBackups(backup)), "the backup is back");
        Assert.IsTrue(File.Exists(root.InBackups(backup + ".migrating")), "with its mark");
        Assert.AreEqual("made since", File.ReadAllText(root.InBackups("notes.txt")));
        Assert.AreEqual("clashes", File.ReadAllText(root.InBackups(backup + ".accounting.tsv")), "a clash replaces nothing");
        string staging = Dotted(root).Single();
        Assert.IsTrue(File.Exists(Path.Combine(staging, "backups", backup + ".accounting.tsv")), "the staging keeps what could not go back");
    }

    [TestMethod]
    public void RecoveryNeverDeletesTheCampaignSetAsideWhenANewFolderTookItsName()
    {
        var (root, _) = Migrated();
        using var __ = root;
        KilledAt(root, "aside");
        string aside = Directory.GetDirectories(root.Adventures, ".replaced-rorn-*").Single();
        string[] kept = Snapshot(aside);
        root.Write("live.json", "{}"); // something wrote into adventures/rorn/ while it was gone
        var result = MigrationRoot.Run("standard", MigrationRoot.Name);
        Assert.AreEqual(1, result.ExitCode);
        Assert.AreEqual($"dmc campaign: an interrupted restore left rorn as adventures/{Path.GetFileName(aside)}, and adventures/rorn exists too: "
            + "keep the one to play, delete the other, and run the command again", result.Stderr.TrimEnd());
        CollectionAssert.AreEqual(kept, Snapshot(aside), "the campaign set aside is untouched");
        Assert.HasCount(2, Dotted(root), "the staging is kept too");
    }

    [TestMethod]
    public void ARestoreKilledAfterTheRenameIntoPlaceIsFinishedByTheNextRun()
    {
        var (root, backup) = Migrated();
        using var _ = root;
        KilledAt(root, "in-place");
        Assert.IsTrue(File.Exists(root.InBackups(backup + ".migrating")), "the mark was not yet removed");
        var result = MigrationRoot.Run("standard", MigrationRoot.Name);
        CollectionAssert.AreEqual(new[] { "recovered rorn from an interrupted restore", "behind: standard 1, kit 2: 002-test-2.md" }, result.StdoutLines);
        Assert.IsEmpty(Dotted(root));
        Assert.IsTrue(File.Exists(root.InBackups(backup)));
    }

    [TestMethod]
    public void WithNoBackupItIsOneLine()
    {
        using var root = new MigrationRoot();
        root.WriteCampaign();
        var result = Restore();
        Assert.AreEqual(1, result.ExitCode);
        Assert.AreEqual("dmc campaign: rorn has no backup: dmc campaign backup rorn takes one", result.Stderr.TrimEnd());
    }
}
