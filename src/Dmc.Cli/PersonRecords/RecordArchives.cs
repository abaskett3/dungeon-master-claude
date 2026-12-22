using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dmc.PersonRecords;

/// <summary>
/// A person's archive of older sheet entries, <c>records/&lt;name&gt;-history.json</c> (spec 036 T041, the player's ruling
/// on ASSUMED 7): the lines the full save moved off a sheet to keep it within budget, one list entry a line, each with the
/// section it came from as its list and a source. <c>dmc</c> prints it as the <c>-history.md</c> file it replaces; the
/// resume never reads it, recall searches it.
/// </summary>
/// <param name="FileName">The file's name in <c>records/</c>.</param>
/// <param name="Person">The person whose sheet it archives.</param>
/// <param name="Archive">The archive file it prints as: <c>npc-&lt;name&gt;-history.md</c> or <c>pc-&lt;name&gt;-history.md</c>.</param>
/// <param name="Title">The print's title when it is not "&lt;person&gt;: older history"; null for that.</param>
/// <param name="Entries">The archived lines.</param>
/// <param name="Problems">What is wrong with the file's shape.</param>
internal sealed record ArchiveRecord(string FileName, string? Person, string? Archive, string? Title, IReadOnlyList<ListEntry> Entries, IReadOnlyList<string> Problems)
{
    /// <summary>The file as a message names it: <c>records/&lt;file&gt;</c>.</summary>
    public string Label => $"{RecordFiles.Folder}/{FileName}";
}

/// <summary>One person of the minor table (spec 036 T042): the six columns of <c>minor-npcs.md</c>, and a source.</summary>
/// <param name="Name">Their name.</param>
/// <param name="Role">Their role.</param>
/// <param name="Where">Where they are found.</param>
/// <param name="Trait">A distinguishing trait or voice.</param>
/// <param name="Attitude">Their attitude to the PC.</param>
/// <param name="Met">When they were first met.</param>
/// <param name="Source">The scene, the player's words, <c>setup</c> or <c>inference</c>.</param>
/// <param name="Problems">What is wrong with the entry's shape.</param>
internal sealed record MinorRow(string? Name, string? Role, string? Where, string? Trait, string? Attitude, string? Met, string? Source, IReadOnlyList<string> Problems)
{
    /// <summary>Their pronouns (<c>she/her</c>, plan 384); null when the entry gives none.</summary>
    public string? Pronouns { get; init; }
}

/// <summary>
/// The minor table, <c>records/minor-npcs.json</c> (spec 036 T042, the player's ruling of 2026-11-28): one entry a person
/// who has no sheet yet, and the notes the file's top says. <c>dmc</c> prints it as <c>minor-npcs.md</c>.
/// </summary>
/// <param name="Notes">Paragraphs printed under the table's standing line, such as what was carried over from another campaign.</param>
/// <param name="Rows">The people.</param>
/// <param name="Problems">What is wrong with the file's shape.</param>
internal sealed record MinorTable(IReadOnlyList<string> Notes, IReadOnlyList<MinorRow> Rows, IReadOnlyList<string> Problems)
{
    /// <summary>The file as a message names it.</summary>
    public static string Label => $"{RecordFiles.Folder}/{RecordArchives.MinorFile}";
}

/// <summary>A file a record prints in <c>character-sheets/</c> that is not a person's sheet: an archive or the minor table.</summary>
/// <param name="File">The file it prints as, in <c>character-sheets/</c>.</param>
/// <param name="Lines">The print without sources.</param>
/// <param name="Sourced">The print with sources.</param>
internal sealed record OtherPrint(string File, IReadOnlyList<string> Lines, IReadOnlyList<string> Sourced);

/// <summary>
/// The archives and the minor table held in <c>records/</c> (spec 036 T041, T042): reading, the check's rules and the
/// print. They are not person records: <see cref="RecordFiles.Read"/> keeps them apart, and no rule of rows applies.
/// </summary>
internal static partial class RecordArchives
{
    /// <summary>The minor table's file in <c>records/</c>.</summary>
    public const string MinorFile = "minor-npcs.json";

    /// <summary>The Markdown file the minor table prints as.</summary>
    public const string MinorSheet = "minor-npcs.md";

    /// <summary>The minor table's columns, in the template's order.</summary>
    public static readonly string[] Columns = ["Name", "Role", "Where", "Distinguishing trait or voice", "Attitude to the PC", "First met"];

    /// <summary>The standing line under the minor table's title, as the Markdown template before standard 11 had it.</summary>
    public const string MinorLine = "Named characters who do not need a full sheet yet. One line each. Promote to `npc-<name>.md` on their second meaningful appearance.";

    /// <summary>The keys of an archive.</summary>
    static readonly string[] ArchiveKeys = ["person", "archive", "title", "lists"];

    /// <summary>The keys of the minor table.</summary>
    static readonly string[] TableKeys = ["notes", "minor"];

    /// <summary>The keys of a minor table's entry.</summary>
    static readonly string[] RowKeys = ["name", "pronouns", "role", "where", "trait", "attitude", "met", "source"];

    /// <summary>An archive's file name: a sheet's name with <c>-history</c> before <c>.md</c>.</summary>
    [GeneratedRegex(@"^(?:pc|npc)-[^/\\]+-history\.md$", RegexOptions.CultureInvariant)]
    private static partial Regex ArchiveName();

    /// <summary>Whether a file of <c>records/</c> is an archive: <c>&lt;name&gt;-history.json</c>.</summary>
    /// <param name="fileName">The file's name.</param>
    public static bool IsArchiveFile(string fileName) => fileName.EndsWith("-history.json", StringComparison.Ordinal);

    /// <summary>Whether a file of <c>records/</c> is an archive or the minor table, not a person's record.</summary>
    /// <param name="fileName">The file's name.</param>
    public static bool IsOther(string fileName) => fileName == MinorFile || IsArchiveFile(fileName);

    /// <summary>An archive from its text; the error line when it is not a JSON object.</summary>
    /// <param name="fileName">The file's name in <c>records/</c>.</param>
    /// <param name="text">The file's text.</param>
    /// <param name="archive">The archive, or null on an error.</param>
    public static string? ParseArchive(string fileName, string text, out ArchiveRecord? archive)
    {
        archive = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return $"{RecordFiles.Folder}/{fileName}: must be a JSON object";
            var problems = RecordFiles.UnknownKeys(root, ArchiveKeys, "an archive has person, archive, title, lists");
            RecordFiles.TextFields(root, ["person", "archive", "title"], problems);
            var entries = RecordFiles.ReadList(root, "lists", RecordFiles.ReadEntry, problems);
            archive = new ArchiveRecord(fileName, RecordFiles.String(root, "person"), RecordFiles.String(root, "archive"), RecordFiles.String(root, "title"), entries, problems);
            return null;
        }
        catch (JsonException e)
        {
            return $"{RecordFiles.Folder}/{fileName}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
        }
    }

    /// <summary>The minor table from its text; the error line when it is not a JSON object.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="table">The table, or null on an error.</param>
    public static string? ParseMinor(string text, out MinorTable? table)
    {
        table = null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return $"{MinorTable.Label}: must be a JSON object";
            var problems = RecordFiles.UnknownKeys(root, TableKeys, "the minor table has notes, minor");
            var notes = RecordFiles.ReadList(root, "notes", n => n.ValueKind == JsonValueKind.String ? n.GetString() ?? "" : "", problems);
            var rows = RecordFiles.ReadList(root, "minor", ReadRow, problems);
            table = new MinorTable(notes, rows, problems);
            return null;
        }
        catch (JsonException e)
        {
            return $"{MinorTable.Label}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
        }
    }

    /// <summary>A minor table's entry as the file gives it.</summary>
    /// <param name="element">The entry's JSON.</param>
    static MinorRow ReadRow(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new MinorRow(null, null, null, null, null, null, null, ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, RowKeys, "an entry has name, pronouns, role, where, trait, attitude, met, source");
        RecordFiles.TextFields(element, RowKeys, problems);
        string? S(string key) => RecordFiles.String(element, key);
        return new MinorRow(S("name"), S("role"), S("where"), S("trait"), S("attitude"), S("met"), S("source"), problems) { Pronouns = S("pronouns") };
    }

    /// <summary>
    /// The breaks of an archive: its person and archive file name, and each entry's list, text, source and dates, as a
    /// record's list entries are checked.
    /// </summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="archive">The archive.</param>
    public static IEnumerable<string> Errors(SceneBook scenes, ArchiveRecord archive)
    {
        foreach (string problem in archive.Problems)
            yield return $"{archive.Label}: {problem}";
        if (string.IsNullOrWhiteSpace(archive.Person))
            yield return $"{archive.Label}: \"person\" must name the person whose sheet it archives";
        if (archive.Archive is not { } file || !ArchiveName().IsMatch(file))
            yield return $"{archive.Label}: archive \"{archive.Archive}\" must be the archive's file name, npc-<name>-history.md or pc-<name>-history.md";
        for (int i = 0; i < archive.Entries.Count; i++)
        {
            var entry = archive.Entries[i];
            string where = $"{archive.Label} list {i + 1}" + (entry.List is { } l ? $" (\"{l}\")" : "");
            foreach (string problem in Shape(entry))
                yield return $"{where}: {problem}";
            if (RecordRules.SourceError(scenes, entry.Source) is { } source)
                yield return $"{where}: {source}";
            if (RecordDates.Error(entry.Text, scenes.Calendar) is { } date)
                yield return $"{where}: {date}";
        }
    }

    /// <summary>What is wrong with the shape of an archive's entry: a bad key or field, no list, no text.</summary>
    /// <param name="entry">The entry.</param>
    static IEnumerable<string> Shape(ListEntry entry)
    {
        foreach (string problem in entry.Problems)
            yield return problem;
        if (string.IsNullOrWhiteSpace(entry.List))
            yield return "no list (the section it was moved from, such as History)";
        if (string.IsNullOrWhiteSpace(entry.Text))
            yield return "no text";
    }

    /// <summary>The first thing that keeps an archive's entries from going back on a sheet; null when they can.</summary>
    /// <param name="archive">The archive.</param>
    public static string? Broken(ArchiveRecord archive) =>
        archive.Problems.FirstOrDefault()
        ?? (archive.Entries.Count == 0 ? "it has no entries"
            : archive.Entries.SelectMany((e, i) => Shape(e).Select(problem => $"list {i + 1}: {problem}")).FirstOrDefault());

    /// <summary>
    /// The breaks of the minor table: each entry's name and source, one entry a name, full dates in every column, and no
    /// entry for a person whose record holds a sheet (promoted: their facts are in their record).
    /// </summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="table">The table.</param>
    /// <param name="records">The campaign's person records.</param>
    public static IEnumerable<string> Errors(SceneBook scenes, MinorTable table, IEnumerable<PersonRecord> records)
    {
        foreach (string problem in table.Problems)
            yield return $"{MinorTable.Label}: {problem}";
        var sheeted = new HashSet<string>(records.Where(r => r.Sheet is not null).Select(r => r.Person), StringComparer.OrdinalIgnoreCase);
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < table.Rows.Count; i++)
        {
            var row = table.Rows[i];
            string where = $"{MinorTable.Label} entry {i + 1}" + (row.Name is { } n ? $" (\"{n}\")" : "");
            foreach (string problem in row.Problems)
                yield return $"{where}: {problem}";
            if (string.IsNullOrWhiteSpace(row.Name))
                yield return $"{where}: no name";
            else if (names.TryGetValue(row.Name.Trim(), out int first))
                yield return $"{where}: {row.Name.Trim()} has entry {first + 1} already: change that one, or put this one back";
            else
            {
                names[row.Name.Trim()] = i;
                if (sheeted.Contains(row.Name.Trim()))
                    yield return $"{where}: {row.Name.Trim()}'s record holds their sheet: move what this entry says into it and remove the entry";
            }
            if (RecordRules.SourceError(scenes, row.Source) is { } source)
                yield return $"{where}: {source}";
            foreach (string? text in new[] { row.Role, row.Where, row.Trait, row.Attitude, row.Met })
                if (RecordDates.Error(text, scenes.Calendar) is { } date)
                {
                    yield return $"{where}: {date}";
                    break;
                }
        }
    }

    /// <summary>
    /// An archive as the <c>-history.md</c> file's Markdown: the title, the standing line, then its entries as bullets,
    /// under a <c>## </c> heading for each list when it has more than one. With <paramref name="sources"/> each ends with its
    /// source in brackets.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="sources">True to print each entry's source.</param>
    public static List<string> Print(ArchiveRecord archive, bool sources)
    {
        string sheet = archive.Archive is { } a ? a.Replace("-history.md", ".md", StringComparison.Ordinal) : "the sheet";
        var lines = new List<string>
        {
            $"# {archive.Title ?? $"{archive.Person}: older history"}",
            "",
            $"Older entries of `{sheet}`, moved at full saves to keep the sheet within budget. Resume does not read this file; search it when a past detail comes up.",
        };
        var lists = archive.Entries.Select(e => e.List ?? "").Distinct(StringComparer.Ordinal).ToList();
        foreach (string list in lists)
        {
            lines.Add("");
            if (lists.Count > 1)
            {
                lines.Add("## " + list);
                lines.Add("");
            }
            foreach (var entry in archive.Entries.Where(e => (e.List ?? "") == list))
                lines.Add($"- {entry.Text}" + (sources && entry.Source is { } s ? $" ({s})" : ""));
        }
        return lines;
    }

    /// <summary>
    /// The minor table as <c>minor-npcs.md</c>: the title, the standing line, the notes, and the table in the template's
    /// columns. With <paramref name="sources"/> a Source column is added.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="sources">True to add each entry's source.</param>
    public static List<string> Print(MinorTable table, bool sources)
    {
        var lines = new List<string> { "# Minor NPCs", "", MinorLine };
        foreach (string note in table.Notes.Where(n => n.Trim().Length > 0))
        {
            lines.Add("");
            lines.Add(note);
        }
        // The Pronouns column (plan 384) is printed once any entry has pronouns, so a table from before it prints as it did.
        bool pronouns = table.Rows.Any(r => !string.IsNullOrWhiteSpace(r.Pronouns));
        string[] columns = pronouns ? [Columns[0], "Pronouns", .. Columns[1..]] : Columns;
        if (sources)
            columns = [.. columns, "Source"];
        lines.Add("");
        lines.Add("| " + string.Join(" | ", columns) + " |");
        lines.Add("|" + string.Concat(columns.Select(_ => "---|")));
        static string Cell(string? text) => (text ?? "").Replace("|", "\\|", StringComparison.Ordinal).Replace('\n', ' ').Trim();
        foreach (var row in table.Rows)
        {
            string?[] cells = pronouns ? [row.Name, row.Pronouns, row.Role, row.Where, row.Trait, row.Attitude, row.Met]
                                       : [row.Name, row.Role, row.Where, row.Trait, row.Attitude, row.Met];
            if (sources)
                cells = [.. cells, row.Source];
            lines.Add("| " + string.Join(" | ", cells.Select(Cell)) + " |");
        }
        return lines;
    }

    /// <summary>
    /// The files of <c>character-sheets/</c> that the campaign's archives and minor table print, where the Markdown file
    /// is gone: each archive's <c>-history.md</c>, then <c>minor-npcs.md</c>. A file still there is left to the file.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<OtherPrint> Printed(string campaignFolder) => Printed(campaignFolder, RecordFiles.Read(campaignFolder));

    /// <summary><see cref="Printed(string)"/> from records already read.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="loaded">Its records.</param>
    public static List<OtherPrint> Printed(string campaignFolder, RecordFiles.Loaded loaded)
    {
        string folder = Path.Combine(campaignFolder, "character-sheets");
        var prints = new List<OtherPrint>();
        foreach (var archive in loaded.Archives.Where(a => a.Archive is { } f && ArchiveName().IsMatch(f) && !File.Exists(Path.Combine(folder, f))))
            prints.Add(new OtherPrint(archive.Archive!, Print(archive, sources: false), Print(archive, sources: true)));
        if (loaded.Minor is { } table && !File.Exists(Path.Combine(folder, MinorSheet)))
            prints.Add(new OtherPrint(MinorSheet, Print(table, sources: false), Print(table, sources: true)));
        return prints;
    }
}
