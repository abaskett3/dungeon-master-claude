using System.Globalization;
using System.Text.RegularExpressions;

namespace Dmc.Campaign;

/// <summary>How <c>dmc campaign backup --prune</c> removes older backups, on the player's yes (FR-005a).</summary>
internal enum PruneMode
{
    /// <summary>Remove nothing.</summary>
    None,

    /// <summary>Remove the single oldest backup counted before the new one.</summary>
    Oldest,

    /// <summary>Remove every backup counted before the new one except the latest two.</summary>
    Old,
}

/// <summary>One counted backup of a campaign.</summary>
/// <param name="FileName">Its file name in the campaign's backups folder.</param>
/// <param name="Stamp">The 14-digit local time in its name (ordering uses the manifest's UTC time; see <see cref="BackupFolder.List"/>).</param>
/// <param name="Suffix">The clash suffix: 1 without one, else the <c>-N</c>.</param>
internal sealed record Backup(string FileName, string Stamp, int Suffix);

/// <summary>
/// The backups of a campaign, <c>exports/backups/&lt;campaign&gt;/</c> in the DMC folder (data-model.md § Backup; research
/// R8; spec 062 moved them out of <c>adventures/&lt;campaign&gt;/backups/</c>, so <c>adventures/</c> holds only campaign
/// files): their names, their order, their companion files and the retention rule. Every number of the retention rule lives
/// here and nowhere else: <c>dmc campaign backups</c> prints the question this class words, and <c>backup --prune</c>
/// applies the yes.
/// </summary>
internal static partial class BackupFolder
{
    /// <summary>The name of the folder that held a campaign's backups inside the campaign before spec 062, and of the folder under <c>exports/</c> that holds them now.</summary>
    public const string FolderName = "backups";

    /// <summary>How many backups make the removal question due.</summary>
    const int Limit = 3;

    /// <summary>How many old backups a <c>--prune old</c> keeps beside the new one.</summary>
    const int Keep = Limit - 1;

    /// <summary>The companion written by DMC during a migration: the accounting of what changed.</summary>
    public const string AccountingSuffix = ".accounting.tsv";

    /// <summary>The companion written by a passing <c>verify</c>: the path and SHA-256 of every campaign file.</summary>
    public const string VerifiedSuffix = ".verified.tsv";

    /// <summary>The companion written by <c>backup</c> when a migration is pending, and removed by a passing <c>verify</c> or a <c>restore</c>: a migration is under way.</summary>
    public const string MigratingSuffix = ".migrating";

    /// <summary>
    /// The companion <c>dmc records draft</c> writes for migration 010 (spec 032 research R7): the rows the migration
    /// proposes before the player rules. It is never a campaign file, and goes when its backup is pruned.
    /// </summary>
    public const string RecordsDraftSuffix = ".records-draft.json";

    /// <summary>
    /// The companion <c>dmc records draft --sheets</c> writes for migration 011 (spec 036 research R7): one entry for each
    /// line of each person sheet, before the model splits them. It is never a campaign file, and goes with its backup.
    /// </summary>
    public const string SheetsDraftSuffix = ".sheets-draft.json";

    /// <summary>Every companion suffix, in the order they are removed.</summary>
    public static readonly string[] CompanionSuffixes = [AccountingSuffix, VerifiedSuffix, MigratingSuffix, RecordsDraftSuffix, SheetsDraftSuffix];

    /// <summary>A counted backup's name, after the campaign's name: <c>_backup_</c>, 14 digits, an optional <c>-N</c>, <c>.zip</c>.</summary>
    [GeneratedRegex(@"^_backup_(\d{14})(?:-(\d+))?\.zip$", RegexOptions.CultureInvariant)]
    private static partial Regex Tail { get; }

    /// <summary>
    /// The backups folder of a campaign folder, <c>&lt;DMC folder&gt;/exports/backups/&lt;campaign&gt;</c>: the campaign folder
    /// is <c>&lt;DMC folder&gt;/adventures/&lt;campaign&gt;</c>, so the DMC folder is its grandparent.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string Of(string campaignFolder)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(campaignFolder));
        string root = Path.GetDirectoryName(Path.GetDirectoryName(full)!)!;
        return Path.Combine(root, "exports", FolderName, Path.GetFileName(full));
    }

    /// <summary>The backups folder of a campaign as messages name it: <c>exports/backups/&lt;campaign&gt;/</c>.</summary>
    /// <param name="campaign">The campaign's name.</param>
    public static string Label(string campaign) => $"exports/{FolderName}/{campaign}/";

    /// <summary>The backups folder inside a campaign folder, where backups lived before spec 062 and a restore stopped before then may have left them.</summary>
    /// <param name="campaignFolder">A campaign folder, or a restore's staging folder.</param>
    public static string LegacyOf(string campaignFolder) => Path.Combine(campaignFolder, FolderName);

    /// <summary>
    /// Moves every campaign's <c>backups/</c> folder from before spec 062 to <see cref="Of"/>, open and closed campaigns alike:
    /// it is not a campaign file (<see cref="CampaignFiles.InBackups"/>), so moving it changes nothing a check reads. Each file
    /// moves only when no file of its name is there already; one that is stays where it was and is named. The old folder is
    /// removed once empty. <c>dmc campaign</c>, <c>dmc calendar</c> and <c>dmc records</c> run it first.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <returns>One line for each campaign whose backups moved, and one for each file that could not.</returns>
    /// <exception cref="DmcException">A file could not be moved: the command stops, and nothing it would have read is half moved.</exception>
    public static IReadOnlyList<string> MoveLegacy(string root)
    {
        var lines = new List<string>();
        string adventures = Path.Combine(root, "adventures");
        if (!Directory.Exists(adventures))
            return lines;
        foreach (var campaign in new DirectoryInfo(adventures).EnumerateDirectories().Where(d => !d.Name.StartsWith('.')))
        {
            string legacy = LegacyOf(campaign.FullName);
            if (!Directory.Exists(legacy) || new DirectoryInfo(legacy).LinkTarget is not null)
                continue;
            string target = Of(campaign.FullName);
            int moved = 0, first = lines.Count;
            try
            {
                Directory.CreateDirectory(target);
                foreach (var file in new DirectoryInfo(legacy).EnumerateFiles())
                {
                    string to = Path.Combine(target, file.Name);
                    if (File.Exists(to))
                    {
                        lines.Add($"{FolderName}/{file.Name} stays in adventures/{campaign.Name}/: {Label(campaign.Name)} has a file of that name");
                        continue;
                    }
                    file.MoveTo(to);
                    moved++;
                }
                if (!Directory.EnumerateFileSystemEntries(legacy).Any())
                    Directory.Delete(legacy);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new DmcException($"could not move adventures/{campaign.Name}/{FolderName}/ to {Label(campaign.Name)}: {e.Message.TrimEnd('.', '\r', '\n', ' ')}");
            }
            if (moved > 0)
                lines.Insert(first, $"moved {campaign.Name}'s backups to {Label(campaign.Name)}");
        }
        return lines;
    }

    /// <summary>The name of a backup taken at a moment, without <c>.zip</c> or a clash suffix: <c>&lt;campaign&gt;_backup_&lt;yyyyMMddHHmmss&gt;</c>, local time.</summary>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="moment">The moment of the backup.</param>
    public static string Stem(string campaign, DateTime moment) =>
        campaign + "_backup_" + moment.ToLocalTime().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    /// <summary>A closing backup's name, after the campaign's name: <c>_closed_</c>, 14 digits, <c>.zip</c>, never a suffix (spec 010 research R4).</summary>
    [GeneratedRegex(@"^_closed_(\d{14})\.zip$", RegexOptions.CultureInvariant)]
    private static partial Regex ClosedTail { get; }

    /// <summary>
    /// The file name of the closing backup taken at a moment: <c>&lt;campaign&gt;_closed_&lt;yyyyMMddHHmmss&gt;.zip</c>, local time,
    /// never suffixed (spec 010 research R4). <see cref="Parse"/> does not match it, so a closing backup is never listed,
    /// counted, offered for removal, pruned, resolved as the latest, or taken for a marked migration.
    /// </summary>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="moment">The moment of the close.</param>
    public static string ClosedName(string campaign, DateTime moment) =>
        campaign + "_closed_" + moment.ToLocalTime().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".zip";

    /// <summary>Reads a file name as a closing backup of a campaign.</summary>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="fileName">A file name.</param>
    /// <returns>The 14-digit local time in the name, or null when it is not a closing backup of this campaign.</returns>
    public static string? ParseClosed(string campaign, string fileName)
    {
        if (!fileName.StartsWith(campaign, StringComparison.Ordinal))
            return null;
        var match = ClosedTail.Match(fileName[campaign.Length..]);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>The closing backups in a campaign's backups folder, by file name in ordinal order: usually one for a closed campaign and none for an open one, more only when a close was stopped before its mark and run again.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    public static IReadOnlyList<string> Closing(string campaignFolder, string campaign)
    {
        string folder = Of(campaignFolder);
        if (!Directory.Exists(folder))
            return [];
        return [.. new DirectoryInfo(folder).EnumerateFiles()
            .Select(f => f.Name)
            .Where(n => ParseClosed(campaign, n) is not null)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Reads a file name as a counted backup of a campaign.</summary>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="fileName">A file name in the backups folder.</param>
    /// <returns>The backup, or null when the name is not one this rule counts (another campaign's, or any other file).</returns>
    public static Backup? Parse(string campaign, string fileName)
    {
        if (!fileName.StartsWith(campaign, StringComparison.Ordinal))
            return null;
        var match = Tail.Match(fileName[campaign.Length..]);
        if (!match.Success)
            return null;
        int suffix = match.Groups[2].Success && int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 1;
        return new Backup(fileName, match.Groups[1].Value, suffix);
    }

    /// <summary>
    /// The counted backups of a campaign, oldest first: by the UTC time in each one's manifest, then the suffix. A backup
    /// whose manifest cannot be read is placed by the local time in its name. The names alone would misorder two backups
    /// taken either side of a clock going back an hour, which makes the later one's name the earlier.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    public static IReadOnlyList<Backup> List(string campaignFolder, string campaign)
    {
        string folder = Of(campaignFolder);
        if (!Directory.Exists(folder))
            return [];
        return [.. new DirectoryInfo(folder).EnumerateFiles()
            .Select(f => Parse(campaign, f.Name))
            .OfType<Backup>()
            .Select(b => (Backup: b, Taken: ExportSummary.ExportedAt(Path.Combine(folder, b.FileName)) ?? NameTime(b.Stamp)))
            .OrderBy(b => b.Taken)
            .ThenBy(b => b.Backup.Stamp, StringComparer.Ordinal)
            .ThenBy(b => b.Backup.Suffix)
            .Select(b => b.Backup)];
    }

    /// <summary>The local time in a backup's name as UTC; the latest time there is when the digits are not a date.</summary>
    /// <param name="stamp">The 14 digits.</param>
    static DateTime NameTime(string stamp) =>
        DateTime.TryParseExact(stamp, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out var time) ? time : DateTime.MaxValue;

    /// <summary>Opens a backup with <see cref="ExportSummary.Open"/> and refuses it unless it is a backup of the campaign.</summary>
    /// <param name="backup">The backup's path.</param>
    /// <param name="campaign">The campaign it must belong to.</param>
    /// <exception cref="DmcException">The backup is not a usable export, or it is another campaign's.</exception>
    public static ExportSummary Open(string backup, string campaign)
    {
        var summary = ExportSummary.Open(backup);
        return summary.Manifest.Campaign == campaign
            ? summary
            : throw new DmcException($"{Path.GetFileName(backup)} is a backup of {summary.Manifest.Campaign}, not {campaign}");
    }

    /// <summary>Removes every <c>.migrating</c> mark in a campaign's backups folder: the migration is finished or undone.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static void ClearMarks(string campaignFolder)
    {
        string folder = Of(campaignFolder);
        if (!Directory.Exists(folder))
            return;
        foreach (string mark in Directory.EnumerateFiles(folder, "*" + MigratingSuffix))
            CampaignBackup.Remove(mark);
    }

    /// <summary>The path of a backup's companion file.</summary>
    /// <param name="backupPath">The backup's full path.</param>
    /// <param name="suffix">One of <see cref="CompanionSuffixes"/>.</param>
    public static string Companion(string backupPath, string suffix) => backupPath + suffix;

    /// <summary>The backup of a campaign with a <c>.migrating</c> mark, the oldest if there were ever more than one.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <returns>The backup's file name, or null when no migration is under way.</returns>
    public static string? Marked(string campaignFolder, string campaign) =>
        List(campaignFolder, campaign)
            .FirstOrDefault(b => File.Exists(Companion(Path.Combine(Of(campaignFolder), b.FileName), MigratingSuffix)))?.FileName;

    /// <summary>
    /// The backup <c>verify</c> and <c>restore</c> use: the one named (a file name in the backups folder, or a path), else the
    /// marked backup of an unfinished migration, else the latest.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="given">What <c>--backup</c> or <c>--from</c> named; null for the default.</param>
    /// <returns>The backup's full path.</returns>
    /// <exception cref="DmcException">The named file does not exist, or the campaign has no backup.</exception>
    public static string Resolve(string campaignFolder, string campaign, string? given)
    {
        string folder = Of(campaignFolder);
        if (given is not null)
        {
            string inFolder = Path.Combine(folder, given);
            if (given.IndexOfAny(['/', '\\']) < 0 && File.Exists(inFolder))
                return inFolder;
            string full = Path.GetFullPath(given);
            return File.Exists(full) ? full : throw new DmcException($"no backup {given}: dmc campaign backups {campaign} lists them");
        }
        if (Marked(campaignFolder, campaign) is { } marked)
            return Path.Combine(folder, marked);
        var all = List(campaignFolder, campaign);
        return all.Count > 0
            ? Path.Combine(folder, all[^1].FileName)
            : throw new DmcException($"{campaign} has no backup: dmc campaign backup {campaign} takes one");
    }

    /// <summary>
    /// Where the closing backup a closed campaign's mark names is (spec 033 research R3; spec 062): in the campaign's own
    /// backups folder (<see cref="Of"/>); else in another campaign's there, since a closed campaign imported under another
    /// name (<c>import --as</c>) keeps the mark of the campaign it was taken of; else the copy of the same name that
    /// <c>close</c> wrote to <c>exports/</c> before spec 062.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="fileName">The closing backup's file name, as the mark records it.</param>
    /// <returns>The full path of the first that exists, or null when none does.</returns>
    public static string? ClosingPath(string root, string campaignFolder, string fileName)
    {
        if (fileName.IndexOfAny(['/', '\\']) >= 0)
            return null;
        string own = Path.Combine(Of(campaignFolder), fileName);
        if (File.Exists(own))
            return own;
        string all = Path.Combine(root, "exports", FolderName);
        if (Directory.Exists(all)
            && new DirectoryInfo(all).EnumerateDirectories().Select(d => Path.Combine(d.FullName, fileName)).Order(StringComparer.Ordinal)
                .FirstOrDefault(File.Exists) is { } other)
            return other;
        string inExports = Path.Combine(root, "exports", fileName);
        return File.Exists(inExports) ? inExports : null;
    }

    /// <summary>The backups a prune removes, chosen from those counted before the new one.</summary>
    /// <param name="earlier">The counted backups before the new one, oldest first.</param>
    /// <param name="mode">What the player agreed to.</param>
    public static IReadOnlyList<Backup> PruneSelection(IReadOnlyList<Backup> earlier, PruneMode mode) => mode switch
    {
        PruneMode.Oldest => [.. earlier.Take(1)],
        PruneMode.Old => [.. earlier.Take(Math.Max(0, earlier.Count - Keep))],
        _ => [],
    };

    /// <summary>
    /// The removal question <c>dmc campaign backups</c> ends with, holding the flag a yes allows: none below the limit or
    /// while a migration is under way; the oldest at exactly the limit; all but the latest two above it.
    /// </summary>
    /// <param name="backups">The counted backups, oldest first.</param>
    /// <param name="marked">True while a backup carries a <c>.migrating</c> mark.</param>
    /// <returns>The <c>ask:</c> line, or null when no question is due.</returns>
    public static string? AskLine(IReadOnlyList<Backup> backups, bool marked)
    {
        if (marked || backups.Count < Limit)
            return null;
        if (backups.Count == Limit)
            return $"ask: may the oldest backup, {backups[0].FileName}, be removed? yes: --prune oldest";
        return string.Create(CultureInfo.InvariantCulture,
            $"ask: may the {backups.Count - Keep} oldest backups be removed, keeping the latest two? yes: --prune old");
    }

    /// <summary>Reads the value of <c>--prune</c>.</summary>
    /// <param name="value">What was given.</param>
    /// <returns>The mode, or null for a value that is not <c>oldest</c> or <c>old</c>.</returns>
    public static PruneMode? ParsePrune(string value) => value switch
    {
        "oldest" => PruneMode.Oldest,
        "old" => PruneMode.Old,
        _ => null,
    };
}
