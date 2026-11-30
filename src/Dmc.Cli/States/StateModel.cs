namespace Dmc.States;

/// <summary>
/// One fact of the game state (spec 050 data-model.md § Fact): a key and its one value within its section and person,
/// with a source. Every field is as the file gives it, null when it is missing or of the wrong type, so
/// <see cref="StateRules"/> can name what is wrong.
/// </summary>
/// <param name="Key">The key (<c>Location</c>, <c>HP</c>).</param>
/// <param name="Source">Where the value comes from (<see cref="PersonRecords.RecordSource"/>).</param>
/// <param name="Value">The value, as text; a JSON number is taken as its text.</param>
/// <param name="Section">The <c>## </c> heading it prints under, without the marks; null for the opening fields.</param>
/// <param name="Person">The Party status block it prints in; null for none.</param>
/// <param name="Problems">What is wrong with its shape.</param>
internal sealed record StateFact(string? Key, string? Source, string? Value, string? Section, string? Person, IReadOnlyList<string> Problems);

/// <summary>One entry of one of the game state's lists (data-model.md § List entry): one fact in free text, with a source.</summary>
/// <param name="List">The list's name (<c>What is happening</c>, <c>Active</c>, <c>Clocks</c>).</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="Text">The fact.</param>
/// <param name="Section">The heading it prints under; null for the opening fields.</param>
/// <param name="Problems">What is wrong with its shape.</param>
internal sealed record StateEntry(string? List, string? Source, string? Text, string? Section, IReadOnlyList<string> Problems);

/// <summary>Where one person is (data-model.md § Place), held once: the Present line and the party blocks print from it.</summary>
/// <param name="Person">The person's full name.</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="Where">The place.</param>
/// <param name="Problems">What is wrong with its shape.</param>
internal sealed record StatePlace(string? Person, string? Source, string? Where, IReadOnlyList<string> Problems);

/// <summary>One full save that kept an order open (data-model.md § Order).</summary>
/// <param name="Reason">Why it stays open.</param>
/// <param name="Source">The scene or ruling behind the reason.</param>
internal sealed record Kept(string? Reason, string? Source);

/// <summary>An order or errand (data-model.md § Order), held once, with the source of its opening and of its closing.</summary>
/// <param name="Id">Its id, <c>o</c> and a number.</param>
/// <param name="Source">Where it was given.</param>
/// <param name="By">Who gave it.</param>
/// <param name="To">Who is to carry it out.</param>
/// <param name="Text">What is to be done.</param>
/// <param name="Due">When it is due: a full date or a condition; null for none.</param>
/// <param name="State"><see cref="OrderState.Open"/>, <see cref="OrderState.Done"/> or <see cref="OrderState.Dropped"/>.</param>
/// <param name="Closed">The source of its closing; null while open.</param>
/// <param name="KeptOpen">The full saves that kept it open.</param>
/// <param name="Problems">What is wrong with its shape.</param>
internal sealed record StateOrder(string? Id, string? Source, string? By, string? To, string? Text, string? Due, string? State, string? Closed, IReadOnlyList<Kept> KeptOpen, IReadOnlyList<string> Problems);

/// <summary>The states an order may be in.</summary>
internal static class OrderState
{
    /// <summary>Not yet settled by play.</summary>
    public const string Open = "open";

    /// <summary>Carried out.</summary>
    public const string Done = "done";

    /// <summary>Called off, or overtaken by play.</summary>
    public const string Dropped = "dropped";

    /// <summary>Every state, in the order errors name them.</summary>
    public static readonly string[] All = [Open, Done, Dropped];
}

/// <summary>The combat tracker while a fight runs (data-model.md § Combat, plan R5).</summary>
/// <param name="Round">The round.</param>
/// <param name="Turn">Whose turn it is, and what they have used.</param>
/// <param name="Rows">One row a combatant: each column's name and its text, in the template's order.</param>
/// <param name="Blocks">The enemy stat blocks in use, and the plan for the fight, one text each.</param>
internal sealed record StateCombat(string? Round, string? Turn, IReadOnlyList<IReadOnlyList<(string Column, string Text)>> Rows, IReadOnlyList<string> Blocks);

/// <summary>A campaign's game state, read from <c>game-state.json</c> (spec 050 FR-001).</summary>
/// <param name="Facts">The facts.</param>
/// <param name="Lists">The list entries.</param>
/// <param name="Places">Where each person is.</param>
/// <param name="Orders">The orders and errands.</param>
/// <param name="Combat">The tracker; null when no fight is running.</param>
/// <param name="Problems">What is wrong with the file's shape: an unknown key, a part that is not a list.</param>
internal sealed record GameStateRecord(IReadOnlyList<StateFact> Facts, IReadOnlyList<StateEntry> Lists, IReadOnlyList<StatePlace> Places, IReadOnlyList<StateOrder> Orders, StateCombat? Combat, IReadOnlyList<string> Problems)
{
    /// <summary>The key of the scene's place.</summary>
    public const string Location = "Location";

    /// <summary>The key of the scene's in-world date and time.</summary>
    public const string DateKey = "In-world date and time";

    /// <summary>The section of the scene.</summary>
    public const string Scene = "Scene";

    /// <summary>The section of the party's blocks.</summary>
    public const string Party = "Party status";

    /// <summary>A fact with no person by its key and section, ignoring case; null when there is none.</summary>
    /// <param name="key">The key.</param>
    /// <param name="section">The section; null for the opening fields.</param>
    public StateFact? Fact(string key, string? section) =>
        Facts.FirstOrDefault(f => f.Person is null && Same(f.Key, key) && Same(f.Section, section));

    /// <summary>The scene's place, or null.</summary>
    public string? SceneLocation => Fact(Location, Scene)?.Value;

    /// <summary>The scene's in-world date and time, or null.</summary>
    public string? Date => Fact(DateKey, Scene)?.Value;

    /// <summary>Whether two optional texts are equal, ignoring case and spaces at the ends.</summary>
    /// <param name="a">One text.</param>
    /// <param name="b">The other.</param>
    internal static bool Same(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
