using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.ContextCheck;
using Dmc.Size;

namespace Dmc.Retrieval;

/// <summary>
/// The hook's sheet lines (spec 016 FR-008, research R4, contracts/context-check-sheets.md): for each person the Scene
/// block's Present line or the Combat tracker names who has a sheet, the lines of that sheet that say what is true of
/// them now (looks, where they are, how they move, what they can and cannot do, what they carry), so DMC has them in
/// front of it before it answers. A person is shown again only once <see cref="Refresh"/> tokens of context have passed
/// since their lines were last shown or their sheet was read: a Read of their file in <c>character-sheets/</c>, or for a
/// sheet held in their record, a Read of <c>records/&lt;name&gt;.json</c> or a <c>dmc records show</c> that prints it
/// (spec 049). <c>dmc context-check</c> prints it after the canon reminder. Reads only, stores nothing: what was shown and read is read back from the session's log.
/// </summary>
internal static partial class SheetReminder
{
    /// <summary>The most bytes the sheet lines may print, their header included: about 4,000 tokens (<c>Measurement.Tokens</c>).</summary>
    public const int CapBytes = 10_000;

    /// <summary>The tokens of context after which a person shown or read is shown again.</summary>
    public const long Refresh = 100_000;

    /// <summary>The start of the header; the log is searched for it.</summary>
    public const string HeaderStart = "Sheets of ";

    /// <summary>The end of the header, after the people's names.</summary>
    public const string HeaderEnd = " (what their sheets say now; read the sheet for more):";

    /// <summary>The separator between the people's names in the header.</summary>
    const string NameSeparator = "; ";

    /// <summary>The folder of the sheets in a campaign.</summary>
    const string SheetsFolder = "character-sheets";

    /// <summary>The options of <c>dmc records show</c> that print a record as a sheet (spec 036 FR-009): each holds the play card's fields.</summary>
    static readonly string[] SheetParts = ["--card", "--sheet", "--all"];

    /// <summary>
    /// The fields printed, in order; each is the labels that may hold it, the play card's first and the older shape's
    /// second. The first line of the sheet with any of a field's labels is the one printed.
    /// </summary>
    internal static readonly string[][] Fields =
    [
        ["Looks", "Appearance"],
        ["Usually found"],
        ["AC, max HP, speed, saves, senses", "Speed"],
        ["Standing traits that change play", "Traits"],
        ["Items used in play"],
    ];

    /// <summary>An HTML comment on one line.</summary>
    [GeneratedRegex(@"<!--.*?-->")]
    private static partial Regex InlineComment();

    /// <summary>What the sheet part found: the lines to print, and the people present whose sheets hold none of the fields.</summary>
    /// <param name="Lines">The header and the lines; empty for none.</param>
    /// <param name="WithoutFields">The titles of the present people whose sheets hold none of the fields, for the canon reminder to cover.</param>
    /// <param name="Due">The people due, in order, so a caller with less room can print them again with <see cref="Lines"/> and a smaller cap, without reading the log and the records again (spec 049).</param>
    internal readonly record struct Found(List<string> Lines, List<string> WithoutFields, List<Person> Due)
    {
        /// <summary>Nothing to print and no one to hand on.</summary>
        public static Found None => new([], [], []);
    }

    /// <summary>One present person's sheet.</summary>
    /// <param name="File">The sheet's file name.</param>
    /// <param name="Title">Its <c># </c> title.</param>
    /// <param name="At">Where the Present text first names them, for the order.</param>
    /// <param name="Lines">The fields' lines found on it, in <see cref="Fields"/> order.</param>
    /// <param name="Record">The record that prints the sheet, when its Markdown file is gone (spec 036 FR-010); null for a Markdown sheet.</param>
    internal sealed record Person(string File, string Title, int At, List<string> Lines, PersonRecords.PersonRecord? Record = null);

    /// <summary>
    /// The sheet lines for a hook's input: nothing when the input has no prompt or folder, the prompt is a command, the
    /// log is fresh (the first message after a <c>/clear</c> or of a session, whose resume reads the sheets next; spec 019
    /// FR-005), there is no active open campaign with a <c>game-state.md</c>, or no one present with a sheet is due.
    /// </summary>
    /// <param name="input">The hook's JSON (<c>prompt</c>, <c>cwd</c>, <c>transcript_path</c>).</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with, used when <c>cwd</c> is not a DMC folder; null for none.</param>
    /// <param name="contextNow">The session's latest context size, in tokens; 0 when it is not known, and then anyone shown or read since the latest compaction is skipped.</param>
    /// <param name="freshLog">True when the session's log holds no compaction boundary and no reply yet (<see cref="TranscriptReader.IsFresh"/>); nothing is printed then.</param>
    /// <param name="cap">The most bytes the lines may take: <see cref="CapBytes"/>, or less when the hook's other parts leave less of its output's cap (<see cref="Commands.ContextCheckCommand.OutputCapBytes"/>).</param>
    /// <returns>The lines to print and the people to hand on to the canon reminder.</returns>
    /// <exception cref="JsonException">The input is not JSON; the caller turns any failure into silence.</exception>
    public static Found For(string input, string? projectFolder, long contextNow, bool freshLog = false, int cap = CapBytes)
    {
        var (_, prompt) = HookInput.Field(input, "prompt");
        if (string.IsNullOrWhiteSpace(prompt) || prompt.TrimStart().StartsWith('/'))
            return Found.None;
        if (freshLog)
            return Found.None;
        var (_, log) = HookInput.Field(input, "transcript_path");
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null || CanonReminder.ActiveCampaign(folder) is not { } campaign)
            return Found.None;
        string root = Path.Combine(folder, "adventures", campaign);
        string gameState = Path.Combine(root, "game-state.md");
        if (Campaign.ClosedCampaign.IsClosed(root) || !File.Exists(gameState))
            return Found.None;

        var present = Present(root, ReadSet.PresentText(Measurement.ReadLines(gameState)));
        if (present.Count == 0)
            return Found.None;
        var without = present.Where(p => p.Lines.Count == 0).Select(p => p.Title).ToList();
        var due = present.Where(p => p.Lines.Count > 0).ToList();
        if (due.Count > 0 && !string.IsNullOrEmpty(log))
        {
            var seen = Seen(Commands.ContextCheckCommand.ExpandUser(log, OperatingSystem.IsWindows()), contextNow);
            if (seen.Shows.Count > 0 && due.Any(p => p.Record is not null))
                AddShows(seen, folder, campaign);
            due = due.Where(p => !Recent(seen, p, contextNow)).ToList();
        }
        return new Found(Lines(due, cap), without, due);
    }

    /// <summary>
    /// The sheets of the people a Present text names, in the order it names them: every <c>character-sheets/*.md</c>
    /// except <c>minor-npcs.md</c>, the <c>*-history.md</c> files and a PC's, matched by <see cref="ReadSet.MentionAt"/>
    /// as <c>dmc size</c> matches a companion's sheet; then each row of the minor table (<c>records/minor-npcs.json</c>)
    /// whose name it names and who has no sheet, as one line of their role, trait and attitude (spec 055: a minor NPC's
    /// row was not in front of DMC when they spoke; since plan 381 the resume reads the table, and the line keeps the
    /// row near the reply, as the sheet lines keep a sheet's). A crowd or a name with neither matches nothing.
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="presentText">The Present line and Combat tracker (<see cref="ReadSet.PresentText"/>).</param>
    internal static List<Person> Present(string root, string presentText)
    {
        string folder = Path.Combine(root, SheetsFolder);
        if (presentText.Trim().Length == 0)
            return [];
        var people = new List<Person>();
        var sheets = new List<(string File, List<Line> Lines, PersonRecords.PersonRecord? Record)>();
        if (Directory.Exists(folder))
            foreach (string file in Directory.EnumerateFiles(folder, "*.md").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal))
                if (PersonRecords.RecordFiles.IsPersonSheet(file))
                    sheets.Add((file, Measurement.ReadLines(Path.Combine(folder, file)), null));
        // A sheet a record prints where its Markdown file is gone (spec 036 FR-010).
        sheets.AddRange(PersonRecords.RecordSheet.Printed(root).Select(p => (p.File, PersonRecords.RecordSheet.Measured(p.Lines), p.Record)));
        foreach (var (file, lines, record) in sheets)
        {
            if (file.StartsWith("pc-", StringComparison.Ordinal))
                continue;
            string title = lines.FirstOrDefault(l => l.Text.StartsWith("# ", StringComparison.Ordinal)).Text is { } t ? t[2..].Trim() : Path.GetFileNameWithoutExtension(file);
            int at = ReadSet.MentionAt(presentText, title);
            if (at >= 0)
                people.Add(new Person(file, title, at, FieldLines(lines), record));
        }
        foreach (var (name, line) in MinorRows(root))
        {
            // The whole name only: a minor NPC's first or last word alone ("Tom") would print one stranger's row for another.
            int at = ReadSet.WholeWordAt(presentText, name);
            if (at >= 0 && !people.Any(p => string.Equals(p.Title, name, StringComparison.OrdinalIgnoreCase)))
                people.Add(new Person(PersonRecords.RecordArchives.MinorFile, name, at, [line]));
        }
        return people.OrderBy(p => p.At).ThenBy(p => p.File, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The minor table's people who have a name, each with one line of what the hook prints for them: their pronouns
    /// in brackets after the name (plan 384), then their role, trait and attitude, each left out when empty (spec 055). A
    /// missing or unreadable table has none.
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    internal static List<(string Name, string Line)> MinorRows(string root)
    {
        string file = Path.Combine(root, PersonRecords.RecordFiles.Folder, PersonRecords.RecordArchives.MinorFile);
        if (!File.Exists(file) || PersonRecords.RecordArchives.ParseMinor(File.ReadAllText(file), out var table) is not null || table is null)
            return [];
        var rows = new List<(string, string)>();
        foreach (var row in table.Rows)
        {
            if (string.IsNullOrWhiteSpace(row.Name))
                continue;
            var parts = new[] { row.Role, row.Trait, row.Attitude is { Length: > 0 } a ? "attitude: " + a : null }
                .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim());
            string pronouns = string.IsNullOrWhiteSpace(row.Pronouns) ? "" : $" ({row.Pronouns.Trim()})";
            rows.Add((row.Name.Trim(), $"- **{row.Name.Trim()}**{pronouns}: {string.Join("; ", parts)}"));
        }
        return rows;
    }

    /// <summary>
    /// The lines of a sheet that hold the <see cref="Fields"/>, one per field, each the first line with any of its labels
    /// (outside HTML comments) that has text after the label. A field the sheet lacks is left out.
    /// </summary>
    /// <param name="lines">The sheet's lines.</param>
    internal static List<string> FieldLines(IReadOnlyList<Line> lines)
    {
        var found = new List<string>();
        var outside = ReadSet.OutsideComments(lines).ToList();
        foreach (var labels in Fields)
        {
            string? line = outside.FirstOrDefault(l => labels.Any(label => HasValue(l, label)));
            if (line is not null)
                found.Add(line.TrimEnd());
        }
        return found;
    }

    /// <summary>Whether a line is a field line with this label, ignoring case as the sheet check does, and some text after the label's colon.</summary>
    /// <param name="line">A sheet line, comments removed.</param>
    /// <param name="label">The field's label, as written between <c>**</c>.</param>
    static bool HasValue(string line, string label)
    {
        string start = $"- **{label}**";
        if (!line.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            return false;
        int colon = line.IndexOf(':', start.Length);
        return colon >= 0 && InlineComment().Replace(line[(colon + 1)..], "").Trim().Length > 0;
    }

    /// <summary>
    /// The header and the lines for some people, in the order given, while the whole fits in the cap. A person whose
    /// lines do not all fit is left out, header and lines, so a later message tries again.
    /// </summary>
    /// <param name="people">The people due, in the Present text's order.</param>
    /// <param name="cap">The most bytes the whole may take; <see cref="CapBytes"/> by default.</param>
    internal static List<string> Lines(IReadOnlyList<Person> people, int cap = CapBytes)
    {
        var shown = new List<Person>();
        var body = new List<string>();
        int used = Recall.Bytes(HeaderStart + HeaderEnd);
        foreach (var person in people)
        {
            string source = person.File == PersonRecords.RecordArchives.MinorFile
                ? PersonRecords.MinorTable.Label
                : $"{SheetsFolder}/{person.File}";
            var lines = person.Lines.Select(l => $"{source} | {l}").ToList();
            int cost = lines.Sum(Recall.Bytes) + Encoding.UTF8.GetByteCount(person.Title) + (shown.Count > 0 ? NameSeparator.Length : 0);
            if (used + cost > cap)
                continue;
            shown.Add(person);
            body.AddRange(lines);
            used += cost;
        }
        if (shown.Count == 0)
            return [];
        var output = new List<string> { HeaderStart + string.Join(NameSeparator, shown.Select(p => p.Title)) + HeaderEnd };
        output.AddRange(body);
        return output;
    }

    /// <summary>When each person was last shown and each sheet last read, in the log's current part.</summary>
    /// <param name="Shown">The context, in tokens, at which each title was last named in a header this hook printed.</param>
    /// <param name="Read">The context at which each sheet file name (lower case) was last opened by a Read tool call.</param>
    /// <param name="Records">
    /// The context at which each record (<see cref="RecordKey"/>: its campaign and file name, so another campaign's
    /// record of the same name is not this one) was last read: opened by a Read tool call in a <c>records/</c> folder,
    /// or (after <see cref="AddShows"/>) printed as a sheet by a <c>dmc records show</c> (spec 049).
    /// </param>
    /// <param name="Shows">Each <c>dmc records show</c> that printed sheets, latest first, for <see cref="AddShows"/> to match to records.</param>
    internal sealed record SeenInLog(Dictionary<string, long> Shown, Dictionary<string, long> Read, Dictionary<string, long> Records, List<RecordsShow> Shows);

    /// <summary>One <c>dmc records show</c> in a Bash or PowerShell call, with <c>--card</c>, <c>--sheet</c> or <c>--all</c> (spec 049).</summary>
    /// <param name="Campaign">The campaign it names, as typed.</param>
    /// <param name="Names">The persons it names, as typed; empty for every record of the campaign.</param>
    /// <param name="At">The context of the call that ran it.</param>
    internal sealed record RecordsShow(string Campaign, List<string> Names, long At);

    /// <summary>What one assistant record's tool calls read.</summary>
    /// <param name="Sheets">The file names (lower case) of the <c>character-sheets/</c> files Read calls open.</param>
    /// <param name="Records">The <c>records/</c> files Read calls open, each as its campaign's folder and file name (<see cref="RecordKey"/>).</param>
    /// <param name="Shows">The campaign and names of each <c>dmc records show</c> that prints sheets.</param>
    internal sealed record CallReads(List<string> Sheets, List<string> Records, List<(string Campaign, List<string> Names)> Shows);

    /// <summary>Whether a person was shown, or their sheet or record read, within <see cref="Refresh"/> tokens of now.</summary>
    /// <param name="seen">What the log holds, with the shows matched to records (<see cref="AddShows"/>).</param>
    /// <param name="person">The person.</param>
    /// <param name="contextNow">The latest context; 0 when not known, which counts anything seen as recent.</param>
    static bool Recent(SeenInLog seen, Person person, long contextNow)
    {
        bool Near(long at) => contextNow == 0 || contextNow - at < Refresh;
        return (seen.Shown.TryGetValue(person.Title, out long shown) && Near(shown))
               || (seen.Read.TryGetValue(person.File.ToLowerInvariant(), out long read) && Near(read))
               || (person.Record is { } record && seen.Records.TryGetValue(RecordKey(record.Campaign, record.FileName), out long held) && Near(held));
    }

    /// <summary>The key of a record in <see cref="SeenInLog.Records"/>: its campaign's folder name and its file name, lower case.</summary>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <param name="file">The record's file name in <c>records/</c>.</param>
    static string RecordKey(string campaign, string file) => $"{campaign}/{file}".ToLowerInvariant();

    /// <summary>
    /// Adds to <see cref="SeenInLog.Records"/> the records each <c>dmc records show</c> of the log printed as a sheet, as
    /// the command picks them (<see cref="Commands.RecordsCommand.Matches"/>; every record of the campaign when it names
    /// no one). Only a show of the active campaign counts: another campaign's print is not this campaign's record. The
    /// index is the one the command reads, so a name picks the record it printed.
    /// </summary>
    /// <param name="seen">What the log holds; its <see cref="SeenInLog.Records"/> grows.</param>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The active campaign's folder name.</param>
    static void AddShows(SeenInLog seen, string folder, string campaign)
    {
        var index = PersonRecords.RecordIndex.Build(folder, campaign);
        foreach (var show in seen.Shows.Where(s => s.Campaign == campaign))
        {
            var records = show.Names.Count == 0
                ? index.Records.Where(r => r.Campaign == campaign)
                : show.Names.SelectMany(n => Commands.RecordsCommand.Matches(index, n));
            foreach (var record in records.Where(r => r.Campaign == campaign))
                if (!seen.Records.TryGetValue(RecordKey(campaign, record.FileName), out long at) || at < show.At)
                    seen.Records[RecordKey(campaign, record.FileName)] = show.At;
        }
    }

    /// <summary>
    /// What the log holds of the last <see cref="Refresh"/> tokens after its latest compaction boundary: each sheet-lines
    /// header this hook printed, at the context of the last call before it, and each Read tool call of a
    /// <c>character-sheets/</c> or <c>records/</c> file and each <c>dmc records show</c> that prints sheets (spec 049), at
    /// the context of the call that made it. The log is read from the end, with the
    /// break line's reader (<see cref="TranscriptReader"/>), and the read stops at the first call more than
    /// <see cref="Refresh"/> below <paramref name="contextNow"/>, since nothing older can be recent, or at a compaction
    /// boundary: about 100,000 tokens of log, not the whole of it (the code review of PR #230 measured the whole-log scan
    /// at 214 ms on a 6.8 MB log). Only lines that could be a call, a boundary or a header are classified, and only a call
    /// that reads a sheet, or a header, is parsed further. A missing log holds nothing. Should the context fall and rise
    /// again within one part, the read stops early and a person is shown sooner, never later.
    /// </summary>
    /// <param name="log">The session's log, a JSON-lines file.</param>
    /// <param name="contextNow">The latest context, in tokens; 0 when not known, and then the whole part is read.</param>
    internal static SeenInLog Seen(string log, long contextNow)
    {
        var seen = new SeenInLog(new Dictionary<string, long>(StringComparer.Ordinal), new Dictionary<string, long>(StringComparer.Ordinal),
            new Dictionary<string, long>(StringComparer.Ordinal), []);
        if (!File.Exists(log))
            return seen;
        long limit = contextNow - Refresh;
        var pending = new List<string>(); // header names waiting for the call before them, which comes later in this read

        // The latest of each is kept: read from the end, that is the first one met.
        void Settle(long at)
        {
            foreach (string title in pending)
                seen.Shown.TryAdd(title, at);
            pending.Clear();
        }

        TranscriptReader.ScanBackwards(log, line =>
        {
            var span = line.Span;
            bool header = span.IndexOf("Sheets of "u8) >= 0;
            if (!header && span.IndexOf("\"type\":\"assistant\""u8) < 0 && span.IndexOf("compact_boundary"u8) < 0)
                return false;
            Classified found;
            try
            {
                found = TranscriptReader.Classify(line);
            }
            catch (Exception e) when (e is InvalidDataException or FormatException or InvalidOperationException)
            {
                return false; // a record of a shape the reader does not know: skipped, as before
            }
            if (found.Kind == RecordKind.Compaction)
            {
                Settle(0);
                return true;
            }
            if (found.Kind == RecordKind.Assistant)
            {
                Settle(found.Context);
                if ((span.IndexOf("character-sheets"u8) >= 0 || span.IndexOf("records"u8) >= 0)
                    && (span.IndexOf("\"name\":\"Read\""u8) >= 0 || span.IndexOf("\"name\":\"Bash\""u8) >= 0 || span.IndexOf("\"name\":\"PowerShell\""u8) >= 0))
                {
                    var reads = Reads(Encoding.UTF8.GetString(span));
                    foreach (string file in reads.Sheets)
                        seen.Read.TryAdd(file, found.Context);
                    foreach (string file in reads.Records)
                        seen.Records.TryAdd(file, found.Context);
                    seen.Shows.AddRange(reads.Shows.Select(s => new RecordsShow(s.Campaign, s.Names, found.Context)));
                }
                return contextNow > 0 && found.Context < limit;
            }
            if (header)
                pending.AddRange(HeaderNames(Encoding.UTF8.GetString(span)));
            return false;
        });
        Settle(0); // headers with no call before them in the log
        return seen;
    }

    /// <summary>
    /// What an assistant record's tool calls read: the <c>character-sheets/</c> and <c>records/</c> files its Read calls
    /// open, and each <c>dmc records show</c> its Bash and PowerShell calls run with <c>--card</c>, <c>--sheet</c> or
    /// <c>--all</c> (<see cref="ShowsIn"/>).
    /// </summary>
    /// <param name="line">One log line holding an assistant record.</param>
    internal static CallReads Reads(string line)
    {
        var reads = new CallReads([], [], []);
        try
        {
            using var record = JsonDocument.Parse(line);
            if (!record.RootElement.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                return reads;
            foreach (var block in content.EnumerateArray())
            {
                if (block.ValueKind != JsonValueKind.Object || String(block, "type") != "tool_use"
                    || !block.TryGetProperty("input", out var toolInput) || toolInput.ValueKind != JsonValueKind.Object)
                    continue;
                string? name = String(block, "name");
                if (name is "Bash" or "PowerShell" && String(toolInput, "command") is { } command)
                {
                    reads.Shows.AddRange(ShowsIn(command));
                    continue;
                }
                if (name != "Read" || String(toolInput, "file_path") is not { } path)
                    continue;
                string normal = path.Replace('\\', '/');
                string? parent = Path.GetFileName(Path.GetDirectoryName(normal) ?? "");
                string file = Path.GetFileName(normal).ToLowerInvariant();
                if (string.Equals(parent, SheetsFolder, StringComparison.OrdinalIgnoreCase))
                    reads.Sheets.Add(file);
                else if (string.Equals(parent, PersonRecords.RecordFiles.Folder, StringComparison.OrdinalIgnoreCase) && file.EndsWith(".json", StringComparison.Ordinal))
                    reads.Records.Add(RecordKey(Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(normal)) ?? "") ?? "", file));
            }
        }
        catch (JsonException)
        {
        }
        return reads;
    }

    /// <summary>
    /// The start of a <c>dmc records show</c> in a shell command: at the start of the command or after <c>;</c>,
    /// <c>&amp;</c>, <c>|</c>, <c>(</c> or a line end, <c>dmc</c> or <c>dmc.exe</c>, bare, quoted or with a path, a
    /// quoted path with spaces included (PowerShell's call operator <c>&amp;</c> allowed), as <c>DigestText</c> finds
    /// <c>dmc roll</c>.
    /// </summary>
    [GeneratedRegex(@"(?:^|[;&|(\n])\s*(?:&\s*)?(?:""[^""\n]*[/\\]|'[^'\n]*[/\\]|[""']|[^\s""']*[/\\])?dmc(?:\.exe)?[""']?\s+records\s+show(?![\w-])")]
    private static partial Regex RecordsShowStart();

    /// <summary>
    /// The campaign and names of each <c>dmc records show</c> in a shell command that prints sheets: one whose only
    /// option is <c>--card</c>, <c>--sheet</c> or <c>--all</c>; <c>--history</c> and <c>--minor</c> print other files.
    /// Its words are split as a shell would, quotes kept together and removed, up to the end of the command
    /// (<see cref="Words(string, int)"/>); <c>--folder</c> and its path are left out. A show the command refuses (no
    /// campaign first, two print options, another option) printed nothing and is left out (the code review of PR #324).
    /// </summary>
    /// <param name="command">The Bash or PowerShell call's command.</param>
    internal static List<(string Campaign, List<string> Names)> ShowsIn(string command)
    {
        var shows = new List<(string, List<string>)>();
        foreach (Match match in RecordsShowStart().Matches(command))
        {
            var words = Words(command, match.Index + match.Length);
            int folderAt = words.IndexOf("--folder");
            if (folderAt >= 0)
            {
                if (folderAt + 1 >= words.Count)
                    continue;
                words.RemoveRange(folderAt, 2);
            }
            // The command's own rules (RecordsCommand.Run and ShowPart): the campaign first, then one print option.
            if (words.Count == 0 || words[0].StartsWith("--", StringComparison.Ordinal))
                continue;
            var flags = words.Skip(1).Where(w => w.StartsWith("--", StringComparison.Ordinal)).ToList();
            if (flags.Count != 1 || !SheetParts.Contains(flags[0]))
                continue;
            shows.Add((words[0], words.Skip(1).Where(w => !w.StartsWith("--", StringComparison.Ordinal)).ToList()));
        }
        return shows;
    }

    /// <summary>
    /// The words of a shell command from a point to the end of its command: split at spaces outside quotes, a
    /// <c>'...'</c> or <c>"..."</c> part kept as one word without its quotes, and ended at a <c>;</c>, <c>&amp;</c>,
    /// <c>|</c>, <c>)</c>, line end, <c>&gt;</c> or <c>&lt;</c> outside quotes. A redirection's stream number
    /// (<c>2&gt;&amp;1</c>) is not a word.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="from">Where the words start.</param>
    static List<string> Words(string command, int from)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        bool inWord = false;
        char quote = '\0';
        for (int i = from; i < command.Length; i++)
        {
            char c = command[i];
            if (quote != '\0')
            {
                if (c == quote)
                    quote = '\0';
                else
                    word.Append(c);
                continue;
            }
            if (c is '"' or '\'')
            {
                quote = c;
                inWord = true;
                continue;
            }
            if (c is ';' or '&' or '|' or ')' or '\n' or '\r' or '>' or '<')
            {
                if (inWord && !(c is '>' or '<' && word.ToString().All(char.IsAsciiDigit)))
                    words.Add(word.ToString());
                return words;
            }
            if (char.IsWhiteSpace(c))
            {
                if (inWord)
                    words.Add(word.ToString());
                word.Clear();
                inWord = false;
                continue;
            }
            word.Append(c);
            inWord = true;
        }
        if (inWord)
            words.Add(word.ToString());
        return words;
    }

    /// <summary>The names in every sheet-lines header of a log line that is the hook's own output.</summary>
    /// <param name="line">One log line.</param>
    static List<string> HeaderNames(string line)
    {
        var names = new List<string>();
        try
        {
            using var record = JsonDocument.Parse(line);
            var root = record.RootElement;
            if (root.ValueKind != JsonValueKind.Object || String(root, "type") != "attachment" || !root.TryGetProperty("attachment", out var attachment)
                || attachment.ValueKind != JsonValueKind.Object || String(attachment, "hookEvent") != "UserPromptSubmit")
                return names;
            foreach (string text in (String(attachment, "content") ?? "").Split('\n'))
                if (text.StartsWith(HeaderStart, StringComparison.Ordinal) && text.EndsWith(HeaderEnd, StringComparison.Ordinal))
                    names.AddRange(text[HeaderStart.Length..^HeaderEnd.Length].Split(NameSeparator));
        }
        catch (JsonException)
        {
        }
        return names;
    }

    /// <summary>A string property of a JSON object, or null.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property's name.</param>
    static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
