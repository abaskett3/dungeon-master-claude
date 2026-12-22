using System.Globalization;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Campaign;

/// <summary>
/// What <c>dmc campaign sequel NAME --start</c> copies from the closing backup into the sequel's own files besides the digest
/// (plan 399, issue #405): the records of the characters <c>--carry</c> names, with their history older than
/// <see cref="SequelHistory.Kept"/> sessions in their archives, the secrets and the settled gaps; and, with <c>--split</c>, when
/// a long campaign goes on in a new one, the running state too: the game state, the DM's notes, the place in the module,
/// the calendar and the map on the player's screen. Each scene gains its campaign's name (<see cref="SceneLinks"/>); every other
/// word is the closed campaign's. A file the sequel has filled is left as it is; one still as its template, or empty, is replaced.
/// </summary>
/// <param name="root">The DMC folder.</param>
/// <param name="source">The closed campaign and the sequel.</param>
/// <param name="links">Names the campaign of each scene.</param>
internal sealed partial class SequelCarry(string root, ClosedSource source, SceneLinks links)
{
    /// <summary>The game state's path in a campaign.</summary>
    const string GameState = "game-state.md";

    /// <summary>The lists of a record whose entries have a source.</summary>
    static readonly string[] RecordLists = ["rows", "limits", "facts", "lists"];

    /// <summary>The fields of a record's entries that hold text.</summary>
    static readonly string[] RecordTexts = ["when", "text", "value"];

    /// <summary>The Markdown files <c>--split</c> copies, each with its template in the DMC folder.</summary>
    static readonly (string Path, string Template)[] StateFiles =
        [(GameState, "templates/campaign/game-state.md"), ("story/dm-notes.md", "templates/campaign/story/dm-notes.md"), ("module-progress.md", "templates/module-progress.md")];

    /// <summary>The files <c>--split</c> copies byte for byte.</summary>
    static readonly string[] StateCopies = ["calendar.json", "maps/" + Maps.MapRedraw.LiveFile];

    /// <summary>A clock in the game state or the DM notes: the stage's start or the session a move happens by.</summary>
    [GeneratedRegex(@"\b(?:current since|by) s\d+\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Clock();

    /// <summary>The game state's session number; group 1 is the line up to it.</summary>
    [GeneratedRegex(@"^(- \*\*Current session\*\*:[ \t]*)\d+", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex CurrentSession();

    /// <summary>The game state's last full save, up to its comment; group 1 is the label.</summary>
    [GeneratedRegex(@"^(- \*\*Last full save\*\*:[ \t]*)[^<\r\n]*", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex LastSave();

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

    /// <summary>
    /// <c>--split</c>: copies the running state. The game state opens session 1 with no full save yet. A clock counts sessions,
    /// which the new campaign starts over: a scene of a session the closed campaign never played (<c>by s20</c>), or one it did
    /// play that a clock counts from or to (<c>current since s8</c>). Each is printed for DMC to restate.
    /// </summary>
    /// <returns>The lines to print.</returns>
    public List<string> State()
    {
        var lines = new List<string>();
        var clocks = new List<string>();
        foreach (var (path, template) in StateFiles)
        {
            if (!source.Files.TryGetValue(path, out byte[]? bytes))
                continue;
            if (!IsFree(path, template))
            {
                lines.Add($"{path} exists in {source.Sequel}: left as it is");
                continue;
            }
            string[] text = SequelDigest.Text(bytes).Split('\n');
            bool comment = false;
            for (int i = 0; i < text.Length; i++)
            {
                // A template's comment names scenes as examples.
                bool skip = comment || text[i].TrimStart().StartsWith("<!--", StringComparison.Ordinal);
                comment = text[i].LastIndexOf("<!--", StringComparison.Ordinal) is var open && text[i].LastIndexOf("-->", StringComparison.Ordinal) is var close && (open > close || comment && close < 0);
                if (skip)
                    continue;
                string? clock = Clock().Match(text[i]) is { Success: true } counted ? counted.Value : null;
                text[i] = links.Text(text[i], source.Name);
                if (links.Unplayed(text[i], source.Name) is { } scene)
                    clocks.Add(string.Create(CultureInfo.InvariantCulture, $"restate: {path}:{i + 1} names {scene}, a session {source.Name} never played"));
                if (clock is not null && links.Unplayed(clock, source.Name) is null)
                    clocks.Add(string.Create(CultureInfo.InvariantCulture, $"restate: {path}:{i + 1} says {clock}, a session of {source.Name}"));
            }
            string written = string.Join('\n', text);
            Write(path, path == GameState ? LastSave().Replace(CurrentSession().Replace(written, "${1}1"), "${1}never ") : written);
            lines.Add($"copied {source.Name}'s {path} to {source.Sequel}");
        }
        foreach (string path in StateCopies.Where(p => source.Files.ContainsKey(p) && !File.Exists(Target(p))))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Target(path))!);
            File.WriteAllBytes(Target(path), source.Files[path]);
            lines.Add($"copied {source.Name}'s {path} to {source.Sequel}");
        }
        return [.. lines, .. clocks];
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

    /// <summary>Whether the sequel has not filled a file: it is missing, or still as the DMC folder's template, line endings aside.</summary>
    /// <param name="path">The file's campaign path.</param>
    /// <param name="template">The template's path in the DMC folder.</param>
    bool IsFree(string path, string template)
    {
        static string Plain(string file) => File.ReadAllText(file).ReplaceLineEndings("\n").Trim();
        string given = Path.Combine(root, template);
        return !File.Exists(Target(path)) || File.Exists(given) && Plain(Target(path)) == Plain(given);
    }
}
