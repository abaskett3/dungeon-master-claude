using Dmc.Campaign;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Dice;

/// <summary>
/// Whose dice are the player's (plan 382, issue #265): <c>dmc roll</c> refuses a labelled roll whose roller is one of
/// them, so a roll DMC was told never to make for the player is stopped where it is made, inside a batch of DMC's own.
/// The people come from the active open campaign's own <c>records/</c>: its PC (the record whose sheet is <c>pc-*</c>),
/// unless the player options' <see cref="ChecksLabel"/> value starts "DMC rolls", and each person the
/// <see cref="AlsoLabel"/> line names. The campaign's overrides section saying "DMC rolls" turns it off. The roller is
/// the label's text before its first comma, the shape <c>kit/dm-rules.md</c> § Dice teaches. It is a backstop, not a
/// gate: anything it cannot tell, it lets roll.
/// </summary>
internal sealed class RollGuard
{
    /// <summary>The player options line that says who rolls the PC's checks (<c>kit/templates/player-options.md</c>, § Dice).</summary>
    public const string ChecksLabel = "Player's character and party checks";

    /// <summary>The player options line that names the companions whose dice the player rolls too (plan 382).</summary>
    public const string AlsoLabel = "The player also rolls for";

    /// <summary>The words, at the start of the checks value or anywhere in a campaign's overrides, that give DMC the PC's dice; compared ignoring case.</summary>
    const string DmcRolls = "DMC rolls";

    /// <summary>A guard that refuses nothing: no campaign, no records, or anything that could not be read.</summary>
    public static readonly RollGuard None = new([]);

    /// <summary>The people guarded, each with the names a label may start with.</summary>
    readonly IReadOnlyList<Guarded> _people;

    /// <summary>A guard for these people.</summary>
    /// <param name="people">The people guarded.</param>
    RollGuard(IReadOnlyList<Guarded> people) => _people = people;

    /// <summary>One person whose dice are the player's.</summary>
    /// <param name="Person">Their full name, as their record has it.</param>
    /// <param name="Names">Their full name and the words of their <c>name</c> rows, longest first.</param>
    sealed record Guarded(string Person, IReadOnlyList<string> Names);

    /// <summary>The full names of the people guarded, in the order found: the PC first, then the listed companions.</summary>
    public IEnumerable<string> People => _people.Select(p => p.Person);

    /// <summary>
    /// The guard of a DMC folder, or of the folder <see cref="DmcFolder.Find()"/> finds when none is given;
    /// <see cref="None"/> on any failure, so a bad file never stops a roll.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder, or null to find it.</param>
    public static RollGuard Of(string? dmcFolder)
    {
        try
        {
            return (dmcFolder ?? DmcFolder.Find()) is { } folder ? Build(folder) : None;
        }
        catch (Exception)
        {
            return None;
        }
    }

    /// <summary>Reads the active campaign, its options and its records into a guard (see the class summary).</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    static RollGuard Build(string dmcFolder)
    {
        if (CanonReminder.ActiveCampaign(dmcFolder) is not { } campaign)
            return None;
        string root = Path.Combine(dmcFolder, "adventures", campaign);
        if (ClosedCampaign.IsClosed(root))
            return None;
        var records = RecordFiles.Read(root).Records;
        if (records.Count == 0)
            return None;
        string campaignOptions = PlayerOptions.Files(dmcFolder, campaign)[0];
        if (PlayerOptions.Section(campaignOptions, PlayerOptions.OverridesHeading)
            .Any(t => t.Contains(DmcRolls, StringComparison.OrdinalIgnoreCase)))
            return None;
        var everyone = records.Select(r => new Guarded(r.Person, NamesOf(r))).ToList();
        var people = new List<Guarded>();
        string? checks = PlayerOptions.Value(dmcFolder, campaign, ChecksLabel);
        bool playerRollsPc = checks is null || !checks.StartsWith(DmcRolls, StringComparison.OrdinalIgnoreCase);
        for (int i = 0; playerRollsPc && i < records.Count; i++)
        {
            if (records[i].Sheet is { } sheet && RecordSheet.IsPc(sheet))
                people.Add(everyone[i]);
        }
        if (PlayerOptions.Value(dmcFolder, campaign, AlsoLabel) is { } also)
        {
            foreach (string item in also.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                         .SelectMany(i => i.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            {
                if (Find(everyone, item.TrimEnd('.')) is { } person && !people.Contains(person))
                    people.Add(person);
            }
        }
        return new RollGuard(people);
    }

    /// <summary>A record's full name and the words of its <c>name</c> rows, longest first; usage and relationship rows never count.</summary>
    /// <param name="record">The record.</param>
    static IReadOnlyList<string> NamesOf(PersonRecord record) =>
        record.Rows.Where(r => r.Kind == RowKind.Name && !string.IsNullOrWhiteSpace(r.Word)).Select(r => r.Word!.Trim())
            .Prepend(record.Person).Distinct(StringComparer.Ordinal).OrderByDescending(n => n.Length).ToList();

    /// <summary>The first person a text starts with (see <see cref="StartsWithName"/>); null when it names none.</summary>
    /// <param name="people">The people to look among.</param>
    /// <param name="text">The text: a label's first segment, or an item of the <see cref="AlsoLabel"/> line.</param>
    static Guarded? Find(IEnumerable<Guarded> people, string text) =>
        people.FirstOrDefault(p => p.Names.Any(n => StartsWithName(text, n)));

    /// <summary>
    /// Whether a text starts with a name as whole words, case kept: the name is followed by the end, or by anything but a
    /// letter, a digit or <c>'s</c>, so "Kibil's breath" is not Kibil's roll.
    /// </summary>
    /// <param name="text">The text, trimmed.</param>
    /// <param name="name">The name.</param>
    static bool StartsWithName(string text, string name)
    {
        if (!text.StartsWith(name, StringComparison.Ordinal))
            return false;
        string rest = text[name.Length..];
        if (rest.Length > 0 && char.IsLetterOrDigit(rest[0]))
            return false;
        return !rest.StartsWith("'s", StringComparison.Ordinal) && !rest.StartsWith("’s", StringComparison.Ordinal);
    }

    /// <summary>
    /// The guarded person whose roll a label is: the one its text before the first comma starts with. Null for none, and
    /// for a label over more than one line, which the roller rejects in one line of its own.
    /// </summary>
    /// <param name="label">The roll's label, as <see cref="DiceRoller.LabelOf"/> gives it.</param>
    public string? Whose(string label) =>
        _people.Count == 0 || label.AsSpan().IndexOfAny(DiceRoller.LineBreaks) >= 0 ? null : Find(_people, label.Split(',')[0].Trim())?.Person;

    /// <summary>The line printed in place of a refused roll: one line, which says how to roll it when the player asked.</summary>
    /// <param name="label">The roll's label.</param>
    /// <param name="person">The guarded person it is.</param>
    public static string Refusal(string label, string person) =>
        $"{label}: not rolled: {person}'s dice are the player's. Ask them; if they asked you, roll that one alone with --asked. " +
        $"A roll of someone else's that names {person} starts its label with its roller.";
}
