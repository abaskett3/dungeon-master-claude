using Dmc.Tests.PersonRecords;

namespace Dmc.Tests.States;

/// <summary>
/// The game state the spec 050 tests run on (tasks T006, T008, T012, T015): the records tests' invented campaign
/// (<see cref="RecordFixtures"/>) with its <c>game-state.md</c> in the checked shape (FR-019), and Benno Kettering as its
/// player character. Never play text.
/// </summary>
internal static class StateFixtures
{
    /// <summary>
    /// A state that passes every rule, in <c>game-state.md</c>'s checked lines (FR-019): the scene on the barge on the 3rd
    /// of Eleint, 1492 DR, Pim and Hessa there ("here", so they move with it), Benno away on an errand (q1, due the next
    /// day) and a goal with no deadline (q2). Its lines: Campaign 3, Location 8, the date 9, the event 13, the places 17
    /// to 19, Benno's HP 25, q1 35, q2 36.
    /// </summary>
    public const string Good = """
        # Game state

        - **Campaign**: Kettle Run (setup)
        - **Current session**: 6 (s6)

        ## Scene

        - **Location**: the barge, galley (s6.2)
        - **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)

        ### What is happening

        - Hessa is boiling eels. (s6.2)

        ## Places

        - Pim Kettering: here (s6.2)
        - Hessa Kettering: here, by the stove (s6.2)
        - Benno Kettering: the quay, selling eels (s6.1)

        ## Party status

        ### Benno Kettering

        - **HP**: 14 / 22 (temp 0) (s6.1)

        ## Combat tracker

        No fight in progress.

        ## Quests

        ### Active

        - q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay and bring back the coin; due the 4th of Eleint, 1492 DR, noon (about 12 PM) (s5.4)
        - q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering (s1.3)
        """;

    /// <summary>A new DMC folder with the records fixture, <see cref="Good"/> as its state, and Benno's PC sheet.</summary>
    public static string NewFolder()
    {
        string folder = RecordFixtures.NewFolder();
        string root = Root(folder);
        Put(folder, Good);
        File.WriteAllText(Path.Combine(root, "character-sheets", "pc-benno-kettering.md"), "# Benno Kettering\n\n## Abilities\n\n- **STR**: 12\n");
        return folder;
    }

    /// <summary>The campaign folder in a fixture's DMC folder.</summary>
    /// <param name="folder">The DMC folder.</param>
    public static string Root(string folder) => Path.Combine(folder, "adventures", RecordFixtures.Campaign);

    /// <summary>The state file's path.</summary>
    /// <param name="folder">The DMC folder.</param>
    public static string StatePath(string folder) => Path.Combine(Root(folder), "game-state.md");

    /// <summary>Writes the state.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="text">The state's text.</param>
    public static void Put(string folder, string text) => File.WriteAllText(StatePath(folder), text.Replace("\r\n", "\n") + "\n");
}
