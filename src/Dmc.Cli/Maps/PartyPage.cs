using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Sheets;

namespace Dmc.Maps;

/// <summary>
/// The map page's party strip, the sheet under it and the Sheets tab (plan 394, issue #395; plan 396, issue #401):
/// <c>maps/live-party.js</c>, one <c>dmcParty({...})</c> call that <c>live.html</c> polls beside <c>live-data.js</c>. Built by <c>dmc</c> from <c>game-state.md</c> § Party
/// status and the party's sheets, never by the model, through the reader and allow-list of <c>dmc sheet</c>
/// (<see cref="SheetExport.Party"/>, <see cref="SheetLayouts"/>), so nothing a printed sheet leaves out reaches the page.
/// The Combat tracker and "With the party, not in it" are never read.
/// </summary>
internal static class PartyPage
{
    /// <summary>The data file, in the campaign's <c>maps/</c> folder beside <see cref="MapRedraw.PageFile"/>.</summary>
    public const string DataFile = "live-party.js";

    /// <summary>A Party status HP value that starts with "current / max", and its temporary HP when written as "temp N".</summary>
    static readonly Regex HpPattern = new(@"^\s*(\d+)\s*/\s*(\d+)(?:.*?\btemp\s*(\d+))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// Whether the data file must be built again: it is missing, or <c>game-state.md</c>, a file in
    /// <c>character-sheets/</c> or one in <c>records/</c> is newer (a strictly later modification time, as
    /// <see cref="MapRedraw.Pending"/> compares). The records of a campaign this one continues are not watched.
    /// </summary>
    /// <param name="campaign">The campaign folder.</param>
    public static bool Stale(string campaign)
    {
        string data = Path.Combine(campaign, "maps", DataFile);
        if (!File.Exists(data))
            return true;
        DateTime built = File.GetLastWriteTimeUtc(data);
        bool Newer(string path) => File.GetLastWriteTimeUtc(path) > built;
        if (File.Exists(Path.Combine(campaign, "game-state.md")) && Newer(Path.Combine(campaign, "game-state.md")))
            return true;
        foreach (string folder in new[] { "character-sheets", "records" })
        {
            string path = Path.Combine(campaign, folder);
            if (Directory.Exists(path) && Directory.EnumerateFiles(path).Any(Newer))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Builds the data file and writes it when its text differs from the file's; otherwise only marks the file as new,
    /// so <see cref="Stale"/> is false again and the page, which redraws on a new stamp, is left alone.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A campaign file cannot be read.</exception>
    public static void Write(string dmcFolder, string campaign)
    {
        string path = Path.Combine(dmcFolder, "adventures", campaign, "maps", DataFile);
        string text = Data(SheetExport.Party(dmcFolder, campaign));
        if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text)
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        else
            MapPage.WriteText(path, text);
    }

    /// <summary>
    /// The data file's text: <c>dmcParty({"stamp", "asOf", "party", "sheets", "partial", "notShown"});</c>. <c>party</c> holds one
    /// entry per Party status block that has a field of the template, for the strip's cards (plan 396):
    /// <list type="bullet">
    /// <item><c>name</c>, and <c>names</c>, the block's name, its sheet's title and file name, for linking a map token to the card;</item>
    /// <item><c>pc</c>, whether its sheet is a player character's;</item>
    /// <item><c>hp</c>: current, max and temporary HP, or null when HP does not start "N / M";</item>
    /// <item><c>fields</c>: each field of the template (<see cref="SheetLayouts.PartyLabels"/>) the block has, as its label, its value and its sub-items;</item>
    /// <item><c>parts</c>: Spell slots left and Class resources cut into their parts (<see cref="Parts"/>);</item>
    /// <item><c>tiles</c> and <c>ac</c>: the stat tiles of its sheet (<see cref="Tiles"/>) and the AC tile's number, or none and null;</item>
    /// <item><c>sheet</c>: the index in <c>sheets</c> of its sheet, or null; <c>failed</c>: whether it has a sheet that cannot be shown (<see cref="Shows"/>).</item>
    /// </list>
    /// <c>sheets</c> is the HTML of each sheet that can be shown (<see cref="Shows"/>), one string each; <c>partial</c> holds
    /// the index in it of each that has a finding of <c>dmc sheet</c>'s check, which the page marks with a note (plan 404);
    /// <c>notShown</c> names the other sheets. Every text is escaped (<see cref="SheetMarkdown"/>). The stamp is a
    /// hash of the rest, so the same party gives the same file.
    /// </summary>
    /// <param name="party">The party, read.</param>
    public static string Data(PartyRead party)
    {
        var shownSheets = party.Sheets.Where(Shows).ToList();
        var partial = shownSheets.Select((s, i) => (Sheet: s, At: (long)i)).Where(x => SheetCheck.Run([x.Sheet]).Findings.Count > 0);
        string asOf = SheetHtml.AsOfLine(party.AsOf);
        var members = new List<object?>();
        foreach (var (name, fields, sheet) in party.Blocks)
        {
            var shown = new List<object?>();
            var parts = new List<object?>();
            List<object?>? hp = null;
            foreach (string label in SheetLayouts.PartyLabels)
            {
                if (fields.FirstOrDefault(f => string.Equals(f.Label, label, StringComparison.OrdinalIgnoreCase)) is not { } field)
                    continue;
                string value = SheetHtml.Value(field), sub = SheetHtml.SubItems(field);
                shown.Add(new List<object?> { label, value.Length + sub.Length > 0 ? value : SheetHtml.Field(field), sub });
                if (label == "HP" && HpPattern.Match(field.Value) is { Success: true } m)
                    hp = [Number(m.Groups[1].Value), Number(m.Groups[2].Value), m.Groups[3].Success ? Number(m.Groups[3].Value) : 0L];
                if (label is "Spell slots left" or "Class resources" && field.Value.Trim().ToLowerInvariant() is not ("" or "none" or "nothing"))
                    parts.Add(new PyDict { ["field"] = label, ["items"] = Parts(field.Value) });
            }
            if (shown.Count == 0) // a block with none of the template's fields (shared supplies) has nothing to show
                continue;
            int index = sheet is null ? -1 : shownSheets.IndexOf(sheet);
            var tiles = index >= 0 ? Tiles(sheet!) : [];
            var names = new List<object?> { SheetMarkdown.Inline(name.Trim()) };
            if (sheet is not null)
            {
                names.Add(SheetMarkdown.Inline(sheet.Title));
                names.Add(SheetMarkdown.Inline(Path.GetFileNameWithoutExtension(sheet.File)));
            }
            members.Add(new PyDict
            {
                ["name"] = SheetMarkdown.Inline(name.Trim()),
                ["names"] = names,
                ["pc"] = sheet?.Kind == SheetKind.Pc,
                ["hp"] = hp,
                ["fields"] = shown,
                ["parts"] = parts,
                ["tiles"] = tiles,
                ["ac"] = tiles.Cast<PyDict>().FirstOrDefault(t => (string?)t["label"] == "AC")?["value"],
                ["sheet"] = index >= 0 ? index : null,
                ["failed"] = sheet is not null && index < 0,
            });
        }
        var payload = new PyDict
        {
            ["asOf"] = asOf,
            ["party"] = members,
            ["sheets"] = shownSheets.Select(s => (object?)SheetHtml.Sections([s], asOf, history: false)).ToList(),
            ["partial"] = partial.Select(x => (object?)x.At).ToList(),
            ["notShown"] = party.Sheets.Except(shownSheets).Select(s => (object?)SheetMarkdown.Inline(s.Title)).ToList(),
        };
        string body = PyJson.Dumps(payload);
        string stamp = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))[..16];
        return "dmcParty({\"stamp\": \"" + stamp + "\", " + body[1..] + ");\n";
    }

    /// <summary>
    /// Whether the page shows a sheet (plan 404): it has a kind, so a layout, and at least one section of its template.
    /// A finding of the check does not hide it: the layout prints only the places it names, so what is off the template
    /// never reaches the page, and a field with no value says so.
    /// </summary>
    /// <param name="sheet">The sheet.</param>
    static bool Shows(CharacterSheet sheet) =>
        sheet.Kind is { } kind && sheet.Sections.Any(s => s.Heading != SheetText.Top
            && SheetLayouts.SectionsOf(kind).Contains(s.Heading, StringComparer.OrdinalIgnoreCase));

    /// <summary>A part of a resource field that reads "LABEL N / M", such as "Second Wind 1 / 1" or "1st 3 / 4 (Shield)"; numbers with letters attached ("5d6 / 8d6") are not counts.</summary>
    static readonly Regex PipPattern = new(@"^(.*?)\s*(?<![\w/])(\d+)\s*/\s*(\d+)(?![\w/])(.*)$", RegexOptions.CultureInvariant);

    /// <summary>
    /// A Spell slots left or Class resources value cut at each <c>;</c> and <c>,</c> outside brackets. A part reading
    /// "LABEL N / M" with M from 1 to 12 and N at most M becomes pips: <c>text</c> (the label and anything after the
    /// numbers), <c>left</c> and <c>max</c>. Any other part ("Cold Breath ready") is a chip: <c>text</c> alone, with
    /// <c>left</c> and <c>max</c> null. Nothing of the value is dropped.
    /// </summary>
    /// <param name="value">The field's value as written.</param>
    internal static List<object?> Parts(string value)
    {
        var items = new List<object?>();
        foreach (string part in SplitOutsideBrackets(value))
        {
            var m = PipPattern.Match(part);
            long left = m.Success ? Number(m.Groups[2].Value) : 0, max = m.Success ? Number(m.Groups[3].Value) : 0;
            bool pips = m.Success && max is >= 1 and <= 12 && left <= max;
            string text = pips ? (m.Groups[1].Value + " " + m.Groups[4].Value.Trim()).Trim() : part;
            items.Add(new PyDict
            {
                ["text"] = SheetMarkdown.Inline(text),
                ["left"] = pips ? left : null,
                ["max"] = pips ? max : null,
            });
        }
        return items;
    }

    /// <summary>A text cut at each <c>;</c> and <c>,</c> that is outside round and square brackets, each part trimmed, empty parts dropped.</summary>
    /// <param name="text">The text.</param>
    static List<string> SplitOutsideBrackets(string text)
    {
        var parts = new List<string>();
        int depth = 0, from = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            char c = i < text.Length ? text[i] : ';';
            if (c is '(' or '[')
                depth++;
            else if (c is ')' or ']' && depth > 0)
                depth--;
            else if (c is ';' or ',' && (depth == 0 || i == text.Length))
            {
                string part = text[from..i].Trim();
                if (part.Length > 0)
                    parts.Add(part);
                from = i + 1;
            }
        }
        return parts;
    }

    /// <summary>The first whole number in a text, with its sign, and the text after it.</summary>
    static readonly Regex FirstNumber = new(@"[+-]?\d+", RegexOptions.CultureInvariant);

    /// <summary>A play card's AC, max HP and speed as a companion's sheet writes them: "AC 15 (...)", "HP 38", "speed 30 ft".</summary>
    static readonly (string Label, Regex Pattern)[] CardStats =
    [
        ("AC", new(@"\bAC\s*(\d+)\s*(\([^)]*\))?", RegexOptions.CultureInvariant)),
        ("Max HP", new(@"\bHP\s*(\d+)\s*(\([^)]*\))?", RegexOptions.CultureInvariant)),
        ("Speed", new(@"\bspeed\s*(\d+\s*ft)\.?\s*(\([^)]*\))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)),
    ];

    /// <summary>The label of the play card's field that holds a companion's AC, max HP and speed.</summary>
    const string CardStatsLabel = "AC, max HP, speed, saves, senses";

    /// <summary>
    /// The stat tiles over a member's sheet (plan 396, the maintainer's option A on issue #401): each <c>label</c>,
    /// <c>value</c> (the number, as written) and <c>rest</c> (what the field says after it, as HTML). A player
    /// character's come from its own Armor Class, Max HP, Speed, Initiative and Passive Perception fields, the first
    /// number of each. A companion's come from those fields, or its stat block's AC, Max HP and Speed, when they hold a
    /// number, otherwise from "AC N", "HP N" and "speed N ft" in its play card's AC, max HP, speed, saves, senses field. A field with no number gives a tile with
    /// <c>value</c> null and the field's text, never a guessed number. Only fields <c>dmc sheet</c> prints are read.
    /// </summary>
    /// <param name="sheet">A sheet the page shows; it may have findings.</param>
    internal static List<object?> Tiles(CharacterSheet sheet)
    {
        static PyDict Tile(string label, string? value, string rest) =>
            new() { ["label"] = label, ["value"] = value, ["rest"] = SheetMarkdown.Inline(rest.Trim()) };

        var tiles = new List<object?>();
        var own = new (string Section, string Field, string Label)[]
        {
            ("Combat", "Armor Class", "AC"), ("Combat", "Max HP", "Max HP"), ("Combat", "Speed", "Speed"),
            ("Combat", "Initiative", "Initiative"), ("Abilities", "Passive Perception", "Passive Perception"),
            ("Stat block", "AC", "AC"), ("Stat block", "Max HP", "Max HP"), ("Stat block", "Speed", "Speed"),
        };
        foreach (var (section, label, tile) in own)
        {
            if (sheet.Field(section, label) is not { Value.Length: > 0 } field)
                continue;
            var m = FirstNumber.Match(field.Value);
            if (m.Success)
                tiles.Add(Tile(tile, m.Value, field.Value[(m.Index + m.Length)..]));
            else if (!sheet.IsCompanion) // a companion's field may only point at its play card, read below
                tiles.Add(Tile(tile, null, field.Value));
        }
        if (tiles.Count > 0 || !sheet.IsCompanion || sheet.Field(SheetLayouts.PlayCard, CardStatsLabel) is not { Value.Length: > 0 } card)
            return tiles;
        foreach (var (label, pattern) in CardStats)
        {
            if (pattern.Match(card.Value) is { Success: true } m)
                tiles.Add(Tile(label, m.Groups[1].Value, m.Groups[2].Value));
        }
        if (tiles.Count == 0)
            tiles.Add(Tile("AC, max HP, speed", null, card.Value));
        return tiles;
    }

    /// <summary>A run of digits as a number, capped so an absurd value cannot overflow.</summary>
    /// <param name="digits">The digits.</param>
    static long Number(string digits) =>
        long.TryParse(digits.Length > 9 ? digits[..9] : digits, NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : 0;
}
