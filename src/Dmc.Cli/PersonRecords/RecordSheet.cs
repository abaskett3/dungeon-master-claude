using Dmc.Sheets;
using MarkdownSheet = Dmc.Sheets.SheetText;

namespace Dmc.PersonRecords;

/// <summary>
/// A record printed as a sheet (spec 036 FR-008, data-model.md § Print, research R2): the Markdown a sheet in its
/// template's shape would hold, built from the record's facts and lists on each run and never stored. The readers of a
/// sheet (the resume's read set, the hook's sheet lines, <c>dmc sheet</c>, the sample check) read this print where the
/// Markdown sheet is gone, through <see cref="Sheets(string)"/>, so their parsing, budgets and layouts stay as they are.
/// </summary>
internal static class RecordSheet
{
    /// <summary>The heading of the history section, which always prints last.</summary>
    public const string History = "History";

    /// <summary>The list whose entries print as the attack table of <c>## Combat</c>.</summary>
    public const string Attacks = "Attacks";

    /// <summary>The header of the attack table, as <c>templates/pc-sheet.md</c> has it.</summary>
    const string AttackHeader = "| Attack | To hit | Damage | Range and notes |";

    /// <summary>One sheet of a campaign, as a reader sees it.</summary>
    /// <param name="File">The sheet's file name in <c>character-sheets/</c> (a record's <c>sheet</c>).</param>
    /// <param name="Lines">The sheet's lines: the file's, or the record's print without sources.</param>
    /// <param name="Record">The record printed, or null for a Markdown sheet.</param>
    internal sealed record SheetLines(string File, IReadOnlyList<string> Lines, PersonRecord? Record);

    /// <summary>Whether a sheet file name is a PC's (<c>pc-*.md</c>).</summary>
    /// <param name="file">The file name.</param>
    public static bool IsPc(string file) => file.StartsWith("pc-", StringComparison.Ordinal);

    /// <summary>
    /// The person sheets of a campaign, in file-name order: each Markdown file of <c>character-sheets/</c> that is one
    /// person's (not <c>minor-npcs.md</c> or a <c>-history.md</c> file), then each record that names a <c>sheet</c> whose
    /// file is not there, printed without sources. A record whose sheet file still exists is left to the file: the full
    /// save's check names the pair (<c>sheet-and-record</c>).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<SheetLines> Sheets(string campaignFolder)
    {
        var found = new List<SheetLines>();
        string folder = Path.Combine(campaignFolder, "character-sheets");
        if (Directory.Exists(folder))
            foreach (string path in Directory.EnumerateFiles(folder, "*.md"))
                if (RecordFiles.IsPersonSheet(Path.GetFileName(path)))
                    found.Add(new SheetLines(Path.GetFileName(path), ReadLines(path), null));
        found.AddRange(Printed(campaignFolder));
        return [.. found.OrderBy(s => s.File, StringComparer.Ordinal)];
    }

    /// <summary>
    /// The sheets a campaign's records print, without sources: each record with facts or lists that names a
    /// <c>sheet</c> whose file is not in <c>character-sheets/</c>, in record order. For a reader that reads the Markdown
    /// files its own way (<c>dmc sheet</c>, the resume's read set) and adds these.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<SheetLines> Printed(string campaignFolder) => Printed(campaignFolder, RecordFiles.Read(campaignFolder));

    /// <summary><see cref="Printed(string)"/> from records already read, so a reader that also prints the archives reads them once.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="loaded">Its records.</param>
    public static List<SheetLines> Printed(string campaignFolder, RecordFiles.Loaded loaded)
    {
        string folder = Path.Combine(campaignFolder, "character-sheets");
        return [.. loaded.Records
            .Where(r => r.Sheet is { } sheet && r.HasSheetContent && !File.Exists(Path.Combine(folder, sheet)))
            .Select(r => new SheetLines(r.Sheet!, Print(r, sources: false), r))];
    }

    /// <summary>A print's lines as <c>dmc size</c> measures a file's: each with a line end, UTF-8 bytes and characters.</summary>
    /// <param name="lines">The print's lines.</param>
    public static List<Size.Line> Measured(IEnumerable<string> lines) =>
        Size.Measurement.Split(System.Text.Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + "\n"))));

    /// <summary>A file's lines, read as UTF-8 with a byte-order mark removed.</summary>
    /// <param name="path">The file.</param>
    static List<string> ReadLines(string path) => [.. File.ReadAllLines(path, System.Text.Encoding.UTF8)];

    /// <summary>
    /// The record as a sheet's Markdown: the title; the opening fields; <c>## Play card</c> with the card's entries when
    /// it has any; then each section, the template's in its order, then any other in record order, History last. A fact
    /// prints <c>- **Key**: value</c>; the entries of a list named as its section print a bullet each; another list's
    /// print on one line, <c>- **List**: …</c>, joined with <c>; </c>, on the line of the fact of that name when the section has one (plan 404). With <paramref name="sources"/>, each entry ends with its source in
    /// brackets; a table row never does. A PC's sheet (<c>pc-….md</c>) opens with the template's <c>Player character</c>
    /// marker, which the record does not hold (the player's ruling, 2026-11-28: the sheet's name says it).
    /// </summary>
    /// <param name="record">The record.</param>
    /// <param name="sources">True to print each entry's source.</param>
    public static List<string> Print(PersonRecord record, bool sources)
    {
        var lines = new List<string> { $"# {record.SheetTitle}" };
        var items = Items(record);
        var opening = items.Where(i => !i.Card && i.Section is null).ToList();
        bool pc = record.Sheet is { } file && IsPc(file);
        if (opening.Count > 0 || pc)
            lines.Add("");
        if (pc)
            lines.Add("- **Player character**");
        lines.AddRange(Body(opening, null, sources));
        var card = items.Where(i => i.Card).ToList();
        if (card.Count > 0)
        {
            lines.Add("");
            lines.Add("## " + SheetLayouts.PlayCard);
            lines.Add("");
            lines.AddRange(Body(card, SheetLayouts.PlayCard, sources));
        }
        foreach (string section in Sections(record, items))
        {
            var these = items.Where(i => !i.Card && i.Section is { } s && s.Equals(section, StringComparison.OrdinalIgnoreCase)).ToList();
            lines.Add("");
            lines.Add("## " + section);
            lines.Add("");
            lines.AddRange(Body(these, section, sources));
        }
        return lines;
    }

    /// <summary>
    /// The lines a reader of <paramref name="part"/> gets: to the end of the play card (all of the print when it has none),
    /// to the History heading, or all of it.
    /// </summary>
    /// <param name="print">A record's print.</param>
    /// <param name="part">Which part.</param>
    public static List<string> Part(List<string> print, PrintPart part)
    {
        int Heading(Func<string, bool> which) => print.FindIndex(l => l.StartsWith("## ", StringComparison.Ordinal) && which(l[3..].Trim()));
        int end = part switch
        {
            PrintPart.Card when Heading(h => h.Equals(SheetLayouts.PlayCard, StringComparison.OrdinalIgnoreCase)) is >= 0 and var card
                => print.FindIndex(card + 1, l => l.StartsWith("## ", StringComparison.Ordinal)),
            PrintPart.Card => -1,
            PrintPart.Sheet => Heading(h => h.Equals(History, StringComparison.OrdinalIgnoreCase)),
            _ => -1,
        };
        var lines = end < 0 ? print : print[..end];
        while (lines.Count > 0 && lines[^1].Length == 0)
            lines = lines[..^1];
        return lines;
    }

    /// <summary>One fact or list entry, as the print places it.</summary>
    /// <param name="Name">The fact's key or the entry's list.</param>
    /// <param name="Text">The fact's value or the entry's text.</param>
    /// <param name="Section">Its section; null for the opening fields.</param>
    /// <param name="Card">True when it prints on the play card.</param>
    /// <param name="Source">Its source.</param>
    /// <param name="IsFact">True for a fact.</param>
    sealed record Item(string Name, string Text, string? Section, bool Card, string? Source, bool IsFact);

    /// <summary>
    /// The record's facts, then its list entries, leaving out any with no name or no text (the check refuses them). A
    /// record with a <c>combat</c> (plan 405) prints that under the template's labels, in the template's order, in place
    /// of the facts and lists it replaces.
    /// </summary>
    /// <param name="record">The record.</param>
    static List<Item> Items(PersonRecord record)
    {
        var own = OwnItems(record);
        if (record.Combat is null)
            return own;
        own.RemoveAll(i => Combat.Replaces(record, i.Name, i.Section, i.Card));
        own.AddRange(Combat.Printed(record).Select(l => new Item(l.Label, l.Text, l.Section, l.Card, null, l.IsFact)));
        var labels = record.Sheet is { } sheet && IsPc(sheet) ? SheetLayouts.PcLabels : SheetLayouts.NpcLabels;
        int Place(Item i)
        {
            string section = i.Card ? SheetLayouts.PlayCard : i.Section ?? MarkdownSheet.Top;
            int at = labels.TryGetValue(section, out string[]? order) || SheetLayouts.PcLabels.TryGetValue(section, out order)
                ? Array.FindIndex(order, l => l.Equals(i.Name, StringComparison.OrdinalIgnoreCase)) : -1;
            return at < 0 ? int.MaxValue : at;
        }
        return [.. own.OrderBy(Place)]; // a stable sort: what the template has no place for keeps the record's order
    }

    /// <summary>The items of a record's facts and lists alone.</summary>
    /// <param name="record">The record.</param>
    static List<Item> OwnItems(PersonRecord record) =>
    [
        .. record.Facts.Where(f => !string.IsNullOrWhiteSpace(f.Key) && !string.IsNullOrWhiteSpace(f.Value))
            .Select(f => new Item(f.Key!.Trim(), f.Value!.Trim(), Blank(f.Section), f.Card || OnCard(f.Section), f.Source, true)),
        .. record.Lists.Where(e => !string.IsNullOrWhiteSpace(e.List) && !string.IsNullOrWhiteSpace(e.Text))
            .Select(e => new Item(e.List!.Trim(), e.Text!.Trim(), Blank(e.Section), e.Card || OnCard(e.Section), e.Source, false)),
    ];

    /// <summary>Whether a section names the play card (<c>"section": "Play card"</c>), which prints the entry on the card as <c>"card": true</c> does.</summary>
    /// <param name="section">The section as written.</param>
    static bool OnCard(string? section) => section is not null && section.Trim().Equals(SheetLayouts.PlayCard, StringComparison.OrdinalIgnoreCase);

    /// <summary>A section's name, or null when it is blank or the opening fields'.</summary>
    /// <param name="section">The section as written.</param>
    static string? Blank(string? section) => string.IsNullOrWhiteSpace(section) || section.Trim() == MarkdownSheet.Top ? null : section.Trim();

    /// <summary>The sections the print has besides the opening fields and the card: the template's in its order, then the others in record order, History last.</summary>
    /// <param name="record">The record.</param>
    /// <param name="items">Its items.</param>
    static List<string> Sections(PersonRecord record, List<Item> items)
    {
        var used = items.Where(i => !i.Card && i.Section is not null).Select(i => i.Section!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var order = record.Sheet is { } s && IsPc(s) ? SheetLayouts.PcSections : SheetLayouts.NpcSections;
        var known = order.Where(o => o != MarkdownSheet.Top && o != SheetLayouts.PlayCard && !o.Equals(History, StringComparison.OrdinalIgnoreCase))
            .Select(o => used.FirstOrDefault(u => u.Equals(o, StringComparison.OrdinalIgnoreCase))).OfType<string>();
        var others = used.Where(u => !order.Contains(u, StringComparer.OrdinalIgnoreCase));
        var history = used.Where(u => u.Equals(History, StringComparison.OrdinalIgnoreCase));
        return [.. known, .. others, .. history];
    }

    /// <summary>
    /// The lines of one section's items: the ability table first in <c>Abilities</c>, then the facts, then each list in
    /// the order it first appears; the attack table last in <c>Combat</c>.
    /// </summary>
    /// <param name="items">The section's items, in record order.</param>
    /// <param name="section">The section's name; null for the opening fields.</param>
    /// <param name="sources">True to print sources.</param>
    static List<string> Body(List<Item> items, string? section, bool sources)
    {
        var lines = new List<string>();
        bool abilities = section is not null && section.Equals("Abilities", StringComparison.OrdinalIgnoreCase);
        var table = abilities ? AbilityTable(items) : [];
        lines.AddRange(table);
        // A score or save prints in the table; with no table (saves and no scores), as a line, so nothing is lost.
        var facts = items.Where(i => i.IsFact && !(table.Count > 0 && CheckedKeys.InAbilityTable(i.Name))).ToList();
        if (section is not null && section.Equals("Stat block", StringComparison.OrdinalIgnoreCase))
            ScoresOnOneLine(facts, sources);
        bool combat = section is not null && section.Equals("Combat", StringComparison.OrdinalIgnoreCase);
        var lists = items.Where(i => !i.IsFact).GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        // A list printed on a line of its own whose label a fact has joins the fact's line: a label prints once (plan 404).
        var joined = lists.Where(l => !(combat && l.Key.Equals(Attacks, StringComparison.OrdinalIgnoreCase))
                && !(section is not null && l.Key.Equals(section, StringComparison.OrdinalIgnoreCase))
                && facts.Any(f => f.Name.Equals(l.Key, StringComparison.OrdinalIgnoreCase)))
            .ToDictionary(l => l.Key, l => l.ToList(), StringComparer.OrdinalIgnoreCase);
        lists.RemoveAll(l => joined.ContainsKey(l.Key));
        foreach (var fact in facts)
        {
            string text = joined.TryGetValue(fact.Name, out var entries)
                ? Joined(entries.Prepend(fact).Select(e => (e.Text, Mark(e, sources))))
                : fact.Text + Mark(fact, sources);
            lines.Add($"- **{fact.Name}**: {text}");
        }
        foreach (var list in lists)
        {
            if (combat && list.Key.Equals(Attacks, StringComparison.OrdinalIgnoreCase))
                continue;
            if (section is not null && list.Key.Equals(section, StringComparison.OrdinalIgnoreCase))
                lines.AddRange(list.Select(e => $"- {e.Text}{Mark(e, sources)}"));
            else
                lines.Add($"- **{list.First().Name}**: {Joined(list.Select(e => (e.Text, Mark(e, sources))))}");
        }
        if (combat && lists.FirstOrDefault(l => l.Key.Equals(Attacks, StringComparison.OrdinalIgnoreCase)) is { } attacks)
        {
            lines.Add("");
            lines.Add("### " + Attacks);
            lines.Add("");
            lines.Add(AttackHeader);
            lines.Add("|---|---|---|---|");
            lines.AddRange(attacks.Select(a => Row(a.Text)));
        }
        return lines;
    }

    /// <summary>
    /// A list's entries on one line, as the sheet wrote them: an entry that ends in its own punctuation (the sheet's
    /// <c>;</c>, <c>,</c> or <c>.</c>, kept by the migration) is followed by a space, any other by <c>; </c>, so two facts
    /// never run together and no mark is doubled (the code review of PR 304, item 2). An entry's own <c>;</c>,
    /// <c>,</c> or full stop goes after its source mark ("x (s1).", not "x. (s1)"); an ellipsis stays where it is.
    /// </summary>
    /// <param name="entries">Each entry's text and its source mark (empty without sources).</param>
    static string Joined(IEnumerable<(string Text, string Mark)> entries)
    {
        var line = new System.Text.StringBuilder();
        foreach (var (text, mark) in entries)
        {
            if (line.Length > 0)
                line.Append(line[^1] is ';' or ',' or '.' or ':' or '!' or '?' ? " " : "; ");
            line.Append(text).Append(mark);
            if (mark.Length > 0 && EndsInSeparator(text))
            {
                // The sheet's separator belongs after the mark: "x; (s1)" reads as "x (s1);".
                line.Remove(line.Length - mark.Length - 1, 1).Append(text[^1]);
            }
        }
        return line.ToString();
    }

    /// <summary>
    /// Whether an entry ends in a separator that belongs after its source mark: a <c>;</c>, a <c>,</c>, or a full
    /// stop that is not the end of an ellipsis ("Hush..." keeps its dots before the mark).
    /// </summary>
    /// <param name="text">The entry's text.</param>
    static bool EndsInSeparator(string text) =>
        text.Length > 0 && (text[^1] is ';' or ',' || text[^1] == '.' && !text.EndsWith("..", StringComparison.Ordinal));

    /// <summary>
    /// The ability table from the six score facts and their saves: Score, Modifier worked out from the score, and Save
    /// when any save fact is there. None when no score fact is there.
    /// </summary>
    /// <param name="items">The section's items.</param>
    static List<string> AbilityTable(List<Item> items)
    {
        string Cell(string key) => items.FirstOrDefault(i => i.IsFact && i.Name.Equals(key, StringComparison.OrdinalIgnoreCase))?.Text ?? "";
        var scores = CheckedKeys.Abilities.Select(Cell).ToList();
        if (scores.All(s => s.Length == 0))
            return [];
        var lines = new List<string>
        {
            "| | " + string.Join(" | ", CheckedKeys.Abilities) + " |",
            "|---|---|---|---|---|---|---|",
            "| Score | " + string.Join(" | ", scores) + " |",
            "| Modifier | " + string.Join(" | ", scores.Select(s => SheetNumbers.ParseSigned(s) is { } n ? CheckedKeys.Modifier(n) : "")) + " |",
        };
        var saves = CheckedKeys.Abilities.Select(a => Cell(a + CheckedKeys.SaveSuffix)).ToList();
        if (saves.Any(s => s.Length > 0))
            lines.Add("| Save | " + string.Join(" | ", saves) + " |");
        lines.Add("");
        return lines;
    }

    /// <summary>
    /// Puts the six score facts of an NPC's <c>## Stat block</c> on the one line its template has for them, where the
    /// first stood, each value with its source mark (plan 404). With a score missing they stay a line each.
    /// </summary>
    /// <param name="facts">The section's facts, changed in place.</param>
    /// <param name="sources">True to print sources.</param>
    static void ScoresOnOneLine(List<Item> facts, bool sources)
    {
        var scores = CheckedKeys.Abilities.Select(a => facts.Find(f => f.Name.Equals(a, StringComparison.OrdinalIgnoreCase))).OfType<Item>().ToList();
        string label = string.Join(" / ", CheckedKeys.Abilities);
        if (scores.Count < CheckedKeys.Abilities.Count || facts.Exists(f => f.Name.Equals(label, StringComparison.OrdinalIgnoreCase)))
            return;
        int at = facts.FindIndex(scores.Contains);
        facts.RemoveAll(scores.Contains);
        facts.Insert(at, scores[0] with { Name = label, Text = string.Join(" / ", scores.Select(s => s.Text + Mark(s, sources))), Source = null });
    }

    /// <summary>An attack entry as a table row: its cells as written between <c>|</c>, or the whole text in the first cell.</summary>
    /// <param name="text">The entry's text, such as <c>Bite | +3 | 1d6+1 piercing | reach 5 ft</c>.</param>
    static string Row(string text)
    {
        var cells = text.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToList();
        while (cells.Count < 4)
            cells.Add("");
        return "| " + string.Join(" | ", cells) + " |";
    }

    /// <summary>An item's source mark, <c> (s4.2)</c>, or nothing.</summary>
    /// <param name="item">The item.</param>
    /// <param name="sources">True to print sources.</param>
    static string Mark(Item item, bool sources) => sources && !string.IsNullOrWhiteSpace(item.Source) ? $" ({item.Source})" : "";
}

/// <summary>Which part of a record's print a reader gets (spec 036 FR-009).</summary>
internal enum PrintPart
{
    /// <summary>To the end of the play card: what the resume reads of a companion.</summary>
    Card,

    /// <summary>To the History heading: what the resume reads of any other sheet.</summary>
    Sheet,

    /// <summary>All of it.</summary>
    All,
}
