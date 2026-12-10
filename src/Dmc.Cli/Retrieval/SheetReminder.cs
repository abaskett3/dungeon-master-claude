using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.ContextCheck;
using Dmc.Size;

namespace Dmc.Retrieval;

/// <summary>
/// The hook's sheet lines (spec 016 FR-008, spec 052, contracts/context-check-sheets.md): for each person the Scene
/// block's Present line or the Combat tracker names who has a sheet, the lines of that sheet that say what is true of
/// them now (looks, how they speak, where they are, how they move, what they can and cannot do, what they carry) and
/// what they know, so DMC has them in front of it before it answers. A person is shown once in each scene (who is
/// present, <see cref="SceneKey"/>), and again within a scene once <see cref="Refresh"/> tokens of context have passed.
/// A Read of their sheet does not count (spec 052, issue #253: to read a fact is not to use it). <c>dmc context-check</c>
/// prints it after the canon reminder. Reads only, stores nothing: what was shown is read back from the session's log.
/// </summary>
internal static partial class SheetReminder
{
    /// <summary>The most bytes the sheet lines may print, their header included: about 4,000 tokens (<c>Measurement.Tokens</c>).</summary>
    public const int CapBytes = 10_000;

    /// <summary>The most bytes one person's "What they know" lines may take, their heading included; the latest lines are kept.</summary>
    public const int KnowsCapBytes = 1_200;

    /// <summary>The tokens of context after which a person shown in this scene is shown again.</summary>
    public const long Refresh = 100_000;

    /// <summary>The start of the header, before the scene's key; the log is searched for it.</summary>
    public const string HeaderStart = "Sheets, scene ";

    /// <summary>The middle of the header, between the scene's key and the people's names.</summary>
    public const string HeaderMiddle = " (lines from their sheets, which can be out of date; read the sheet for more): ";

    /// <summary>The separator between the people's names in the header.</summary>
    const string NameSeparator = "; ";

    /// <summary>The folder of the sheets in a campaign.</summary>
    const string SheetsFolder = "character-sheets";

    /// <summary>The heading of a sheet's section of what the person knows, as <c>templates/npc-sheet.md</c> has it.</summary>
    public const string KnowsHeading = "What they know";

    /// <summary>
    /// The line after the header when any "What they know" lines print (#253, after the #335 replay: in all four runs a
    /// companion stated a fact from the brief that he never learned in play, with his knowledge lines silent on it).
    /// </summary>
    public const string KnowsRule = "A person knows only their \"What they know\" lines and what they saw or were told in play; the brief, the summary and the DM's notes are not theirs to know.";

    /// <summary>
    /// The fields printed, in order; each is the labels that may hold it, the play card's first and the older shape's
    /// second. The first line of the sheet with any of a field's labels is the one printed, so a sheet with a play card
    /// prints the card's Voice, not the Voice of Playing them.
    /// </summary>
    internal static readonly string[][] Fields =
    [
        ["Looks", "Appearance"],
        ["Voice"],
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
    /// <param name="Due">The people due, in order, so a caller with less room can print them again with <see cref="SheetReminder.Lines"/> and a smaller cap, without reading the log and the records again (spec 049).</param>
    /// <param name="Scene">The scene's key (<see cref="SceneKey"/>), for the header of such a second print.</param>
    internal readonly record struct Found(List<string> Lines, List<string> WithoutFields, List<Person> Due, string Scene)
    {
        /// <summary>Nothing to print and no one to hand on.</summary>
        public static Found None => new([], [], [], "");
    }

    /// <summary>One present person's sheet.</summary>
    /// <param name="File">The sheet's file name.</param>
    /// <param name="Title">Its <c># </c> title.</param>
    /// <param name="At">Where the Present text first names them, for the order.</param>
    /// <param name="Lines">The fields' lines found on it, in <see cref="Fields"/> order.</param>
    /// <param name="Knows">Its "What they know" lines that fit <see cref="KnowsCapBytes"/>, the latest kept, in the sheet's order (<see cref="KnowsLines"/>).</param>
    /// <param name="KnowsLeft">How many earlier "What they know" lines did not fit.</param>
    internal sealed record Person(string File, string Title, int At, List<string> Lines, List<string> Knows, int KnowsLeft = 0);

    /// <summary>
    /// The sheet lines for a hook's input: nothing when the input has no prompt or folder, the prompt is a command, the
    /// log is fresh (the first message after a <c>/clear</c> or of a session, whose resume reads the sheets next; spec 019
    /// FR-005), there is no active open campaign with a <c>game-state.md</c>, or no one present with a sheet is due.
    /// </summary>
    /// <param name="input">The hook's JSON (<c>prompt</c>, <c>cwd</c>, <c>transcript_path</c>).</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with, used when <c>cwd</c> is not a DMC folder; null for none.</param>
    /// <param name="contextNow">The session's latest context size, in tokens; 0 when it is not known, and then anyone shown in this scene since the latest compaction is skipped.</param>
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
        string scene = SceneKey(present.Select(p => p.Title));
        // Someone the sheet part prints nothing for is handed to canon; someone with only knowledge is printed here.
        var without = present.Where(p => p.Lines.Count == 0 && p.Knows.Count == 0).Select(p => p.Title).ToList();
        var due = present.Where(p => p.Lines.Count > 0 || p.Knows.Count > 0).ToList();
        if (due.Count > 0 && !string.IsNullOrEmpty(log))
        {
            var shown = Seen(Commands.ContextCheckCommand.ExpandUser(log, OperatingSystem.IsWindows()), contextNow, scene);
            due = due.Where(p => !Recent(shown, scene, p, contextNow)).ToList();
        }
        return new Found(Lines(due, scene, cap), without, due, scene);
    }

    /// <summary>
    /// The key of a scene for the sheet lines: <see cref="RowsReminder.SceneKey"/> of the titles of the people present
    /// with a sheet, so a change in who of them is present makes a new scene and nothing else does (not an HP change in
    /// the Combat tracker, nor a note).
    /// </summary>
    /// <param name="titles">The present people's sheet titles.</param>
    internal static string SceneKey(IEnumerable<string> titles) => RowsReminder.SceneKey(titles);

    /// <summary>
    /// The sheets of the people a Present text names, in the order it names them: every <c>character-sheets/*.md</c>
    /// except <c>minor-npcs.md</c>, the <c>*-history.md</c> files and a PC's, and every sheet a record prints (spec 036),
    /// matched by <see cref="ReadSet.MentionAt"/> as the resume matches them; then each row of the minor table
    /// (<c>records/minor-npcs.json</c>) whose name it names and who has no sheet, as one line of their role, trait and
    /// attitude (spec 055: a minor NPC's row was never in front of DMC when they spoke). A crowd or a name with neither
    /// matches nothing.
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="presentText">The Present line and Combat tracker (<see cref="ReadSet.PresentText"/>).</param>
    internal static List<Person> Present(string root, string presentText)
    {
        string folder = Path.Combine(root, SheetsFolder);
        if (presentText.Trim().Length == 0)
            return [];
        var people = new List<Person>();
        var sheets = new List<(string File, List<Line> Lines)>();
        if (Directory.Exists(folder))
            foreach (string file in Directory.EnumerateFiles(folder, "*.md").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal))
                if (PersonRecords.RecordFiles.IsPersonSheet(file))
                    sheets.Add((file, Measurement.ReadLines(Path.Combine(folder, file))));
        // A sheet a record prints where its Markdown file is gone (spec 036 FR-010).
        sheets.AddRange(PersonRecords.RecordSheet.Printed(root).Select(p => (p.File, PersonRecords.RecordSheet.Measured(p.Lines))));
        foreach (var (file, lines) in sheets)
        {
            if (file.StartsWith("pc-", StringComparison.Ordinal))
                continue;
            string title = lines.FirstOrDefault(l => l.Text.StartsWith("# ", StringComparison.Ordinal)).Text is { } t ? t[2..].Trim() : Path.GetFileNameWithoutExtension(file);
            int at = ReadSet.MentionAt(presentText, title);
            if (at >= 0)
            {
                var (knows, left) = KnowsLines(lines, file);
                people.Add(new Person(file, title, at, FieldLines(lines), knows, left));
            }
        }
        foreach (var (name, line) in MinorRows(root))
        {
            // The whole name only: a minor NPC's first or last word alone ("Tom") would print one stranger's row for another.
            int at = ReadSet.WholeWordAt(presentText, name);
            if (at >= 0 && !people.Any(p => string.Equals(p.Title, name, StringComparison.OrdinalIgnoreCase)))
                people.Add(new Person(PersonRecords.RecordArchives.MinorFile, name, at, [line], []));
        }
        return people.OrderBy(p => p.At).ThenBy(p => p.File, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// The minor table's people who have a name, each with one line of what the hook prints for them: their role, trait
    /// and attitude, each left out when empty (spec 055). A missing or unreadable table has none.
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
            rows.Add((row.Name.Trim(), $"- **{row.Name.Trim()}**: {string.Join("; ", parts)}"));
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

    /// <summary>
    /// The lines of a sheet's <c>## What they know</c> section (spec 052): every line with text, outside HTML comments, up
    /// to the next <c>#</c> or <c>##</c> heading. When they take more than <see cref="KnowsCapBytes"/> as printed (each
    /// with its <c>character-sheets/&lt;file&gt; | </c> prefix, the heading line included), the latest are kept (a sheet
    /// adds what a person learns at the end), in the sheet's order, and a line counts the rest. When not even the latest
    /// fits, it is kept cut short with an ellipsis, so the newest knowledge is never lost without a trace (the code review
    /// of PR #328).
    /// </summary>
    /// <param name="lines">The sheet's lines.</param>
    /// <param name="file">The sheet's file name, for the prefix each printed line carries.</param>
    /// <returns>The lines kept, and how many earlier ones were left out.</returns>
    internal static (List<string> Knows, int Left) KnowsLines(IReadOnlyList<Line> lines, string file)
    {
        var section = new List<string>();
        bool inside = false;
        foreach (string text in ReadSet.OutsideComments(lines))
        {
            // Only a title or a section heading ends the section; a deeper heading is part of it.
            if (text.StartsWith("# ", StringComparison.Ordinal) || text.StartsWith("## ", StringComparison.Ordinal))
            {
                inside = text.StartsWith("## ", StringComparison.Ordinal) && text[3..].Trim().Equals(KnowsHeading, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (inside && text.Trim().Length > 0)
                section.Add(text.TrimEnd());
        }
        if (section.Count == 0)
            return ([], 0);
        string prefix = Prefix(file);
        int Cost(string line) => Recall.Bytes(prefix + line);
        int heading = Cost("## " + KnowsHeading);
        if (heading + section.Sum(Cost) <= KnowsCapBytes)
            return (section, 0);
        // Not all fit: the count line is printed too, so it counts against the cap.
        int used = heading + Cost(LeftLine(section.Count));
        int keep = 0;
        for (int i = section.Count - 1; i >= 0 && used + Cost(section[i]) <= KnowsCapBytes; i--)
        {
            used += Cost(section[i]);
            keep++;
        }
        if (keep > 0)
            return (section.GetRange(section.Count - keep, keep), section.Count - keep);
        return ([Cut(section[^1], KnowsCapBytes - used - Recall.Bytes(prefix))], section.Count - 1);
    }

    /// <summary>A line cut to at most this many UTF-8 bytes, ellipsis included, at a character boundary.</summary>
    /// <param name="line">The line.</param>
    /// <param name="bytes">The most bytes, without the line end.</param>
    static string Cut(string line, int bytes)
    {
        const string Ellipsis = "…";
        int room = Math.Max(0, bytes - Encoding.UTF8.GetByteCount(Ellipsis));
        var cut = new StringBuilder();
        foreach (var rune in line.EnumerateRunes())
        {
            if (Encoding.UTF8.GetByteCount(cut.ToString()) + rune.Utf8SequenceLength > room)
                break;
            cut.Append(rune.ToString());
        }
        return cut.ToString().TrimEnd() + Ellipsis;
    }

    /// <summary>The prefix of each printed line of a person: <c>character-sheets/&lt;file&gt; | </c>, or the minor table's label for a minor row (spec 055).</summary>
    /// <param name="file">The sheet's file name.</param>
    static string Prefix(string file) =>
        (file == PersonRecords.RecordArchives.MinorFile ? PersonRecords.MinorTable.Label : $"{SheetsFolder}/{file}") + " | ";

    /// <summary>The line that says how many earlier "What they know" lines were left out.</summary>
    /// <param name="left">How many.</param>
    static string LeftLine(int left) => $"({left} earlier {(left == 1 ? "line" : "lines")}: read the sheet)";

    /// <summary>Whether a line is a field line with this label and some text after the label's colon.</summary>
    /// <param name="line">A sheet line, comments removed.</param>
    /// <param name="label">The field's label, as written between <c>**</c>.</param>
    static bool HasValue(string line, string label)
    {
        string start = $"- **{label}**";
        if (!line.StartsWith(start, StringComparison.Ordinal))
            return false;
        int colon = line.IndexOf(':', start.Length);
        return colon >= 0 && InlineComment().Replace(line[(colon + 1)..], "").Trim().Length > 0;
    }

    /// <summary>
    /// The header and the lines for some people, in the order given, while the whole fits in the cap, in three passes
    /// (spec 052): first each person's looks and voice lines (<see cref="IsFirst"/>), whole; then each shown person's
    /// "What they know" lines, whole, while they fit; then the rest of each shown person's field lines, whole, while they
    /// fit. So in a crowded scene a speaker's voice and knowledge come before anyone's numbers and items (the quick check
    /// of #253: at a point with seven people, the field lines filled the cap and no knowledge printed). A person whose
    /// looks and voice do not fit is left out, header and lines, so a later message tries again. A person with neither
    /// is shown in the later passes when their lines fit. A person named in the header whose knowledge or other lines did
    /// not fit is not shown them again in this scene. When any knowledge prints, <see cref="KnowsRule"/> follows the
    /// header, its bytes counted with the first knowledge that fits.
    /// </summary>
    /// <param name="people">The people due, in the Present text's order.</param>
    /// <param name="scene">The scene's key (<see cref="SceneKey"/>).</param>
    /// <param name="cap">The most bytes the whole may take; <see cref="CapBytes"/> by default.</param>
    internal static List<string> Lines(IReadOnlyList<Person> people, string scene, int cap = CapBytes)
    {
        var shown = new List<Person>();
        var printed = new Dictionary<Person, List<string>>();
        int used = Recall.Bytes(HeaderStart + scene + HeaderMiddle);
        string PrefixOf(Person person) => Prefix(person.File);
        int NameCost(Person person) => shown.Contains(person) ? 0 : Encoding.UTF8.GetByteCount(person.Title) + (shown.Count > 0 ? NameSeparator.Length : 0);

        // Adds a person's lines when they fit, with the person's name in the header if it is not there yet.
        // Whether a knowledge block has been added, so the rule line after the header is counted once.
        bool rule = false;
        void Add(Person person, List<string> lines, bool knows = false)
        {
            if (lines.Count == 0)
                return;
            int cost = lines.Sum(l => Recall.Bytes(PrefixOf(person) + l)) + NameCost(person) + (knows && !rule ? Recall.Bytes(KnowsRule) : 0);
            if (used + cost > cap)
                return;
            rule |= knows;
            if (!shown.Contains(person))
                shown.Add(person);
            if (!printed.TryGetValue(person, out var list))
                printed[person] = list = [];
            list.AddRange(lines);
            used += cost;
        }

        // A person whose looks and voice did not fit gets nothing more: named in the header, they would be held back for the scene.
        bool Open(Person person) => shown.Contains(person) || !person.Lines.Any(IsFirst);
        foreach (var person in people)
            Add(person, person.Lines.Where(IsFirst).ToList());
        foreach (var person in people.Where(Open))
            Add(person, KnowsBlock(person), knows: true);
        foreach (var person in people.Where(Open))
            Add(person, person.Lines.Where(l => !IsFirst(l)).ToList());
        if (shown.Count == 0)
            return [];
        var ordered = people.Where(shown.Contains).ToList();
        var output = new List<string> { HeaderStart + scene + HeaderMiddle + string.Join(NameSeparator, ordered.Select(p => p.Title)) };
        if (rule)
            output.Add(KnowsRule);
        foreach (var person in ordered)
        {
            var lines = printed[person];
            output.AddRange(person.Lines.Where(lines.Contains).Select(l => PrefixOf(person) + l));
            if (lines.Contains("## " + KnowsHeading))
                output.AddRange(KnowsBlock(person).Select(l => PrefixOf(person) + l));
        }
        return output;
    }

    /// <summary>Whether a field line is a looks or voice line, which the first pass of <see cref="Lines"/> places.</summary>
    /// <param name="line">A field line.</param>
    static bool IsFirst(string line) =>
        line.StartsWith("- **Looks**", StringComparison.Ordinal) || line.StartsWith("- **Appearance**", StringComparison.Ordinal)
        || line.StartsWith("- **Voice**", StringComparison.Ordinal);

    /// <summary>A person's "What they know" lines as printed: the heading, the count of earlier lines left out when there are any, then the lines; none when they know nothing.</summary>
    /// <param name="person">The person.</param>
    static List<string> KnowsBlock(Person person)
    {
        if (person.Knows.Count == 0)
            return [];
        var block = new List<string> { "## " + KnowsHeading };
        if (person.KnowsLeft > 0)
            block.Add(LeftLine(person.KnowsLeft));
        block.AddRange(person.Knows);
        return block;
    }

    /// <summary>Whether a person was shown in this scene within <see cref="Refresh"/> tokens of now.</summary>
    /// <param name="shown">When each <c>scene|title</c> was last shown (<see cref="Seen"/>).</param>
    /// <param name="scene">The scene's key.</param>
    /// <param name="person">The person.</param>
    /// <param name="contextNow">The latest context; 0 when not known, which counts anything shown in this scene as recent.</param>
    static bool Recent(Dictionary<string, long> shown, string scene, Person person, long contextNow) =>
        shown.TryGetValue(scene + "|" + person.Title, out long at) && (contextNow == 0 || contextNow - at < Refresh);

    /// <summary>
    /// When each person was last shown in this scene, in the log's current part: each sheet-lines header this hook printed
    /// for this scene since the latest header of another scene, as <c>scene|title</c>, at the context of the last call
    /// before it. So a return to an earlier set of people is a new scene, and its people are shown again (the code review
    /// of PR #328). The log is read from the end, with the break line's reader (<see cref="TranscriptReader"/>), and the
    /// read stops at a header of another scene, at the first call more than <see cref="Refresh"/> below
    /// <paramref name="contextNow"/>, since nothing older can be recent, or at a compaction boundary. Only lines that
    /// could be a call, a boundary or a header are classified, and only a header is parsed further. A missing log holds
    /// nothing. Should the context fall and rise again within one part, the read stops early and a person is shown sooner,
    /// never later.
    /// </summary>
    /// <param name="log">The session's log, a JSON-lines file.</param>
    /// <param name="contextNow">The latest context, in tokens; 0 when not known, and then the whole part is read.</param>
    /// <param name="scene">The scene's key (<see cref="SceneKey"/>).</param>
    internal static Dictionary<string, long> Seen(string log, long contextNow, string scene)
    {
        var shown = new Dictionary<string, long>(StringComparer.Ordinal);
        if (!File.Exists(log))
            return shown;
        long limit = contextNow - Refresh;
        var pending = new List<string>(); // header entries waiting for the call before them, which comes later in this read
        bool ended = false; // a header of another scene was met: older headers are of an earlier visit

        // The latest of each is kept: read from the end, that is the first one met.
        void Settle(long at)
        {
            foreach (string entry in pending)
                shown.TryAdd(entry, at);
            pending.Clear();
        }

        TranscriptReader.ScanBackwards(log, line =>
        {
            var span = line.Span;
            bool header = span.IndexOf("Sheets, scene "u8) >= 0;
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
                return ended || contextNow > 0 && found.Context < limit;
            }
            if (header && !ended)
                foreach (string entry in HeaderEntries(Encoding.UTF8.GetString(span)))
                {
                    if (entry.StartsWith(scene + "|", StringComparison.Ordinal))
                        pending.Add(entry);
                    else
                        ended = true;
                }
            return false;
        });
        Settle(0); // headers with no call before them in the log
        return shown;
    }

    /// <summary>The <c>scene|title</c> entries of every sheet-lines header of a log line that is the hook's own output.</summary>
    /// <param name="line">One log line.</param>
    static List<string> HeaderEntries(string line)
    {
        var entries = new List<string>();
        try
        {
            using var record = JsonDocument.Parse(line);
            var root = record.RootElement;
            if (root.ValueKind != JsonValueKind.Object || String(root, "type") != "attachment" || !root.TryGetProperty("attachment", out var attachment)
                || attachment.ValueKind != JsonValueKind.Object || String(attachment, "hookEvent") != "UserPromptSubmit")
                return entries;
            foreach (string text in (String(attachment, "content") ?? "").Split('\n'))
            {
                if (!text.StartsWith(HeaderStart, StringComparison.Ordinal))
                    continue;
                int middle = text.IndexOf(HeaderMiddle, HeaderStart.Length, StringComparison.Ordinal);
                if (middle < 0)
                    continue;
                string scene = text[HeaderStart.Length..middle];
                entries.AddRange(text[(middle + HeaderMiddle.Length)..].Split(NameSeparator).Select(title => scene + "|" + title));
            }
        }
        catch (JsonException)
        {
        }
        return entries;
    }

    /// <summary>A string property of a JSON object, or null.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property's name.</param>
    static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
