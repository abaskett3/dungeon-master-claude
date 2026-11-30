using System.Text.Json.Nodes;
using Dmc.Tests.Support;

namespace Dmc.Tests.Labels;

/// <summary>
/// The invented campaign the label check's tests run on (spec 039 tasks T005, T006), never play text: the PC Wren
/// Talloway; Tobin Reed, whom Wren calls "Tobin" (a row from the PC); Mossa Venn, whom Wren has not met; Pella Drum, who
/// gave her name in quoted speech in session 1 (where Mossa is only "a woman in grey", so no session log names her); Ash Brook, whose surname is an ordinary word; and Quill Harrow in the minor
/// table; Sedge Marrow, who calls Wren "girl" on her record but has not given his name. Each test gets its own copy in a temporary DMC folder.
/// </summary>
internal static class LabelFixtures
{
    /// <summary>The campaign's folder name.</summary>
    public const string Campaign = "salt-hollow";

    /// <summary>The records, by file name.</summary>
    static readonly Dictionary<string, string> Records = new()
    {
        ["wren-talloway.json"] = """{ "person": "Wren Talloway", "rows": [ { "kind": "name", "from": "anyone", "word": "Wren", "source": "setup" }, { "kind": "usage", "from": "Sedge Marrow", "word": "girl", "source": "s1.1" } ], "limits": [] }""",
        ["sedge-marrow.json"] = """{ "person": "Sedge Marrow", "rows": [], "limits": [] }""",
        ["tobin-reed.json"] = """{ "person": "Tobin Reed", "rows": [ { "kind": "usage", "from": "Wren Talloway", "word": "Tobin", "source": "s1.1" } ], "limits": [] }""",
        ["mossa-venn.json"] = """{ "person": "Mossa Venn", "rows": [ { "kind": "name", "from": "anyone", "word": "the Grey Widow", "source": "setup" }, { "kind": "usage", "from": "Tobin Reed", "word": "Auntie", "source": "s1.2" } ], "limits": [] }""",
        ["pella-drum.json"] = """{ "person": "Pella Drum", "rows": [], "limits": [] }""",
        ["ash-brook.json"] = """{ "person": "Ash Brook", "rows": [ { "kind": "name", "from": "anyone", "word": "Red", "source": "setup" } ], "limits": [] }""",
        ["minor-npcs.json"] = """{ "notes": [], "minor": [ { "name": "Quill Harrow", "role": "ferryman", "source": "s1.3" } ] }""",
    };

    /// <summary>A new temporary DMC folder holding the fixture; the test deletes it with <see cref="DmcFolders.Delete"/>.</summary>
    /// <param name="withRecords">False for a campaign before standard 10: no <c>records/</c>.</param>
    public static string NewFolder(bool withRecords = true)
    {
        string folder = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());
        string adventures = Path.Combine(folder, "adventures");
        string root = Path.Combine(adventures, Campaign);
        Directory.CreateDirectory(Path.Combine(root, "story", "sessions"));
        Directory.CreateDirectory(Path.Combine(root, "character-sheets"));
        File.WriteAllText(Path.Combine(adventures, ".active-campaign"), Campaign);
        File.WriteAllText(Path.Combine(root, "game-state.md"), "# Game state\n\n## Scene\n\n- **Present**: Wren, Tobin\n");
        File.WriteAllText(Path.Combine(root, "story", "canon.md"), "# Canon\n\n## People\n");
        File.WriteAllText(Path.Combine(root, "story", "dm-notes.md"), "# DM notes\n");
        File.WriteAllText(Path.Combine(root, "character-sheets", "pc-wren-talloway.md"), "# Wren Talloway\n\n- **Backstory**: raised by her uncle Dobbin on the salt flats.\n");
        File.WriteAllText(Path.Combine(root, "story", "sessions", "session-001.md"),
            "# Session 1\n\n- **Played on**: 2026-11-01\n\n### Scene 1: The quay\n\n- Present: Wren, Tobin, the cook.\n- The cook: \"I'm Pella Drum, and you're late.\"\n- A woman in grey watched from the tower.\n");
        if (withRecords)
        {
            Directory.CreateDirectory(Path.Combine(root, "records"));
            foreach (var (name, text) in Records)
                File.WriteAllText(Path.Combine(root, "records", name), text);
        }
        return folder;
    }

    /// <summary>The campaign folder of a fixture folder.</summary>
    /// <param name="folder">The DMC folder.</param>
    public static string Root(string folder) => Path.Combine(folder, "adventures", Campaign);

    /// <summary>The <c>PreToolUse</c> hook's JSON for an Edit of a file.</summary>
    /// <param name="folder">The DMC folder (the hook's <c>cwd</c>).</param>
    /// <param name="path">The file's full path.</param>
    /// <param name="oldText">The text replaced.</param>
    /// <param name="newText">The text it becomes.</param>
    /// <param name="log">The session's log; null for none.</param>
    public static string Edit(string folder, string path, string oldText, string newText, string? log = null) =>
        Input(folder, "Edit", new JsonObject { ["file_path"] = path, ["old_string"] = oldText, ["new_string"] = newText }, log);

    /// <summary>The <c>PreToolUse</c> hook's JSON for a Write of a file.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="path">The file's full path.</param>
    /// <param name="content">The new content.</param>
    public static string Write(string folder, string path, string content) =>
        Input(folder, "Write", new JsonObject { ["file_path"] = path, ["content"] = content }, null);

    /// <summary>The <c>PreToolUse</c> hook's JSON for a MultiEdit of a file.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="path">The file's full path.</param>
    /// <param name="edits">The pairs of old and new text.</param>
    public static string MultiEdit(string folder, string path, params (string Old, string New)[] edits) =>
        Input(folder, "MultiEdit", new JsonObject
        {
            ["file_path"] = path,
            ["edits"] = new JsonArray(edits.Select(e => (JsonNode)new JsonObject { ["old_string"] = e.Old, ["new_string"] = e.New }).ToArray()),
        }, null);

    /// <summary>A hook input.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="tool">The tool's name.</param>
    /// <param name="toolInput">The tool's input.</param>
    /// <param name="log">The session's log; null for none.</param>
    static string Input(string folder, string tool, JsonObject toolInput, string? log)
    {
        var input = new JsonObject { ["hook_event_name"] = "PreToolUse", ["tool_name"] = tool, ["tool_input"] = toolInput, ["cwd"] = folder };
        if (log is not null)
            input["transcript_path"] = log;
        return input.ToJsonString();
    }

    /// <summary>A Claude Code log of the player's typed messages and DMC's reply texts, in order.</summary>
    /// <param name="folder">Where to write it.</param>
    /// <param name="turns">Each turn: who (<c>user</c> or <c>assistant</c>) and the text.</param>
    public static string Log(string folder, params (string Who, string Text)[] turns)
    {
        string path = Path.Combine(folder, "session.jsonl");
        File.WriteAllLines(path, turns.Select(t => t.Who == "user"
            ? new JsonObject { ["type"] = "user", ["message"] = new JsonObject { ["role"] = "user", ["content"] = t.Text } }.ToJsonString()
            : new JsonObject
            {
                ["type"] = "assistant",
                ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = t.Text }) },
            }.ToJsonString()));
        return path;
    }
}
