using Dmc.PersonRecords;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// Two invented party members whose records hold <c>combat</c> (plan 405), for the campaign of
/// <see cref="Dmc.Tests.Sheets.SheetFixtures"/>: Ana Reed, a cleric and player character, and Bram, a fighter and
/// companion on the NPC template. Each text that is not combat holds a word starting <c>SPOILER</c>.
/// </summary>
internal static class CombatFixtures
{
    /// <summary>Ana's <c>combat</c>.</summary>
    public const string AnaCombat = """
        {
          "class": "Cleric 7, Light Domain", "ac": 17, "maxHp": 47, "initiative": "-1", "speed": "30 ft",
          "senses": "Darkvision 60 ft", "resistances": "Resists poison", "notes": ["AC 18 with Bram within 5 ft"],
          "saves": { "WIS": "+7", "CHA": "+4" },
          "stats": [["Spell save DC", 15], ["Spell attack", "+7"]],
          "attacks": [
            { "name": "Mace", "roll": "+5 to hit", "damage": "1d6+2 bludgeoning", "range": "5 ft" },
            { "name": "Sacred Flame", "roll": "DEX save 15", "damage": "2d8 radiant", "range": "60 ft", "note": "Ignores cover" },
            { "name": "Sun Flask", "roll": "DEX save 13", "damage": "2d6 fire", "range": "20 ft", "uses": "Sun Flask" }
          ],
          "abilities": [
            { "name": "Divine Spark", "when": "Action", "text": "30 ft: heal 1d8+4.", "uses": "Channel Divinity" },
            { "name": "Turn Undead", "when": "Action", "text": "30 ft: WIS save 15 or frightened.", "uses": "Channel Divinity" },
            { "name": "Warding Flare", "when": "Reaction", "text": "30 ft: disadvantage on the attack.", "uses": "Warding Flare" }
          ],
          "spells": [
            { "level": "Cantrips", "text": "Guidance, Light, Sacred Flame" },
            { "level": "1st", "text": "Bless, Healing Word" },
            { "level": "2nd", "text": "Aid, Spiritual Weapon" },
            { "level": "No slot", "text": "Sanctuary", "uses": "Sanctuary" },
            { "level": "Out of combat", "text": "Purify Food and Drink" }
          ],
          "items": ["Healer's kit"]
        }
        """;

    /// <summary>Bram's <c>combat</c>.</summary>
    public const string BramCombat = """
        {
          "class": "Fighter 7, Battle Master", "ac": 19, "maxHp": 68, "speed": "30 ft",
          "saves": { "STR": "+7" },
          "stats": [["Maneuver DC", "15"], ["Attacks", "2"], ["Critical hit", "19 or 20"]],
          "attacks": [
            { "name": "Longsword", "roll": "+7 to hit", "damage": "1d8+6 slashing", "range": "5 ft", "note": "Sap" }
          ],
          "abilities": [
            { "name": "Precision Attack", "when": "On a miss", "text": "+d8 to the attack roll.", "uses": "Superiority dice" },
            { "name": "Parry", "when": "Reaction", "text": "Reduce melee damage by d8+2.", "uses": "Superiority dice" },
            { "name": "Second Wind", "when": "Bonus action", "text": "Regain 1d10+7 HP.", "uses": "Second Wind" }
          ]
        }
        """;

    /// <summary>Ana's record around a <c>combat</c>.</summary>
    /// <param name="combat">The object's JSON; null for a record without one.</param>
    public static string Ana(string? combat = AnaCombat) => "{\n\"person\": \"Ana Reed\", \"pronouns\": \"she/her\", \"sheet\": \"pc-ana.md\", \"rows\": [], \"limits\": [],\n"
        + (combat is null ? "" : "\"combat\": " + combat + ",\n") + """
        "facts": [
          { "key": "Species and background", "value": "human, SPOILER-BACKGROUND", "source": "setup" },
          { "key": "Hit dice", "value": "7d8", "section": "Combat", "source": "setup" },
          { "key": "STR", "value": "14", "section": "Abilities", "source": "setup" },
          { "key": "DEX", "value": "8", "section": "Abilities", "source": "setup" },
          { "key": "CON", "value": "14", "section": "Abilities", "source": "setup" },
          { "key": "INT", "value": "10", "section": "Abilities", "source": "setup" },
          { "key": "WIS", "value": "18", "section": "Abilities", "source": "setup" },
          { "key": "CHA", "value": "12", "section": "Abilities", "source": "setup" },
          { "key": "Passive Perception", "value": "14", "section": "Abilities", "source": "setup" }
        ],
        "lists": [
          { "list": "Features and traits", "text": "AC from chain mail. SPOILER-FEATURE", "section": "Features and traits", "source": "setup" }
        ]
        }
        """;

    /// <summary>Bram's record around a <c>combat</c>.</summary>
    /// <param name="combat">The object's JSON; null for a record without one.</param>
    public static string Bram(string? combat = BramCombat) => "{\n\"person\": \"Bram\", \"pronouns\": \"he/him\", \"sheet\": \"npc-bram.md\", \"rows\": [], \"limits\": [],\n"
        + (combat is null ? "" : "\"combat\": " + combat + ",\n") + """
        "facts": [
          { "key": "Role in the story", "value": "SPOILER-ROLE", "source": "setup" },
          { "key": "STR", "value": "18", "section": "Stat block", "source": "setup" },
          { "key": "DEX", "value": "10", "section": "Stat block", "source": "setup" },
          { "key": "CON", "value": "14", "section": "Stat block", "source": "setup" },
          { "key": "INT", "value": "10", "section": "Stat block", "source": "setup" },
          { "key": "WIS", "value": "12", "section": "Stat block", "source": "setup" },
          { "key": "CHA", "value": "10", "section": "Stat block", "source": "setup" }
        ],
        "lists": [
          { "list": "Secrets", "text": "SPOILER-SECRET", "section": "Secrets", "source": "setup" }
        ]
        }
        """;

    /// <summary>Ana's and Bram's Party status blocks, and the rest of a game state.</summary>
    public const string GameState = """
        # Game state

        ## Scene

        - **In-world date and time**: 3 Harvestmoon, late afternoon

        ## Party status

        ### Ana Reed

        - **HP**: 31 / 47 (temp 5)
        - **Spell slots left**: 1st 3 / 4, 2nd 0 / 3
        - **Class resources**: Channel Divinity 1 / 2; Warding Flare 3 / 4 (long rest); Sanctuary spent; Sun Flask ready; Lay of the Land 2 / 2
        - **Conditions**: prone
        - **Concentrating on**: nothing
        - **Gold**: SPOILER-GOLD

        ### Bram

        - **HP**: 68 / 68
        - **Spell slots left**: none
        - **Class resources**: superiority dice (d8) 4 / 5; Second Wind 2 / 3
        - **Conditions**: none; rested

        ### Shared supplies

        - **Rations**: 6 days
        """;

    /// <summary>A record read from its JSON, which must parse.</summary>
    /// <param name="json">The record.</param>
    public static PersonRecord Read(string json)
    {
        Assert.IsNull(RecordFiles.Parse("", "record.json", json, out var record));
        return record!;
    }

    /// <summary>Puts both members and their game state into a campaign, in place of its sheets and records.</summary>
    /// <param name="campaign">The campaign folder.</param>
    public static void Write(string campaign)
    {
        foreach (string folder in new[] { "character-sheets", "records" })
            if (Directory.Exists(Path.Combine(campaign, folder)))
                Directory.Delete(Path.Combine(campaign, folder), recursive: true);
        Directory.CreateDirectory(Path.Combine(campaign, "records"));
        File.WriteAllText(Path.Combine(campaign, "records", "ana-reed.json"), Ana());
        File.WriteAllText(Path.Combine(campaign, "records", "bram.json"), Bram());
        File.WriteAllText(Path.Combine(campaign, "game-state.md"), GameState + "\n");
    }
}
