using System.Globalization;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Campaign;

/// <summary>
/// What <c>dmc campaign sequel NAME --start</c> copies from the closing backup into the sequel's own files besides the digest
/// (plan 399, issue #405): the records of the characters <c>--carry</c> names, with their history older than
/// <see cref="SequelHistory.Kept"/> sessions in their archives, the secrets and the settled gaps. Each scene gains its
/// campaign's name (<see cref="SceneLinks"/>); every other word is the closed campaign's. A file the sequel has filled is
/// left as it is; an empty one is replaced.
/// </summary>
/// <param name="source">The closed campaign and the sequel.</param>
/// <param name="links">Names the campaign of each scene.</param>
internal sealed class SequelCarry(ClosedSource source, SceneLinks links)
{
    /// <summary>The lists of a record whose entries have a source.</summary>
    static readonly string[] RecordLists = ["rows", "limits", "facts", "lists"];

    /// <summary>The fields of a record's entries that hold text.</summary>
    static readonly string[] RecordTexts = ["when", "text", "value"];

    /// <summary>The closed campaign's records that hold a sheet, by path, for each name <c>--carry</c> gives; its people are compared without nicknames and brackets.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="carry">The names given.</param>
    /// <returns>Each person's title on their sheet, and their record; null for a person whose sheet is Markdown.</returns>
    /// <exception cref="DmcException">A name that is on no sheet.</exception>
    public static List<(string Title, string? Path, PersonRecord? Record)> People(ClosedSource source, IReadOnlyList<string> carry)
    {
        var titles = SequelDigest.SheetPeople(source.Files);
        var records = new Dictionary<string, (string Path, PersonRecord Record)>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in source.Files.Keys.Where(SequelDigest.IsRecord).Order(StringComparer.Ordinal))
            if (RecordFiles.Parse(source.Name, path[(RecordFiles.Folder.Length + 1)..], SequelDigest.Text(source.Files[path]), out var record) is null && record!.Sheet is not null)
                records.TryAdd(SequelDigest.PlainTitle(record.SheetTitle), (path, record));
        var people = new List<(string, string?, PersonRecord?)>();
        foreach (string name in carry)
        {
            string plain = SequelDigest.PlainTitle(name);
            string title = titles.FirstOrDefault(t => SequelDigest.PlainTitle(t).Equals(plain, StringComparison.OrdinalIgnoreCase))
                ?? throw new DmcException($"{source.Name} has no sheet titled {name}: --carry takes {string.Join("; ", titles)}");
            people.Add(records.TryGetValue(plain, out var found) ? (title, found.Path, found.Record) : (title, null, null));
        }
        return people;
    }

    /// <summary>Copies the carried characters' records and archives, and moves the old history of those it copied.</summary>
    /// <param name="people">The characters, from <see cref="People"/>.</param>
    /// <param name="keep">How many sessions' history their sheets keep.</param>
    /// <returns>The lines to print.</returns>
    public List<string> Records(List<(string Title, string? Path, PersonRecord? Record)> people, int keep)
    {
        var lines = new List<string>();
        var copied = new List<string>();
        foreach (var (title, path, record) in people)
        {
            if (path is null)
                lines.Add($"carry by hand: {title} (their sheet is Markdown: the part that holds it writes their record)");
            else if (File.Exists(Target(path)))
                lines.Add($"{path} exists in {source.Sequel}: left as it is");
            else if (links.Json(SequelDigest.Text(source.Files[path]), source.Name, RecordLists, RecordTexts) is { } linked)
            {
                Write(path, record!.Of is null ? RecordSplice.Add(linked, "person", "of", source.Name) : linked);
                copied.Add(record.FileName);
                string archive = $"{RecordFiles.Folder}/{RecordHistory.ArchiveOf(record.FileName)}";
                if (source.Files.TryGetValue(archive, out byte[]? older) && !File.Exists(Target(archive))
                    && links.Json(SequelDigest.Text(older), source.Name, ["lists"], ["text"]) is { } held)
                    Write(archive, held);
            }
        }
        if (copied.Count > 0)
        {
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"copied {copied.Count} records to {source.Sequel}: {string.Join(", ", copied)}"));
            lines.AddRange(SequelHistory.Apply(source.SequelFolder, source.Sequel, keep, copied));
        }
        return lines;
    }

    /// <summary>Copies the ledger of secrets and the settled gaps.</summary>
    /// <returns>The lines to print.</returns>
    public List<string> Ledgers()
    {
        var lines = new List<string>();
        if (source.Files.TryGetValue(Secrets.Label, out byte[]? bytes))
        {
            string text = SequelDigest.Text(bytes);
            string target = Target(Secrets.Label);
            if (Secrets.Parse(text, out var held) is { } bad)
                lines.Add($"{source.Name}'s {Secrets.Label} does not read, not copied: {bad}");
            else if (held.Count > 0 && File.Exists(target) && !(Secrets.Parse(File.ReadAllText(target), out var there) is null && there.Count == 0))
                lines.Add($"{Secrets.Label} exists in {source.Sequel}: left as it is");
            else if (held.Count > 0)
            {
                Write(Secrets.Label, links.Json(text, source.Name, ["secrets"], ["text"])!);
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"copied {source.Name}'s {Secrets.Label} to {source.Sequel} ({held.Count} secrets)"));
            }
        }
        if (source.Files.TryGetValue(CarryOver.SettledPath, out byte[]? settled) && !File.Exists(Target(CarryOver.SettledPath)))
        {
            Write(CarryOver.SettledPath, SequelDigest.Text(settled));
            lines.Add($"copied {source.Name}'s {CarryOver.SettledPath} to {source.Sequel}");
        }
        return lines;
    }

    /// <summary>A campaign path in the sequel's folder.</summary>
    /// <param name="path">The path, with <c>/</c>.</param>
    string Target(string path) => Path.Combine(source.SequelFolder, path);

    /// <summary>Writes a file of the sequel, making its folder.</summary>
    /// <param name="path">Its campaign path.</param>
    /// <param name="text">Its text.</param>
    void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Target(path))!);
        SequelDigest.WriteText(Target(path), text);
    }
}
