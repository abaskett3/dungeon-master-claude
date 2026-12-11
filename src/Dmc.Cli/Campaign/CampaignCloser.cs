using System.Globalization;

namespace Dmc.Campaign;

/// <summary>What <c>dmc campaign close</c> found it can do, or did.</summary>
/// <param name="Name">The campaign's folder name.</param>
/// <param name="Files">How many campaign files the closing backup holds, the mark included.</param>
/// <param name="Backup">The closing backup's file name in the campaign's backups folder, <c>exports/backups/&lt;campaign&gt;/</c>.</param>
/// <param name="Moment">The moment of the close, UTC, to the second: the mark's time, the manifest's <c>exportedAt</c> and the time in the name.</param>
/// <param name="PlayLogs">How many play sessions' logs the closing backup holds (spec 062).</param>
/// <param name="ToRemove">How many of those sessions the close removes from Claude Code's folder: not one that may still be running or that also belongs to a campaign still open.</param>
/// <param name="Removed">After the close: how many sessions it removed.</param>
/// <param name="NotRemoved">After the close: how many it should have removed but could not; they stay in Claude Code's folder.</param>
internal sealed record ClosePlan(string Name, int Files, string Backup, DateTime Moment, int PlayLogs = 0, int ToRemove = 0, int Removed = 0, int NotRemoved = 0);

/// <summary>
/// <c>dmc campaign close NAME [--yes]</c> (spec 010 contracts/campaign-close.md; research R3; spec 062): closes a current
/// campaign for good, in an order in which a failure, or the process being stopped, leaves it open. The plan refuses a
/// campaign that is already closed, unfinished, behind or ahead, and a closing backup name already taken in its backups
/// folder, and writes nothing. The close then writes the one closing backup to <c>exports/backups/&lt;campaign&gt;/</c>
/// (holding the mark, added from memory, and the campaign's play logs), checks it whole, play logs included, and writes the
/// mark into the campaign last. A failure at any step removes what this run wrote: the mark, then the backup. Only once the
/// campaign is closed are the play logs removed from Claude Code's folder; a removal that fails leaves the campaign closed
/// and is reported.
/// </summary>
internal static class CampaignCloser
{
    /// <summary>The steps of a close, in order, as a failure names them.</summary>
    internal static readonly string[] Steps = ["backup", "check backup", "mark"];

    /// <summary>
    /// A test's fault seam (CloseFailureTests only): called with the name of each step just before it is done. An exception it
    /// throws is a failure of that step. Null in the program.
    /// </summary>
    internal static Action<string>? BeforeStep { get; set; }

    /// <summary>Checks that a campaign can be closed now, and fixes the closing backup's name. Writes nothing.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's folder name.</param>
    /// <param name="now">The moment of the close; the clock when null.</param>
    /// <param name="environment">Reads an environment variable, to find Claude Code's folder; the real environment when null.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="DmcException">
    /// In this order: no such campaign; already closed; an unfinished migration; behind; ahead; a record or migration that
    /// cannot be read; a file already by the closing backup's name in the backups folder; a campaign an export would refuse.
    /// </exception>
    public static ClosePlan Plan(string root, string name, DateTime? now = null, Func<string, string?>? environment = null) =>
        Planned(root, name, now, environment ?? Environment.GetEnvironmentVariable).Plan;

    /// <summary>The plan of <see cref="Plan"/>, with the play sessions the closing backup will hold.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's folder name.</param>
    /// <param name="now">The moment of the close; the clock when null.</param>
    /// <param name="environment">Reads an environment variable.</param>
    static (ClosePlan Plan, IReadOnlyList<PlaySession> Sessions) Planned(string root, string name, DateTime? now, Func<string, string?> environment)
    {
        DateTime moment = Second(now ?? DateTime.UtcNow);
        string adventures = Path.Combine(root, "adventures");
        string campaign = Path.Combine(adventures, CampaignExporter.FindCampaign(adventures, name));
        if (ClosedCampaign.IsClosed(campaign))
            throw new DmcException($"{name} is already closed: start a sequel to continue its story");

        var status = StandardRecord.Status(root, name);
        switch (status.State)
        {
            case StandardState.Unfinished:
                throw new DmcException($"{name} has an unfinished migration from {status.Marked}: finish it or restore it before closing");
            case StandardState.Behind:
                throw new DmcException(string.Create(CultureInfo.InvariantCulture,
                    $"{name} is behind (standard {status.Campaign}, kit {status.Kit}): bring it up to date before closing"));
            case StandardState.Ahead:
                throw new DmcException(string.Create(CultureInfo.InvariantCulture,
                    $"{name} is ahead (standard {status.Campaign}, kit {status.Kit}): update dmc"));
        }

        string file = BackupFolder.ClosedName(name, moment);
        string path = Path.Combine(BackupFolder.Of(campaign), file);
        if (File.Exists(path) || Directory.Exists(path))
            throw new DmcException($"{name} cannot be closed: {BackupFolder.Label(name)}{file} already exists");
        var sessions = PlayLogs.Of(root, Path.GetFileName(campaign), environment, moment);
        int toRemove = sessions.Count(s => PlayLogs.Removable(root, s, Path.GetFileName(campaign)));
        // The backup will hold every file an export takes now, and the mark.
        return (new ClosePlan(name, CampaignExporter.Count(root, name) + 1, file, moment, sessions.Count, toRemove), sessions);
    }

    /// <summary>
    /// Closes a campaign: plans it, then writes the closing backup with the play logs, checks it, and writes the mark last;
    /// then removes the play logs it holds from Claude Code's folder.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's folder name.</param>
    /// <param name="now">The moment of the close; the clock when null.</param>
    /// <param name="environment">Reads an environment variable, to find Claude Code's folder; the real environment when null.</param>
    /// <returns>What was written and removed.</returns>
    /// <exception cref="DmcException">A refusal of <see cref="Plan"/>, or a step failed: then nothing this run wrote is left and the campaign is still open.</exception>
    public static ClosePlan Close(string root, string name, DateTime? now = null, Func<string, string?>? environment = null)
    {
        environment ??= Environment.GetEnvironmentVariable;
        var (plan, sessions) = Planned(root, name, now, environment);
        string campaign = Path.Combine(root, "adventures", name);
        string backups = BackupFolder.Of(campaign);
        string backup = Path.Combine(backups, plan.Backup);
        // The folders this run may make, innermost first (exports/backups/<campaign>, exports/backups, exports), and which were there.
        string[] made = [backups, Path.GetDirectoryName(backups)!, Path.GetDirectoryName(Path.GetDirectoryName(backups)!)!];
        bool[] had = [.. made.Select(Directory.Exists)];
        bool marked = false, backedUp = false;
        string step = Steps[0];
        byte[] mark = ClosedCampaign.Bytes(plan.Moment, plan.Backup);

        // Starts a step: names it for a failure, and gives a test's fault seam its chance to fail it.
        void Begin(string next)
        {
            step = next;
            BeforeStep?.Invoke(next);
        }

        try
        {
            Begin(Steps[0]);
            var export = CampaignExporter.ClosingBackup(root, name, plan.Backup, plan.Moment, mark, [.. sessions.SelectMany(s => s.Files)]);
            backedUp = true;

            Begin(Steps[1]);
            var summary = BackupFolder.Open(backup, name);
            var held = summary.ReadCampaign();
            if (!held.TryGetValue(ClosedCampaign.FileName, out var heldMark) || !heldMark.SequenceEqual(mark))
                throw new DmcException($"{plan.Backup} does not hold the mark");
            PlayLogs.Check(summary);

            Begin(Steps[2]);
            ClosedCampaign.Write(campaign, plan.Moment, plan.Backup);
            marked = true;

            plan = plan with { Files = export.Files };
        }
        catch (Exception e) when (e is DmcException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            var left = new List<string>();
            if (marked && !ClosedCampaign.Remove(campaign))
                left.Add($"adventures/{name}/{ClosedCampaign.FileName}");
            if (backedUp && !CampaignBackup.Remove(backup))
                left.Add($"{BackupFolder.Label(name)}{plan.Backup}");
            for (int i = 0; i < made.Length; i++)
            {
                if (!had[i])
                    RemoveIfEmpty(made[i]);
            }
            string reason = e.Message.TrimEnd('.', '\r', '\n', ' ');
            throw new DmcException(left.Count == 0
                ? $"could not close {name}: {step}: {reason}; it is still open"
                : $"could not close {name}: {step}: {reason}; could not remove {string.Join(", ", left)}: delete them by hand");
        }

        // The campaign is closed and its closing backup holds the logs: only now do the originals go.
        var (removed, notRemoved) = PlayLogs.Remove(root, sessions, Path.GetFileName(campaign), environment);
        return plan with { Removed = removed, NotRemoved = notRemoved };
    }

    /// <summary>Deletes a folder this run made, if nothing is in it.</summary>
    /// <param name="folder">The folder.</param>
    static void RemoveIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // An empty folder left behind holds nothing; the failure being reported matters more.
        }
    }

    /// <summary>A moment cut to the whole second, as UTC: the mark and the manifest keep seconds only, so all three records agree.</summary>
    /// <param name="moment">The moment.</param>
    static DateTime Second(DateTime moment)
    {
        var utc = moment.ToUniversalTime();
        return new DateTime(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
    }
}
