using System.Globalization;
using Dmc.PersonRecords;
using Dmc.Size;

namespace Dmc.Sheets;

/// <summary>What an export or a check did.</summary>
/// <param name="Lines">What goes to standard output: the findings and warnings (capped at <see cref="Budgets.CheckLines"/>), then, for an export that was written, its one line.</param>
/// <param name="Refused">The one line of a refused export, for standard error and exit code 1; null when nothing was refused.</param>
/// <param name="Written">The page written, or null for a check or a refusal.</param>
internal sealed record SheetOutcome(IReadOnlyList<string> Lines, string? Refused, string? Written);

/// <summary>The party as <see cref="SheetExport.Party"/> reads it, for the map page (plan 394).</summary>
/// <param name="AsOf">The Scene's In-world date and time as written, or null when it has none.</param>
/// <param name="Blocks">Each <c>### </c> block under Party status, in order, with its fields and the sheet it names (one of <paramref name="Sheets"/>), or null when it names none or two (plan 396).</param>
/// <param name="Sheets">The sheet of each block that names exactly one, in the blocks' order, each once, not checked.</param>
internal sealed record PartyRead(string? AsOf, IReadOnlyList<(string Name, IReadOnlyList<SheetField> Fields, CharacterSheet? Sheet)> Blocks, IReadOnlyList<CharacterSheet> Sheets);

/// <summary>
/// The work of <c>dmc sheet</c> (spec 031): which characters, their files read, the structure check, and the page
/// written to <c>exports/sheets/&lt;campaign&gt;/</c> in the DMC folder, outside <c>adventures/</c>, so <c>dmc size</c>
/// and <c>dmc campaign export</c> never read it. Takes the DMC folder and the date as parameters, so a test touches
/// neither the real folder nor the clock. Writes only the one page, and only when the check finds nothing.
/// </summary>
internal static class SheetExport
{
    /// <summary>The folder under the DMC folder that holds the pages, one folder per campaign.</summary>
    public const string ExportFolder = "exports/sheets";

    /// <summary>The file name of the page <c>--party</c> writes.</summary>
    public const string PartyFile = "party.html";

    /// <summary>The file name of a page of several characters that is not the party.</summary>
    public const string SeveralFile = "sheets.html";


    /// <summary>A sheet file as found in <c>character-sheets/</c>, before it is chosen.</summary>
    /// <param name="File">The file name.</param>
    /// <param name="Title">Its <c># </c> title, or the file name without <c>.md</c>.</param>
    /// <param name="Lines">Its lines, comments removed.</param>
    /// <param name="Record">The record that prints it, or null for a Markdown sheet.</param>
    sealed record SheetFileText(string File, string Title, List<string> Lines, PersonRecord? Record)
    {
        /// <summary>Whether this is a player character's sheet (<c>pc-*.md</c>).</summary>
        public bool Pc => File.StartsWith("pc-", StringComparison.Ordinal);
    }

    /// <summary>Runs an export, or a check with <see cref="SheetRequest.Check"/>.</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="request">The command line, read.</param>
    /// <param name="today">The real date of the export, printed on the page.</param>
    /// <exception cref="DmcException">The campaign, a name or the party cannot be resolved, or a file cannot be read or written (one line, exit 1).</exception>
    public static SheetOutcome Run(string dmcFolder, SheetRequest request, DateOnly today)
    {
        string campaign = SizeReport.Target(dmcFolder, request.Campaign, "dmc sheet --campaign NAME");
        string root = Path.Combine(dmcFolder, "adventures", campaign);
        var files = SheetFiles(root);
        var state = GameState(root);
        var blocks = PartyBlocks(state);

        var skipped = new List<string>();
        var chosen = Choose(files, blocks, request, campaign, skipped);
        var records = RecordIndex.Build(dmcFolder, campaign).Records;
        var archives = new Lazy<List<OtherPrint>>(() => RecordArchives.Printed(root));
        var sheets = chosen.Select(f => Read(root, f, blocks, request.History, records, archives)).ToList();

        var result = SheetCheck.Run(sheets);
        var lines = Capped([.. result.Findings, .. result.Warnings]);
        if (request.Check)
            return new SheetOutcome(lines, null, null);
        if (result.Findings.Count > 0)
            return new SheetOutcome(lines,
                $"refused: {Count(result.Findings.Count, "problem")} in the files: fix each one and run it again", null);

        string asOf = AsOf(state);
        string name = request.Party ? PartyFile : sheets.Count == 1 ? OnePage(sheets[0].File) : SeveralFile;
        string relative = $"{ExportFolder}/{campaign}/{name}";
        string target = Path.Combine(dmcFolder, ExportFolder.Replace('/', Path.DirectorySeparatorChar), campaign, name);
        Write(target, SheetHtml.Page(sheets, asOf.Length > 0 ? asOf : null, today, request.History));

        string line = $"wrote {relative}: {Count(sheets.Count, "sheet")} ({string.Join(", ", sheets.Select(s => s.Title))})";
        if (skipped.Count > 0)
            line += "; skipped " + string.Join(", ", skipped.Select(s => s + " (no sheet)"));
        return new SheetOutcome([.. lines, line], null, target);
    }

    /// <summary>
    /// The party as the map page's party strip, sheet and Sheets tab show it (plans 394 and 396): the Party status blocks,
    /// and the sheet of each block that names exactly one, read as <c>--party</c> reads it. Unlike <see cref="Run"/> it refuses nothing: a
    /// block that names no sheet, or two, simply has none, so the party's cards still show when no block names a sheet. The
    /// sheets are not checked here; the caller checks each on its own.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A file cannot be read.</exception>
    public static PartyRead Party(string dmcFolder, string campaign)
    {
        string root = Path.Combine(dmcFolder, "adventures", campaign);
        var state = GameState(root);
        var blocks = PartyBlocks(state);
        var files = SheetFiles(root);
        var chosen = new List<SheetFileText>();
        var named = new List<SheetFileText?>(); // the sheet each block names, or null
        foreach (var (name, _) in blocks)
        {
            var found = files.Where(f => Names(f, name)).ToList();
            named.Add(found.Count == 1 ? found[0] : null);
            if (found.Count == 1 && !chosen.Contains(found[0]))
                chosen.Add(found[0]);
        }
        var sheets = new List<CharacterSheet>();
        if (chosen.Count > 0)
        {
            var records = RecordIndex.Build(dmcFolder, campaign).Records;
            var archives = new Lazy<List<OtherPrint>>(() => RecordArchives.Printed(root));
            sheets = [.. chosen.Select(f => Read(root, f, blocks, false, records, archives))];
        }
        var fields = blocks.Select((b, i) => (b.Name, (IReadOnlyList<SheetField>)SheetText.Fields(b.Lines),
            named[i] is { } f ? sheets[chosen.IndexOf(f)] : null)).ToList();
        string asOf = AsOf(state);
        return new PartyRead(asOf.Length > 0 ? asOf : null, fields, sheets);
    }

    /// <summary>
    /// What <c>dmc sheet --check --party</c> finds out of shape in the party's sheets, without its warnings, for the full
    /// save's <c>dmc records check</c> (plan 404): at most <see cref="Budgets.CheckLines"/> lines.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A file cannot be read.</exception>
    public static List<string> PartyFindings(string dmcFolder, string campaign) =>
        Capped([.. SheetCheck.Run(Party(dmcFolder, campaign).Sheets).Findings]);

    /// <summary>The sections of the campaign's <c>game-state.md</c>, comments removed; none when it is missing.</summary>
    /// <param name="root">The campaign folder.</param>
    /// <exception cref="DmcException">It cannot be read.</exception>
    static List<SheetSection> GameState(string root) =>
        File.Exists(Path.Combine(root, "game-state.md"))
            ? SheetText.Sections(SheetText.LinesWithoutComments(ReadText(Path.Combine(root, "game-state.md"))))
            : [];

    /// <summary>The Scene's In-world date and time as written, or an empty string when it has none.</summary>
    /// <param name="state">The sections of <c>game-state.md</c>.</param>
    static string AsOf(IReadOnlyList<SheetSection> state) =>
        SheetText.Find(state, "Scene") is { } scene
            ? SheetText.Fields(scene.Lines).FirstOrDefault(f => f.Label.Equals("In-world date and time", StringComparison.OrdinalIgnoreCase))?.Value ?? ""
            : "";

    /// <summary>
    /// The page of one character: the sheet's file name with <c>.html</c>, or with <c>-sheet.html</c> when that would be
    /// <see cref="PartyFile"/> or <see cref="SeveralFile"/>, so one character's page never replaces the party's.
    /// </summary>
    /// <param name="sheetFile">The sheet's file name.</param>
    static string OnePage(string sheetFile)
    {
        string page = Path.GetFileNameWithoutExtension(sheetFile) + ".html";
        return page.Equals(PartyFile, StringComparison.OrdinalIgnoreCase) || page.Equals(SeveralFile, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(sheetFile) + "-sheet.html" : page;
    }

    /// <summary>
    /// The findings and warnings as printed: at most <see cref="Budgets.CheckLines"/> lines, the last saying how many more
    /// there are when they do not fit (as <c>dmc size --check</c> does).
    /// </summary>
    /// <param name="lines">Every finding, then every warning.</param>
    static List<string> Capped(List<string> lines)
    {
        if (lines.Count <= Budgets.CheckLines)
            return lines;
        int shown = Budgets.CheckLines - 1;
        return [.. lines.Take(shown), $"... and {lines.Count - shown} more: fix these and run it again"];
    }

    /// <summary>A count and a noun, with an <c>s</c> unless the count is 1.</summary>
    /// <param name="count">How many.</param>
    /// <param name="noun">The noun, singular.</param>
    static string Count(int count, string noun) => string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");

    /// <summary>A file's text, read as UTF-8.</summary>
    /// <param name="path">The file.</param>
    /// <exception cref="DmcException">It cannot be read.</exception>
    static string ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path, System.Text.Encoding.UTF8);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DmcException($"cannot read {path}: {e.Message.TrimEnd('.', '\r', '\n')}");
        }
    }

    /// <summary>
    /// The sheets in <c>character-sheets/</c>, in file name order: every <c>*.md</c> but <c>minor-npcs.md</c> and the
    /// <c>-history.md</c> files; and each sheet a record prints where its Markdown file is gone (spec 036 FR-010).
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    static List<SheetFileText> SheetFiles(string root) =>
        [.. RecordSheet.Sheets(root).Select(s => SheetText.LinesWithoutComments(string.Join("\n", s.Lines)) is var lines
            ? new SheetFileText(s.File, SheetText.Title(lines) ?? s.Record?.SheetTitle ?? Path.GetFileNameWithoutExtension(s.File), lines, s.Record) : null!)];

    /// <summary>
    /// The <c>### </c> blocks under <c>## Party status</c>, in order, with their lines: every one but
    /// "With the party, not in it" (or its name before spec 055) and the template's bracketed placeholder.
    /// </summary>
    /// <param name="state">The sections of <c>game-state.md</c>.</param>
    internal static List<(string Name, IReadOnlyList<string> Lines)> PartyBlocks(IReadOnlyList<SheetSection> state) =>
        SheetText.Find(state, "Party status") is { } party
            ? [.. party.Subsections.Where(s => s.Heading.Length > 0
                                              && !ReadSet.IsNotInParty(s.Heading)
                                              && !(s.Heading.StartsWith('(') && s.Heading.EndsWith(')')))]
            : [];

    /// <summary>
    /// The sheet a name gives: one whose title is the name, or whose file name is the name with or without <c>.md</c>,
    /// ignoring case. Nothing looser (spec 031 FR-003): a party block or a name must name its sheet exactly, so an NPC's
    /// sheet is never picked by a shared word.
    /// </summary>
    /// <param name="files">The sheets.</param>
    /// <param name="name">A name, or a block's heading.</param>
    /// <exception cref="DmcException">The name gives two sheets.</exception>
    static SheetFileText? Match(List<SheetFileText> files, string name)
    {
        string n = name.Trim();
        var found = files.Where(f => Names(f, n)).ToList();
        return found.Count switch
        {
            0 => null,
            1 => found[0],
            _ => throw new DmcException($"{n} names {found.Count} sheets ({string.Join(", ", found.Select(f => f.File))}): give the file name"),
        };
    }

    /// <summary>Whether a name or a block's heading names this sheet: its title or its file name, with or without <c>.md</c>, ignoring case.</summary>
    /// <param name="file">The sheet.</param>
    /// <param name="name">The name.</param>
    static bool Names(SheetFileText file, string name) => Names(file.Title, file.File, name);

    /// <summary>Whether a name or a block's heading names the sheet of this title and file, as <see cref="Names(SheetFileText, string)"/>.</summary>
    /// <param name="title">The sheet's title.</param>
    /// <param name="file">Its file name.</param>
    /// <param name="name">The name.</param>
    internal static bool Names(string title, string file, string name)
    {
        string n = name.Trim();
        return title.Equals(n, StringComparison.OrdinalIgnoreCase) || file.Equals(n, StringComparison.OrdinalIgnoreCase)
               || Path.GetFileNameWithoutExtension(file).Equals(n, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Which sheets an export prints, in order, each once.</summary>
    /// <param name="files">The sheets.</param>
    /// <param name="blocks">The Party status blocks.</param>
    /// <param name="request">The command line.</param>
    /// <param name="campaign">The campaign's name, for the messages.</param>
    /// <param name="skipped">Receives the Party status blocks that name no sheet (with <c>--party</c>).</param>
    /// <exception cref="DmcException">There is nobody to print, or a name is not a PC or a party member, or names no sheet.</exception>
    static List<SheetFileText> Choose(List<SheetFileText> files, List<(string Name, IReadOnlyList<string> Lines)> blocks, SheetRequest request,
        string campaign, List<string> skipped)
    {
        var chosen = new List<SheetFileText>();
        void Add(SheetFileText f)
        {
            if (!chosen.Contains(f))
                chosen.Add(f);
        }

        if (request.Party)
        {
            foreach (var (block, _) in blocks)
            {
                if (Match(files, block) is { } f)
                    Add(f);
                else
                    skipped.Add(block);
            }
            return chosen.Count > 0 ? chosen
                : throw new DmcException($"no block under Party status in {campaign}/game-state.md names a sheet in character-sheets/");
        }
        if (request.Names.Count == 0)
        {
            foreach (var pc in files.Where(f => f.Pc))
                Add(pc);
            return chosen.Count > 0 ? chosen
                : throw new DmcException($"no player character's sheet (character-sheets/pc-*.md) in {campaign}");
        }

        foreach (string name in request.Names)
        {
            var f = Match(files, name) ?? throw new DmcException($"no sheet named {name} in {campaign}/character-sheets/ (give its title or its file name)");
            if (!f.Pc && !blocks.Any(b => Names(f, b.Name)))
                throw new DmcException($"{name} is not a player character or in the party: an NPC's sheet holds spoilers, so it is not exported");
            Add(f);
        }
        return chosen;
    }

    /// <summary>
    /// A chosen sheet read: its sections and kind, its Party status block, with <c>--history</c> a PC's history file, and
    /// the limits of its person's record.
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="file">The sheet.</param>
    /// <param name="blocks">The Party status blocks.</param>
    /// <param name="history">Whether <c>--history</c> was given.</param>
    /// <param name="records">The records of the campaign and of each campaign it continues, the campaign's first.</param>
    /// <param name="archives">The archives records print, read once for every sheet (spec 036 T041).</param>
    static CharacterSheet Read(string root, SheetFileText file, List<(string Name, IReadOnlyList<string> Lines)> blocks, bool history,
        IReadOnlyList<PersonRecord> records, Lazy<List<OtherPrint>> archives)
    {
        var sections = SheetText.Sections(file.Lines);
        SheetKind? kind = file.Pc ? SheetKind.Pc : CharacterSheet.CompanionKind(sections);
        IReadOnlyList<SheetField>? party = null;
        var others = new List<string>();
        foreach (var (name, lines) in blocks)
        {
            if (Names(file, name))
            {
                party = SheetText.Fields(lines, others);
                break;
            }
        }
        IReadOnlyList<string>? older = null;
        string historyPath = Path.Combine(root, "character-sheets", Path.GetFileNameWithoutExtension(file.File) + "-history.md");
        if (history && file.Pc && File.Exists(historyPath))
            older = [.. SheetText.LinesWithoutComments(ReadText(historyPath)).Where(l => !l.StartsWith("# ", StringComparison.Ordinal))];
        else if (history && file.Pc && archives.Value.FirstOrDefault(p => p.File == Path.GetFileName(historyPath)) is { } archived)
            older = [.. archived.Lines.Where(l => !l.StartsWith("# ", StringComparison.Ordinal))];
        return new CharacterSheet(file.File, file.Title, kind, sections, party, others, older, Limits(records, file.Title)) { Record = file.Record };
    }

    /// <summary>
    /// The limit texts of the person a sheet's title names (<see cref="RecordFiles.SheetPerson"/>): from the first record
    /// of that person, ignoring case, so the campaign's own record wins over an earlier campaign's. None when there is no
    /// such record; a limit with no text is left out.
    /// </summary>
    /// <param name="records">The records, the campaign's first.</param>
    /// <param name="title">The sheet's title.</param>
    static List<string> Limits(IReadOnlyList<PersonRecord> records, string title)
    {
        string person = RecordFiles.SheetPerson(title);
        var record = records.FirstOrDefault(r => r.Person.Equals(person, StringComparison.OrdinalIgnoreCase));
        return record is null ? [] : [.. record.Limits.Select(l => l.Text?.Trim() ?? "").Where(t => t.Length > 0)];
    }

    /// <summary>Writes the page: to a file beside it first, then over the old page, so a failed write leaves the old one whole.</summary>
    /// <param name="target">The page's path.</param>
    /// <param name="html">The page.</param>
    /// <exception cref="DmcException">It cannot be written.</exception>
    static void Write(string target, string html)
    {
        string temp = target + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(temp, Io.Utf8Replacing.GetBytes(html));
            File.Move(temp, target, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception d) when (d is IOException or UnauthorizedAccessException)
            {
            }
            throw new DmcException($"cannot write {target}: {e.Message.TrimEnd('.', '\r', '\n')}");
        }
    }
}
