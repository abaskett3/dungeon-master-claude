using System.Text.Json.Nodes;
using Dmc.Maps;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// A fight shaped like Highharvestide's barn fight (session 13, issue #381), for the fight map check (plan 383): a
/// Combat tracker in <c>game-state.md</c> and the <c>maps/live.json</c> that draws it. Three Large spear-carriers, Tam,
/// and the party (Shale, Kibil, Hala), with four magmins in the walls that the map does not show.
/// </summary>
public static class FightFixtures
{
    /// <summary>
    /// The tracker's rows as the template now asks for them: one row a creature, a Large one's size at the end of its
    /// Combatant cell, in the map's turn order. The magmins are unseen and not on the map.
    /// </summary>
    public static readonly string[] Rows =
    [
        "| 21 | Magmins ×4 | 14 | 9 each | unseen, inside the walls | — | yes |",
        "| 18 | Spear-carrier a (Large) | 15 | 30/45 | | A9 | yes |",
        "| 18 | Spear-carrier b (Large) | 15 | 45/45 | | A11 | yes |",
        "| 18 | Spear-carrier c (Large) | 15 | 45/45 | | C12 | yes |",
        "| 15 | Tam | 10 | 9/9 | | K11 (behind Hala) | yes |",
        "| 12 | Shale | 18 | 69/103 | | L10 | yes |",
        "| 11 | Kibil | 16 | 44/44 | flying | D6 hovering at the gable door | no |",
        "| 9 | Hala | 14 | 36/44 | | J11 | no |",
    ];

    /// <summary>
    /// The rows as Highharvestide's tracker really had them (file history of session 13): the spear-carriers and the
    /// snakes as groups, and the party in one row with three cells.
    /// </summary>
    public static readonly string[] RecordedRows =
    [
        "| 21 | Magmins ×4 (unseen) | 14 | 9 each | inside the walls | — | yes |",
        "| 18 | Spearmen ×3 (seen) | 15 | 45 each | Large (2×2) | A9-B10, A11-B12, C12-D13 | yes |",
        "| 15 | Tam | 10 | 9/9 | | K11 (behind Hala) | yes |",
        "| 14 | Burning snakes ×2 | 13 | 11 each | | G4, H4 | yes |",
        "| 12 | Shale (Kibil, Hala after him) | 18 | 69/103 | | L10 / D6 hovering at the gable door / J11 | no |",
    ];

    /// <summary>A <c>game-state.md</c> with a running fight: round 2, this current turn, and these table rows.</summary>
    /// <param name="current">The Current turn line's value, with its colon and what follows.</param>
    /// <param name="rows">The table's rows.</param>
    /// <param name="header">The table's header line.</param>
    public static string GameState(string current = "Kibil: movement 0 ft used, 30 ft left", string[]? rows = null,
        string header = "| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round |") =>
        string.Join("\n",
        [
            "# Game state", "", "## Scene", "", "- **Present**: the party, Tam", "",
            "## Combat tracker", "",
            "- **Round**: 2",
            $"- **Current turn**: {current}", "",
            header,
            "|" + string.Concat(Enumerable.Repeat("---|", header.Count(c => c == '|') - 1)),
            .. rows ?? Rows,
            "", "## Plan and standing orders", "", "- none", "",
        ]);

    /// <summary>The template's Combat tracker as a new campaign has it: no fight, the block's example inside a comment.</summary>
    public static readonly string NoFight = string.Join("\n",
    [
        "# Game state", "", "## Combat tracker", "", "<!--",
        "- **Round**: 1",
        "- **Current turn**: (name): movement 0 ft used",
        "",
        "| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |",
        "|---|---|---|---|---|---|---|---|",
        "-->", "", "No combat in progress.", "", "## Plan and standing orders", "", "- none", "",
    ]);

    /// <summary>
    /// The map's creatures, as DMC drew them: each name with the HP the player sees, the spear-carriers sharing one name.
    /// Each change replaces one key of one token, or removes it when the value is null.
    /// </summary>
    /// <param name="changes">The token's id, the key, and its new value.</param>
    public static List<object?> BarnTokens(params (string Id, string Key, object? Value)[] changes)
    {
        var tokens = new List<PyDict>
        {
            Obj(("id", "S"), ("name", "Shale 69/103"), ("kind", "pc"), ("at", "L10")),
            Obj(("id", "K"), ("name", "Kibil 44/44"), ("kind", "party"), ("at", "D6")),
            Obj(("id", "H"), ("name", "Hala 36/44"), ("kind", "party"), ("at", "J11")),
            Obj(("id", "T"), ("name", "Tam"), ("kind", "neutral"), ("at", "K11")),
            Obj(("id", "a"), ("name", "Spear-carrier"), ("kind", "enemy"), ("at", "A9"), ("size", 2)),
            Obj(("id", "b"), ("name", "Spear-carrier"), ("kind", "enemy"), ("at", "A11"), ("size", 2)),
            Obj(("id", "c"), ("name", "Spear-carrier"), ("kind", "enemy"), ("at", "C12"), ("size", 2)),
        };
        foreach (var (id, key, value) in changes)
        {
            var token = tokens.Single(t => (string?)t["id"] == id);
            if (value is null)
                token.Remove(key);
            else
                token[key] = value is int n ? (long)n : value;
        }
        return tokens.Cast<object?>().ToList();
    }

    /// <summary>The barn's map: 16 by 16 floor squares, the creatures, the turn order and Kibil's turn. Each change replaces a key.</summary>
    /// <param name="changes">Keys to replace; a null value is written as JSON null.</param>
    public static PyDict BarnMap(params (string Key, object? Value)[] changes)
    {
        var map = Obj(
            ("title", "The gable barn"),
            ("grid", Arr(Enumerable.Repeat(new string('.', 16), 16).ToArray())),
            ("tokens", BarnTokens()),
            ("initiative", Arr("a", "b", "c", "T", "S", "K", "H")),
            ("current", "K"));
        foreach (var (key, value) in changes)
            map[key] = value is string[] list ? Arr(list) : value is int n ? (long)n : value;
        return map;
    }

    /// <summary>A tracker edit's new text, as DMC writes one each combat reply: the Round line and a row.</summary>
    public const string TrackerEdit = "- **Round**: 2\n- **Current turn**: Kibil\n\n| 11 | Kibil | 16 | 44/44 | flying | D6 | no |";

    /// <summary>
    /// A session log: each string is a message the player typed, and each (path, text) an assistant's Edit of that file
    /// with that new text, followed by its tool result (a user record that is not a player message).
    /// </summary>
    /// <param name="folder">Where to write it.</param>
    /// <param name="entries">The messages and edits, in order.</param>
    /// <returns>The log's path.</returns>
    public static string Log(string folder, params object[] entries)
    {
        var lines = new List<string>();
        int id = 0;
        foreach (object entry in entries)
        {
            if (entry is string message)
            {
                lines.Add(new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = message } }.ToJsonString());
                continue;
            }
            var (path, text) = ((string, string))entry;
            string use = $"toolu_{++id}";
            var input = new JsonObject { ["file_path"] = path, ["old_string"] = "x", ["new_string"] = text };
            var call = new JsonObject { ["type"] = "tool_use", ["id"] = use, ["name"] = "Edit", ["input"] = input };
            lines.Add(new JsonObject { ["type"] = "assistant", ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = new JsonArray(call) } }.ToJsonString());
            var result = new JsonObject { ["type"] = "tool_result", ["tool_use_id"] = use, ["content"] = "The file has been updated." };
            lines.Add(new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(result) } }.ToJsonString());
        }
        string log = Path.Combine(folder, "session.jsonl");
        File.WriteAllLines(log, lines);
        return log;
    }

    /// <summary>Writes a campaign's <c>game-state.md</c> and its <c>maps/live.json</c>.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="gameState">The text of <c>game-state.md</c>.</param>
    /// <param name="map">The map, or a string for the file's text.</param>
    /// <returns>The path of <c>maps/live.json</c>.</returns>
    public static string Write(string campaignFolder, string gameState, object map)
    {
        File.WriteAllText(Path.Combine(campaignFolder, "game-state.md"), gameState);
        string maps = Path.Combine(campaignFolder, "maps");
        Directory.CreateDirectory(maps);
        WriteFile(maps, "live.json", map);
        return Path.Combine(maps, "live.json");
    }
}
