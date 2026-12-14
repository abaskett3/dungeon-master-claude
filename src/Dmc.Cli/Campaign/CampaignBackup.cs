namespace Dmc.Campaign;

/// <summary>What a backup did.</summary>
/// <param name="FileName">The backup's file name in the campaign's backups folder.</param>
/// <param name="Files">How many campaign files it holds.</param>
/// <param name="Removed">How many older backups <c>--prune</c> removed.</param>
/// <param name="NotRemoved">The older backups or companions <c>--prune</c> chose but could not remove, by file name.</param>
/// <param name="PlayLogs">How many play sessions' logs it holds (<c>--play-logs</c>, spec 062); 0 without the option.</param>
internal sealed record BackupResult(string FileName, int Files, int Removed, IReadOnlyList<string> NotRemoved, int PlayLogs = 0);

/// <summary>
/// <c>dmc campaign backup NAME [--prune oldest|old] [--play-logs]</c> (contracts/campaign-commands.md § backup; research R8):
/// refuses while a migration is unfinished; writes the backup with the exporter, with the campaign's play logs when asked
/// (spec 062); checks it whole, play logs included; marks the migration under way when one is pending; and only
/// then removes the older backups the player agreed to, each with its companion files. A removal that fails is reported and
/// does not fail the backup.
/// </summary>
internal static class CampaignBackup
{
    /// <summary>Takes a backup.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's folder name.</param>
    /// <param name="prune">What older backups the player agreed to remove.</param>
    /// <param name="now">The moment of the backup; the clock when null.</param>
    /// <param name="playLogs">True for <c>--play-logs</c>: the campaign's Claude Code play logs go in the backup too.</param>
    /// <param name="environment">Reads an environment variable, to find Claude Code's folder; the real environment when null.</param>
    /// <returns>What was written and removed.</returns>
    /// <exception cref="DmcException">There is no such campaign, it is closed (spec 010), a migration is unfinished, or the backup could not be written or checked. Nothing is removed and no file is left under the backup's name.</exception>
    public static BackupResult Take(string root, string name, PruneMode prune, DateTime? now = null, bool playLogs = false,
        Func<string, string?>? environment = null)
    {
        string adventures = Path.Combine(root, "adventures");
        string campaign = Path.Combine(adventures, CampaignExporter.FindCampaign(adventures, name));
        ClosedCampaign.Refuse(root, campaign);
        if (BackupFolder.Marked(campaign, name) is { } marked)
            throw new DmcException($"{name} has an unfinished migration from {marked}: finish it or restore it");

        var earlier = BackupFolder.List(campaign, name);
        bool pending = MigrationPending(root, campaign, name);
        var sessions = playLogs
            ? PlayLogs.Of(root, Path.GetFileName(campaign), environment ?? Environment.GetEnvironmentVariable, now ?? DateTime.UtcNow)
            : [];
        var export = CampaignExporter.Backup(root, name, now, [.. sessions.SelectMany(s => s.Files)]);
        string fileName = Path.GetFileName(export.Archive);
        try
        {
            var summary = ExportSummary.Open(export.Archive);
            summary.ReadCampaign();
            PlayLogs.Check(summary);
            if (pending)
                File.WriteAllText(BackupFolder.Companion(export.Archive, BackupFolder.MigratingSuffix), "");
        }
        catch (Exception e) when (e is DmcException or IOException or UnauthorizedAccessException)
        {
            Remove(export.Archive);
            Remove(BackupFolder.Companion(export.Archive, BackupFolder.MigratingSuffix));
            throw e as DmcException ?? new DmcException($"could not back up {name}: {e.Message.TrimEnd('.', '\r', '\n', ' ')}");
        }

        int removed = 0;
        var stuck = new List<string>();
        foreach (var old in BackupFolder.PruneSelection(earlier, prune))
        {
            string path = Path.Combine(BackupFolder.Of(campaign), old.FileName);
            if (Remove(path))
                removed++;
            else
                stuck.Add(old.FileName);
            foreach (string suffix in BackupFolder.CompanionSuffixes)
            {
                if (!Remove(BackupFolder.Companion(path, suffix)))
                    stuck.Add(old.FileName + suffix);
            }
        }
        return new BackupResult(fileName, export.Files, removed, stuck, sessions.Count);
    }

    /// <summary>
    /// True when the campaign is behind the kit, so the backup starts a migration and gets the mark. A campaign that is
    /// current or ahead gets a plain backup: a mark there could never be cleared by <c>verify</c>, which has nothing to
    /// verify, and would hold play until a restore. A kit or record that cannot be read gets no mark either; the backup is
    /// still worth having, and <c>standard</c> reports the problem.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="campaign">The campaign folder.</param>
    /// <param name="name">The campaign's name.</param>
    static bool MigrationPending(string root, string campaign, string name)
    {
        try
        {
            return MigrationSet.Read(root).Pending(StandardRecord.Read(campaign, name)).Count > 0;
        }
        catch (DmcException)
        {
            return false;
        }
    }

    /// <summary>Deletes a file if it is there.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when the file is gone (or was never there); false when it could not be deleted.</returns>
    internal static bool Remove(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
