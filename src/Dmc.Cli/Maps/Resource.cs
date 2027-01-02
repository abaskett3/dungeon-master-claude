using System.Globalization;
using System.Text.RegularExpressions;
using Dmc.Sheets;

namespace Dmc.Maps;

/// <summary>
/// One part of a Spell slots left or Class resources field of <c>game-state.md</c> (plans 396 and 405): what it is called
/// and, when the part gives one, how many are left of how many. The map page draws it on the party's cards, and on a sheet
/// beside whatever spends it.
/// </summary>
/// <param name="Field">The field it is in.</param>
/// <param name="Name">What it is called, for a <c>uses</c> to name: the words before its count, or before its brackets when it has none.</param>
/// <param name="Text">The part as it shows beside its squares: the name and anything after the count; the whole part when it has no squares.</param>
/// <param name="Left">How many are left, or null when the part gives no count.</param>
/// <param name="Max">How many there are, or null.</param>
internal sealed partial record Resource(string Field, string Name, string Text, long? Left, long? Max)
{
    /// <summary>The field of the spell slots.</summary>
    public const string Slots = "Spell slots left";

    /// <summary>The field of the class resources.</summary>
    public const string Class = "Class resources";

    /// <summary>The most a count may be to show as squares; a larger one shows as its numbers.</summary>
    const int MostSquares = 12;

    /// <summary>A part that reads "LABEL N / M", such as "Second Wind 1 / 1" or "1st 3 / 4 (Shield)"; numbers with letters attached ("5d6 / 8d6") are not counts.</summary>
    [GeneratedRegex(@"^(.*?)\s*(?<![\w/])(\d+)\s*/\s*(\d+)(?![\w/])(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex Count();

    /// <summary>A part that reads "LABEL ready", "LABEL used" or "LABEL spent", each with or without "not" or "not yet" before it, with nothing or a bracket after it, and no digit in the label.</summary>
    [GeneratedRegex(@"^([^\d(]*?[^\d\s(])\s+(not\s+(?:yet\s+)?)?(ready|used|spent)\s*((?:\(.*)?)\.?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Word();

    /// <summary>A spell level's ordinal at the start of a name: <c>1st</c>.</summary>
    [GeneratedRegex(@"^\d(?:st|nd|rd|th)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Ordinal();

    /// <summary>A bracket at the end of a name.</summary>
    [GeneratedRegex(@"\s*\([^()]*\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Bracket();

    /// <summary>Whether the count shows as squares.</summary>
    public bool Squares => Max is >= 1 and <= MostSquares && Left <= Max;

    /// <summary>
    /// A field's value cut at each <c>;</c> and <c>,</c> outside brackets, one resource a part. "N / M" is a count;
    /// "ready", "not used" and "not spent" are 1 of 1, and "used", "spent" and "not ready" are 0 of 1. Any other part has no count. Nothing is dropped.
    /// </summary>
    /// <param name="field">The field's label.</param>
    /// <param name="value">Its value as written; <c>none</c> and <c>nothing</c> give no part.</param>
    public static List<Resource> Parse(string field, string value)
    {
        var parts = new List<Resource>();
        if (value.Trim().ToLowerInvariant() is "" or "none" or "nothing")
            return parts;
        foreach (string part in Split(value))
        {
            if (Count().Match(part) is { Success: true } c)
            {
                string name = c.Groups[1].Value.Trim().TrimEnd(':').TrimEnd();
                var resource = new Resource(field, name, (name + " " + c.Groups[4].Value.Trim()).Trim(), PartyPage.Number(c.Groups[2].Value), PartyPage.Number(c.Groups[3].Value));
                parts.Add(resource.Squares ? resource : resource with { Text = part });
            }
            else if (Word().Match(part) is { Success: true } w)
            {
                string name = w.Groups[1].Value.Trim().TrimEnd(':').TrimEnd();
                parts.Add(new Resource(field, name, (name + " " + w.Groups[4].Value).Trim(), w.Groups[3].Value.Equals("ready", StringComparison.OrdinalIgnoreCase) != w.Groups[2].Success ? 1 : 0, 1));
            }
            else
            {
                parts.Add(new Resource(field, part.IndexOf('(') is var at and > 0 ? part[..at].Trim() : part, part, null, null));
            }
        }
        return parts;
    }

    /// <summary>The resource a <c>uses</c> names: the one with that name, ignoring case, the kind of apostrophe and bold marks; else the one with that name once its own last bracket is dropped; null when none has.</summary>
    /// <param name="resources">A party member's resources.</param>
    /// <param name="uses">The name.</param>
    public static Resource? Named(IReadOnlyList<Resource> resources, string uses)
    {
        static string Plain(string name) => name.Replace("*", "").Replace('’', '\'').Trim().ToLowerInvariant();
        string wanted = Plain(uses);
        return resources.FirstOrDefault(r => Plain(r.Name) == wanted) ?? resources.FirstOrDefault(r => Plain(Bracket().Replace(r.Name, "")) == wanted);
    }

    /// <summary>The slots of a spell level: the part of Spell slots left that starts with the same ordinal (<c>1st</c>), or that has the level's own name when it has no ordinal (<c>Level 1</c>); null when the level has none.</summary>
    /// <param name="resources">A party member's resources.</param>
    /// <param name="level">The level as a sheet's row names it.</param>
    public static Resource? SlotsOf(IReadOnlyList<Resource> resources, string level) =>
        Ordinal().Match(level.Trim()) is { Success: true } o
            ? resources.FirstOrDefault(r => r.Field == Slots && Ordinal().Match(r.Name).Value.Equals(o.Value, StringComparison.OrdinalIgnoreCase))
            : Named([.. resources.Where(r => r.Field == Slots)], level);

    /// <summary>The count as the page's data holds it: <c>[left, max]</c> for squares, <c>"40 / 50"</c> for a count too long for them, null for none.</summary>
    public object? Shown() =>
        Squares ? new List<object?> { Left, Max } : Max is null ? null : string.Create(CultureInfo.InvariantCulture, $"{Left} / {Max}");

    /// <summary>A text cut at each <c>;</c> and <c>,</c> that is outside round and square brackets, each part trimmed, empty parts dropped.</summary>
    /// <param name="text">The text.</param>
    public static List<string> Split(string text)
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

    /// <summary>Every resource of a Party status block: its spell slots, then its class resources.</summary>
    /// <param name="fields">The block's fields.</param>
    public static List<Resource> Of(IReadOnlyList<SheetField> fields) =>
        [.. new[] { Slots, Class }.SelectMany(label => fields.Where(f => f.Label.Equals(label, StringComparison.OrdinalIgnoreCase)).Take(1).SelectMany(f => Parse(label, f.Value)))];
}
