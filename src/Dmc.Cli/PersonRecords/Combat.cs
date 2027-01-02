using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.Sheets;

namespace Dmc.PersonRecords;

/// <summary>One attack of a party member (plan 405): a line of the page's attack table.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Roll">What is rolled: <c>+6 to hit</c>, <c>DEX save 14</c>.</param>
/// <param name="Damage">Its damage and type.</param>
/// <param name="Range">Its reach, range or area.</param>
/// <param name="Note">What else it does, in a few words.</param>
/// <param name="Uses">The resource it spends, as <c>game-state.md</c> names it.</param>
internal sealed record CombatAttack(string? Name, string? Roll, string? Damage, string? Range, string? Note, string? Uses);

/// <summary>One limited or triggered ability of a party member (plan 405).</summary>
/// <param name="Name">What it is called.</param>
/// <param name="When">When it is used, one of <see cref="Combat.Whens"/>.</param>
/// <param name="Text">What it does, in a line.</param>
/// <param name="Uses">The resource it spends, as <c>game-state.md</c> names it.</param>
internal sealed record CombatAbility(string? Name, string? When, string? Text, string? Uses);

/// <summary>The spells of one level of a party member (plan 405).</summary>
/// <param name="Level">The level as <c>Spell slots left</c> names it (<c>1st</c>), <see cref="Combat.Cantrips"/>, <see cref="Combat.OutOfCombat"/>, or a name of its own.</param>
/// <param name="Text">The spells.</param>
/// <param name="Uses">The resource the row spends when it is not the slots of its level.</param>
internal sealed record CombatSpells(string? Level, string? Text, string? Uses);

/// <summary>
/// The <c>combat</c> object of a party member's record (plan 405, issue #417): the one home of the numbers a fight
/// needs, each in a field of its own, so the map page can lay them out the same way for everyone and no code has to cut
/// a sentence up. It prints under the template's labels (<see cref="Printed"/>) in place of the facts and lists that
/// held them (<see cref="Replaced"/>). The ability scores stay facts, and every count stays in <c>game-state.md</c>.
/// </summary>
internal sealed partial record Combat
{
    /// <summary>The keys the object may have.</summary>
    static readonly string[] Keys = ["class", "ac", "maxHp", "initiative", "speed", "senses", "resistances", "notes", "saves", "stats", "attacks", "abilities", "spells", "items"];

    /// <summary>When an ability may be used, in the order the page shows them.</summary>
    public static IReadOnlyList<string> Whens { get; } = ["Action", "Bonus action", "Reaction", "Any time", "On a hit", "On a miss"];

    /// <summary>The <c>level</c> of the cantrips' row, which the page shows as used at will.</summary>
    public const string Cantrips = "Cantrips";

    /// <summary>The <c>level</c> of the spells that never matter in a fight, which the page leaves off.</summary>
    public const string OutOfCombat = "Out of combat";

    /// <summary>The longest text of an ability.</summary>
    const int AbilityLength = 160;

    /// <summary>The longest text of a row of spells.</summary>
    const int SpellsLength = 300;

    /// <summary>The longest text of a note and of every other field.</summary>
    const int NoteLength = 60;

    /// <summary>The word a field with nothing in it prints as, as the templates ask.</summary>
    const string None = "none";

    /// <summary>The label of a play card's line of numbers.</summary>
    const string CardNumbers = "AC, max HP, speed, saves, senses";

    /// <summary>The label of a play card's limited abilities.</summary>
    const string CardAbilities = "Recharge and limited abilities";

    /// <summary>The label of a play card's items.</summary>
    const string CardItems = "Items used in play";

    /// <summary>The class and level, or what stands for them (<c>Silver dragon wyrmling</c>).</summary>
    public string? Class { get; init; }

    /// <summary>The Armor Class; null when it is missing, which is a problem.</summary>
    public int? Ac { get; init; }

    /// <summary>The HP maximum; null when it is missing, which is a problem.</summary>
    public int? MaxHp { get; init; }

    /// <summary>The initiative bonus with its sign, or null.</summary>
    public string? Initiative { get; init; }

    /// <summary>The speeds, or null.</summary>
    public string? Speed { get; init; }

    /// <summary>The senses, or null.</summary>
    public string? Senses { get; init; }

    /// <summary>The resistances, immunities and vulnerabilities, or null.</summary>
    public string? Resistances { get; init; }

    /// <summary>What changes a number or a roll now and then (<c>AC 21 with Bram within 10 ft</c>).</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>The saves that differ from the ability's modifier: the ability and the bonus with its sign.</summary>
    public IReadOnlyDictionary<string, string> Saves { get; init; } = new Dictionary<string, string>();

    /// <summary>Other numbers worth a place at the top, each a label and a value (<c>Spell save DC</c>, <c>16</c>).</summary>
    public IReadOnlyList<(string Label, string Value)> Stats { get; init; } = [];

    /// <summary>The attacks, cantrips that deal damage included.</summary>
    public IReadOnlyList<CombatAttack> Attacks { get; init; } = [];

    /// <summary>The limited and triggered abilities.</summary>
    public IReadOnlyList<CombatAbility> Abilities { get; init; } = [];

    /// <summary>The spells, a row a level.</summary>
    public IReadOnlyList<CombatSpells> Spells { get; init; } = [];

    /// <summary>The items used in a fight.</summary>
    public IReadOnlyList<string> Items { get; init; } = [];

    /// <summary>What is wrong with the object, first problem first; empty when the page can draw it.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];

    /// <summary>One label of the sheet as the object fills it.</summary>
    /// <param name="Label">The template's label.</param>
    /// <param name="Text">What it prints; for <c>IsFact</c> false, one row of the attack table.</param>
    /// <param name="Section">Its section; null for the opening fields and for the play card.</param>
    /// <param name="Card">True when it prints on the play card.</param>
    /// <param name="IsFact">False for a row of a PC's attack table.</param>
    internal sealed record Line(string Label, string Text, string? Section, bool Card, bool IsFact = true);

    /// <summary>Reads a record's <c>combat</c>, with every problem in it.</summary>
    /// <param name="element">Its JSON.</param>
    public static Combat Read(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new Combat { Problems = ["must be an object"] };
        var problems = RecordFiles.UnknownKeys(element, Keys, "combat has " + string.Join(", ", Keys));
        string? Text(string key, int longest = NoteLength) => TextOf(element, key, key, longest, problems);
        int? Whole(string key)
        {
            if (!element.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null)
                problems.Add($"no \"{key}\": write the number");
            else if ((v.ValueKind == JsonValueKind.Number ? v.GetRawText() : v.ValueKind == JsonValueKind.String ? v.GetString()! : "") is var raw
                     && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0)
                return n;
            else
                problems.Add($"\"{key}\" must be one whole number: what changes it goes in \"notes\"");
            return null;
        }
        return new Combat
        {
            Class = Text("class"),
            Ac = Whole("ac"),
            MaxHp = Whole("maxHp"),
            Initiative = Bonus(element, "initiative", "\"initiative\"", problems),
            Speed = Text("speed"),
            Senses = Text("senses"),
            Resistances = Text("resistances"),
            Notes = Texts(element, "notes", problems),
            Saves = ReadSaves(element, problems),
            Stats = ReadStats(element, problems),
            Attacks = Rows(element, "attacks", ["name", "roll", "damage", "range", "note", "uses"], ["name"], problems,
                (e, at) => new CombatAttack(Of(e, "name", at), Of(e, "roll", at), Of(e, "damage", at), Of(e, "range", at), Of(e, "note", at), Of(e, "uses", at))),
            Abilities = Rows(element, "abilities", ["name", "when", "text", "uses"], ["name", "when", "text"], problems,
                (e, at) => new CombatAbility(Of(e, "name", at), When(e, at), TextOf(e, "text", at + " text", AbilityLength, problems), Of(e, "uses", at))),
            Spells = Rows(element, "spells", ["level", "text", "uses"], ["level", "text"], problems,
                (e, at) => new CombatSpells(Of(e, "level", at), TextOf(e, "text", at + " text", SpellsLength, problems), Of(e, "uses", at))),
            Items = Texts(element, "items", problems),
            Problems = problems,
        };

        string? Of(JsonElement e, string key, string at) => TextOf(e, key, $"{at} {key}", NoteLength, problems);
        string? When(JsonElement e, string at)
        {
            string? when = Of(e, "when", at);
            string? known = Whens.FirstOrDefault(w => w.Equals(when, StringComparison.OrdinalIgnoreCase));
            if (when is not null && known is null)
                problems.Add($"{at} when \"{when}\" must be one of {string.Join(", ", Whens)}");
            return known;
        }
    }

    /// <summary>A field's text, trimmed; null when it is missing or blank. A number is taken as its text.</summary>
    /// <param name="element">The object.</param>
    /// <param name="key">The field.</param>
    /// <param name="where">What a problem calls it.</param>
    /// <param name="longest">How long it may be.</param>
    /// <param name="problems">Receives a problem when it is not text or too long.</param>
    static string? TextOf(JsonElement element, string key, string where, int longest, List<string> problems)
    {
        if (!element.TryGetProperty(key, out var v) || v.ValueKind == JsonValueKind.Null)
            return null;
        if (v.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
        {
            problems.Add($"{where} must be text");
            return null;
        }
        return Fits(v.ValueKind == JsonValueKind.Number ? v.GetRawText() : v.GetString()!, where, longest, problems);
    }

    /// <summary>A text trimmed, null when blank; a problem when it is longer than it may be.</summary>
    /// <param name="text">The text.</param>
    /// <param name="where">What a problem calls it.</param>
    /// <param name="longest">How long it may be.</param>
    /// <param name="problems">Receives the problem.</param>
    static string? Fits(string text, string where, int longest, List<string> problems)
    {
        text = text.Trim();
        if (text.Length > longest)
            problems.Add($"{where} is {text.Length} characters, and may be {longest}: say only what the fight needs");
        return text.Length > 0 ? text : null;
    }

    /// <summary>A signed bonus; null when it is missing, a problem when it does not read as one number.</summary>
    /// <param name="element">The object.</param>
    /// <param name="key">The field.</param>
    /// <param name="where">What a problem calls it.</param>
    /// <param name="problems">Receives the problem.</param>
    static string? Bonus(JsonElement element, string key, string where, List<string> problems)
    {
        if (TextOf(element, key, where, NoteLength, problems) is not { } text)
            return null;
        if (SignedNumber().IsMatch(text))
            return SheetNumbers.WithSign(SheetNumbers.ParseSigned(text)!.Value);
        problems.Add($"{where} must be one signed number (+3, -1): what changes it goes in \"notes\"");
        return null;
    }

    /// <summary>A whole number with or without a sign, and nothing else.</summary>
    [GeneratedRegex(@"^[+\-−–]?\d{1,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex SignedNumber();

    /// <summary>A list of short texts; empty when it is missing.</summary>
    /// <param name="element">The object.</param>
    /// <param name="key">The list's key.</param>
    /// <param name="problems">Receives the problems.</param>
    static List<string> Texts(JsonElement element, string key, List<string> problems)
    {
        var texts = new List<string>();
        foreach (var (item, at) in ListOf(element, key, problems))
        {
            if (item.ValueKind != JsonValueKind.String)
                problems.Add($"{at} must be text");
            else if (Fits(item.GetString()!, at, NoteLength, problems) is { } text)
                texts.Add(text);
        }
        return texts;
    }

    /// <summary>The items of a list with what a problem calls each (<c>attacks 2</c>); none when it is missing, a problem when it is no list.</summary>
    /// <param name="element">The object.</param>
    /// <param name="key">The list's key.</param>
    /// <param name="problems">Receives the problem.</param>
    static List<(JsonElement Item, string At)> ListOf(JsonElement element, string key, List<string> problems)
    {
        if (!element.TryGetProperty(key, out var list))
            return [];
        if (list.ValueKind == JsonValueKind.Array)
            return [.. list.EnumerateArray().Select((item, i) => (item, $"{key} {i + 1}"))];
        problems.Add($"\"{key}\" must be a list");
        return [];
    }

    /// <summary>A list of objects, each read by <paramref name="read"/>; an item that is no object, has an unknown key or lacks a field it needs is a problem.</summary>
    /// <typeparam name="T">The item's type.</typeparam>
    /// <param name="element">The object.</param>
    /// <param name="key">The list's key.</param>
    /// <param name="keys">The keys an item may have.</param>
    /// <param name="needed">The keys it must have.</param>
    /// <param name="problems">Receives the problems.</param>
    /// <param name="read">Reads one item, given what a problem calls it.</param>
    static List<T> Rows<T>(JsonElement element, string key, string[] keys, string[] needed, List<string> problems, Func<JsonElement, string, T> read)
    {
        var rows = new List<T>();
        foreach (var (item, at) in ListOf(element, key, problems))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{at} must be an object");
                continue;
            }
            problems.AddRange(RecordFiles.UnknownKeys(item, keys, "it has " + string.Join(", ", keys)).Select(p => $"{at}: {p}"));
            problems.AddRange(needed.Where(n => !item.TryGetProperty(n, out var v) || v.ValueKind == JsonValueKind.Null
                || v.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(v.GetString())).Select(n => $"{at} has no {n}"));
            rows.Add(read(item, at));
        }
        return rows;
    }

    /// <summary>The <c>saves</c>: an object of abilities and signed bonuses.</summary>
    /// <param name="element">The object.</param>
    /// <param name="problems">Receives the problems.</param>
    static Dictionary<string, string> ReadSaves(JsonElement element, List<string> problems)
    {
        var saves = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!element.TryGetProperty("saves", out var given))
            return saves;
        if (given.ValueKind != JsonValueKind.Object)
        {
            problems.Add("\"saves\" must be an object, such as { \"WIS\": \"+8\" }");
            return saves;
        }
        problems.AddRange(RecordFiles.UnknownKeys(given, [.. CheckedKeys.Abilities], "saves has " + string.Join(", ", CheckedKeys.Abilities)));
        foreach (string ability in CheckedKeys.Abilities)
            if (Bonus(given, ability, $"saves {ability}", problems) is { } bonus)
                saves[ability] = bonus;
        return saves;
    }

    /// <summary>The <c>stats</c>: a list of pairs, a label and a value.</summary>
    /// <param name="element">The object.</param>
    /// <param name="problems">Receives the problems.</param>
    static List<(string Label, string Value)> ReadStats(JsonElement element, List<string> problems)
    {
        var stats = new List<(string, string)>();
        foreach (var (item, at) in ListOf(element, "stats", problems))
        {
            var pair = item.ValueKind == JsonValueKind.Array ? item.EnumerateArray().ToList() : [];
            if (pair.Count != 2 || pair.Any(p => p.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)))
                problems.Add($"{at} must be a label and its value, such as [\"Spell save DC\", \"16\"]");
            else if (Fits(pair[0].ToString(), at, NoteLength, problems) is { } label && Fits(pair[1].ToString(), at, NoteLength, problems) is { } value)
                stats.Add((label, value));
            else
                problems.Add($"{at} has a blank label or value");
        }
        return stats;
    }

    /// <summary>Whether a companion's record follows the PC template: its opening fields say so, as <see cref="CharacterSheet.CompanionKind"/> reads a sheet.</summary>
    /// <param name="record">The record.</param>
    static bool OnPcTemplate(PersonRecord record)
    {
        bool Has(string key) => record.Facts.Any(f => string.IsNullOrWhiteSpace(f.Section) && !f.Card && Same(f.Key, key));
        return !Has("Role in the story") && !Has("Species, occupation, age")
               && (Has("Species and background") || Has("Class and level") || Has("Companion") || record.Facts.Any(f => Same(f.Section, "Abilities")));
    }

    /// <summary>
    /// The record's <c>combat</c> as the labels of its sheet: a player character's under the PC template's, a companion's
    /// on the play card, with its spells where its template has them. An empty field prints <c>none</c>, so the sheet's
    /// check finds every label. A PC's abilities and items are not printed: Features and traits and Inventory hold them.
    /// </summary>
    /// <param name="record">A record.</param>
    /// <returns>The lines; none when the record has no <c>combat</c>.</returns>
    public static List<Line> Printed(PersonRecord record)
    {
        if (record.Combat is not { } c)
            return [];
        bool pc = record.Sheet is { } file && RecordSheet.IsPc(file);
        bool pcTemplate = pc || OnPcTemplate(record);
        var lines = new List<Line>();
        void Fact(string label, string? text, string? section) => lines.Add(new Line(label, text is { Length: > 0 } ? text : None, section, false));
        void Card(string label, string? text) => lines.Add(new Line(label, text is { Length: > 0 } ? text : None, null, true));

        string stats = string.Join(", ", c.Stats.Select(s => $"{s.Label} {s.Value}"));
        if (pcTemplate)
            Fact("Class and level", c.Class, null);
        if (pc)
        {
            Fact("Armor Class", string.Join("; ", c.Notes.Prepend(Number(c.Ac))), "Combat");
            Fact("Max HP", Number(c.MaxHp), "Combat");
            Fact("Initiative", c.Initiative, "Combat");
            Fact("Speed", c.Speed, "Combat");
            Fact("Senses", c.Senses, "Combat");
            Fact("Resistances, immunities, vulnerabilities", c.Resistances, "Combat");
            lines.AddRange(c.SaveRow(record).Select(s => new Line(s.Key + CheckedKeys.SaveSuffix, s.Value, "Abilities", false)));
            lines.AddRange(c.Attacks.Select(a => new Line(RecordSheet.Attacks,
                string.Join(" | ", new[] { a.Name, a.Roll, a.Damage, Join(", ", a.Range, a.Note, Spends(a.Uses)) }.Select(x => (x ?? "").Replace('|', '/'))), "Combat", false, IsFact: false)));
        }
        else
        {
            string saves = string.Join(", ", c.Saves.Select(s => $"{s.Key} {s.Value}"));
            Card(CardNumbers, Join("; ", [pcTemplate ? null : c.Class, "AC " + Number(c.Ac), "HP " + Number(c.MaxHp), c.Initiative is { } i ? "initiative " + i : null,
                c.Speed is { } s ? "speed " + s : null, saves.Length > 0 ? "saves " + saves : null, c.Senses, c.Resistances, .. c.Notes]));
            Card(RecordSheet.Attacks, string.Join("; ", c.Attacks.Select(a => Join(", ", a.Name + (a.Roll is null ? "" : " " + a.Roll), a.Damage, a.Range, a.Note, Spends(a.Uses)))));
            Card(CardAbilities, string.Join("; ", c.Abilities.Select(a => $"{a.Name} ({Join(", ", a.When, Spends(a.Uses))}): {a.Text}")));
            Card(CardItems, string.Join("; ", c.Items));
        }
        string Rows(Func<CombatSpells, bool> which) => string.Join("; ", c.Spells.Where(which).Select(s =>
            (Same(s.Level, Cantrips) && pcTemplate ? "" : s.Level + (s.Uses is { } uses ? $" ({Spends(uses)})" : "") + ": ") + s.Text));
        if (pcTemplate)
        {
            Fact("Casting ability, save DC, attack bonus", stats, "Spellcasting");
            Fact("Cantrips", Rows(s => Same(s.Level, Cantrips)), "Spellcasting");
            Fact("Prepared or known spells", Rows(s => !Same(s.Level, Cantrips)), "Spellcasting");
        }
        else
        {
            Fact("Spells or special abilities", Join("; ", stats, Rows(_ => true)), "Stat block");
        }
        return lines;
    }

    /// <summary>The Save row of a PC's ability table: each ability with a score, its save when given, else the score's modifier; the given saves alone when the record has no score.</summary>
    /// <param name="record">The record, for its scores.</param>
    public IEnumerable<KeyValuePair<string, string>> SaveRow(PersonRecord record) =>
        CheckedKeys.Abilities.Select(a => KeyValuePair.Create(a, Saves.TryGetValue(a, out string? save) ? save : Score(record, a) is { } n ? CheckedKeys.Modifier(n) : ""))
            .Where(s => s.Value.Length > 0);

    /// <summary>A record's score in an ability, from its fact; null when it has none.</summary>
    /// <param name="record">The record.</param>
    /// <param name="ability">The ability's three letters.</param>
    public static int? Score(PersonRecord record, string ability) =>
        record.Facts.FirstOrDefault(f => Same(f.Key, ability)) is { Value: { } value } ? SheetNumbers.ParseSigned(value) : null;

    /// <summary>
    /// The labels of the record's facts and lists that <c>combat</c> replaces and that are still there, each once: the
    /// labels <see cref="Printed"/> fills, a PC's saves, and the AC, Max HP and Speed of an NPC's stat block, which would
    /// be a second home of the same numbers.
    /// </summary>
    /// <param name="record">A record.</param>
    /// <returns>The labels; none when the record has no <c>combat</c>.</returns>
    public static List<string> Replaced(PersonRecord record) =>
        record.Combat is null ? []
            : [.. record.Facts.Where(f => Replaces(record, f.Key, f.Section, f.Card)).Select(f => f.Key!.Trim())
                .Concat(record.Lists.Where(e => Replaces(record, e.List, e.Section, e.Card)).Select(e => e.List!.Trim())).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Whether <c>combat</c> replaces a fact or a list of this label in this place.</summary>
    /// <param name="record">The record; one with no <c>combat</c> replaces nothing.</param>
    /// <param name="label">The fact's key or the list's name.</param>
    /// <param name="section">Its section.</param>
    /// <param name="card">Whether it prints on the play card.</param>
    public static bool Replaces(PersonRecord record, string? label, string? section, bool card)
    {
        if (record.Combat is null)
            return false;
        bool pc = record.Sheet is { } file && RecordSheet.IsPc(file);
        if (card || Same(section, SheetLayouts.PlayCard))
            return !pc && new[] { CardNumbers, RecordSheet.Attacks, CardAbilities, CardItems }.Any(l => Same(l, label));
        if (string.IsNullOrWhiteSpace(section) || section.Trim() == SheetText.Top)
            return Same(label, "Class and level");
        string[] labels = section.Trim().ToLowerInvariant() switch
        {
            "combat" => ["Armor Class", "Max HP", "Initiative", "Speed", "Senses", "Resistances, immunities, vulnerabilities", RecordSheet.Attacks],
            "abilities" => [.. CheckedKeys.Abilities.Select(a => a + CheckedKeys.SaveSuffix)],
            "spellcasting" => ["Casting ability, save DC, attack bonus", "Cantrips", "Prepared or known spells"],
            "stat block" => ["AC", "Max HP", "Speed", "Spells or special abilities"],
            _ => [],
        };
        return labels.Any(l => Same(l, label));
    }

    /// <summary>A number as text, or a question mark when it is missing.</summary>
    /// <param name="n">The number.</param>
    static string Number(int? n) => n?.ToString(CultureInfo.InvariantCulture) ?? "?";

    /// <summary>How a printed line names the resource something spends; null when it spends none.</summary>
    /// <param name="uses">The resource.</param>
    static string? Spends(string? uses) => uses is null ? null : "uses " + uses;

    /// <summary>The texts that are there, joined.</summary>
    /// <param name="between">What goes between two.</param>
    /// <param name="texts">The texts; a null or blank one is left out.</param>
    static string Join(string between, params string?[] texts) => string.Join(between, texts.Where(t => !string.IsNullOrWhiteSpace(t)));

    /// <summary>Whether two names are the same, ignoring case and the spaces around them.</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
