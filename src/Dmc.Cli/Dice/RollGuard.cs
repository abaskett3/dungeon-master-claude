using Dmc.Campaign;
using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Dice;

/// <summary>
/// Whose dice are the player's (plan 382, issue #265): <c>dmc roll</c> refuses a labelled roll whose roller is one of
/// them, so a roll DMC was told never to make for the player is stopped where it is made, inside a batch of DMC's own.
/// The people come from the active open campaign's own <c>records/</c>: its PC (the record whose sheet is <c>pc-*</c>),
/// unless the player options' <see cref="ChecksLabel"/> value starts "DMC rolls", and each person the
/// <see cref="AlsoLabel"/> line names. A campaign's overrides that give DMC every roll ("DMC rolls everything") turn it
/// off. The roller is the label's text before its first comma, the shape <c>kit/dm-rules.md</c> § Dice teaches. It is a
/// backstop, not a gate: anything it cannot tell, it lets roll.
/// </summary>
internal sealed class RollGuard
{
    /// <summary>The player options line that says who rolls the PC's checks (<c>kit/templates/player-options.md</c>, § Dice).</summary>
    public const string ChecksLabel = "Player's character and party checks";

    /// <summary>The player options line that names the companions whose dice the player rolls too (plan 382).</summary>
    public const string AlsoLabel = "The player also rolls for";

    /// <summary>The words, at the start of the checks value or before "everything" in a campaign's overrides, that give DMC the PC's dice; compared ignoring case.</summary>
    const string DmcRolls = "DMC rolls";

    /// <summary>A guard that refuses nothing: no campaign, no records, or anything that could not be read.</summary>
    public static readonly RollGuard None = new([], []);

    /// <summary>The people guarded, each with the names a label may start with.</summary>
    readonly IReadOnlyList<Guarded> _people;

    /// <summary>Everyone in the campaign's records, guarded or not, so a label is matched against the best name of all.</summary>
    readonly IReadOnlyList<Guarded> _everyone;

    /// <summary>A guard for these people.</summary>
    /// <param name="people">The people guarded.</param>
    /// <param name="everyone">Everyone a label may name, the guarded included.</param>
    RollGuard(IReadOnlyList<Guarded> people, IReadOnlyList<Guarded> everyone) => (_people, _everyone) = (people, everyone);

    /// <summary>One person of the campaign's records.</summary>
    /// <param name="Person">Their full name, as their record has it.</param>
    /// <param name="Names">Their full name and the words of their <c>name</c> rows.</param>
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
        if (PlayerOptions.Section(campaignOptions, PlayerOptions.OverridesHeading).Any(GivesDmcEverything))
            return None;
        var everyone = records.Select(r => new Guarded(r.Person, NamesOf(r))).ToList();
        var people = new List<Guarded>();
        string? checks = PlayerOptions.Value(dmcFolder, campaign, ChecksLabel);
        if (checks is null || !checks.StartsWith(DmcRolls, StringComparison.OrdinalIgnoreCase))
            people.AddRange(Pcs(root, records, everyone));
        if (PlayerOptions.Value(dmcFolder, campaign, AlsoLabel) is { } also)
        {
            foreach (string item in also.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                         .SelectMany(i => i.Split(" and ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)))
            {
                // The player writes this line, in any case ("kibil"); a label keeps its case.
                if (Match(everyone, item.TrimEnd('.'), StringComparison.OrdinalIgnoreCase) is { } person && !people.Contains(person))
                    people.Add(person);
            }
        }
        return new RollGuard(people, everyone);
    }

    /// <summary>
    /// Whether a line of a campaign's overrides gives DMC every roll: free text (not another option's <c>**Label**:</c>
    /// line) that says "DMC rolls everything" or "DMC rolls all", as the template's example does. An override of one
    /// option, such as the NPCs' line, or "DMC rolls Kibil's initiative", leaves the guard on (code review of PR #389).
    /// </summary>
    /// <param name="text">A line of the section, outside comments.</param>
    static bool GivesDmcEverything(string text)
    {
        string item = text.TrimStart().TrimStart('-').TrimStart();
        if (item.StartsWith("**", StringComparison.Ordinal))
            return false;
        int at = item.IndexOf(DmcRolls, StringComparison.OrdinalIgnoreCase);
        if (at < 0)
            return false;
        string rest = item[(at + DmcRolls.Length)..].TrimStart();
        return rest.StartsWith("everything", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("all", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The campaign's PCs: each record whose sheet is <c>pc-*</c>. A campaign whose records hold rows only (standard 10)
    /// names no sheet, so then each <c>character-sheets/pc-*.md</c> whose title names a record's person is the PC.
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="records">The campaign's records.</param>
    /// <param name="everyone">The same records as people, in the same order.</param>
    static IEnumerable<Guarded> Pcs(string root, IReadOnlyList<PersonRecord> records, IReadOnlyList<Guarded> everyone)
    {
        var pcs = records.Select((r, i) => (r, i)).Where(p => p.r.Sheet is { } sheet && RecordSheet.IsPc(sheet)).Select(p => everyone[p.i]).ToList();
        string sheets = Path.Combine(root, "character-sheets");
        if (pcs.Count > 0 || !Directory.Exists(sheets))
            return pcs;
        foreach (string file in Directory.EnumerateFiles(sheets, "pc-*.md").Order(StringComparer.Ordinal))
        {
            string? title = File.ReadLines(file).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..];
            if (title is not null && everyone.FirstOrDefault(p => string.Equals(p.Person, RecordFiles.SheetPerson(title), StringComparison.OrdinalIgnoreCase)) is { } pc)
                pcs.Add(pc);
        }
        return pcs;
    }

    /// <summary>A record's full name and the words of its <c>name</c> rows; usage and relationship rows never count.</summary>
    /// <param name="record">The record.</param>
    static IReadOnlyList<string> NamesOf(PersonRecord record) =>
        record.Rows.Where(r => r.Kind == RowKind.Name && !string.IsNullOrWhiteSpace(r.Word)).Select(r => r.Word!.Trim())
            .Prepend(record.Person).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// The person a text starts with: of every name of every person that the text starts with as whole words (followed by
    /// the end or by anything but a letter or a digit), the longest decides, so "Mira Thornfield" is not Mira Vale's
    /// "Mira", and "Kibil Rornson's breath" is not Kibil's "Kibil" (code review of PR #389). When that name is followed by
    /// <c>'s</c>, the text is the person's only if <paramref name="possessive"/>.
    /// </summary>
    /// <param name="people">Everyone the text may name.</param>
    /// <param name="text">The text, trimmed: a label's first segment, or an item of the <see cref="AlsoLabel"/> line.</param>
    /// <param name="comparison">How names are compared: case kept for a label, ignored for the player's own line.</param>
    /// <param name="possessive">Whether <c>Name's</c> is the person's: true for a label with no comma ("Shale's Dex save").</param>
    /// <returns>The person, or null when the text starts with no one's name.</returns>
    static Guarded? Match(IEnumerable<Guarded> people, string text, StringComparison comparison, bool possessive = false)
    {
        Guarded? best = null;
        string bestName = "";
        foreach (var person in people)
        {
            foreach (string name in person.Names)
            {
                if (name.Length > bestName.Length && text.StartsWith(name, comparison)
                    && (text.Length == name.Length || !char.IsLetterOrDigit(text[name.Length])))
                    (best, bestName) = (person, name);
            }
        }
        if (best is null)
            return null;
        string rest = text[bestName.Length..];
        bool apostrophe = rest.StartsWith("'s", StringComparison.Ordinal) || rest.StartsWith("\u2019s", StringComparison.Ordinal);
        return !apostrophe || possessive ? best : null;
    }

    /// <summary>
    /// The guarded person whose roll a label is. The roller is the label's text before its first comma, matched against
    /// every record (<see cref="Match"/>), so another person whose name starts the same way is never refused. A label
    /// with no comma that starts with a guarded person's possessive ("Shale's Dex save") is theirs; with a comma, the
    /// possessive is the effect and the roller follows it ("Kibil's breath, spear-carrier Dex save"). Null for none, and
    /// for a label over more than one line, which the roller rejects in one line of its own.
    /// </summary>
    /// <param name="label">The roll's label, as <see cref="DiceRoller.LabelOf"/> gives it.</param>
    public string? Whose(string label)
    {
        if (_people.Count == 0 || label.AsSpan().IndexOfAny(DiceRoller.LineBreaks) >= 0)
            return null;
        int comma = label.IndexOf(',');
        string first = (comma < 0 ? label : label[..comma]).Trim();
        return Match(_everyone, first, StringComparison.Ordinal, possessive: comma < 0) is { } person && _people.Contains(person) ? person.Person : null;
    }

    /// <summary>The line printed in place of a refused roll: one line, which says how to roll it when the player asked.</summary>
    /// <param name="label">The roll's label.</param>
    /// <param name="person">The guarded person it is.</param>
    public static string Refusal(string label, string person) =>
        $"{label}: not rolled: {person}'s dice are the player's. Ask them; if they asked you, roll that one alone with --asked. " +
        $"A roll of someone else's that names {person} starts its label with its roller.";
}
