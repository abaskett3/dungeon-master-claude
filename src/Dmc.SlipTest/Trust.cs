using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dmc.SlipTest;

/// <summary>
/// Whether Claude Code trusts a folder (#289 defect 3, spec 040): in a folder it does not trust, Claude Code ignores the
/// project's allow rules, so a run's permissions could differ from play's. Read from Claude Code's own record of trusted
/// folders, never written: accepting the trust dialog stays a step for the maintainer (FR-003).
/// </summary>
/// <remarks>
/// The rule, read from Claude Code 2.1.332's code: the global config (<c>~/.claude.json</c>, or <c>.claude.json</c> in
/// <c>CLAUDE_CONFIG_DIR</c> when it is set) holds <c>projects[&lt;path&gt;].hasTrustDialogAccepted</c>, the path written
/// with <c>/</c> on Windows. A folder is trusted when that is true for it or for a folder above it; inside a git
/// repository, no folder above the repository's root counts. Not verified on Windows: the PR's local check does.
/// </remarks>
internal static class Trust
{
    /// <summary>
    /// The global config Claude Code reads trust from: its legacy <c>.config.json</c> in the Claude Code folder when that
    /// is a file that is not empty, as Claude Code 2.1.332 prefers it; else <c>.claude.json</c> beside the Claude Code
    /// folder (<c>~/.claude</c> gives <c>~/.claude.json</c>), or inside it when <c>CLAUDE_CONFIG_DIR</c> names it.
    /// </summary>
    /// <param name="claudeHome">The Claude Code folder (<see cref="Folders.ClaudeHome"/>).</param>
    /// <param name="configDirSet">Whether <c>CLAUDE_CONFIG_DIR</c> is set, so the Claude Code folder is that folder.</param>
    public static string ConfigFile(string claudeHome, bool configDirSet)
    {
        var legacy = new FileInfo(Path.Combine(claudeHome, ".config.json"));
        if (legacy.Exists && legacy.Length > 0)
            return legacy.FullName;
        return configDirSet
            ? Path.Combine(claudeHome, ".claude.json")
            : Path.Combine(Path.GetDirectoryName(Folders.Full(claudeHome)) ?? claudeHome, ".claude.json");
    }

    /// <summary>The global config of this process's Claude Code folder.</summary>
    public static string ConfigFile() =>
        ConfigFile(Folders.ClaudeHome(), Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 });

    /// <summary>
    /// Whether Claude Code trusts a folder, by the rule in this class's remarks. A config that is missing or does not
    /// parse trusts nothing.
    /// </summary>
    /// <param name="config">The global config file.</param>
    /// <param name="folder">The folder.</param>
    public static bool IsTrusted(string config, string folder)
    {
        if (!File.Exists(config))
            return false;
        JsonObject? projects;
        try
        {
            projects = (JsonNode.Parse(File.ReadAllText(config)) as JsonObject)?["projects"] as JsonObject;
        }
        catch (JsonException)
        {
            return false;
        }
        if (projects is null)
            return false;
        string? dir = Folders.Full(folder);
        string? gitRoot = GitRoot(dir);
        while (dir is not null)
        {
            if (Accepted(projects, dir))
                return true;
            if (gitRoot is not null && dir.Equals(gitRoot, Folders.PathComparison))
                return false;
            dir = Path.GetDirectoryName(dir);
        }
        return false;
    }

    /// <summary>Refuses a copy folder Claude Code does not trust, in one line that names the fix (FR-003).</summary>
    /// <param name="config">The global config file.</param>
    /// <param name="copy">The copy folder.</param>
    /// <exception cref="SlipTestException">The folder is not trusted.</exception>
    public static void Guard(string config, string copy)
    {
        if (!IsTrusted(config, copy))
            throw new SlipTestException($"Claude Code does not trust the copy folder {copy}, so it would ignore the project's allow rules: open it once in Claude Code, accept the trust dialog, quit, and run this again (prepare makes the copy again), or trust a folder above it");
    }

    /// <summary>
    /// Whether the config's projects record trust for a folder: its key as Claude Code writes it (with <c>/</c> on
    /// Windows), or as given; on Windows the key's case is ignored, as paths there ignore case.
    /// </summary>
    /// <param name="projects">The config's <c>projects</c>.</param>
    /// <param name="dir">The folder's full path.</param>
    static bool Accepted(JsonObject projects, string dir)
    {
        string slashed = dir.Replace('\\', '/');
        foreach (var (key, value) in projects)
        {
            if (!key.Equals(slashed, Folders.PathComparison) && !key.Equals(dir, Folders.PathComparison))
                continue;
            if (value is JsonObject p && p["hasTrustDialogAccepted"]?.GetValueKind() == JsonValueKind.True)
                return true;
        }
        return false;
    }

    /// <summary>The nearest folder at or above a folder that holds <c>.git</c> (a folder or a file), or null.</summary>
    /// <param name="dir">The folder's full path.</param>
    static string? GitRoot(string dir)
    {
        for (string? d = dir; d is not null; d = Path.GetDirectoryName(d))
        {
            string git = Path.Combine(d, ".git");
            if (Directory.Exists(git) || File.Exists(git))
                return d;
        }
        return null;
    }
}
