using System.Globalization;
using Dmc.PersonRecords;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// <c>dmc campaign sequel NAME --history all|N</c> (plan 399, issue #405): moves the dated history on the sheets of an open
/// campaign's records to each person's archive, <c>records/&lt;name&gt;-history.json</c>, which no resume reads and recall
/// searches, except what the last N sessions of the whole story wrote; <c>all</c> puts every entry back. <c>--start</c> does it
/// with N 10 to the records it copies. It is a trial the maintainer asked to be able to undo, so an entry moves as it is
/// written and comes back the same.
/// </summary>
internal static class SequelHistory
{
    /// <summary>How many sessions' history a sheet keeps when <c>--start</c> copies it.</summary>
    public const int Kept = 10;

    /// <summary><c>--history all</c>: every session.</summary>
    public const int All = int.MaxValue;

    /// <summary>Runs <c>--history</c> on every record of a campaign.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="campaign">The campaign's name, as given.</param>
    /// <param name="keep">How many sessions' history stays; <see cref="All"/> to put it back.</param>
    /// <returns>The lines to print.</returns>
    /// <exception cref="DmcException">No campaign has that name, it is closed, or it has no records.</exception>
    public static List<string> Run(string root, string campaign, int keep)
    {
        string adventures = Path.Combine(root, "adventures");
        string name = CampaignExporter.FindCampaign(adventures, campaign);
        string folder = Path.Combine(adventures, name);
        ClosedCampaign.Refuse(root, folder);
        if (!RecordFiles.Has(folder))
            throw new DmcException($"{name} has no {RecordFiles.Folder}/: its sheets are Markdown, and no command moves their history");
        return Apply(folder, name, keep, null);
    }

    /// <summary>Moves the history of a campaign's records.</summary>
    /// <param name="folder">The campaign's folder.</param>
    /// <param name="name">Its name.</param>
    /// <param name="keep">How many sessions' history stays; <see cref="All"/> to put it back.</param>
    /// <param name="only">The records' file names to change; null for every record.</param>
    /// <returns>The lines to print: a line for each archive that does not read, for each that <c>all</c> left (its shape is wrong, or no sheet is that person's), then who had how many entries moved and the tokens each resume saves or gains.</returns>
    public static List<string> Apply(string folder, string name, int keep, IReadOnlyCollection<string>? only)
    {
        var loaded = RecordFiles.Read(folder);
        var lines = loaded.Errors.ToList();
        var order = Sessions(folder, name);
        bool? IsOld(string? source) =>
            source is not null && RecordSource.Scene(source.Trim()) is { } scene
            && order.TryGetValue((scene.Campaign ?? name, scene.Session.ToString(CultureInfo.InvariantCulture)), out int at) ? at < order.Count - keep : null;
        var moved = new List<string>();
        int entries = 0;
        long characters = 0;
        foreach (var record in loaded.Records.Where(r => r.Sheet is not null && (only is null || only.Contains(r.FileName))))
        {
            // An archive is found by its file's name, or by the person it names: DMC wrote the first ones, and named some otherwise.
            string file = RecordHistory.ArchiveOf(record.FileName);
            var archive = loaded.Archives.FirstOrDefault(a => a.FileName == file)
                ?? loaded.Archives.FirstOrDefault(a => string.Equals(a.Person?.Trim(), record.Person?.Trim(), StringComparison.OrdinalIgnoreCase));
            file = archive?.FileName ?? file;
            string path = Path.Combine(folder, RecordFiles.Folder, record.FileName);
            string archivePath = Path.Combine(folder, RecordFiles.Folder, file);
            if (archive is null && File.Exists(archivePath))
                continue; // It does not read: its error is printed above, and it is DMC's to mend.
            string json = SequelDigest.Text(File.ReadAllBytes(path));
            string? held = archive is null ? null : SequelDigest.Text(File.ReadAllBytes(archivePath));
            string after;
            int count;
            // The archive is written first when entries go to it and goes last when they leave it, so a run cut short may double an entry and never loses one.
            if (keep != All)
            {
                (after, held, count) = RecordHistory.Archive(record, json, held, IsOld);
                if (count == 0)
                    continue;
                SequelDigest.WriteText(archivePath, held!);
                SequelDigest.WriteText(path, after);
            }
            else
            {
                if (archive is null || archive.Problems.Count > 0)
                    continue;
                (after, count) = (RecordHistory.Restore(record, json, archive, held!), archive.Entries.Count);
                SequelDigest.WriteText(path, after);
                File.Delete(archivePath);
            }
            entries += count;
            characters += Math.Abs(after.Length - json.Length);
            moved.Add(string.Create(CultureInfo.InvariantCulture, $"{record.Person} {count}"));
        }
        if (keep == All && only is null)
            lines.AddRange(loaded.Archives.Where(a => File.Exists(Path.Combine(folder, RecordFiles.Folder, a.FileName)))
                .Select(a => string.Create(CultureInfo.InvariantCulture, $"left: {a.Label}, {a.Entries.Count} entries: {a.Problems.FirstOrDefault() ?? $"no sheet in {RecordFiles.Folder}/ is {a.Person}'s"}")));
        string tokens = Measurement.FormatTokens(Measurement.Tokens(characters));
        lines.Add(entries == 0
            ? keep == All ? $"no archived history to put back in {name}" : string.Create(CultureInfo.InvariantCulture, $"no history older than the last {keep} sessions in {name}")
            : keep == All
                ? string.Create(CultureInfo.InvariantCulture, $"put back {entries} archived entries in {name}: {string.Join(", ", moved)} ({tokens} tokens more at each resume)")
                : string.Create(CultureInfo.InvariantCulture, $"moved {entries} history entries older than the last {keep} sessions to {RecordFiles.Folder}/<name>-history.json: {string.Join(", ", moved)} ({tokens} tokens less at each resume; undo: dmc campaign sequel {name} --history all)"));
        return lines;
    }

    /// <summary>Every session of the story so far, with its place in it: each digested campaign's, the oldest campaign first, then this one's own logs.</summary>
    /// <param name="folder">The campaign's folder.</param>
    /// <param name="name">Its name.</param>
    static Dictionary<(string Campaign, string Session), int> Sessions(string folder, string name)
    {
        var order = new Dictionary<(string, string), int>();
        foreach (string digest in SequelDigest.HeldDigests(folder, name).AsEnumerable().Reverse())
            foreach (string session in SequelDigest.SpineSessions(folder, digest))
                order.TryAdd((digest, session), order.Count);
        foreach (string session in SequelDigest.OwnSessions(folder))
            order.TryAdd((name, session), order.Count);
        return order;
    }
}
