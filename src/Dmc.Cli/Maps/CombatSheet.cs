using System.Globalization;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;
using Dmc.Sheets;

namespace Dmc.Maps;

/// <summary>
/// A party member's combat sheet as the map page draws it (plan 405, issue #417): their record's <c>combat</c> laid out,
/// with the live counts of their Party status block beside whatever spends them. Every choice of layout that depends on
/// what a member has is made here, so the page's script only draws, and everyone's sheet comes out in the same shape.
/// Every text is escaped HTML (<see cref="SheetMarkdown.Inline"/>).
/// </summary>
internal static partial class CombatSheet
{
    /// <summary>What a tile shows for a number the record does not give.</summary>
    const string Missing = "–";

    /// <summary>How many of <c>stats</c> get a tile; the others join the line under the abilities.</summary>
    const int StatTiles = 2;

    /// <summary>The Party status fields shown in the line under the name when they say something.</summary>
    static readonly string[] States = ["Conditions", "Concentrating on", "Exhaustion", "Death saves"];

    /// <summary>A value of one of <see cref="States"/> that says nothing is going on: "none" or "nothing", whatever is added after it, or only zeros.</summary>
    [GeneratedRegex(@"^(?:$|(?:none|nothing)\b|0(?: successes)?(?:,? *0 failures)?\.?$)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SaysNothing();

    /// <summary>The capitalised words a note starts with (<c>Passive Perception</c>, <c>Resists</c>), or an AC with its number, which show in bold.</summary>
    [GeneratedRegex(@"^(?:AC \d+|\p{Lu}[\p{L}'’]*(?: \p{Lu}[\p{L}'’]*)*)", RegexOptions.CultureInvariant)]
    private static partial Regex Lead();

    /// <summary>The start of a <c>resistances</c> text that says what it is itself.</summary>
    [GeneratedRegex(@"^(?:resist|immun|vulnerab|advantage)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex SaysItself();

    /// <summary>
    /// The sheet's data: <c>written</c> (false when the record has no readable <c>combat</c>, and then only <c>state</c>
    /// and <c>others</c> hold anything); <c>class</c>; <c>state</c>, the conditions and the like that are not empty, each a
    /// label and a text; <c>tiles</c>, each a label and a value; <c>abilities</c>, each the name, the modifier, the save and
    /// whether the save is better than the modifier; <c>facts</c>, the line under them; <c>attacks</c>, each the name, roll, damage,
    /// range, note and count; <c>spells</c>, each the level, the count and the text; <c>sections</c> (<see cref="Sections"/>);
    /// <c>items</c>; and <c>others</c>, each resource nothing on the sheet spends, as its text and count.
    /// </summary>
    /// <param name="sheet">The member's sheet; null when no one sheet has their name.</param>
    /// <param name="fields">Their Party status block.</param>
    public static PyDict Of(CharacterSheet? sheet, IReadOnlyList<SheetField> fields)
    {
        var resources = Resource.Of(fields);
        var spent = new HashSet<Resource>();
        object? Count(string? uses)
        {
            if (uses is null || Resource.Named(resources, uses) is not { } r)
                return null;
            spent.Add(r);
            return r.Shown();
        }
        var c = Written(sheet);
        var data = new PyDict { ["written"] = c is not null, ["class"] = Html(c?.Class) };
        data["state"] = States.Select(label => (Label: label, Value: fields.FirstOrDefault(f => Same(f.Label, label))?.Value.Trim() ?? ""))
            .Where(s => !SaysNothing().IsMatch(s.Value)).Select(s => Row(s.Label, Html(s.Value))).ToList();
        if (c is not null)
        {
            var record = sheet!.Record!;
            data["tiles"] = new[] { ("AC", c.Ac?.ToString(CultureInfo.InvariantCulture)), ("Initiative", c.Initiative), ("Speed", c.Speed) }
                .Concat(c.Stats.Take(StatTiles).Select(s => (s.Label, (string?)s.Value))).Select(t => Row(Html(t.Item1), t.Item2 is null ? Missing : Html(t.Item2))).ToList();
            data["abilities"] = CheckedKeys.Abilities.Select(a =>
            {
                int? score = Combat.Score(record, a);
                string? modifier = score is { } n ? CheckedKeys.Modifier(n) : null, save = c.Saves.GetValueOrDefault(a) ?? modifier;
                bool better = save is not null && modifier is not null && SheetNumbers.ParseSigned(save) > SheetNumbers.ParseSigned(modifier);
                return Row(a, modifier ?? Missing, save ?? Missing, better);
            }).ToList();
            data["facts"] = Facts(c, record).Select(f => (object?)SheetMarkdown.Inline(f)).ToList();
            data["attacks"] = c.Attacks.Select(a => Row(Html(a.Name), Html(a.Roll), Html(a.Damage), Html(a.Range), Html(a.Note), Count(a.Uses))).ToList();
            data["spells"] = c.Spells.Where(s => !Same(s.Level, Combat.OutOfCombat)).Select(s =>
            {
                object? count = Count(s.Uses);
                if (s.Uses is null && Resource.SlotsOf(resources, s.Level ?? "") is { } slots)
                {
                    spent.Add(slots);
                    count = slots.Shown();
                }
                return Row(Html(s.Level), Same(s.Level, Combat.Cantrips) ? "At will" : count, Html(s.Text));
            }).ToList();
            foreach (var left in c.Spells.Where(s => Same(s.Level, Combat.OutOfCombat)))
                Count(left.Uses); // a resource only such spells spend is left off with them
            data["sections"] = Sections(c, Count, uses => Resource.Named(resources, uses)?.Text ?? uses);
            data["items"] = c.Items.Select(i => (object?)Html(i)).ToList();
        }
        data["others"] = resources.Where(r => !spent.Contains(r)).Select(r => Row(Html(r.Squares ? r.Text : r.Max is null ? r.Text : r.Name), r.Shown())).ToList();
        return data;
    }

    /// <summary>A member's <c>combat</c> when the page can draw it: their sheet is a record's and its <c>combat</c> has no problem; null otherwise.</summary>
    /// <param name="sheet">The member's sheet, or null.</param>
    public static Combat? Written(CharacterSheet? sheet) => sheet?.Record?.Combat is { Problems.Count: 0 } c ? c : null;

    /// <summary>
    /// The abilities in their sections, each a <c>title</c>, a <c>count</c>, and <c>rows</c> or <c>blocks</c>. Abilities
    /// that spend one resource at different times (a fighter's maneuvers) are a section of their own, named for the
    /// resource, with its squares in the heading and a row each: the name, when, and the text. Those that spend one
    /// resource at the same time (Channel Divinity) are one block in that time's section, named for the resource. Any
    /// other is a block of its own: the name, the count and its lines, each a bold lead and a text.
    /// </summary>
    /// <param name="c">The combat numbers.</param>
    /// <param name="count">The count of a resource, by the name a <c>uses</c> gives it.</param>
    /// <param name="text">What the resource is called in <c>game-state.md</c>, with what its part adds (<c>superiority dice (d10)</c>).</param>
    static List<object?> Sections(Combat c, Func<string?, object?> count, Func<string, string> text)
    {
        var sections = new List<object?>();
        var groups = c.Abilities.Select((a, i) => (Ability: a, Key: a.Uses?.ToLowerInvariant() ?? "\0" + i)) // one that spends nothing stands alone, whatever its name
            .GroupBy(a => a.Key, a => a.Ability).ToList();
        foreach (var g in groups.Where(g => g.Select(a => a.When).Distinct().Count() > 1))
            sections.Add(new PyDict
            {
                ["title"] = Html(Capital(text(g.First().Uses!))),
                ["count"] = count(g.First().Uses),
                ["rows"] = g.OrderBy(a => Order(a.When)).Select(a => Row(Html(a.Name), Html(a.When), Html(a.Text))).ToList(),
            });
        foreach (var when in groups.Where(g => g.Select(a => a.When).Distinct().Count() == 1).GroupBy(g => g.First().When).OrderBy(w => Order(w.Key)))
            sections.Add(new PyDict
            {
                ["title"] = when.Key,
                ["count"] = null,
                ["blocks"] = when.Select(g => g.Count() == 1
                    ? Row(Html(g.First().Name), count(g.First().Uses), new List<object?> { Row("", Html(g.First().Text)) })
                    : Row(Html(Capital(g.First().Uses!)), count(g.First().Uses), g.Select(a => Row(Html(a.Name), Html(a.Text))).ToList())).ToList(),
            });
        return sections;
    }

    /// <summary>A time's place in the order the page shows them.</summary>
    /// <param name="when">One of <see cref="Combat.Whens"/>.</param>
    static int Order(string? when) => Combat.Whens.ToList().IndexOf(when ?? "");

    /// <summary>
    /// The line under the abilities: the resistances, each sense, passive Perception from a PC's fact when the senses do
    /// not give it, the notes, and the stats past the tiles; each with its first words in bold.
    /// </summary>
    /// <param name="c">The combat numbers.</param>
    /// <param name="record">The record, for its Passive Perception.</param>
    static IEnumerable<string> Facts(Combat c, PersonRecord record)
    {
        var facts = new List<string>();
        if (c.Resistances is { } r && !Same(r, "none"))
            facts.Add(SaysItself().IsMatch(r) ? Capital(r) : "Resists " + r);
        if (c.Senses is { } senses && !Same(senses, "none"))
            facts.AddRange(Resource.Split(senses).Select(s => Capital(s).Replace("Passive perception", "Passive Perception")));
        facts.AddRange(c.Notes.Select(Capital));
        facts.AddRange(c.Stats.Skip(StatTiles).Select(s => $"**{s.Label}** {s.Value}"));
        if (!facts.Any(f => f.Contains(CheckedKeys.PassivePerception, StringComparison.OrdinalIgnoreCase))
            && record.Facts.FirstOrDefault(f => Same(f.Key, CheckedKeys.PassivePerception))?.Value is { } passive && SheetNumbers.ParseSigned(passive) is { } n)
            facts.Add($"{CheckedKeys.PassivePerception} {n}");
        return facts.Select(f => f.Contains("**", StringComparison.Ordinal) ? f : Lead().Replace(f, m => $"**{m.Value}**"));
    }

    /// <summary>
    /// Why the page cannot draw a member's sheet in full, or null when it can. Every reason is one DMC can act on
    /// without the player.
    /// </summary>
    /// <param name="sheet">The member's sheet; null when no one sheet has their name.</param>
    public static string? Gap(CharacterSheet? sheet) => sheet switch
    {
        null => "no one sheet has this name as its title",
        { Record: null } => $"character-sheets/{sheet.File} is a Markdown sheet, so there is no record to hold combat",
        { Record: { Combat: null } record } => $"{record.Label} has no combat",
        { Record: { Combat.Problems: [var problem, ..] } record } => $"{record.Label} combat: {problem}",
        _ => null,
    };

    /// <summary>Each <c>uses</c> of a member's <c>combat</c> that names no part of their Class resources or Spell slots left, so its count cannot show.</summary>
    /// <param name="c">The combat numbers.</param>
    /// <param name="fields">Their Party status block.</param>
    public static List<string> UnnamedUses(Combat c, IReadOnlyList<SheetField> fields)
    {
        var resources = Resource.Of(fields);
        return [.. c.Attacks.Select(a => a.Uses).Concat(c.Abilities.Select(a => a.Uses)).Concat(c.Spells.Select(s => s.Uses)).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Where(uses => Resource.Named(resources, uses) is null)];
    }

    /// <summary>A text as escaped HTML; empty for none.</summary>
    /// <param name="text">The text.</param>
    static string Html(string? text) => text is null ? "" : SheetMarkdown.Inline(text);

    /// <summary>A row of the data.</summary>
    /// <param name="cells">Its cells.</param>
    static object? Row(params object?[] cells) => new List<object?>(cells);

    /// <summary>A text with its first letter a capital.</summary>
    /// <param name="text">The text.</param>
    static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Whether two names are the same, ignoring case and the spaces around them.</summary>
    /// <param name="a">One.</param>
    /// <param name="b">The other.</param>
    static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
