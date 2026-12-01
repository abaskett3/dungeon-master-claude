using Dmc.Tests.PersonRecords;

namespace Dmc.Tests.States;

/// <summary>
/// The game state the spec 050 tests run on (tasks T006, T008, T012, T015): the records tests' invented campaign
/// (<see cref="RecordFixtures"/>) with a <c>game-state.json</c> in place of its <c>game-state.md</c>, and Benno Kettering as
/// its player character. Never play text.
/// </summary>
internal static class StateFixtures
{
    /// <summary>A state that passes every rule: the scene on the barge on the 3rd of Eleint, 1492 DR, Pim and Hessa there (\"here\", so they move with it), Benno away on an errand (q1, due the next day) and a goal with no deadline (q2).</summary>
    public const string Good = """
        {
          "facts": [
            { "key": "Campaign", "source": "setup", "value": "Kettle Run" },
            { "key": "Current session", "source": "s6", "value": "6" },
            { "key": "Location", "source": "s6.2", "value": "the barge, galley", "section": "Scene" },
            { "key": "In-world date and time", "source": "s6.2", "value": "the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", "section": "Scene" },
            { "key": "HP", "person": "Benno Kettering", "source": "s6.1", "value": "14 / 22 (temp 0)", "section": "Party status" }
          ],
          "lists": [
            { "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }
          ],
          "places": [
            { "person": "Pim Kettering", "source": "s6.2", "place": "here" },
            { "person": "Hessa Kettering", "source": "s6.2", "place": "here, by the stove" },
            { "person": "Benno Kettering", "source": "s6.1", "place": "the quay, selling eels" }
          ],
          "quests": [
            { "id": "q1", "source": "s5.4", "by": "Hessa Kettering", "to": "Benno Kettering", "text": "Sell the eels at the quay and bring back the coin",
              "due": "the 4th of Eleint, 1492 DR, noon (about 12 PM)", "state": "open" },
            { "id": "q2", "source": "s1.3", "by": "Benno Kettering", "to": "Benno Kettering", "text": "Find the lost bell", "with": ["Pim Kettering"], "state": "open" }
          ],
          "combat": null
        }
        """;

    /// <summary>A new DMC folder with the records fixture, <see cref="Good"/> as its state, no <c>game-state.md</c>, and Benno's PC sheet.</summary>
    public static string NewFolder()
    {
        string folder = RecordFixtures.NewFolder();
        string root = Root(folder);
        File.Delete(Path.Combine(root, "game-state.md"));
        Put(folder, Good);
        File.WriteAllText(Path.Combine(root, "character-sheets", "pc-benno-kettering.md"), "# Benno Kettering\n\n## Abilities\n\n- **STR**: 12\n");
        return folder;
    }

    /// <summary>The campaign folder in a fixture's DMC folder.</summary>
    /// <param name="folder">The DMC folder.</param>
    public static string Root(string folder) => Path.Combine(folder, "adventures", RecordFixtures.Campaign);

    /// <summary>The state file's path.</summary>
    /// <param name="folder">The DMC folder.</param>
    public static string StatePath(string folder) => Path.Combine(Root(folder), "game-state.json");

    /// <summary>Writes the state.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="json">The state's text.</param>
    public static void Put(string folder, string json) => File.WriteAllText(StatePath(folder), json.Replace("\r\n", "\n") + "\n");
}
