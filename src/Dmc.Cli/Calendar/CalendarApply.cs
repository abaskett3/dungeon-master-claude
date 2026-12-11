using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dmc.Campaign;

namespace Dmc.Calendar;

/// <summary>What a run of the change list did.</summary>
/// <param name="Found">The lines of the list.</param>
/// <param name="Changed">The changes written.</param>
/// <param name="Kept">The lines left as they are (<c>keep</c>, or a date inside a holiday line the player rewrote).</param>
/// <param name="Files">The files changed.</param>
/// <param name="Backup">The backup taken before the run, for a closed campaign; null otherwise.</param>
/// <param name="Closing">The new closing backup, for a closed campaign; null otherwise.</param>
internal sealed record CalendarRun(int Found, int Changed, int Kept, int Files, string? Backup, string? Closing);

/// <summary>
/// <c>dmc calendar apply &lt;campaign&gt; --yes</c> (spec 037 FR-005, plan § The run): rewrites the lines of an approved
/// change list. It refuses a list that is not approved or still holds a <c>?</c>, and a list any of whose old words are
/// not where it says (then nothing is written). In a closed campaign, the one exception the player granted
/// (2026-11-28): the campaign must match its closing backup first; then a backup; then the changes; then a new closing
/// backup pair (<c>backups/</c> and <c>exports/</c>) and the mark rewritten to name it. The old closing backups stay.
/// It is the only writer allowed in a closed campaign, and writes only the listed files. In an open campaign it writes
/// the changes and accounts for each changed line in the migration backup's accounting file, so <c>dmc campaign
/// verify</c> passes.
/// </summary>
internal static class CalendarApply
{
    /// <summary>Applies a campaign's approved change list.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <param name="now">The moment of the run; the clock when null.</param>
    /// <exception cref="DmcException">The list is not approved, holds a <c>?</c>, or does not match the files; a closed campaign does not match its closing backup; a backup step failed.</exception>
    public static CalendarRun Run(string root, string campaign, DateTime? now = null)
    {
        DateTime moment = new DateTime((now ?? DateTime.UtcNow).ToUniversalTime().Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        string folder = Path.Combine(root, "adventures", campaign);
        var changes = CalendarDraft.Read(CalendarDraft.PathFor(folder, campaign), out string? approved);
        if (approved is null)
            throw new DmcException($"the change list of {campaign} is not approved: the player approves it, then \"approved:\" holds the date");
        if (changes.FirstOrDefault(c => c.New == CalendarDraft.Ask) is { } open)
            throw new DmcException($"the change list still needs a ruling: `{open.File}:{open.Line}:{open.Column}` {open.Old}");

        // Plan every file first; any mismatch refuses the whole run before a byte is written.
        var plans = new SortedDictionary<string, (byte[] Before, byte[] After, List<(string Old, string New)> Lines)>(StringComparer.Ordinal);
        int changed = 0, kept = 0;
        foreach (var file in changes.GroupBy(c => c.File))
        {
            string path = Path.Combine(folder, file.Key.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path) || !CampaignExporter.IsInside(Path.GetFullPath(path), Path.GetFullPath(folder)))
                throw new DmcException($"the change list names {file.Key}, which {campaign} does not hold");
            byte[] before = File.ReadAllBytes(path);
            var (after, lines, c, k) = Rewrite(file.Key, before, file.ToList());
            changed += c;
            kept += k;
            if (c > 0)
                plans[file.Key] = (before, after, lines);
        }

        bool closed = ClosedCampaign.IsClosed(folder);
        string? backup = null;
        if (closed)
        {
            // The campaign must be as it closed; calendar.json, which the migration adds first, is the one file allowed to differ.
            string closingBackup = CampaignVerifier.ClosingBackup(root, folder, campaign, "--backup");
            var other = CampaignVerifier.ClosedDifferences(folder, ExportSummary.Open(closingBackup).ReadCampaign(), out _)
                .Where(l => !l.EndsWith(" " + CalendarFile.Name, StringComparison.Ordinal)).ToList();
            if (other.Count > 0)
                throw new DmcException($"{campaign} does not match its closing backup, so the calendar run stops: {other[0]}");
            // A closing backup's name holds the second: a close in the same second as this run takes the next free one.
            while (File.Exists(Path.Combine(BackupFolder.Of(folder), BackupFolder.ClosedName(campaign, moment)))
                   || File.Exists(Path.Combine(root, "exports", BackupFolder.ClosedName(campaign, moment))))
                moment = moment.AddSeconds(1);
            backup = CampaignExporter.Backup(root, campaign, moment).Archive;
        }
        foreach (var (rel, plan) in plans)
            WriteAtomic(Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar)), plan.After);
        // A calendar the draft took from outside the campaign becomes its calendar.json now.
        string keptCalendar = CalendarDraft.CalendarPathFor(folder, campaign);
        if (File.Exists(keptCalendar))
        {
            // Installed once, then removed, so a later run never puts a stale copy over the campaign's own file.
            WriteAtomic(CalendarFile.PathIn(folder), File.ReadAllBytes(keptCalendar));
            File.Delete(keptCalendar);
        }

        string? closing = null;
        if (closed)
            closing = Reclose(root, campaign, folder, moment);
        else if (plans.Count > 0)
            Account(folder, campaign, plans);
        return new CalendarRun(changes.Count, changed, kept, plans.Count, backup is null ? null : Path.GetFileName(backup), closing);
    }

    /// <summary>
    /// A file's bytes with its changes made, each checked against the old words at its line and column. A change other
    /// than <c>keep</c> that covers another (a holiday line the player rewrote, holding a date) wins, and the one inside is
    /// kept as the rewrite has it.
    /// </summary>
    /// <param name="file">The campaign path, for messages.</param>
    /// <param name="bytes">The file's bytes.</param>
    /// <param name="changes">The file's changes.</param>
    /// <returns>The new bytes, each changed line's old and new text, the changes made and the changes left.</returns>
    /// <exception cref="DmcException">A change's old words are not at its line and column, or two rewrites overlap.</exception>
    internal static (byte[] After, List<(string Old, string New)> Lines, int Changed, int Kept) Rewrite(string file, byte[] bytes, List<CalendarChange> changes)
    {
        bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        string text = Encoding.UTF8.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        string[] lines = text.Split('\n');
        var report = new List<(string, string)>();
        int changed = 0, kept = 0;
        foreach (var byLine in changes.GroupBy(c => c.Line).OrderBy(g => g.Key))
        {
            int index = byLine.Key - 1;
            if (index < 0 || index >= lines.Length)
                throw new DmcException($"{file}:{byLine.Key}: no such line");
            string line = lines[index];
            bool cr = line.EndsWith('\r');
            string body = cr ? line[..^1] : line;
            foreach (var c in byLine)
            {
                int at = c.Column - 1;
                if (at < 0 || at + c.Old.Length > body.Length || string.CompareOrdinal(body, at, c.Old, 0, c.Old.Length) != 0)
                    throw new DmcException($"{file}:{c.Line}:{c.Column}: \"{c.Old}\" is not there: the file changed since the draft; draft it again");
            }
            var live = byLine.Where(c => c.New != CalendarDraft.Keep).OrderBy(c => c.Column).ThenByDescending(c => c.Old.Length).ToList();
            kept += byLine.Count() - live.Count;
            var taken = new List<CalendarChange>();
            foreach (var c in live)
            {
                if (taken.FirstOrDefault(t => c.Column - 1 < t.Column - 1 + t.Old.Length && t.Column - 1 < c.Column - 1 + c.Old.Length) is { } over)
                {
                    bool inside = c.Column >= over.Column && c.Column - 1 + c.Old.Length <= over.Column - 1 + over.Old.Length;
                    if (!inside)
                        throw new DmcException($"{file}:{c.Line}: two changes overlap at columns {over.Column} and {c.Column}");
                    kept++;
                    continue;
                }
                taken.Add(c);
            }
            if (taken.Count == 0)
                continue;
            var sb = new StringBuilder();
            int from = 0;
            foreach (var c in taken.OrderBy(t => t.Column))
            {
                sb.Append(body, from, c.Column - 1 - from).Append(c.New);
                from = c.Column - 1 + c.Old.Length;
            }
            sb.Append(body, from, body.Length - from);
            string next = sb.ToString();
            if (next != body)
            {
                report.Add((body, next));
                changed += taken.Count;
            }
            lines[index] = cr ? next + "\r" : next;
        }
        byte[] after = Encoding.UTF8.GetBytes(string.Join('\n', lines));
        return (bom ? [0xEF, 0xBB, 0xBF, .. after] : after, report, changed, kept);
    }

    /// <summary>Writes a file through a temporary file renamed into place.</summary>
    /// <param name="path">The file.</param>
    /// <param name="bytes">Its new bytes.</param>
    static void WriteAtomic(string path, byte[] bytes)
    {
        string partial = path + ".partial-" + Guid.NewGuid().ToString("N")[..8];
        File.WriteAllBytes(partial, bytes);
        File.Move(partial, path, overwrite: true);
    }

    /// <summary>
    /// Closes a closed campaign again over its changed files: the mark is set aside, a new closing backup is written with a
    /// new mark and checked, copied to <c>exports/</c> and checked, and the new mark written. A failure puts the old mark
    /// back and removes what this step wrote; the changed files stay, with the run's backup to restore from.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="folder">The campaign folder.</param>
    /// <param name="moment">The moment, UTC, to the second.</param>
    /// <returns>The new closing backup's file name.</returns>
    static string Reclose(string root, string campaign, string folder, DateTime moment)
    {
        string markPath = ClosedCampaign.PathOf(folder);
        byte[] oldMark = File.ReadAllBytes(markPath);
        string name = BackupFolder.ClosedName(campaign, moment);
        string backup = Path.Combine(BackupFolder.Of(folder), name);
        string copy = Path.Combine(root, "exports", name);
        if (File.Exists(backup) || File.Exists(copy))
            throw new DmcException($"{name} already exists: run again in a second");
        byte[] mark = ClosedCampaign.Bytes(moment, name);
        File.Delete(markPath);
        try
        {
            CampaignExporter.ClosingBackup(root, campaign, name, moment, mark);
            var held = BackupFolder.Open(backup, campaign).ReadCampaign();
            if (!held.TryGetValue(ClosedCampaign.FileName, out var heldMark) || !heldMark.SequenceEqual(mark))
                throw new DmcException($"{name} does not hold the mark");
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(backup, copy);
            BackupFolder.Open(copy, campaign).ReadCampaign();
            if (!SHA256.HashData(File.ReadAllBytes(copy)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(backup))))
                throw new DmcException($"exports/{name} differs from {BackupFolder.FolderName}/{name}");
            ClosedCampaign.Write(folder, moment, name);
            return name;
        }
        catch (Exception e) when (e is DmcException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            CampaignBackup.Remove(copy);
            CampaignBackup.Remove(backup);
            if (!File.Exists(markPath))
                File.WriteAllBytes(markPath, oldMark);
            throw new DmcException($"the calendar changes are written, but closing {campaign} again failed ({e.Message.TrimEnd('.', ' ')}); its old mark is back");
        }
    }

    /// <summary>
    /// Accounts for each changed line of an open campaign in the latest backup's accounting file: a content unit that is
    /// gone is <c>reworded</c>, anchored on its new text, so <c>dmc campaign verify</c> finds it.
    /// </summary>
    /// <param name="folder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="plans">The files changed.</param>
    static void Account(string folder, string campaign, SortedDictionary<string, (byte[] Before, byte[] After, List<(string Old, string New)> Lines)> plans)
    {
        string backup;
        try
        {
            backup = BackupFolder.Resolve(folder, campaign, null);
        }
        catch (DmcException)
        {
            return;
        }
        var sb = new StringBuilder();
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (rel, plan) in plans)
        {
            if (!rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                continue;
            var after = ContentUnits.Lines(Encoding.UTF8.GetString(plan.After).TrimStart('﻿')).ToDictionary(u => u.Line, u => u.Unit);
            var now = after.Values.ToHashSet(StringComparer.Ordinal);
            foreach (var (line, unit) in ContentUnits.Lines(Encoding.UTF8.GetString(plan.Before).TrimStart('﻿')))
            {
                if (now.Contains(unit) || !after.TryGetValue(line, out string? anchor) || anchor.Length < AccountingFile.MinAnchor)
                    continue;
                string id = ContentUnits.Id(unit);
                if (written.Add(id))
                    sb.Append(id).Append('\t').Append(AccountingFile.Reworded).Append('\t').Append(anchor).Append('\n');
            }
        }
        if (sb.Length > 0)
            File.AppendAllText(BackupFolder.Companion(backup, BackupFolder.AccountingSuffix), "# calendar (spec 037)\n" + sb, new UTF8Encoding(false));
    }

    /// <summary>The run's report lines.</summary>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="run">The run.</param>
    public static IEnumerable<string> Report(string campaign, CalendarRun run)
    {
        yield return string.Create(CultureInfo.InvariantCulture, $"{campaign}: {run.Found} lines in the change list: {run.Changed} changed in {run.Files} files, {run.Kept} kept");
        if (run.Backup is not null)
            yield return $"backup before the run: {BackupFolder.FolderName}/{run.Backup}";
        if (run.Closing is not null)
            yield return $"closed again: {BackupFolder.FolderName}/{run.Closing} and exports/{run.Closing}";
    }
}
