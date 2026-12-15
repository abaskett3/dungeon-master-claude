using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dmc.Campaign;
using Dmc.Commands;
using Dmc.Digest;
using Dmc.Kit;
using Dmc.Size;
using Dmc.Tests.Distribution;
using Dmc.Tests.Support;

namespace Dmc.Tests.Toolkit;

/// <summary>
/// The toolkit as a whole: <c>kit/</c>, the source of everything <c>dmc</c> writes into a DMC folder (the rules, the settings,
/// the player skills, the templates), the developer files that stay in the repository, and the files the prompts point at.
/// These are the checks of the deleted <c>tests/test_toolkit.py</c>, rewritten for <c>dmc</c> and then moved from the
/// repository's own <c>CLAUDE.md</c>, <c>.claude/</c> and <c>templates/</c> to <c>kit/</c>: every command the prompts tell DMC
/// to run is a real subcommand and needs no permission prompt, the hooks work with and without <c>dmc</c>, the generated files
/// cannot land in the player's folders, and nothing still points at the old scripts and launchers.
/// </summary>
[TestClass]
public sealed partial class ToolkitTests
{
    /// <summary>The play settings in the kit, which a DMC folder gets as <c>.claude/settings.json</c>.</summary>
    const string KitSettings = "kit/settings.json";

    /// <summary>The developer's own settings in the repository.</summary>
    const string DevSettings = ".claude/settings.json";

    /// <summary>A file of the repository (path relative to the root) as text, with LF line endings.</summary>
    static string Read(string path) => File.ReadAllText(Path.Combine(TestEnv.Root, path)).Replace("\r\n", "\n");

    /// <summary>A settings file of the repository, parsed.</summary>
    static JsonNode Settings(string path) => JsonNode.Parse(Read(path))!;

    /// <summary>The names of the player skills: the folders under <c>kit/skills</c>, in ordinal order.</summary>
    static string[] SkillNames() =>
        Directory.GetDirectories(Path.Combine(TestEnv.Root, "kit", "skills")).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal).ToArray();

    /// <summary>The folder names under <c>.claude/skills</c>, in ordinal order: the developer skills.</summary>
    static string[] DeveloperSkillNames() =>
        Directory.GetDirectories(Path.Combine(TestEnv.Root, ".claude", "skills")).Select(d => Path.GetFileName(d)!)
            .Order(StringComparer.Ordinal).ToArray();

    /// <summary>Every Markdown file under a folder of the repository, relative to the root, with forward slashes, in ordinal order.</summary>
    static string[] MarkdownUnder(string folder) =>
        Directory.EnumerateFiles(Path.Combine(TestEnv.Root, folder), "*.md", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(TestEnv.Root, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

    /// <summary>The prompts a DMC folder gets, as files of <c>kit/</c>: the rules, the skills, the templates and the migrations. DMC reads these in play.</summary>
    static string[] KitPrompts() => ["kit/dm-rules.md", .. MarkdownUnder("kit/skills"), .. MarkdownUnder("kit/templates"), .. MarkdownUnder("kit/migrations")];

    /// <summary>The prompts that stay in the repository: the developer <c>CLAUDE.md</c>, the README and the developer skills.</summary>
    static string[] DeveloperPrompts() =>
        ["CLAUDE.md", "README.md", .. MarkdownUnder(".claude/skills")];

    /// <summary>Every prompt, of the kit and of the repository.</summary>
    static string[] PromptFiles() => [.. KitPrompts(), .. DeveloperPrompts()];

    /// <summary>
    /// The <c>Tool(pattern)</c> rules of one permission list (<c>allow</c> or <c>deny</c>) of a settings file, each with
    /// its pattern as a regex. One parser serves both lists so that they cannot disagree about what a pattern matches.
    /// </summary>
    static (string Tool, string Pattern, Regex Matches)[] Rules(string file, string list) =>
        (Settings(file)["permissions"]?[list]?.AsArray() ?? []).Select(r => Rule().Match((string)r!)).Where(m => m.Success)
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value, PatternRegex(m.Groups[1].Value, m.Groups[2].Value)))
            .ToArray();

    /// <summary>
    /// A rule's pattern as a regex over one command, as Claude Code documents the matching: <c>*</c> stands for any
    /// text wherever it is; a trailing <c> *</c> also matches the bare command, but only when it is the pattern's only
    /// wildcard (<c>find * -delete *</c> does not match <c>find x -delete</c>); PowerShell matching ignores case.
    /// </summary>
    static Regex PatternRegex(string tool, string pattern)
    {
        string regex = pattern.EndsWith(" *", StringComparison.Ordinal) && pattern.Count(c => c == '*') == 1
            ? Regex.Escape(pattern[..^2]) + "( .*)?"
            : Regex.Escape(pattern).Replace(@"\*", ".*");
        return new Regex("^" + regex + "$", RegexOptions.Singleline | (tool == "PowerShell" ? RegexOptions.IgnoreCase : RegexOptions.None));
    }

    /// <summary>The rules of the allow list in the kit's settings, which a player's session has.</summary>
    static readonly (string Tool, string Pattern, Regex Matches)[] AllowRules = Rules(KitSettings, "allow");

    /// <summary>The rules of the allow list in the developer's settings.</summary>
    static readonly (string Tool, string Pattern, Regex Matches)[] DevAllowRules = Rules(DevSettings, "allow");

    /// <summary>The rules of the deny list in the kit's settings.</summary>
    static readonly (string Tool, string Pattern, Regex Matches)[] DenyRules = Rules(KitSettings, "deny");

    /// <summary>A permission rule such as <c>Bash(dmc roll *)</c>: group 1 is the tool, group 2 the pattern.</summary>
    [GeneratedRegex(@"^(\w+)\((.*)\)$")]
    private static partial Regex Rule();

    /// <summary>Whether an allow rule of a list takes the whole command.</summary>
    static bool Allowed(IEnumerable<(string Tool, string Pattern, Regex Matches)> rules, string tool, string command) =>
        rules.Any(r => r.Tool == tool && r.Matches.IsMatch(command));

    /// <summary>Whether a deny rule of the kit's settings takes the whole command (one subcommand: Claude Code splits chains itself).</summary>
    static bool Denied(string tool, string command) => DenyRules.Any(r => r.Tool == tool && r.Matches.IsMatch(command));

    /// <summary>
    /// A command the prompts tell DMC to run: <c>dmc</c> and a word, at the start of a line (a code block) or right after a
    /// backtick (a code span), up to the end of the code span or line. A bare "dmc" in a sentence is not one.
    /// </summary>
    [GeneratedRegex(@"(?:(?<=`)|^)dmc [a-z][^`\n]*", RegexOptions.Multiline)]
    private static partial Regex DmcCommand();

    /// <summary>A subcommand, as in <c>`dmc map`</c> or a line <c>dmc pdf info &lt;pdf&gt;</c>, and the word after it, if that is a plain word.</summary>
    [GeneratedRegex(@"(?:(?<=`)|^)dmc ([a-z][a-z-]*)(?: ([a-z][a-z-]*))?", RegexOptions.Multiline)]
    private static partial Regex Subcommand();

    /// <summary>The subcommands of the commands that have their own, taken from the parsers.</summary>
    static readonly Dictionary<string, string[]> Choices = new()
    {
        ["campaign"] = CampaignArguments.Commands,
        ["digest"] = DigestArguments.Commands,
        ["pdf"] = PdfCommand.Commands,
    };

    /// <summary>
    /// The commands a player runs in a terminal, never DMC in play: the prompts may name them for the player, the kit's settings
    /// deny them to DMC, and the program refuses them inside a Claude Code session.
    /// </summary>
    static readonly string[] PlayerCommands = ["install", "update", "refresh"];

    /// <summary>
    /// <c>dmc --help</c> lists every command of <see cref="CommandTable.All"/> on a line of its own with its summary, and no
    /// summary is empty (issue #364, which replaced one such test per command).
    /// </summary>
    [TestMethod]
    public void EveryCommandIsListedInTheGeneralHelpWithItsSummary()
    {
        var result = DmcRunner.InProcess(["--help"]);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        foreach (var command in CommandTable.All)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(command.Summary), $"{command.Name} has no summary");
            CollectionAssert.Contains(result.StdoutLines.ToArray(), $"  {command.Name,-14}{command.Summary}", $"dmc --help does not list {command.Name}");
        }
    }

    // ---------- the settings ----------

    [TestMethod]
    public void EveryDmcCommandInThePromptsIsARealSubcommandAndTheOnesDmcRunsNeedNoPermissionPrompt()
    {
        var known = CommandTable.All.Select(c => c.Name).ToHashSet();
        var used = new HashSet<string>();
        foreach (string file in PromptFiles())
        {
            string text = Read(file);
            foreach (Match m in Subcommand().Matches(text))
            {
                Assert.Contains(m.Groups[1].Value, known, $"{file} names `dmc {m.Groups[1].Value}`, which is not a dmc subcommand");
                used.Add(m.Groups[1].Value);
                if (Choices.TryGetValue(m.Groups[1].Value, out var choices) && m.Groups[2].Success)
                    Assert.Contains(m.Groups[2].Value, choices, $"{file} names `dmc {m.Groups[1].Value} {m.Groups[2].Value}`, which is not one of: {string.Join(", ", choices)}");
            }
        }
        CollectionAssert.IsSubsetOf(new[] { "roll", "map", "pdf", "digest", "folder", "lookup", "recall" }, used.ToArray(), "the prompts name every subcommand DMC runs");

        // What DMC is told to run in play needs no permission prompt in either shell, and is not one a player-only deny rule takes.
        foreach (string file in KitPrompts())
        {
            foreach (string command in DmcCommand().Matches(Read(file)).Select(m => m.Value.TrimEnd()))
            {
                string name = command.Split(' ')[1];
                if (PlayerCommands.Contains(name))
                {
                    Assert.IsTrue(Denied("Bash", command) && Denied("PowerShell", command), $"{file}: `{command}` is for the player, so DMC must be denied it");
                    continue;
                }
                // The same words run in either shell, so both must be allowed.
                Assert.IsTrue(Allowed(AllowRules, "Bash", command), $"{file}: `{command}` is not allowed for Bash in kit/settings.json");
                Assert.IsTrue(Allowed(AllowRules, "PowerShell", command), $"{file}: `{command}` is not allowed for PowerShell in kit/settings.json");
                Assert.IsFalse(Denied("Bash", command) || Denied("PowerShell", command), $"{file}: `{command}` is denied in kit/settings.json");
            }
        }
        // The developer skills run dmc from the developer's own session.
        foreach (string file in MarkdownUnder(".claude/skills"))
        {
            foreach (string command in DmcCommand().Matches(Read(file)).Select(m => m.Value.TrimEnd()).Where(c => !PlayerCommands.Contains(c.Split(' ')[1])))
            {
                Assert.IsTrue(Allowed(DevAllowRules, "Bash", command), $"{file}: `{command}` is not allowed for Bash in .claude/settings.json");
                Assert.IsTrue(Allowed(DevAllowRules, "PowerShell", command), $"{file}: `{command}` is not allowed for PowerShell in .claude/settings.json");
            }
        }

        // The rules for dmc itself, in both shells, and the way to get a missing dmc back: the player reinstalls it.
        foreach (string command in new[] { "dmc roll 1d20", "dmc map x.json --png", "dmc pdf info a.pdf", "dmc --version" })
        {
            Assert.IsTrue(Allowed(AllowRules, "Bash", command), command);
            Assert.IsTrue(Allowed(AllowRules, "PowerShell", command), command);
        }
        // Spec 055: the rules point to the session-start note, which holds the install line, instead of repeating it.
        StringAssert.Contains(Read("kit/dm-rules.md"), "the session-start note gives the install line");
        string settings = Read("kit/settings.json");
        StringAssert.Contains(settings, "irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1 | iex");
        StringAssert.Contains(settings, "curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh");
    }

    [TestMethod]
    public void TheAllowListsNameOnlyDmcAndTheCampaignFolders()
    {
        foreach (var (tool, pattern, _) in AllowRules.Concat(DevAllowRules).Where(r => r.Tool is "Bash" or "PowerShell"))
            Assert.IsTrue(pattern.StartsWith("dmc ", StringComparison.Ordinal) || pattern == "dmc", $"{tool}({pattern}) is not dmc");
        CollectionAssert.AreEquivalent(new[] { "Edit(adventures/**)", "Edit(feedback/**)", "Edit(modules/**)", "Edit(rules/**)", "Bash(dmc *)", "PowerShell(dmc *)" },
            Settings(KitSettings)["permissions"]!["allow"]!.AsArray().Select(r => (string)r!).ToArray());
    }

    /// <summary>The kit's settings allow editing <c>feedback/</c>, so <c>dmc-record-feedback</c> raises no permission prompt in play.</summary>
    [TestMethod]
    public void RecordingFeedbackInPlayRaisesNoPermissionPrompt()
    {
        string[] allowed = Settings(KitSettings)["permissions"]!["allow"]!.AsArray().Select(r => (string)r!).ToArray();
        CollectionAssert.Contains(allowed, "Edit(feedback/**)", "kit/settings.json must allow editing feedback/, where dmc-record-feedback writes");
    }

    /// <summary>
    /// The campaign folders are allowed relative to the current folder, never with a leading <c>/</c>: in project settings that
    /// would mean the settings file's folder only by a rule of Claude Code that the generated-file denies rely on instead
    /// (research R6), and the allow rules are the ones that must keep working from a subfolder.
    /// </summary>
    [TestMethod]
    public void CampaignAllowRulesDoNotStartWithASlash()
    {
        foreach (var (tool, pattern, _) in AllowRules.Where(r => r.Tool is "Edit" or "Write" or "Read"))
            Assert.IsFalse(pattern.StartsWith('/'), $"{tool}({pattern}) starts with /");
    }

    /// <summary>
    /// A player's session may not edit or write the generated files, and may not run <c>dmc update</c>, <c>install</c> or
    /// <c>refresh</c> (FR-005, FR-016): <c>Edit</c> deny rules anchored at the project folder with <c>/</c>, and the three commands
    /// in both shells. Claude Code applies an <c>Edit</c> rule to every tool that edits files, <c>Write</c> included, and never
    /// matches a <c>Write(...)</c> rule (it warns that such a rule has no effect), so the kit holds none.
    /// </summary>
    [TestMethod]
    public void TheKitSettingsProtectTheGeneratedFiles()
    {
        string[] denied = Settings(KitSettings)["permissions"]!["deny"]!.AsArray().Select(r => (string)r!).ToArray();
        foreach (string path in new[] { "/CLAUDE.md", "/.claude/**", "/templates/**", "/migrations/**", "/.dmc/**" })
            CollectionAssert.Contains(denied, $"Edit({path})");
        var allowed = Settings(KitSettings)["permissions"]!["allow"]!.AsArray().Select(r => (string)r!);
        Assert.IsFalse(denied.Concat(allowed).Any(r => r.StartsWith("Write(", StringComparison.Ordinal)), "Claude Code never matches a Write(...) rule; Edit(...) covers Write");
        foreach (string tool in new[] { "Bash", "PowerShell" })
        {
            foreach (string command in new[] { "update", "install", "refresh" })
            {
                CollectionAssert.Contains(denied, $"{tool}(dmc {command}*)");
                Assert.IsTrue(Denied(tool, $"dmc {command}"), $"{tool}: dmc {command}");
                Assert.IsTrue(Denied(tool, $"dmc {command} --all"), $"{tool}: dmc {command} --all");
            }
        }
        Assert.IsNull(Settings(KitSettings)["enabledPlugins"], "the maintainer's own plugin setting is meaningless to players");
    }

    /// <summary>
    /// DMC's edits can neither set nor clear a campaign's closed mark (spec 010 FR-010, research R2): an <c>Edit</c> deny rule
    /// for <c>adventures/*/.closed</c>, which beats the <c>Edit(adventures/**)</c> allow. Deleting it is already denied with
    /// every shell delete.
    /// </summary>
    [TestMethod]
    public void TheKitSettingsProtectTheClosedMark()
    {
        string[] denied = Settings(KitSettings)["permissions"]!["deny"]!.AsArray().Select(r => (string)r!).ToArray();
        CollectionAssert.Contains(denied, "Edit(/adventures/*/.closed)");
    }

    [TestMethod]
    public void HooksAreCommands()
    {
        foreach (string name in new[] { KitSettings, DevSettings })
        {
            foreach (var (eventName, groups) in Settings(name)["hooks"]?.AsObject() ?? [])
            {
                foreach (var hook in groups!.AsArray().SelectMany(g => g!["hooks"]!.AsArray()))
                {
                    Assert.AreEqual("command", (string?)hook!["type"], $"{name} {eventName}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace((string?)hook["command"]), $"{name} {eventName}");
                }
            }
        }
        Assert.IsNull(Settings(DevSettings)["hooks"], "development needs no hook: the play hooks are in kit/settings.json");
    }

    /// <summary>
    /// Run a hook's command the way Claude Code does, with bash, in a fresh DMC-like folder, with <c>dmc</c> found by name on the
    /// <c>PATH</c>. The <c>PATH</c> never holds a real <c>dmc</c> but the one the test asks for: the published program
    /// (<see cref="DmcRunner.Binary"/>, so <c>DMC_BIN</c> is honoured), a file that is not a program, or none.
    /// </summary>
    static ProcessResult RunHook(string command, BinDmc dmc, Func<string, string>? stdin = null, Action<string>? seed = null)
    {
        string project = Path.Combine(Path.GetTempPath(), "dmc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(project);
        try
        {
            string bin = Path.Combine(project, "bin");
            string? first = null;
            if (dmc == BinDmc.Published)
                first = Path.GetDirectoryName(DmcRunner.Binary())!;
            if (dmc == BinDmc.Junk)
            {
                Directory.CreateDirectory(bin);
                string exe = Path.Combine(bin, Bootstrap.ExeName);
                File.WriteAllText(exe, "not a program\n");
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                first = bin;
            }
            string[] others = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(p => !HoldsDmc(p)).ToArray();
            string path = string.Join(Path.PathSeparator, first is null ? others : others.Prepend(first));
            seed?.Invoke(project);
            return TestEnv.Run(Bootstrap.Shell("bash"), ["-c", command], stdin?.Invoke(project), cwd: project,
                environment: new Dictionary<string, string?> { ["CLAUDE_PROJECT_DIR"] = project, ["PATH"] = path });
        }
        finally
        {
            Directory.Delete(project, recursive: true);
        }
    }

    /// <summary>Whether a <c>PATH</c> folder holds a program called <c>dmc</c>, which a hook test must not find by accident (a developer may have installed one).</summary>
    static bool HoldsDmc(string folder)
    {
        try
        {
            return File.Exists(Path.Combine(folder.Trim('"'), "dmc")) || File.Exists(Path.Combine(folder.Trim('"'), "dmc.exe"));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>What <c>dmc</c> is on the <c>PATH</c> in a test of a hook.</summary>
    enum BinDmc
    {
        /// <summary>There is none.</summary>
        Missing,

        /// <summary>A file that is not a program.</summary>
        Junk,

        /// <summary>The published binary under test, which runs.</summary>
        Published,
    }

    [TestMethod]
    public void WithoutAWorkingDmcASessionIsToldOnceToReinstall()
    {
        string[] commands = Settings(KitSettings)["hooks"]!["SessionStart"]!.AsArray()
            .Where(g => g!["matcher"] is null).SelectMany(g => g!["hooks"]!.AsArray()).Select(h => (string)h!["command"]!)
            .Where(c => c.Contains("--version", StringComparison.Ordinal)).ToArray();
        Assert.HasCount(1, commands, "one SessionStart hook, for every kind of start, checks that dmc runs");

        foreach (var dmc in new[] { BinDmc.Missing, BinDmc.Junk })
        {
            var told = RunHook(commands[0], dmc);
            Assert.AreEqual(0, told.ExitCode, told.ToString());
            Assert.HasCount(1, told.StdoutLines, $"{dmc}: {told}");
            StringAssert.Contains(told.Stdout, "dmc is not found or will not start, so DMC cannot play until it does: reinstall it in a terminal with the install line (Windows PowerShell: irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1 | iex; Linux: curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh)");
            Assert.AreEqual("", told.Stderr, dmc.ToString());
        }
        var working = RunHook(commands[0], BinDmc.Published);
        Assert.AreEqual(0, working.ExitCode, working.ToString());
        Assert.AreEqual("", working.Stdout + working.Stderr, "silent when dmc runs");
    }

    [TestMethod]
    public void TheCompactMessageNamesTheResumeSkill()
    {
        string[] commands = Settings(KitSettings)["hooks"]!["SessionStart"]!.AsArray()
            .Where(g => (string?)g!["matcher"] == "compact").SelectMany(g => g!["hooks"]!.AsArray()).Select(h => (string)h!["command"]!).ToArray();
        Assert.HasCount(1, commands);
        StringAssert.Contains(commands[0], "dmc-resume-campaign");
        Assert.Contains("dmc-resume-campaign", SkillNames());
    }

    /// <summary>
    /// The play settings run <c>dmc context-check</c> as their one UserPromptSubmit hook, which prints nothing and exits 0
    /// without <c>dmc</c>, and prints the break line from a log 150k past its baseline with it.
    /// </summary>
    [TestMethod]
    public void PlayRunsTheBreakReminderBeforeEachMessageAndItNeverGetsInTheWay()
    {
        string[] commands = (Settings(KitSettings)["hooks"]?["UserPromptSubmit"]?.AsArray() ?? [])
            .SelectMany(g => g!["hooks"]!.AsArray()).Select(h => (string)h!["command"]!).ToArray();
        Assert.HasCount(1, commands, string.Join("\n", commands));
        string hook = commands[0];
        StringAssert.StartsWith(hook, "dmc context-check");
        // Exit code 2 from a UserPromptSubmit hook blocks the prompt; a shell that cannot find dmc exits 127.
        Assert.IsTrue(hook.TrimEnd().EndsWith("|| true", StringComparison.Ordinal), hook);

        // Without dmc: no output at all, and exit 0.
        var missing = RunHook(hook, BinDmc.Missing, _ => "{}");
        Assert.AreEqual(0, missing.ExitCode, missing.ToString());
        Assert.AreEqual("", missing.Stdout + missing.Stderr, "a missing dmc must not show in every prompt");

        // With the published dmc: the reminder, from a log 150k past its 31k baseline (plan 380).
        var due = RunHook(hook, BinDmc.Published, project => new JsonObject { ["transcript_path"] = Path.Combine(project, "session.jsonl") }.ToJsonString(),
            project => File.WriteAllText(Path.Combine(project, "session.jsonl"), ContextCheck.ContextCheckContract.Assistant(31000).ToJsonString() + "\n"
                + ContextCheck.ContextCheckContract.User("go on").ToJsonString() + "\n"
                + ContextCheck.ContextCheckContract.Assistant(181400).ToJsonString() + "\n"));
        Assert.AreEqual(0, due.ExitCode, due.ToString());
        StringAssert.StartsWith(due.Stdout, "Context 181k is large, break due since 181k", due.ToString());
    }

    /// <summary>The Stop hook's command in the kit's settings; fails unless there is exactly one.</summary>
    static string StopHook()
    {
        string[] commands = (Settings(KitSettings)["hooks"]?["Stop"]?.AsArray() ?? [])
            .SelectMany(g => g!["hooks"]!.AsArray()).Select(h => (string)h!["command"]!).ToArray();
        Assert.HasCount(1, commands, "kit/settings.json needs one Stop hook: " + string.Join("\n", commands));
        return commands[0];
    }

    /// <summary>
    /// Seeds a folder for a Stop-hook test: an active campaign <c>test</c> whose <c>maps/live.json</c> holds
    /// <paramref name="title"/>, drawn once with the published <c>dmc</c> when <paramref name="drawn"/> is true, as
    /// <c>dmc map</c> does when DMC first shows a map. The folder is a DMC folder, as the hook's project folder is.
    /// </summary>
    static Action<string> Campaign(string title, bool drawn = true) => project =>
    {
        DmcFolders.MakeDmcFolder(project);
        string maps = Path.Combine(project, "adventures", "test", "maps");
        Directory.CreateDirectory(maps);
        File.WriteAllText(Path.Combine(project, "adventures", ".active-campaign"), "test\n");
        File.WriteAllText(Path.Combine(maps, "live.json"), PlaceJson(title));
        if (drawn)
        {
            var map = TestEnv.Run(DmcRunner.Binary(), ["map", Path.Combine(maps, "live.json")]);
            Assert.AreEqual(0, map.ExitCode, map.ToString());
        }
    };

    /// <summary>A small valid map file with this title; with <paramref name="refused"/>, one that <c>dmc map</c> refuses (rows of different lengths).</summary>
    static string PlaceJson(string title, bool refused = false) =>
        new JsonObject { ["title"] = title, ["grid"] = new JsonArray("#####", refused ? "#..#" : "#...#", "#####") }.ToJsonString();

    /// <summary>Edits <c>maps/live.json</c> after the drawing: the picture is dated ten seconds back, then the file gets new text.</summary>
    static Action<string> Edited(string title, bool refused = false) => project =>
    {
        Campaign("first")(project);
        string live = Path.Combine(project, "adventures", "test", "maps", "live.json");
        File.SetLastWriteTimeUtc(Path.Combine(Path.GetDirectoryName(live)!, "live-data.js"), DateTime.UtcNow.AddSeconds(-10));
        File.WriteAllText(live, PlaceJson(title, refused));
    };

    /// <summary>Hook input as Claude Code sends it to a Stop hook.</summary>
    static string StopInput(bool active) => new JsonObject { ["hook_event_name"] = "Stop", ["stop_hook_active"] = active }.ToJsonString();

    [TestMethod]
    public void PlayRedrawsTheMapAfterEachReplyAndOnlyRefusalsAreHeard()
    {
        string hook = StopHook();
        StringAssert.Contains(hook, "dmc redraw");

        // Nothing changed, and nothing to draw (no page and no live.json; with a live.json and no page the hook would draw and open it): no output, exit 0.
        Action<string> noMap = project =>
        {
            Campaign("none", drawn: false)(project);
            File.Delete(Path.Combine(project, "adventures", "test", "maps", "live.json"));
        };
        foreach (var seed in new Action<string>?[] { Campaign("same"), project => DmcFolders.MakeDmcFolder(project), noMap })
        {
            var quiet = RunHook(hook, BinDmc.Published, _ => StopInput(false), seed);
            Assert.AreEqual(0, quiet.ExitCode, quiet.ToString());
            Assert.AreEqual("", quiet.Stdout + quiet.Stderr);
        }

        // A changed file is drawn again, silently; the hook runs in a subshell so that the picture can be read after it.
        string showPicture = "(" + hook + "); echo \"hook exit $?\"; cat \"$CLAUDE_PROJECT_DIR/adventures/test/maps/live-data.js\"";
        var drawn = RunHook(showPicture, BinDmc.Published, _ => StopInput(false), Edited("After the reply"));
        Assert.AreEqual(0, drawn.ExitCode, drawn.ToString());
        StringAssert.StartsWith(drawn.Stdout, "hook exit 0");
        StringAssert.Contains(drawn.Stdout, "After the reply");
        Assert.AreEqual("", drawn.Stderr);

        // A refused file: one line on stderr and exit 2, which makes Claude Code hand it to DMC.
        var refused = RunHook(hook, BinDmc.Published, _ => StopInput(false), Edited("Broken", refused: true));
        Assert.AreEqual(2, refused.ExitCode, refused.ToString());
        Assert.AreEqual("", refused.Stdout);
        Assert.HasCount(1, refused.StderrLines, refused.ToString());
        StringAssert.StartsWith(refused.Stderr, "dmc redraw: live.json was not drawn");

        // With a Stop hook already active this turn, a refusal is not reported again.
        var again = RunHook(hook, BinDmc.Published, _ => StopInput(true), Edited("Broken", refused: true));
        Assert.AreEqual(0, again.ExitCode, again.ToString());
        Assert.AreEqual("", again.Stdout + again.Stderr);

        // A fight map that disagrees with the Combat tracker (plan 383): one line and exit 2 the same way.
        Action<string> fight = project =>
        {
            Campaign("fight")(project);
            Map.FightFixtures.Write(Path.Combine(project, "adventures", "test"), Map.FightFixtures.GameState(),
                Map.FightFixtures.BarnMap(("initiative", null), ("current", null)));
        };
        var disagrees = RunHook(hook, BinDmc.Published, _ => StopInput(false), fight);
        Assert.AreEqual(2, disagrees.ExitCode, disagrees.ToString());
        Assert.HasCount(1, disagrees.StderrLines, disagrees.ToString());
        StringAssert.StartsWith(disagrees.Stderr, "dmc redraw: the map and the Combat tracker disagree: the map has no turn order");
    }

    [TestMethod]
    public void TheStopHookIsSilentWithoutADmcThatKnowsRedraw()
    {
        string hook = StopHook();
        // A 0.1.2 dmc exits 1 with "unknown command"; no program or one that is not a program exits 126 or 127. None may block or print.
        Action<string> oldDmc = project =>
        {
            Campaign("same", drawn: false)(project);
            string exe = Path.Combine(project, "bin", "dmc");
            Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
            File.WriteAllText(exe, "#!/bin/sh\necho 'dmc: unknown command \"redraw\" (try roll, context-check, map, pdf, digest, play, --version)' >&2\nexit 1\n");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(exe, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        };
        foreach (var (dmc, seed) in new (BinDmc, Action<string>?)[] { (BinDmc.Missing, oldDmc), (BinDmc.Missing, Campaign("same", drawn: false)), (BinDmc.Junk, Campaign("same", drawn: false)) })
        {
            var result = RunHook(hook, dmc, _ => StopInput(false), seed);
            Assert.AreEqual(0, result.ExitCode, $"{dmc}: {result}");
            Assert.AreEqual("", result.Stdout + result.Stderr, dmc.ToString());
        }
    }

    [TestMethod]
    public void TheKitSettingsKeepEverythingPlayNeeds()
    {
        var settings = Settings(KitSettings);
        // Tools play, the dice and map commands, rules lookups and the module and import skills need.
        string[] needed = ["Read", "Write", "Edit", "Glob", "Grep", "Bash", "PowerShell", "Skill", "ToolSearch",
                           "AskUserQuestion", "WebSearch", "WebFetch", "Agent"];
        // Bash(rm *) removes one command, not the tool, and Edit(/CLAUDE.md) one file, not the tool; every other rule (a bare name or glob, Bash(*), Edit(**)) can take away what play needs.
        foreach (string rule in (settings["permissions"]?["deny"]?.AsArray().Select(r => (string)r!) ?? []).Where(r => !NamesACommand(r) && !NamesAFile(r)))
        {
            string toolName = Rule().Match(rule) is { Success: true } m ? m.Groups[1].Value : rule;
            string pattern = "^" + Regex.Escape(toolName).Replace(@"\*", ".*") + "$";
            foreach (string tool in needed)
                Assert.IsFalse(Regex.IsMatch(tool, pattern), $"kit/settings.json denies {tool} ({rule}), which play needs");
        }
        var overrides = settings["skillOverrides"]?.AsObject();
        foreach (string skill in SkillNames())
            Assert.AreEqual("on", (string?)overrides?[skill] ?? "on", $"kit/settings.json hides /{skill}");
        Assert.IsNotNull(settings["permissions"]?["allow"], "the DMC folder's one settings file carries the allow rules too");
    }

    /// <summary>
    /// Whether a deny rule names one specific command, <c>Bash(rm *)</c> or <c>PowerShell(Remove-Item *)</c>, as opposed
    /// to a whole tool (<c>Bash</c>, <c>Bash(*)</c>, <c>Bash(* --help)</c>) or a file rule (<c>Edit(adventures/**)</c>).
    /// </summary>
    static bool NamesACommand(string rule) =>
        Rule().Match(rule) is { Success: true } m && m.Groups[1].Value is "Bash" or "PowerShell"
        && m.Groups[2].Value.Length > 0 && (char.IsLetter(m.Groups[2].Value[0]) || m.Groups[2].Value[0] == '.');

    /// <summary>
    /// Whether a rule names specific files of one tool, <c>Edit(/CLAUDE.md)</c> or <c>Write(/templates/**)</c>: an
    /// <c>Edit</c>, <c>Write</c> or <c>Read</c> rule whose pattern is more than wildcards and slashes.
    /// </summary>
    static bool NamesAFile(string rule) =>
        Rule().Match(rule) is { Success: true } m && m.Groups[1].Value is "Edit" or "Write" or "Read"
        && m.Groups[2].Value.Trim('*', '/').Length > 0;

    [TestMethod]
    public void OnlyARuleNamingACommandOrAFileEscapesTheToolGuard()
    {
        foreach (string rule in new[] { "Bash(rm *)", "PowerShell(Remove-Item *)", "Bash(git clean *)", "Bash(find * -delete*)", "PowerShell(mv *)", "Bash(dmc update*)" })
            Assert.IsTrue(NamesACommand(rule), rule);
        foreach (string rule in new[] { "Bash", "Bash(*)", "PowerShell(*)", "Bash(* --help)", "Edit(adventures/**)", "Read(**)", "Write(*)", "mcp__*", "Skill(dmc-rewind-campaign)" })
            Assert.IsFalse(NamesACommand(rule), rule);
        foreach (string rule in new[] { "Edit(/CLAUDE.md)", "Write(/.claude/**)", "Edit(adventures/**)" })
            Assert.IsTrue(NamesAFile(rule), rule);
        foreach (string rule in new[] { "Edit", "Edit(*)", "Write(**)", "Read(**)", "Bash(/x)" })
            Assert.IsFalse(NamesAFile(rule), rule);
    }

    /// <summary>
    /// The shell deletes and moves play must not run (issue #36), as <c>Tool(pattern)</c> deny rules. <c>Remove-Item</c>,
    /// <c>Move-Item</c> and their aliases are listed one by one so a rule does not depend on how Claude Code canonicalizes
    /// an alias. <c>xargs * rm*</c> covers <c>xargs</c> with flags, which Claude Code does not strip before matching
    /// (a bare <c>xargs rm</c> is matched as <c>rm</c>).
    /// </summary>
    static readonly string[] ShellDeleteRules =
    [
        "Bash(rm *)", "Bash(rmdir *)", "Bash(unlink *)", "Bash(mv *)", "Bash(git clean *)",
        "Bash(find * -delete*)", "Bash(xargs rm*)", "Bash(xargs * rm*)",
        "PowerShell(Remove-Item *)", "PowerShell(rm *)", "PowerShell(del *)", "PowerShell(erase *)",
        "PowerShell(rd *)", "PowerShell(ri *)", "PowerShell(rmdir *)",
        "PowerShell(Move-Item *)", "PowerShell(mi *)", "PowerShell(move *)", "PowerShell(mv *)", "PowerShell(git clean *)",
    ];

    [TestMethod]
    public void TheKitSettingsDenyShellDeletes()
    {
        string[] denied = Settings(KitSettings)["permissions"]!["deny"]!.AsArray().Select(r => (string)r!).ToArray();
        foreach (string rule in ShellDeleteRules)
            CollectionAssert.Contains(denied, rule, $"kit/settings.json does not deny {rule}");

        foreach (string command in new[]
                 {
                     "rm a.md", "rm -rf adventures/x", "rm", "rmdir adventures/x", "unlink a.md", "mv a.md b.md", "git clean -fd",
                     "find adventures -name x -delete", "find . -delete", "xargs rm", "xargs rm -f", "xargs -n1 rm a", "xargs -0 -n1 rm -rf",
                 })
            Assert.IsTrue(Denied("Bash", command), $"Bash: {command}");
        foreach (string command in new[]
                 {
                     "Remove-Item a.md", "remove-item -Recurse -Force adventures/x", "Remove-Item", "rm a.md", "del a.md", "erase a.md",
                     "rd adventures/x", "ri a.md", "rmdir adventures/x", "RI a.md", "Move-Item a.md b.md", "mi a b", "move a b", "mv a b", "git clean -fd",
                 })
            Assert.IsTrue(Denied("PowerShell", command), $"PowerShell: {command}");

        // What play does run is not caught: reading, listing, dmc, and commands that only start with the same letters.
        foreach (string command in new[]
                 {
                     "ls adventures", "cat a.md", "dmc roll 1d20", "rmx a.md", "rmdirs a", "mvx a", "git status",
                     "find adventures -name x", "xargs grep x",
                 })
            Assert.IsFalse(Denied("Bash", command), $"Bash: {command}");
        foreach (string command in new[] { "Get-ChildItem adventures", "dmc roll 1d20", "Remove-Itemx a", "ri2 a", "Move-Itemx a", "git status" })
            Assert.IsFalse(Denied("PowerShell", command), $"PowerShell: {command}");

        // An inner * is a wildcard even when the pattern ends in " *": "find * -delete *" does not take a bare "find x -delete".
        Assert.IsTrue(PatternRegex("Bash", "find * -delete *").IsMatch("find x -delete y"));
        Assert.IsFalse(PatternRegex("Bash", "find * -delete *").IsMatch("find x -delete"));
        Assert.IsTrue(PatternRegex("Bash", "rm *").IsMatch("rm"));

        // Toolkit work is not blocked: none of these rules is in the developer's settings.
        string[] shared = Settings(DevSettings)["permissions"]?["deny"]?.AsArray().Select(r => (string)r!).ToArray() ?? [];
        foreach (string rule in ShellDeleteRules)
            CollectionAssert.DoesNotContain(shared, rule, $".claude/settings.json applies to toolkit work and must not deny {rule}");
    }

    /// <summary>
    /// The shell writes Claude Code's <c>auto</c> mode invites ("sed, heredocs, or short scripts"), as deny rules, and
    /// Claude Code's <c>SendFeedback</c> tool (issue #245, spec 020). They take the usual forms only: not a redirect,
    /// <c>bash -c</c>, a full program path, <c>cmd /c</c>, <c>powershell -c</c>, <c>cp</c>, <c>awk -i inplace</c>,
    /// <c>-i</c> bundled with flags other than <c>-E</c> or <c>-r</c> (<c>sed -ni</c>), or PowerShell's
    /// <c>Tee-Object</c> and the aliases <c>tee</c> and <c>ac</c> (spec 020 Clarifications, 2026-11-21). The bundled
    /// and long sed forms and the PowerShell script runners were added after the code review of PR #272.
    /// </summary>
    static readonly string[] ShellWriteRules =
    [
        "Bash(sed -i*)", "Bash(sed * -i*)", "Bash(sed -Ei*)", "Bash(sed -ri*)", "Bash(sed --in-place*)",
        "Bash(sed * --in-place*)", "Bash(python *)", "Bash(python3 *)", "Bash(py *)", "Bash(node *)",
        "Bash(perl *)", "Bash(tee *)",
        "PowerShell(Set-Content *)", "PowerShell(Add-Content *)", "PowerShell(Out-File *)", "PowerShell(python *)",
        "PowerShell(py *)", "PowerShell(python3 *)", "PowerShell(node *)", "PowerShell(perl *)",
        "SendFeedback",
    ];

    /// <summary>
    /// The kit's settings deny the usual shell writes and the <c>SendFeedback</c> tool, the commands of the spec's
    /// contract are refused in their shell and their look-alikes and what play runs are not, and toolkit work keeps them
    /// all (spec 020 FR-001 to FR-003, FR-006; <c>specs/020-deny-shell-writes/contracts/kit-settings-deny.md</c>).
    /// </summary>
    [TestMethod]
    public void TheKitSettingsDenyShellWritesAndSendFeedback()
    {
        string[] denied = Settings(KitSettings)["permissions"]!["deny"]!.AsArray().Select(r => (string)r!).ToArray();
        foreach (string rule in ShellWriteRules)
            CollectionAssert.Contains(denied, rule, $"kit/settings.json does not deny {rule}");

        foreach (string command in new[]
                 {
                     "sed -i 's/a/b/' f", "sed -i.bak 's/a/b/' f", "sed -i -e x f", "sed -e x -i f", "sed -E -i 's/a/b/' f",
                     "sed -Ei 's/a/b/' f", "sed -Ei.bak 's/a/b/' f", "sed -ri 's/a/b/' f", "sed --in-place 's/a/b/' f",
                     "sed --in-place=.bak 's/a/b/' f", "sed -E --in-place 's/a/b/' f",
                     "python fix.py", "python -c \"x\"", "python", "python3 fix.py", "py fix.py", "py -c \"x\"",
                     "node x.js", "node -e \"x\"", "perl -pi -e 's/a/b/' f", "tee f", "tee -a f",
                 })
            Assert.IsTrue(Denied("Bash", command), $"Bash: {command}");
        foreach (string command in new[]
                 {
                     "Set-Content f x", "set-content -Path f -Value x", "Add-Content f x", "Out-File f", "python fix.py", "py fix.py",
                     "python3 fix.py", "node x.js", "node -e \"x\"", "perl -pi -e 's/a/b/' f",
                 })
            Assert.IsTrue(Denied("PowerShell", command), $"PowerShell: {command}");

        // Reads, look-alikes that only start with the same letters, and what play runs are not caught.
        foreach (string command in new[]
                 {
                     "sed -n 1,20p f", "sed 's/a/b/' f", "sed -n 1p f", "sed -E 's/a/b/' f", "sed -En 1p f", "pythonw x", "pytest", "python3x", "pyright", "nodemon x",
                     "perldoc x", "teed x", "cat a.md", "ls adventures", "dmc roll 1d20",
                 })
            Assert.IsFalse(Denied("Bash", command), $"Bash: {command}");
        foreach (string command in new[] { "Get-Content f", "Set-ContentX f", "Out-Host", "pytest", "nodemon x", "perldoc x", "Get-ChildItem adventures", "dmc roll 1d20" })
            Assert.IsFalse(Denied("PowerShell", command), $"PowerShell: {command}");

        // Toolkit work is not blocked: none of these rules is in the developer's settings.
        string[] shared = Settings(DevSettings)["permissions"]?["deny"]?.AsArray().Select(r => (string)r!).ToArray() ?? [];
        foreach (string rule in ShellWriteRules)
            CollectionAssert.DoesNotContain(shared, rule, $".claude/settings.json applies to toolkit work and must not deny {rule}");
    }

    /// <summary>A code span: the text between two single backticks on one line.</summary>
    [GeneratedRegex(@"(?<!`)`([^`\n]+)`(?!`)")]
    private static partial Regex CodeSpan();

    /// <summary>The separators between the commands of a chain or pipeline: <c>&amp;&amp;</c>, <c>||</c>, <c>|</c> and <c>;</c>.</summary>
    [GeneratedRegex(@"\s*(?:&&|\|\||\||;)\s*")]
    private static partial Regex CommandSeparator();

    /// <summary>
    /// No kit prompt tells DMC to run a command the shell write rules deny (spec 020 FR-007): every code span and every
    /// line of a fenced code block in the kit's prompts is split into the commands of its chain or pipeline, as Claude
    /// Code checks each of them, and each command that starts with a letter is checked against the <c>Bash(...)</c>
    /// and <c>PowerShell(...)</c> rules of <see cref="ShellWriteRules"/>, so a later step that names such a command
    /// fails here and not in a play session.
    /// </summary>
    [TestMethod]
    public void NoKitPromptNamesACommandTheShellWriteRulesDeny()
    {
        var rules = ShellWriteRules.Select(r => Rule().Match(r)).Where(m => m.Success)
            .Select(m => (Tool: m.Groups[1].Value, Matches: PatternRegex(m.Groups[1].Value, m.Groups[2].Value))).ToArray();
        foreach (string file in KitPrompts())
        {
            bool fenced = false;
            foreach (string line in Read(file).Split('\n'))
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) { fenced = !fenced; continue; }
                IEnumerable<string> texts = fenced ? [line.Trim()] : CodeSpan().Matches(line).Select(m => m.Groups[1].Value.Trim());
                foreach (string text in texts.SelectMany(t => CommandSeparator().Split(t)).Select(t => t.Trim())
                             .Where(t => t.Length > 0 && char.IsLetter(t[0])))
                    foreach (var rule in rules)
                        Assert.IsFalse(rule.Matches.IsMatch(text), $"{file} names `{text}`, which kit/settings.json denies ({rule.Tool})");
            }
        }
    }

    // ---------- the shell scripts ----------

    [TestMethod]
    public void ShellScriptsHaveUnixLineEndingsAndAreExecutable()
    {
        // The install line for Linux, which every release carries, the script that signs a release's checksum list, and
        // the one CI runs on both systems to decide whether a change needs the tests.
        string[] scripts = ["tools/install.sh", ".github/release/sign.sh", ".github/ci/needs-tests.sh"];
        foreach (string script in scripts)
            Assert.DoesNotContain((byte)'\r', File.ReadAllBytes(Path.Combine(TestEnv.Root, script)), $"{script} has Windows line endings");
        StringAssert.Contains(Read(".gitattributes"), "*.sh text eol=lf");

        var git = GitLsFiles(["-s", .. scripts]);
        foreach (string script in scripts)
            Assert.IsTrue(git.Any(l => l.StartsWith("100755 ", StringComparison.Ordinal) && l.EndsWith("\t" + script, StringComparison.Ordinal)),
                $"{script} is not executable in git:\n{string.Join('\n', git)}");
    }

    /// <summary>
    /// <c>.github/ci/needs-tests.sh</c>, the rule <c>tests.yml</c> uses to decide whether a change needs the build and
    /// tests: only changed or added Markdown and text files outside the prompts do not, and a deleted file always does.
    /// The changes are written <c>status path</c> and separated by <c>|</c> here, and given to the script as
    /// <c>git diff --name-status</c> prints them, tab-separated, one per line; an empty string is no changes at all.
    /// </summary>
    [TestMethod]
    [DataRow("M .docs/roadmap.md", false)]
    [DataRow("A specs/004-docs-only-required-checks/tasks.md|M notes.txt", false)]
    [DataRow("M docs/README.md|A .docs/skills/kit/CLAUDE.md", false)]
    [DataRow("", false)]
    [DataRow("M CLAUDE.md", true)]
    [DataRow("M README.md", true)]
    [DataRow("A .claude/skills/review-feedback/SKILL.md", true)]
    [DataRow("M kit/dm-rules.md", true)]
    [DataRow("M src/Dmc.Cli/CommandTable.cs", true)]
    [DataRow("M .github/workflows/tests.yml", true)]
    [DataRow("M .docs/roadmap.md|A tools/install.sh|M .docs/decisions.md", true)]
    [DataRow("D .docs/dmc-reference.md", true)]
    [DataRow("D src/Dmc.Cli/Maps/Fonts/LICENSE-LiberationSans.txt|A src/Dmc.Cli/Maps/Fonts/LICENSE.txt", true)]
    public void CiRunsTheTestsForEveryChangeButDocumentation(string changes, bool needsTests)
    {
        string stdin = changes.Length == 0 ? "" : string.Join('\n', changes.Split('|').Select(c => c.Replace(' ', '\t'))) + "\n";
        var result = TestEnv.Run(Bootstrap.Shell("bash"), [Path.Combine(TestEnv.Root, ".github", "ci", "needs-tests.sh")], stdin);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual(needsTests ? "true" : "false", result.Stdout.Trim(), $"for {changes}");
    }

    /// <summary>
    /// <c>tests.yml</c> always reports both required checks: it has no <c>paths</c> filter, so it starts on every change,
    /// and no job-level <c>if</c>, which would report the skipped matrix job under its unexpanded name. Every step after
    /// the one that decides carries a condition on its answer, so a documentation-only change builds and tests nothing.
    /// </summary>
    [TestMethod]
    public void CiReportsTheRequiredChecksOnEveryChange()
    {
        string[] lines = Read(".github/workflows/tests.yml").Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        Assert.IsFalse(lines.Any(l => Regex.IsMatch(l, @"^\s*paths(-ignore)?:")), "tests.yml must not filter by paths");
        Assert.IsFalse(lines.Any(l => Regex.IsMatch(l, @"^    if:")), "the dotnet job must not have a job-level if");
        CollectionAssert.Contains(lines, "    name: dotnet (${{ matrix.os }})");

        // The steps are the items at six spaces under "steps:"; each one's lines run to the next item.
        int start = Array.IndexOf(lines, "    steps:");
        Assert.IsGreaterThanOrEqualTo(0, start, "tests.yml has no steps");
        var steps = new List<List<string>>();
        foreach (string line in lines.Skip(start + 1).TakeWhile(l => l.Length == 0 || l.StartsWith("      ", StringComparison.Ordinal)))
        {
            if (line.StartsWith("      - ", StringComparison.Ordinal))
                steps.Add([]);
            if (steps.Count > 0 && !line.TrimStart().StartsWith('#'))
                steps[^1].Add(line);
        }
        int decide = steps.FindIndex(s => s.Any(l => l.Trim() == "id: changes"));
        Assert.IsGreaterThan(0, decide, "tests.yml has no step with id: changes after the checkout");
        foreach (var step in steps.Skip(decide + 1))
            Assert.IsTrue(step.Any(l => l.TrimStart().StartsWith("if: ", StringComparison.Ordinal) && l.Contains("steps.changes.outputs.code", StringComparison.Ordinal)),
                $"this step of tests.yml runs whether or not the change needs the tests:\n{string.Join('\n', step)}");
    }

    /// <summary>
    /// <c>claude-code-review.yml</c> appends a system prompt that gives the CI review constitution Development 4: every
    /// claim it posts cites a file and line or a command, or says "unverified", and its subagents get the same rule
    /// (issue #218, spec 034). The plugin's prompt is upstream, so this appended prompt is the only place the rule
    /// reaches the review; the test fails if a reset of the workflow drops it.
    /// </summary>
    [TestMethod]
    public void CiReviewCitesItsClaims()
    {
        string workflow = Read(".github/workflows/claude-code-review.yml");
        // The flag must be in the claude_args block (its lines are indented deeper than the key), not a comment or another input.
        var args = Regex.Match(workflow, @"^([ \t]*)claude_args: \|\n((?:\1[ \t]+.*\n)+)", RegexOptions.Multiline);
        Assert.IsTrue(args.Success, "claude-code-review.yml has no claude_args block");
        var prompt = Regex.Match(args.Groups[2].Value, @"--append-system-prompt\s+(""(?:[^""\\]|\\.)+""|'[^']+')");
        Assert.IsTrue(prompt.Success, "claude-code-review.yml passes no --append-system-prompt");
        foreach (string part in new[] { "Development 4", ".docs/constitution.md", "path:line", "unverified", "subagent" })
            StringAssert.Contains(prompt.Groups[1].Value, part, $"the review's appended prompt must name {part}");
        StringAssert.Contains(Read(".docs/constitution.md"), "### Development 4. Grounded in the code",
            "the prompt points at Development 4, which the constitution must still hold");
    }

    /// <summary>Nothing under the personal folders (<c>adventures/</c>, <c>exports/</c>, <c>feedback/</c>, <c>modules/</c>, <c>rules/</c>) or <c>bin/</c> is tracked, and <c>.gitignore</c> still ignores them, so a <c>git add .</c> in a maintainer's old checkout cannot pick up their files: players keep them in a DMC folder.</summary>
    [TestMethod]
    public void PersonalFilesStayOutOfGit()
    {
        CollectionAssert.AreEqual(Array.Empty<string>(), GitLsFiles(["adventures", "exports", "feedback", "modules", "rules", "bin"]));
        string[] ignored = Read(".gitignore").Split('\n').Select(l => l.Trim()).ToArray();
        foreach (string entry in new[] { "adventures/*", "exports/*", "feedback/*", "modules/*", "rules/*", "bin/" })
            CollectionAssert.Contains(ignored, entry, $".gitignore must ignore {entry}");
    }

    /// <summary>The files git tracks under these paths (<c>git ls-files</c>, from the repository root). The test is skipped, or fails on CI, outside a git checkout.</summary>
    static string[] GitLsFiles(string[] args)
    {
        TestEnv.Need(Directory.Exists(Path.Combine(TestEnv.Root, ".git")) || File.Exists(Path.Combine(TestEnv.Root, ".git")), "a git checkout");
        var result = TestEnv.Run("git", ["ls-files", .. args]);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        return result.StdoutLines;
    }

    // ---------- kit/: what is embedded, mapped and named ----------

    /// <summary>Every file under <c>kit/</c> in the repository, as the name it is embedded under (<c>kit/...</c>, with <c>/</c>), in ordinal order.</summary>
    static string[] KitFileNames() =>
        Directory.EnumerateFiles(Path.Combine(TestEnv.Root, "kit"), "*", SearchOption.AllDirectories)
            .Select(f => "kit/" + Path.GetRelativePath(Path.Combine(TestEnv.Root, "kit"), f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Every file under <c>kit/</c> is an embedded resource and is in the table, and the program's generated files are exactly their targets.</summary>
    [TestMethod]
    public void EveryFileUnderKitIsEmbeddedAndInTheTable()
    {
        string[] files = KitFileNames();
        Assert.IsNotEmpty(files);
        CollectionAssert.AreEqual(files, GeneratedFiles.ResourceNames(typeof(GeneratedFiles).Assembly).ToArray(),
            "the files under kit/ and the embedded resources differ: a file the glob in Dmc.Cli.csproj missed, or one that is gone");
        string[] targets = files.Select(GeneratedFiles.TargetOf).Order(StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(targets, GeneratedFiles.All.Select(f => f.Path).ToArray());
        foreach (var file in GeneratedFiles.All)
        {
            string source = files.First(f => GeneratedFiles.TargetOf(f) == file.Path);
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(TestEnv.Root, source)), file.Bytes, $"{file.Path} is not what {source} holds");
        }
        // The four mappings of the table, by example.
        Assert.AreEqual("CLAUDE.md", GeneratedFiles.TargetOf("kit/dm-rules.md"));
        Assert.AreEqual(".claude/settings.json", GeneratedFiles.TargetOf("kit/settings.json"));
        Assert.AreEqual(".claude/skills/dmc-draw-map/map-format.md", GeneratedFiles.TargetOf("kit/skills/dmc-draw-map/map-format.md"));
        Assert.AreEqual("templates/campaign/game-state.md", GeneratedFiles.TargetOf("kit/templates/campaign/game-state.md"));
    }

    /// <summary>Nothing in the table lands under the player's folders (FR-012), and no file of <c>kit/</c> is left out of it.</summary>
    [TestMethod]
    public void NoTableTargetIsUnderAPlayerFolder()
    {
        foreach (var file in GeneratedFiles.All)
            GeneratedFiles.Guard(file.Path);
        foreach (string folder in GeneratedFiles.PlayerFolders)
            Assert.IsFalse(GeneratedFiles.All.Any(f => f.Path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase)), folder);
        foreach (string name in KitFileNames())
            Assert.IsNotNull(GeneratedFiles.TargetOf(name), name);
    }

    /// <summary>The sixteen player skills are in <c>kit/skills</c> under <c>dmc-&lt;name&gt;</c>, and each says so in its front matter.</summary>
    [TestMethod]
    public void EveryPlayerSkillFolderAndNameIsDmcPrefixed()
    {
        CollectionAssert.AreEqual(new[]
        {
            "dmc-campaign-full-save", "dmc-character-sheet-update", "dmc-check-campaign", "dmc-close-campaign", "dmc-draw-map", "dmc-generate-image-prompt", "dmc-ingest-module", "dmc-migrate-campaign", "dmc-new-campaign",
            "dmc-plan-encounter", "dmc-record-feedback", "dmc-resume-campaign", "dmc-rewind-campaign", "dmc-setup-rules", "dmc-update-game-state", "dmc-update-place",
        }, SkillNames());
        foreach (string name in SkillNames())
        {
            var match = Regex.Match(Read($"kit/skills/{name}/SKILL.md"), @"^---\n(.*?)\n---\n", RegexOptions.Singleline);
            Assert.IsTrue(match.Success, name);
            StringAssert.Contains(match.Groups[1].Value, $"name: {name}\n");
        }
    }

    /// <summary>Every skill a prompt of the kit names exists: a player skill in <c>kit/skills</c>, or one of the developer skills a worker is pointed at.</summary>
    [TestMethod]
    public void EverySkillAKitPromptNamesExists()
    {
        string[] real = [.. SkillNames(), .. DeveloperSkillNames()];
        foreach (string file in KitPrompts())
        {
            foreach (Match m in Regex.Matches(Read(file), @"`/?((?:dmc|review)-[a-z]+(?:-[a-z]+)*)`"))
                Assert.Contains(m.Groups[1].Value, real, $"{file} names the skill {m.Groups[1].Value}, which does not exist");
        }
        // The old names are gone from the kit: a player skill is never named without its prefix.
        string[] old = ["campaign-full-save", "character-sheet-update", "draw-map", "ingest-module", "new-campaign", "record-feedback",
                        "resume-campaign", "rewind-campaign", "setup-rules", "update-game-state"];
        foreach (string file in KitPrompts())
        {
            string text = Read(file);
            foreach (string name in old)
                Assert.IsFalse(Regex.IsMatch(text, @"(?<![\w-])" + name + @"(?![\w-])"), $"{file} still names {name} without the dmc- prefix");
        }
    }

    /// <summary>No file of the kit names the launcher days: <c>./bin/dmc</c>, <c>get-dmc</c>, <c>play.ps1</c>, <c>play.sh</c> or a <c>tools/</c> path.</summary>
    [TestMethod]
    public void NoKitFileNamesTheOldInstall()
    {
        foreach (string name in KitFileNames())
        {
            string text = Read(name);
            foreach (string old in new[] { "./bin/dmc", "get-dmc", "play.ps1", "play.sh", "tools/" })
                Assert.DoesNotContain(old, text, $"{name} names {old}");
        }
    }

    [TestMethod]
    public void TheDeveloperClaudeMdHoldsNoDungeonMasterSection()
    {
        string claude = Read("CLAUDE.md");
        foreach (string heading in new[] { "## Dice", "## Combat encounters", "## Maps", "## Narration", "## Starting a session" })
            Assert.DoesNotContain(heading, claude, $"CLAUDE.md still has {heading}");
        StringAssert.Contains(claude, "kit/dm-rules.md");
        StringAssert.Contains(claude, "## Git and GitHub");
        Assert.AreEqual(1, Regex.Matches(claude, "^# ", RegexOptions.Multiline).Count, "one title only");
        // The rules themselves moved whole.
        string rules = Read("kit/dm-rules.md");
        foreach (string heading in new[] { "## Dice", "## Combat encounters", "## Running the story", "## Maps", "## Narration", "## Starting a session" })
            StringAssert.Contains(rules, heading);
        Assert.DoesNotContain("## Git and GitHub", rules);
        StringAssert.Contains(rules, "offer to record it as feedback with `dmc-record-feedback`");
    }

    [TestMethod]
    public void TheRepositorysSkillsHoldNoPlayerSkill()
    {
        CollectionAssert.AreEqual(new[] { "build-change", "plan-change", "review-feedback", "review-transcript" }, DeveloperSkillNames());
        Assert.IsFalse(Directory.Exists(Path.Combine(TestEnv.Root, "templates")), "templates/ moved into kit/");
        Assert.IsFalse(File.Exists(Path.Combine(TestEnv.Root, ".claude", "play-settings.json")), "play-settings.json moved into kit/settings.json");
    }

    // ---------- the skills and the prompts ----------

    [TestMethod]
    public void EverySkillHasANameAndADescription()
    {
        Assert.IsNotEmpty(SkillNames());
        foreach (string folder in new[] { "kit/skills", ".claude/skills" })
        {
            foreach (string name in Directory.GetDirectories(Path.Combine(TestEnv.Root, folder)).Select(d => Path.GetFileName(d)!)
                         .Order(StringComparer.Ordinal))
            {
                var match = Regex.Match(Read($"{folder}/{name}/SKILL.md"), @"^---\n(.*?)\n---\n(.*)$", RegexOptions.Singleline);
                Assert.IsTrue(match.Success, $"{name}: SKILL.md must start with a --- front matter block");
                var fields = match.Groups[1].Value.Split('\n').Where(l => l.Contains(':'))
                    .ToDictionary(l => l[..l.IndexOf(':')], l => l[(l.IndexOf(':') + 1)..].Trim());
                Assert.AreEqual(name, fields.GetValueOrDefault("name"), $"{name}: the name must match the folder");
                Assert.IsFalse(string.IsNullOrEmpty(fields.GetValueOrDefault("description")), $"{name}: the description is empty");
                Assert.IsFalse(string.IsNullOrWhiteSpace(match.Groups[2].Value), $"{name}: the skill has no instructions");
            }
        }
    }

    [TestMethod]
    public void TheReadmeListsEverySkillAndThePromptsNameOnlyRealOnes()
    {
        string readme = Read("README.md");
        foreach (string name in SkillNames())
            StringAssert.Contains(readme, $"`/{name}`", $"README.md does not mention /{name}");
        // Only names that follow the toolkit's own pattern; /compact and /clear are Claude Code's.
        string[] real = [.. SkillNames(), .. DeveloperSkillNames()];
        foreach (string file in PromptFiles())
        {
            foreach (Match m in Regex.Matches(Read(file), @"`/([a-z]+(?:-[a-z]+)+)`"))
                Assert.Contains(m.Groups[1].Value, real, $"{file} mentions /{m.Groups[1].Value}, which is not a skill");
        }
    }

    /// <summary>
    /// The planning skills (<c>.docs/development.md</c> § Planning a change) load only when the maintainer runs them, so they
    /// cost an idle session nothing: each sets <c>disable-model-invocation: true</c> and stays within 4 KB. <c>plan-change</c> gives its
    /// reviewer constitution Development 4 and the path of the whole constitution (<c>CLAUDE.md</c> § Review), and the plan
    /// stays within 8 KB. <c>build-change</c> waits for the maintainer's OK and publishes before it tests.
    /// </summary>
    [TestMethod]
    public void ThePlanningSkillsLoadOnlyWhenRunAndPointAtTheConstitution()
    {
        foreach (string name in new[] { "plan-change", "build-change" })
        {
            string path = $".claude/skills/{name}/SKILL.md";
            var match = Regex.Match(Read(path), @"^---\n(.*?)\n---\n", RegexOptions.Singleline);
            Assert.IsTrue(match.Success, $"{name}: SKILL.md must start with a --- front matter block");
            StringAssert.Contains(match.Groups[1].Value, "disable-model-invocation: true", $"{name} must load only when run");
            Assert.IsLessThanOrEqualTo(4096L, new FileInfo(Path.Combine(TestEnv.Root, path)).Length, $"{name} is over 4 KB");
            StringAssert.Contains(Read(path), ".docs/development.md` § Planning a change", $"{name} must point at the rule's home");
        }
        string plan = Read(".claude/skills/plan-change/SKILL.md");
        foreach (string part in new[] { ".docs/constitution.md", "Development 4", "path:line", "unverified", "at most 8 KB" })
            StringAssert.Contains(plan, part, $"plan-change must name {part}");
        string build = Read(".claude/skills/build-change/SKILL.md");
        StringAssert.Contains(build, "OK", "build-change must wait for the maintainer's OK");
        StringAssert.Contains(build, "Publish, then test", "build-change must publish before it tests");
        StringAssert.Contains(Read(".docs/constitution.md"), "### Development 4. Grounded in the code", "plan-change points at Development 4");
    }

    /// <summary>
    /// Spec Kit was removed (see <c>.docs/decisions.md</c>, "Spec Kit is removed; a change is planned on its issue"): no
    /// <c>.specify/</c> folder, no <c>speckit-*</c> skill, no <c>SPECKIT START</c> block in <c>CLAUDE.md</c>, and nothing of it
    /// in the developer settings or the kit. A <c>specify init</c> run by habit fails here instead of quietly returning.
    /// </summary>
    [TestMethod]
    public void SpecKitStaysRemoved()
    {
        Assert.IsFalse(Directory.Exists(Path.Combine(TestEnv.Root, ".specify")), ".specify/ must not come back");
        Assert.IsEmpty(DeveloperSkillNames().Where(n => n.StartsWith("speckit-", StringComparison.Ordinal)).ToArray(),
            ".claude/skills must hold no speckit-* skill");
        string settings = Read(DevSettings);
        Assert.IsFalse(settings.Contains("speckit", StringComparison.OrdinalIgnoreCase)
            || settings.Contains(".specify", StringComparison.OrdinalIgnoreCase), "settings.json must have no Spec Kit hook");
        Assert.DoesNotContain("SPECKIT START", Read("CLAUDE.md"), "CLAUDE.md must have no SPECKIT START block");
        foreach (string name in KitFileNames())
            Assert.IsFalse(Read(name).Contains("speckit", StringComparison.OrdinalIgnoreCase), $"{name} names Spec Kit");
    }

    /// <summary>
    /// The feedback entry template has the frontmatter keys and every section heading that <c>dmc-record-feedback</c> names,
    /// so that the skill and the template cannot drift apart, and the skill fills in the <c>dmc:</c> key (FR-017).
    /// </summary>
    [TestMethod]
    public void TheFeedbackTemplateHasWhatRecordFeedbackFillsIn()
    {
        string template = Read("kit/templates/feedback.md");
        var front = Regex.Match(template, @"^---\n(.*?)\n---\n", RegexOptions.Singleline);
        Assert.IsTrue(front.Success, "kit/templates/feedback.md must start with a --- front matter block");
        foreach (string key in new[] { "status", "category", "source", "recorded", "dmc" })
            Assert.IsTrue(Regex.IsMatch(front.Groups[1].Value, $@"^{key}:", RegexOptions.Multiline), $"kit/templates/feedback.md has no `{key}:` line");
        Assert.IsTrue(front.Groups[1].Value.IndexOf("recorded:", StringComparison.Ordinal) < front.Groups[1].Value.IndexOf("dmc:", StringComparison.Ordinal), "dmc: comes after recorded:");

        string skill = Read("kit/skills/dmc-record-feedback/SKILL.md");
        var headings = Regex.Matches(template, @"^## (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToArray();
        CollectionAssert.AreEqual(new[] { "What happened", "What the player said", "What should happen instead", "Right fact", "Occurrences", "Done in play", "Context", "Worker notes" }, headings);
        // The sections dmc-record-feedback tells DMC to fill in.
        foreach (string heading in new[] { "What happened", "What the player said", "Right fact", "Occurrences", "Done in play", "Context" })
            StringAssert.Contains(skill, heading, $"dmc-record-feedback does not mention the section '{heading}'");
        StringAssert.Contains(skill, "templates/feedback.md");
        StringAssert.Contains(skill, "`dmc:`");
        StringAssert.Contains(skill, "dmc --version");
    }

    /// <summary>
    /// The general player options template ships the <c>## Image styles</c> section that <c>dmc-generate-image-prompt</c> reads
    /// and writes, in the shape of <c>specs/007-image-prompts/contracts/image-styles-section.md</c>: one such heading, after
    /// <c>## Style</c> and before <c>## Other requests</c>, holding only its comment, <c>- **Last used**: none</c> and blank lines.
    /// The skill writes the section from this template on a first save, so the two must agree.
    /// </summary>
    [TestMethod]
    public void TheGeneralPlayerOptionsTemplateShipsAnEmptyImageStylesSection()
    {
        string template = Read("kit/templates/player-options.md");
        string[] headings = Regex.Matches(template, @"^## (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToArray();
        Assert.AreEqual(1, headings.Count(h => h == "Image styles"), "kit/templates/player-options.md must have exactly one `## Image styles` heading");
        int at = Array.IndexOf(headings, "Image styles");
        Assert.IsTrue(at > 0 && at < headings.Length - 1, "`## Image styles` lies between `## Style` and `## Other requests`, not first or last");
        Assert.AreEqual("Style", headings[at - 1], "`## Image styles` comes right after `## Style`");
        Assert.AreEqual("Other requests", headings[at + 1], "`## Image styles` comes right before `## Other requests`");

        var section = Regex.Match(template, @"^## Image styles\n(.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value;
        string[] lines = section.Split('\n').Where(l => l.Trim().Length > 0).ToArray();
        string[] bullets = lines.Where(l => l.StartsWith("- ", StringComparison.Ordinal)).ToArray();
        CollectionAssert.AreEqual(new[] { "- **Last used**: none" }, bullets, "the template's only bullet is `- **Last used**: none`");
        foreach (string line in lines.Where(l => !l.StartsWith("- ", StringComparison.Ordinal)))
            Assert.IsTrue(line.StartsWith("<!--", StringComparison.Ordinal) && line.EndsWith("-->", StringComparison.Ordinal), $"`## Image styles` holds only its comment, the Last used line and blank lines, not: {line}");
        StringAssert.Contains(section, "Storybook", "the comment names the built-in default");
        StringAssert.Contains(section, "/dmc-generate-image-prompt", "the comment names the skill that writes the section");
    }

    /// <summary>The review skills read a DMC folder: they name <c>dmc folder</c> and <c>--folder</c>, and never <c>./bin/dmc</c>; the files to tune are in <c>kit/</c>.</summary>
    [TestMethod]
    public void TheReviewSkillsReadADmcFolder()
    {
        foreach (string name in new[] { "review-feedback", "review-transcript" })
        {
            string text = Read($".claude/skills/{name}/SKILL.md");
            StringAssert.Contains(text, "`dmc folder`", name);
            StringAssert.Contains(text, "--folder", name);
            StringAssert.Contains(text, "kit/", name);
            Assert.DoesNotContain("./bin/dmc", text, name);
            Assert.DoesNotContain("play-settings", text, name);
            Assert.DoesNotContain("`record-feedback`", text, name);
        }
        StringAssert.Contains(Read(".claude/skills/review-feedback/SKILL.md"), "`kit/dm-rules.md`");
    }

    /// <summary>
    /// Spec 027 (issue #266): <c>review-feedback</c> names one of four kinds of cause for each entry, with what shows it;
    /// only the first kind ends in changed words, and a fix of that kind that adds words is held until the maintainer says
    /// otherwise on its own issue (issue #343, which replaced the slip-test trial when the slip test was dropped).
    /// </summary>
    [TestMethod]
    public void ReviewFeedbackNamesTheKindOfEachCause()
    {
        string skill = Read(".claude/skills/review-feedback/SKILL.md");
        StringAssert.Contains(skill, "Then name one of four kinds of cause, each with the file and line or the log record that shows it", "spec 027 FR-001");
        foreach (string kind in new[] { "1. **The instructions say the wrong thing**", "2. **A mechanism is missing, or cannot do its work.**", "3. **The story files are wrong.**", "4. **The model does not do it reliably**" })
            StringAssert.Contains(skill, kind, "spec 027 FR-001");
        Assert.AreEqual(4, skill.Split("Example: ").Length - 1, "spec 027 FR-005: a worked example for each kind");
        StringAssert.Contains(skill, "**Only kind 1 ends in changed words**", "spec 027 FR-002");
        StringAssert.Contains(skill, "is listed under \"Held: adds words\" with its byte cost", "issue #343, replacing spec 027 FR-002's trial");
        StringAssert.Contains(skill, "Kinds 2, 3 and 4 never add a sentence to the prompts", "spec 027 FR-003");
        StringAssert.Contains(skill, "Record \"the model does not do this reliably\" and add no sentence", "spec 027 FR-003");
        Assert.DoesNotContain("The hold ends at the first of", skill, "spec 027 FR-004: the hold of spec 023 is replaced");
    }

    /// <summary>
    /// Spec 028 (issue #267): "fixed" means the slip stopped. The template has the released and fixed statuses and reads
    /// the old one; the two skills that record entries search the released and fixed ones too and open an entry again
    /// when its fault comes back; <c>review-feedback</c> gives the condition for fixed.
    /// </summary>
    [TestMethod]
    public void FixedMeansTheSlipStopped()
    {
        string template = Read("kit/templates/feedback.md");
        StringAssert.Contains(template, "status: open | filed #N | released in X.Y.Z | fixed in X.Y.Z: no case in N play turns |", "spec 028 FR-001");
        StringAssert.Contains(template, "an older entry may say fixed in PR #N; review-feedback reads it as released", "spec 028 FR-005");
        foreach (string path in new[] { "kit/skills/dmc-record-feedback/SKILL.md", ".claude/skills/review-transcript/SKILL.md" })
        {
            string skill = Read(path);
            StringAssert.Contains(skill, "Grep `^status: (open|filed|released|fixed)` in `feedback/`", $"{path}: spec 028 FR-004");
            StringAssert.Contains(skill, "came back after <the status>", $"{path}: spec 028 FR-004");
            Assert.DoesNotContain("Grep `^status: (open|filed)`", skill, $"{path}: spec 028 FR-004");
        }
        string review = Read(".claude/skills/review-feedback/SKILL.md");
        StringAssert.Contains(review, "Grep `^status: (open|filed|released|fixed in PR)` in `feedback/`", "spec 028 FR-002");
        StringAssert.Contains(review, "Then set `released in X.Y.Z`, the first such release.", "spec 028 FR-002");
        StringAssert.Contains(review, "have at least 300 play turns, as `review-transcript` § 7 counts them, and none of them has a case of the entry's fault.", "spec 028 FR-003");
        Assert.DoesNotContain("set the status to `fixed in PR #N`", review, "spec 028 FR-002");
    }

    /// <summary>Feedback has one route: <c>dmc-record-feedback</c> writes to <c>feedback/</c> and to nothing else, and has no stopgap copy in a campaign.</summary>
    [TestMethod]
    public void FeedbackHasOneRoute()
    {
        string skill = Read("kit/skills/dmc-record-feedback/SKILL.md");
        Assert.DoesNotContain("stopgap", skill, StringComparison.OrdinalIgnoreCase, "dmc-record-feedback must not write a second copy of feedback into a campaign");
        StringAssert.Contains(skill, "Never record such feedback by hand, or anywhere else");
        StringAssert.Contains(Read("kit/dm-rules.md"), "Something wrong with DMC is feedback (`dmc-record-feedback`), never written into campaign files or player options.");
    }

    /// <summary>The prompt fixes from the first feedback review are in the files they belong in.</summary>
    [TestMethod]
    public void TheFirstFeedbackReviewFixesAreInThePrompts()
    {
        string claude = Read("kit/dm-rules.md");
        StringAssert.Contains(claude, "Use Write only to create a new file");
        StringAssert.Contains(claude, "then the reply as one block with no tool call after it");
        StringAssert.Contains(claude, "Never list routine upkeep");
        StringAssert.Contains(Read("kit/templates/campaign/game-state.md"), "## Reserved by the player");
        StringAssert.Contains(Read("kit/templates/campaign/player-options.md"), "**Story timeline**");
        StringAssert.Contains(Read("kit/templates/session-log.md"), "what the player said out of character stays out");
    }

    /// <summary>Every resume ends the last session and starts a new one, and the citation form is stated in the session log template.</summary>
    [TestMethod]
    public void EveryResumeStartsANewSession()
    {
        string resume = Read("kit/skills/dmc-resume-campaign/SKILL.md");
        StringAssert.Contains(resume, "Every resume ends the previous session and starts a fresh one");
        StringAssert.Contains(resume, "has no scenes yet, use it");
        Assert.DoesNotContain("keep using the current one", resume, "a resume must not continue the previous session");
        StringAssert.Contains(Read("kit/templates/session-log.md"), "`sN.M`");
    }

    /// <summary>
    /// A fight is planned with an ending, its objective (plan 064), and fleeing is never an open-ended tool. Plan 068
    /// (issue #370): its budget counts only the party members DMC judges will fight, each at the row for its own level
    /// or CR, not every member present at the party's level.
    /// </summary>
    [TestMethod]
    public void FightsArePlannedWithAnEnding()
    {
        string claude = Read("kit/dm-rules.md");
        StringAssert.Contains(claude, "against the party members who will fight in it. Who will is your call for each encounter; name them in the combat tracker.", "plan 068");
        StringAssert.Contains(claude, "each at the row for its own level or CR (or its base block's CR).", "plan 068");
        Assert.IsFalse(claude.Contains("every party member counted as a character", StringComparison.Ordinal), "plan 068: the old full count is gone");
        Assert.IsFalse(claude.Contains("times the number of characters", StringComparison.Ordinal), "plan 068: the old per-head budget is gone");
        StringAssert.Contains(claude, "**How it ends.** Know before initiative how it ends (its objective won or lost, the enemy fled for good, or caught)");
        StringAssert.Contains(claude, "An enemy that flees, heals or calls for help has a reason and an end you can state; help brings only what the budget counted.");
        StringAssert.Contains(claude, "flee for good");
    }

    /// <summary>
    /// Sheets end with their history, where a sheet's budget stops counting (the resume reads the whole sheet since plan
    /// 381, <see cref="TheResumeReadsEveryPersonWholeSoThePresentLineReadsNothing"/>), and the full save reads by target,
    /// never whole files again.
    /// </summary>
    [TestMethod]
    public void SheetsEndWithTheirHistoryAndTheFullSaveReadsByTarget()
    {
        foreach (string sheet in new[] { "kit/templates/pc-sheet.md", "kit/templates/npc-sheet.md" })
        {
            string last = Regex.Matches(Read(sheet), @"^## (.+)$", RegexOptions.Multiline).Last().Groups[1].Value;
            Assert.AreEqual("History", last, $"{sheet} must end with its History section");
        }
        string save = Read("kit/skills/dmc-campaign-full-save/SKILL.md");
        StringAssert.Contains(save, "with targeted reads");
        StringAssert.Contains(save, "never one Edit per line");
        Assert.DoesNotContain("Read every file this save changed again", save);
    }

    /// <summary>
    /// Spec 030 (issue #286): both sheet templates hold <c>## Wardrobe and keepsakes</c> right before <c>## History</c>,
    /// Looks is what they wear now, the sheet-update skill makes a change of clothes a swap and carries the wardrobe into
    /// a sequel, and migration 009 names the check that holds the shape.
    /// </summary>
    [TestMethod]
    public void SheetsKeepAWardrobeAndAChangeOfClothesIsASwap()
    {
        foreach (string sheet in new[] { "kit/templates/pc-sheet.md", "kit/templates/npc-sheet.md" })
        {
            string text = Read(sheet);
            var headings = Regex.Matches(text, @"^## (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
            Assert.AreEqual("Wardrobe and keepsakes", headings[^2], $"{sheet}: the wardrobe comes right before History");
            StringAssert.Contains(text, "- **Looks** (worn now):", sheet);
            StringAssert.Contains(text, "on the owner's sheet", sheet);
        }
        string update = Read("kit/skills/dmc-character-sheet-update/SKILL.md");
        StringAssert.Contains(update, "A change of clothes moves the old outfit there and the new one to Looks, so nothing is lost");
        StringAssert.Contains(update, "their appearance and their wardrobe and keepsakes go on the sheet itself");
        StringAssert.Contains(Read("kit/migrations/009-wardrobe-and-keepsakes.md"), "checks: [wardrobe-sections-in-place]");
    }

    /// <summary>The rules for messages that are not actions, and for NPCs that must not re-ask, are in the rules.</summary>
    [TestMethod]
    public void MessagesThatAreNotActionsAreHandled()
    {
        string claude = Read("kit/dm-rules.md");
        StringAssert.Contains(claude, "A message that arrives while you are working is a new message");
        StringAssert.Contains(claude, "Nothing said out of character is an action in the game.");
        StringAssert.Contains(claude, "never asks again what was answered");
    }

    /// <summary>Resume and full save never load the feedback folder: play pays nothing in context for feedback once it is written.</summary>
    [TestMethod]
    public void ResumeAndFullSaveDoNotTouchFeedback()
    {
        foreach (string skill in new[] { "dmc-resume-campaign", "dmc-campaign-full-save" })
            Assert.DoesNotContain("feedback/", Read($"kit/skills/{skill}/SKILL.md"), $"{skill} must not load feedback/");
    }

    /// <summary>Tuning DMC happens in one place: only <c>review-feedback</c> files issues or opens PRs; <c>review-transcript</c> only records, and no player skill does either.</summary>
    [TestMethod]
    public void OnlyReviewFeedbackTunesDmc()
    {
        string transcript = Read(".claude/skills/review-transcript/SKILL.md");
        StringAssert.Contains(transcript, "kit/templates/feedback.md");
        StringAssert.Contains(transcript, "review-feedback");
        foreach (string file in MarkdownUnder("kit").Concat(MarkdownUnder(".claude/skills").Where(f => !f.StartsWith(".claude/skills/review-feedback/", StringComparison.Ordinal))))
        {
            Assert.IsFalse(Regex.IsMatch(Read(file), @"\bgh (issue|pr)\b"), $"{file} mentions gh issue or gh pr; only review-feedback acts on feedback");
        }
    }

    /// <summary>
    /// Every path the prompts name under <c>templates/</c>, <c>tools/</c>, <c>.claude/skills/</c> or <c>.docs/</c> exists, so DMC
    /// is never sent to a file that is not there. A bare folder (<c>.docs/</c>) counts as a path too. A prompt of the kit names
    /// the DMC folder's paths: <c>templates/</c> is <c>kit/templates/</c> here and <c>.claude/skills/</c> is <c>kit/skills/</c>, and
    /// it may not name <c>tools/</c> or <c>.docs/</c>, which a DMC folder does not have. The developer prompts name the repository's own.
    /// </summary>
    [TestMethod]
    public void PathsNamedInThePromptsExist()
    {
        var pattern = new Regex(@"(?<![\w/.-])(?:templates|tools|\.claude/skills|\.docs)/[A-Za-z0-9_./-]*");
        foreach (string file in KitPrompts())
        {
            foreach (Match m in pattern.Matches(Read(file)))
            {
                string named = m.Value.TrimEnd('.', '/');
                string inKit = named.StartsWith("templates", StringComparison.Ordinal) ? "kit/" + named
                    : named.StartsWith(".claude/skills", StringComparison.Ordinal) ? "kit/skills" + named[".claude/skills".Length..]
                    : "";
                Assert.IsTrue(inKit.Length > 0 && Path.Exists(Path.Combine(TestEnv.Root, inKit)), $"{file} points at {named}, which a DMC folder does not have ({inKit})");
            }
        }
        foreach (string file in DeveloperPrompts())
        {
            foreach (Match m in pattern.Matches(Read(file)))
            {
                string named = m.Value.TrimEnd('.', '/');
                bool player = named.StartsWith("templates", StringComparison.Ordinal) || named.StartsWith(".claude/skills", StringComparison.Ordinal);
                if (player && file == "README.md")
                    continue; // the README talks to players about their DMC folder: checked by the kit tests above
                if (player && file.StartsWith(".claude/skills/review-", StringComparison.Ordinal))
                    continue;
                Assert.IsTrue(Path.Exists(Path.Combine(TestEnv.Root, named)), $"{file} points at {named}, which does not exist");
            }
        }
    }

    /// <summary>
    /// A new campaign's links live in a Continuity section right after Rules, three lines of <c>none</c>, and the old
    /// Predecessor line is gone (spec 011 FR-001; data-model.md § Continuity section).
    /// </summary>
    [TestMethod]
    public void TheCampaignOptionsTemplateHasTheContinuitySectionAndNoPredecessorLine()
    {
        string text = Read("kit/templates/campaign/player-options.md");
        Assert.DoesNotContain("**Predecessor**", text);
        var lines = text.Split('\n').ToList();
        int rules = lines.IndexOf("## Rules");
        Assert.IsGreaterThanOrEqualTo(0, rules, "the template has no ## Rules section");
        int next = lines.FindIndex(rules + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        Assert.AreEqual("## Continuity", lines[next], "the section after ## Rules is not ## Continuity");
        int end = lines.FindIndex(next + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
        var body = lines.GetRange(next + 1, (end < 0 ? lines.Count : end) - next - 1).Where(l => l.Length > 0).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "- **Continues**: none <!-- a sequel: the closed campaign's folder in adventures/ -->",
            "- **Side campaign of**: none <!-- a campaign played alongside a main one, in its world: that campaign's folder -->",
            "- **Shares a world with**: none <!-- other campaigns in the same world, folders separated by commas -->",
        }, body);
    }

    /// <summary>
    /// The full save works on the active campaign or on the one the skill that called it names, so closing a predecessor
    /// from a sequel's migration never switches the active campaign (spec 011 R13).
    /// </summary>
    [TestMethod]
    public void TheFullSaveTakesTheCampaignItsCallerNames()
    {
        string line = Read("kit/skills/dmc-campaign-full-save/SKILL.md").Split('\n').Single(l => l.StartsWith("The campaign folder is", StringComparison.Ordinal));
        StringAssert.Contains(line, "adventures/.active-campaign");
        StringAssert.Contains(line, "the skill that called this one names");
    }

    /// <summary>
    /// The close skill closes the campaign the skill that called it names, not the active one, leaves the active campaign
    /// as it is, and hands back to its caller; the migrate skill then goes on to its backup. Migration 005 closes a
    /// sequel's predecessor this way (spec 011 R13; both found in quickstart step 6's live run).
    /// </summary>
    [TestMethod]
    public void TheCloseSkillClosesTheCampaignItsCallerNames()
    {
        string text = Read("kit/skills/dmc-close-campaign/SKILL.md").Replace("\r\n", "\n").Replace('\n', ' ');
        StringAssert.Contains(text, "unless the player, or the skill that called this one, named another");
        StringAssert.Contains(text, "`adventures/.active-campaign` stays as it is");
        StringAssert.Contains(text, "go back to that skill where it called this one");
        string migrate = Read("kit/skills/dmc-migrate-campaign/SKILL.md").Replace("\r\n", "\n").Replace('\n', ' ');
        StringAssert.Contains(migrate, "come back here and go on to step 3 for this campaign without asking again");
    }

    /// <summary>
    /// The play rules' line on recall says what each of the four labels a hit can carry means, in that one line
    /// (spec 011 FR-020): who knows a <c>(continues)</c> fact, that a <c>(sequel)</c> fact has not happened yet, and that
    /// a <c>(side)</c> or <c>(world)</c> fact is the world's.
    /// </summary>
    [TestMethod]
    public void ThePlayRulesSayWhatEachRecallLabelMeansInOneLine()
    {
        string line = Read("kit/dm-rules.md").Split('\n').Single(l => l.Contains("dmc recall <campaign> <words>", StringComparison.Ordinal));
        StringAssert.Contains(line, "A `(continues)` hit is known to those who were there");
        StringAssert.Contains(line, "a `(sequel)` hit has not happened yet");
        StringAssert.Contains(line, "a `(side)` or `(world)` hit is a fact of the world");
    }

    [TestMethod]
    public void ANewCampaignGetsEveryFileTheRulesDescribeAndNoPromptIsEmpty()
    {
        string campaign = Path.Combine(TestEnv.Root, "kit", "templates", "campaign");
        foreach (string name in new[] { "player-options.md", "game-state.md", "story/canon.md", "story/summary.md", "story/dm-notes.md", "records/minor-npcs.json" })
            Assert.IsTrue(File.Exists(Path.Combine(campaign, name)), $"kit/templates/campaign/{name} is missing");
        foreach (string folder in new[] { "maps", "story/sessions" })
            Assert.IsTrue(Directory.Exists(Path.Combine(campaign, folder)), $"kit/templates/campaign/{folder}/ is missing");
        foreach (string file in PromptFiles())
            Assert.IsFalse(string.IsNullOrWhiteSpace(Read(file)), $"{file} is empty");
    }

    /// <summary>
    /// The Python scripts and the two dice rollers are gone (Phase 6 of #3). Nothing DMC reads as instructions or
    /// settings, and nothing that tests play, may still send it to them.
    /// </summary>
    [TestMethod]
    public void NothingStillPointsAtTheOldScripts()
    {
        string[] files = [.. PromptFiles(), KitSettings, DevSettings, ".gitignore", ".github/workflows/tests.yml", ".github/workflows/release.yml"];
        // The deleted files, and the library and installer they needed. The one mention allowed is the .gitignore rule for
        // the scripts/.pylib/ folder an older checkout may still hold.
        var old = new Regex(@"map_render|pdf_extract|transcript_digest|context_check\.py|roll\.ps1|roll\.sh|requirements\.txt|test_\w+\.py|pymupdf|\.pylib|pip install",
            RegexOptions.IgnoreCase);
        foreach (string file in files)
        {
            string text = file == ".gitignore" ? Read(file).Replace("\nscripts/.pylib/\n", "\n") : Read(file);
            var hit = old.Match(text);
            Assert.IsFalse(hit.Success, $"{file} still names {hit.Value}");
        }
    }

    /// <summary>The launchers are gone and stay gone: <c>play.ps1</c> and <c>play.sh</c> are not back at the repository's root (FR-020).</summary>
    [TestMethod]
    public void TheLaunchersAreGone()
    {
        Assert.IsFalse(File.Exists(Path.Combine(TestEnv.Root, "play.ps1")));
        Assert.IsFalse(File.Exists(Path.Combine(TestEnv.Root, "play.sh")));
    }

    // ---------- dmc lookup and dmc recall in the play rules (spec 009) ----------

    /// <summary>
    /// The line count of <c>kit/dm-rules.md</c>, which spec 009 (FR-022) let grow by two and which spec 013 (FR-028) holds
    /// at what it was; spec 014 (FR-008) adds no line. Spec 055 rewrote the file and lowers the cap to its new length.
    /// Every always-loaded line is paid in every exchange of every session.
    /// </summary>
    const int DmRulesLines = 210;

    /// <summary>
    /// The byte cap of <c>kit/dm-rules.md</c>: spec 013 (FR-028) held it at 30,043; spec 014 (FR-008, at most 593)
    /// raised it by 588 to the file's size once "yes, and" and "no, but" landed (about 179 more tokens per turn); and
    /// spec 015 (FR-008, at most 300) raised it by 283 for the jump offer in § Narration (about 71 more tokens per turn);
    /// and spec 016 (FR-027, the measured amount) raised it by 1,608 for the clauses of the feedback round of #181, each
    /// on an existing line (about 402 more tokens per turn); and spec 017 (FR-009) lowered it by 12: 16 when the fallback
    /// for a missing <c>dmc</c> went, less 4 when its review named a missing <c>dmc</c> as one not found or that will
    /// not start. Spec 022 (FR-004) kept it: the Present-line read of a sheet names the play card (+33), " as before"
    /// left the recall fallback (-10) and ": it is closed for good" the closed-campaign rule (-23). Spec 035 (FR-008) kept it: the
    /// module-world bullet is paid for by cuts in the same section, leaving the file at 32,503 bytes. Spec 038 (FR-006) kept it:
    /// the inference rule (+216) is paid for by cuts that change no instruction (-192) and 24 of the 31 bytes left
    /// under the cap, leaving the file at 32,503 bytes. Spec 055 rewrote the file at 31,069 bytes and lowers the cap to that.
    /// Spec 056 lowers it by 9: the in-world date's "(Harptos, no weekday)" became "(no weekday)", as the campaign's
    /// <c>calendar.json</c> names its calendar. Spec 062 (issue #338) raises it by 134 for source 1, what happened in
    /// play, against a copied stat block (+131), and its heading (+3), less 3 for "5e" leaving source 3 (about 34 more
    /// tokens per turn).
    /// Plan 058 adds 88 bytes pointing to <c>story/secrets.json</c> (the dm-notes row and the "Say only what the listener
    /// could know" bullet), leaving the file at 31,282.
    /// Plan 063 (issue #358) raises it by 197: the word "encounter" in the word list (+145) and the Beat and Encounter
    /// lines at a scene's end (+52), leaving the file at 31,479.
    /// Plan 064 (issue #359) raises it by 358: § Combat encounters' boss phase (item 1), budget exceptions (item 2) and
    /// type and objective from <c>dmc-plan-encounter</c> (item 4), and § Fun first's boss-battle exception, leaving the
    /// file at 31,837 (about 90 more tokens per turn).
    /// Plan 067 (issue #367) raises it by 88: the first-attack "no, but" is given with no roll and never in that NPC's
    /// boss battle or a module's climax, leaving the file at 31,925 (about 22 more tokens per turn).
    /// Plan 068 (issue #370) raises it by 70: § Combat encounters sizes against the members DMC judges will fight, named
    /// in the combat tracker, each at the budget row for its own level or CR, leaving the file at 31,995 (about 18 more
    /// tokens per turn).
    /// Plan 182 (issue #182) raises it by 42: a new fact about a place with a record goes to its record in
    /// <c>places/</c> (+56), and the time-and-distance line no longer names canon (-14), leaving the file at 32,037.
    /// Plan 381 (issue #383) lowers it by 303: the resume reads every sheet whole, so the Present-line read of a sheet and
    /// "read the rest of the sheet" go, and the recall line no longer says resume does not load the sheets, leaving the
    /// file at 31,734 (about 76 fewer tokens per turn).
    /// </summary>
    const int DmRulesBytesAllowed = 31_734;

    /// <summary>
    /// The always-loaded rules stay within their caps: the line count spec 013 FR-028 set, and the bytes spec 014 FR-008 set.
    /// </summary>
    [TestMethod]
    public void TheAlwaysLoadedRulesStayAtTheirLineAndByteCaps()
    {
        string rules = Read("kit/dm-rules.md");
        int lines = rules.TrimEnd('\n').Split('\n').Length;
        Assert.IsLessThanOrEqualTo(DmRulesLines, lines, $"kit/dm-rules.md has {lines} lines; spec 013 FR-028 allows at most {DmRulesLines}");
        int bytes = System.Text.Encoding.UTF8.GetByteCount(rules);
        Assert.IsLessThanOrEqualTo(DmRulesBytesAllowed, bytes, $"kit/dm-rules.md is {bytes} bytes; specs 014 to 022 allow at most {DmRulesBytesAllowed}");
    }

    /// <summary>
    /// Plan 381 (issue #383): resume step 2.5 (item 5 of the resume skill's § 2) reads every sheet and record whole, the
    /// <c>-history</c> archives excepted, so spec 022's rule for the Present line (read a sheet through its play card before
    /// adding its person) and the rule to read the rest of a sheet later are gone from <c>kit/dm-rules.md</c>.
    /// </summary>
    [TestMethod]
    public void TheResumeReadsEveryPersonWholeSoThePresentLineReadsNothing()
    {
        string rules = Read("kit/dm-rules.md");
        Assert.DoesNotContain("Before you add someone to the Scene's Present line", rules, "plan 381: the resume has read every sheet");
        Assert.DoesNotContain("read the rest of the sheet", rules, "plan 381: the resume has read the whole sheet");
        string read = SectionOf(Read("kit/skills/dmc-resume-campaign/SKILL.md"), "2. Read, in this order");
        string step = read.Split('\n').Single(l => l.StartsWith("5. ", StringComparison.Ordinal));
        StringAssert.StartsWith(step, "5. Every person: Read each file in `character-sheets/` and `records/` whole", "plan 381");
        StringAssert.Contains(step, "except the `-history` archives", "plan 381: archives are searched, not read");
        Assert.DoesNotContain("Play card", step, "plan 381: no sheet is read only to its card");
        Assert.DoesNotContain("Present line", step, "plan 381: no choice by who is in the scene");
    }

    /// <summary>
    /// Spec 015 FR-007: § Narration of <c>kit/dm-rules.md</c> offers the jump once a scene's point has landed, judged by
    /// the break test of § Compaction and long sessions, which it points at instead of copying.
    /// </summary>
    [TestMethod]
    public void NarrationOffersTheJumpByTheBreakTest()
    {
        string narration = SectionOf(Read("kit/dm-rules.md"), "Narration");
        StringAssert.Contains(narration, "(\"Skip to the morning?\")", "spec 015 FR-007");
        StringAssert.Contains(narration, "(the break test, § Compaction and long sessions)", "spec 015 FR-007, FR-010");
    }

    /// <summary>
    /// Spec 014 (FR-001, FR-002): § Fun first of <c>kit/dm-rules.md</c> names "yes, and" and "no, but" as techniques, so a
    /// later cut to the always-loaded rules cannot drop them silently. Plan 067 (issue #367): the first-attack "no, but"
    /// is given with no roll, and never in that NPC's boss battle.
    /// </summary>
    [TestMethod]
    public void FunFirstNamesYesAndAndNoBut()
    {
        string rules = Read("kit/dm-rules.md");
        int start = rules.IndexOf("\n## Fun first\n", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, "kit/dm-rules.md has a § Fun first");
        int end = rules.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        string section = end < 0 ? rules[start..] : rules[start..end];
        StringAssert.Contains(section, "\"yes, and\"", "spec 014 FR-001");
        StringAssert.Contains(section, "\"no, but\"", "spec 014 FR-002");
        StringAssert.Contains(section, "\"no, but\", with no roll", "plan 067");
        StringAssert.Contains(section, "never in their boss battle (`dmc-plan-encounter`) or the module's climax", "plan 067");
    }

    /// <summary>
    /// Plan 064 (issue #359): § Combat encounters of <c>kit/dm-rules.md</c> sends an encounter to <c>dmc-plan-encounter</c>,
    /// that skill names all 8 types and 12 objectives, and the Arc plan template shows the Mix line's encounter tag, so a
    /// later cut cannot drop them silently.
    /// </summary>
    [TestMethod]
    public void EncountersHaveTypesAndObjectives()
    {
        string rules = Read("kit/dm-rules.md");
        int start = rules.IndexOf("\n## Combat encounters\n", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, "kit/dm-rules.md has a § Combat encounters");
        int end = rules.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        StringAssert.Contains(end < 0 ? rules[start..] : rules[start..end], "`dmc-plan-encounter`", "plan 064");

        string skill = Read("kit/skills/dmc-plan-encounter/SKILL.md");
        foreach (string name in new[]
        {
            "Skirmish", "Ambush", "Targeted strike", "Horde", "Elite team", "Stomping ground", "Boss battle", "Puzzle",
            "Deathmatch", "Stop the ritual", "Daring escape", "Hold the fort", "Waves", "Save the NPC", "Sabotage", "Escort",
            "Base defense", "Grab and go", "Peacemakers", "The arrest",
        })
            StringAssert.Contains(skill, $"**{name}.**", $"plan 064: {name}");

        StringAssert.Contains(Read("kit/templates/campaign/story/dm-notes.md"), "`crisis: boss battle, stop the ritual`", "plan 064");
    }

    /// <summary>
    /// Spec 035 (issue #215, constitution Dungeon Master 3): § Running a published module keeps the party in the module's
    /// world, turned back in the fiction and never by an out-of-character no, with its monsters and encounters from the
    /// module and the rest from it first; and <c>dmc-new-campaign</c> step 4a keeps the world's character after the module
    /// ends and offers the player another setting. A later cut to the always-loaded rules cannot drop them silently.
    /// </summary>
    [TestMethod]
    public void AModuleCampaignStaysInItsModulesWorld()
    {
        string module = SectionOf(Read("kit/dm-rules.md"), "Running a published module");
        StringAssert.Contains(module, "**Leave the script, not the world.**", "spec 035 FR-001");
        StringAssert.Contains(module, "A party leaving its world turns back for a safe in-world reason", "spec 035 FR-002");
        StringAssert.Contains(module, "never an out-of-character no; a border the module closes holds.", "spec 035 FR-002, FR-003");
        StringAssert.Contains(module, "Monsters and encounters are the module's; NPCs, species, spells and abilities come from it first, then core rules or another module; invent only a minor NPC none of its fit.", "spec 035 FR-004, FR-005");
        Assert.IsFalse(module.Contains("improvise in keeping with it", StringComparison.Ordinal), "spec 035 FR-001: the old line that let play leave the world is back");
        string arc = SectionOf(Read("kit/skills/dmc-new-campaign/SKILL.md"), "4a. Designing the arc");
        StringAssert.Contains(arc, "**After a module.**", "spec 035 FR-006");
        StringAssert.Contains(arc, "to take the characters to another setting (`dmc-close-campaign`, then a sequel, § 1c)", "spec 035 FR-007");
        StringAssert.Contains(arc, "a few newcomers fit, a world overrun by them does not.", "spec 035 FR-006");
    }

    /// <summary>
    /// Spec 062 (issue #338): a stat block copied into the campaign files from the module or the rules loses to its
    /// source unless the copy names what play changed, source 3 names no edition family, and the Opposition table's
    /// template asks for a block's name and source, in full only if invented or changed.
    /// </summary>
    [TestMethod]
    public void ALookedUpStatBlockBeatsACopyInTheFiles()
    {
        string accuracy = SectionOf(Read("kit/dm-rules.md"), "Accuracy and consistency");
        StringAssert.Contains(accuracy, "1. **What happened in play.** If the files say what happened in play, that is what is true. A stat block copied from the module or the rules is not: the source wins, unless the copy names what play changed.", "spec 062 A");
        StringAssert.Contains(accuracy, "3. **The rules** in the edition named in `player-options.md`.", "spec 062 A2");
        string notes = Read("kit/templates/campaign/story/dm-notes.md");
        StringAssert.Contains(notes, "| Stat block (name and source; in full only if invented or changed) |", "spec 062 B");
        Assert.IsFalse(notes.Contains("Stat block (AC, HP, attacks)", StringComparison.Ordinal), "spec 062 B: the template asks for a full copy again");
    }

    /// <summary>
    /// Spec 038 (issue #261): § Accuracy and consistency is the one home of what an inference is. A line marked
    /// <c>(inference)</c> is a guess, not a fact, so DMC neither narrates it as settled nor builds on it, and what DMC
    /// infers and play never settled is written only so marked. <c>dmc-update-game-state</c> points at that home instead
    /// of keeping a rule of its own, and the design rule in <c>.docs/architecture.md</c> says the same.
    /// </summary>
    [TestMethod]
    public void AnInferenceIsAGuessNotAFact()
    {
        string accuracy = SectionOf(Read("kit/dm-rules.md"), "Accuracy and consistency");
        StringAssert.Contains(accuracy, "A line marked `(inference)` is a guess: never narrate it as settled or build on it; ask, or keep it vague.", "spec 038 FR-001, FR-002");
        StringAssert.Contains(accuracy, "Write what you infer and play never settled (who slept, what someone is like) only so marked, or not at all.", "spec 038 FR-003");
        string gameState = Read("kit/skills/dmc-update-game-state/SKILL.md");
        StringAssert.Contains(gameState, "is marked `(inference)` or left out, as CLAUDE.md § Accuracy and consistency says", "spec 038 FR-004");
        Assert.IsFalse(gameState.Contains("marked as an inference", StringComparison.Ordinal), "spec 038 FR-004: the skill's own wording of the rule is back");
        StringAssert.Contains(Read(".docs/architecture.md"), "A line marked `(inference)` (a record's source `inference`) is DMC's guess, not a fact", "spec 038 FR-005");
    }

    /// <summary>
    /// The text of one <c>## </c> section of a markdown file, from its heading to the next <c>## </c> heading, comments
    /// included; fails the test when the file has no such section.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="heading">The heading's words, without the <c>## </c>.</param>
    static string SectionOf(string text, string heading)
    {
        int start = text.IndexOf($"\n## {heading}\n", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, $"a ## {heading} section");
        int end = text.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    /// <summary>
    /// Spec 015 (FR-002, FR-004 to FR-006): the template's Arc plan comment names the Five Commandments and points at
    /// <c>dmc-new-campaign</c> step 4a, and asks for a session budget per stage and milestones with an equivalent; its
    /// Antagonists comment asks for each next move, timed in sessions. Plan 053: it also asks for grim portents, and the
    /// Secrets comment for three clues.
    /// </summary>
    [TestMethod]
    public void TheDmNotesTemplatePlansArcsOnAStructureAndTimesAntagonistsInSessions()
    {
        string template = Read("kit/templates/campaign/story/dm-notes.md");
        string arc = SectionOf(template, "Arc plan");
        StringAssert.Contains(arc, "Five Commandments", "spec 015 FR-002");
        StringAssert.Contains(arc, "`dmc-new-campaign` step 4a", "spec 015 FR-002");
        StringAssert.Contains(arc, "about 4 sessions", "spec 015 FR-006");
        StringAssert.Contains(arc, "or a victory of the same weight", "spec 015 FR-005");
        StringAssert.Contains(SectionOf(template, "Antagonists"), "next move", "spec 015 FR-004");
        StringAssert.Contains(SectionOf(template, "Antagonists"), "grim portents", "plan 053");
        StringAssert.Contains(SectionOf(template, "Secrets"), "at least three clues", "plan 053");
    }

    /// <summary>
    /// Spec 015 FR-001: <c>dmc-new-campaign</c> carries the arc guidance in step 4a, on the Five Commandments and the
    /// Hero's Journey, and step 4 points to it. Plan 053: step 4a groups its frameworks into narrative, campaign and
    /// dungeon kinds, then Running the plan, and names the three-act structure.
    /// </summary>
    [TestMethod]
    public void NewCampaignCarriesTheArcGuidanceInStepFourA()
    {
        string skill = Read("kit/skills/dmc-new-campaign/SKILL.md");
        string guidance = SectionOf(skill, "4a. Designing the arc");
        StringAssert.Contains(guidance, "Five Commandments", "spec 015 FR-001");
        StringAssert.Contains(guidance, "Hero's Journey", "spec 015 FR-001");
        foreach (string kind in new[] { "Narrative frameworks", "Campaign frameworks", "Dungeon frameworks", "Running the plan" })
            StringAssert.Contains(guidance, $"\n### {kind}\n", "plan 053: step 4a groups the frameworks by kind");
        StringAssert.Contains(guidance, "three-act structure", "plan 053");
        StringAssert.Contains(SectionOf(skill, "4. The world behind the curtain"), "step 4a", "step 4 points at step 4a");
    }

    /// <summary>
    /// Spec 015 FR-003 to FR-006, FR-010: the full save's arc check plans and revises by <c>dmc-new-campaign</c> step 4a,
    /// which it points at instead of copying, and checks pace and the antagonists' clocks, in the contract's order.
    /// </summary>
    [TestMethod]
    public void TheFullSaveRevisesByStepFourAAndChecksPaceAndClocks()
    {
        string save = SectionOf(Read("kit/skills/dmc-campaign-full-save/SKILL.md"), "5. DM notes");
        StringAssert.Contains(save, "`dmc-new-campaign` step 4a", "spec 015 FR-003, FR-010");
        string[] order = ["**Arc plan.**", "**Revise.**", "**Pace.**", "**Clocks.**", "**Mix.**", "**Progression.**", "**Promises.**"];
        int[] at = [.. order.Select(b => save.IndexOf(b, StringComparison.Ordinal))];
        Assert.IsFalse(at.Any(i => i < 0), $"step 5 has every check: {string.Join(", ", order)}");
        CollectionAssert.AreEqual(at.Order().ToArray(), at, "the checks run in the contract's order");
        StringAssert.Contains(save, "or a victory of the same weight", "spec 015 FR-005");
        StringAssert.Contains(save, "`Show next session:`", "spec 015 FR-004");
        Assert.DoesNotContain("word for word", save, "the rules of a revision live in step 4a only (FR-010)");
    }

    [TestMethod]
    public void ThePlayRulesNameRecallAndLookupAndKeepTheFallback()
    {
        string rules = Read("kit/dm-rules.md");
        StringAssert.Contains(rules, "`dmc recall <campaign> <words>`", "the rules say how to recall a fact (FR-020)");
        StringAssert.Contains(rules, "`dmc lookup rules <entry>`", "the rules say how to look a rules entry up (FR-020)");
        StringAssert.Contains(rules, "`dmc lookup <module> <heading>`", "the rules say how to look a module section up (FR-020)");
        StringAssert.Contains(rules, "`dmc recall` does not hold it, read its sheet", "a recall that finds nothing is still followed by the sheet and a search (FR-021; spec 017 FR-004)");
        StringAssert.Contains(rules, "a fact not found is not a fact denied", "not found is not untrue (FR-021)");
        StringAssert.Contains(Read("kit/skills/dmc-setup-rules/SKILL.md"), "`dmc lookup rules <entry>`");
    }

    /// <summary>
    /// Spec 009 FR-020a, as spec 012 FR-016 and plan 381 amend it: the resume and the full save use lookup only in the
    /// resume's module item (step 9, Phase C), and recall nowhere: the resume reads canon whole and then each place record
    /// (step 7), where from spec 013 to plan 381 it ran <c>dmc recall &lt;campaign&gt; --scene</c>, which no kit prompt names now.
    /// </summary>
    [TestMethod]
    public void TheResumeAndTheFullSaveUseNoRecallAndLookupOnlyForTheModule()
    {
        foreach (string skill in new[] { "kit/skills/dmc-resume-campaign/SKILL.md", "kit/skills/dmc-campaign-full-save/SKILL.md" })
        {
            string text = string.Join('\n', Read(skill).Split('\n').Where(l => !l.StartsWith("9. If `module-progress.md` exists", StringComparison.Ordinal)));
            Assert.DoesNotContain("dmc lookup", text, $"{skill}: only the module read uses lookup (spec 012 FR-016)");
            Assert.DoesNotContain("dmc recall", text, $"{skill}: canon is read whole (plan 381)");
        }
        string canon = Read("kit/skills/dmc-resume-campaign/SKILL.md").Split('\n').Single(l => l.StartsWith("7. `story/canon.md`", StringComparison.Ordinal));
        StringAssert.StartsWith(canon, "7. `story/canon.md` whole (in parts by line range if the Read tool says it is too large)", "plan 381");
        StringAssert.Contains(canon, "then each `places/*.json` whole", "plan 381, the maintainer's Q4");
        foreach (string file in KitPrompts())
            Assert.DoesNotContain("--scene", Read(file), $"{file} names dmc recall's --scene, gone since plan 381");
    }

    [TestMethod]
    public void TheResumeReadsTheModulePointersHeadingsWithLookup()
    {
        string step = Read("kit/skills/dmc-resume-campaign/SKILL.md").Split('\n').Single(l => l.StartsWith("9. If `module-progress.md` exists", StringComparison.Ordinal));
        StringAssert.Contains(step, "`dmc lookup modules/<module>/chapters/NN-title.md <heading>`", "spec 012 FR-001");
        StringAssert.Contains(step, "and nothing else of the module", "spec 012 FR-001");
        StringAssert.Contains(step, "the nearest heading", "spec 012 FR-003");
        StringAssert.Contains(Read("kit/templates/module-progress.md"), "chapters/NN-title.md § <the area's heading>", "spec 012 FR-002");
        StringAssert.Contains(Read("kit/dm-rules.md"), "point \"Digest to read before continuing\" at the area the party is in", "spec 012 FR-002");
        StringAssert.Contains(step, "a line that starts `none` names no digest", "spec 012 FR-003: as dmc size reads it");
    }

    [TestMethod]
    public void TheRulesSayWhatToDoWhenALookupInPlayFindsNoHeading() =>
        StringAssert.Contains(Read("kit/dm-rules.md"),
            "If no heading matches, try the nearest one it lists, then Grep the module's files (never read one whole)",
            "spec 012 FR-015");

    [TestMethod]
    public void TheIngestSkillAsksForOneHeadingPerEntryAndRunsTheModuleCheck()
    {
        string skill = Read("kit/skills/dmc-ingest-module/SKILL.md");
        StringAssert.Contains(skill, "each under a heading of its own, `## NN. Name (PDF n)`", "spec 012 FR-005: areas");
        StringAssert.Contains(skill, "one heading each, `### Name (PDF n)`", "spec 012 FR-005: a chapter's NPCs");
        StringAssert.Contains(skill, "Every stat block, NPC, item, spell, rule, player option and handout gets a heading of its own", "spec 012 FR-005");
        StringAssert.Contains(SkillSection("kit/skills/dmc-ingest-module/SKILL.md", 5), "Run `dmc module check <module>`", "spec 012 FR-010");
        StringAssert.Contains(SkillSection("kit/skills/dmc-ingest-module/SKILL.md", 6), "only once `dmc module check` prints nothing", "spec 012 FR-010");
    }

    // ---------- dmc size and the size rules ----------

    /// <summary>The text of one numbered section (<c>## N. ...</c>) of a skill, up to the next numbered section.</summary>
    /// <param name="file">The skill, relative to the repository root.</param>
    /// <param name="number">The section's number.</param>
    static string SkillSection(string file, int number)
    {
        string text = Read(file);
        int start = text.IndexOf($"\n## {number}.", StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, $"{file} has no section {number}");
        int end = text.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    /// <summary>
    /// <c>dmc size</c> follows the read rules of <c>dmc-resume-campaign</c> § 2 in its own code (<c>ReadSet</c>); every marker
    /// that code relies on must still be in § 2 word for word, so a change to the rules fails here until the code follows.
    /// </summary>
    [TestMethod]
    public void ResumeStepTwoStillHoldsEveryMarkerDmcSizeReads()
    {
        string section = SkillSection("kit/skills/dmc-resume-campaign/SKILL.md", 2);
        foreach (string marker in ReadSet.Markers)
            StringAssert.Contains(section, marker, $"dmc-resume-campaign § 2 no longer says \"{marker}\", which dmc size's ReadSet relies on");
    }

    /// <summary>Canon's limit is measured in tokens by <c>dmc size</c>: no kit prompt counts canon's lines any more.</summary>
    [TestMethod]
    public void NoKitRuleCountsCanonInLines()
    {
        foreach (string file in KitPrompts())
        {
            string text = Read(file);
            Assert.DoesNotContain("230", text, $"{file} still states the old 230-line canon limit");
            Assert.DoesNotContain("pattern `^`, count mode", text, $"{file} still counts lines with Grep");
        }
    }

    /// <summary>A size target written in lines or words.</summary>
    [GeneratedRegex(@"about \d+ (lines|words)", RegexOptions.IgnoreCase)]
    private static partial Regex LineOrWordTarget();

    /// <summary>Every size rule is measured the same way, in tokens by <c>dmc size</c>: no kit prompt states one in lines or words (SC-006).</summary>
    [TestMethod]
    public void NoSizeRuleInTheKitIsInLinesOrWords()
    {
        foreach (string file in KitPrompts())
        {
            var match = LineOrWordTarget().Match(Read(file));
            Assert.IsFalse(match.Success, $"{file} states a size in lines or words (\"{match.Value}\"): name the check dmc size makes instead");
        }
    }

    /// <summary>The resume and the full save run the play form of <c>dmc size</c>, and <c>review-transcript</c> the full report of a DMC folder.</summary>
    [TestMethod]
    public void TheResumeAndTheFullSaveRunDmcSizeCheck()
    {
        StringAssert.Contains(SkillSection("kit/skills/dmc-resume-campaign/SKILL.md", 2), "`dmc size <campaign> --check`");
        StringAssert.Contains(SkillSection("kit/skills/dmc-campaign-full-save/SKILL.md", 7), "`dmc size <campaign> --check`");
        StringAssert.Contains(Read(".claude/skills/review-transcript/SKILL.md"), "dmc size --folder");
    }

    /// <summary>
    /// The budgets live in <c>Budgets</c>; <c>.docs/campaign-files.md</c> lists them for readers and the reference repeats the
    /// thresholds, so this keeps both copies equal to the code (a number changed in one place only fails here).
    /// </summary>
    [TestMethod]
    public void TheDocumentedBudgetsEqualTheCode()
    {
        static string N(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        string files = Read(".docs/campaign-files.md");
        (string What, int Value)[] rows =
        [
            ("`game-state.md`", Budgets.GameState),
            ("`story/dm-notes.md`", Budgets.DmNotes),
            ("its About this player section", Budgets.DmNotesAboutThePlayer),
            ("its Arc plan section", Budgets.DmNotesArcPlan),
            ("`story/summary.md`", Budgets.Summary),
            ("a PC's sheet, down to its history", Budgets.PcSheet),
            ("any other sheet, down to its history", Budgets.OtherSheet),
            ("a companion's sheet, through its play card", Budgets.PlayCard),
            ("`story/canon.md`: a full save archives above", Budgets.CanonLimit),
            ("`story/canon.md`: a full save archives down to", Budgets.CanonArchiveMark),
            ("`legacy.md`", Budgets.Legacy),
        ];
        foreach (var (what, value) in rows)
            StringAssert.Contains(files, $"| {what} | {N(value)} |", $"campaign-files.md must list {what} at {N(value)}, as Budgets does");
        foreach (string doc in new[] { ".docs/campaign-files.md", ".docs/dmc-reference.md" })
        {
            string text = Read(doc);
            StringAssert.Contains(text, $"{N(Budgets.NearCapTokens)} tokens of Read cost or {N(Budgets.NearCapLines)} lines", doc);
            StringAssert.Contains(text, $"Prices, debts and promises section over {N(Budgets.CanonPricesSection)}", doc);
            StringAssert.Contains(text, $"lines over {Budgets.LongLineCharacters} characters", doc);
        }
    }

    /// <summary>
    /// Spec 021 FR-001: every token figure comes from <c>Measurement.Tokens</c>, the one home of the measure, so no code
    /// under <c>src/</c> divides a byte count or a length by 4 to get tokens, as eleven places once did.
    /// </summary>
    [TestMethod]
    public void NoCodeDividesBytesIntoTokens()
    {
        var division = new System.Text.RegularExpressions.Regex(@"(Bytes|Length)\)?\s*/\s*4\b|Sum\([^)]*Bytes[^)]*\)\s*/\s*4\b");
        var found = Directory.EnumerateFiles(Path.Combine(TestEnv.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => division.IsMatch(l.Text))
            .Select(l => $"{Path.GetRelativePath(TestEnv.Root, l.File)}:{l.Line}: {l.Text.Trim()}")
            .ToList();
        Assert.IsEmpty(found, "use Measurement.Tokens: " + string.Join("; ", found));
    }

    /// <summary>
    /// The legacy template (spec 011 FR-025, data-model.md § Legacy file): its header, the Written line <c>dmc</c> reads,
    /// the section of changes, and its guidance in an HTML comment, which costs nothing when another campaign reads the
    /// file.
    /// </summary>
    [TestMethod]
    public void TheLegacyTemplateHasItsHeaderWrittenLineSectionAndCommentedGuidance()
    {
        string text = Read("kit/templates/legacy.md");
        StringAssert.StartsWith(text, "# Legacy of");
        StringAssert.Contains(text, "\n- **Written**: session ");
        Assert.AreEqual(3, Dmc.Campaign.CampaignLinks.WrittenSession(text.Replace("session N", "session 3")), "dmc reads the template's Written line");
        StringAssert.Contains(text, "\n## What changed in the world\n");
        string guidance = text[text.IndexOf("<!--", StringComparison.Ordinal)..];
        StringAssert.Contains(guidance, "-->");
        StringAssert.Contains(guidance, "sN.M");
    }

    /// <summary>
    /// The full save acts on both legacy lines of its <c>dmc size --check</c> (contracts/prompts.md, PR 3): it brings
    /// <c>legacy.md</c> up to date from the template on <c>legacy due</c>, folds each legacy a <c>legacy:</c> line names,
    /// and keeps the Legacies folded line in step 1; the resume reads each legacy a <c>legacy:</c> line names; and the
    /// closing save, which leaves every other <c>dmc size</c> line, acts on these.
    /// </summary>
    [TestMethod]
    public void TheSkillsActOnTheLegacyLines()
    {
        string save = Read("kit/skills/dmc-campaign-full-save/SKILL.md");
        StringAssert.Contains(save, "`legacy due:`");
        StringAssert.Contains(save, "`legacy:`");
        StringAssert.Contains(save, "templates/legacy.md");
        StringAssert.Contains(save, "Legacies folded");
        StringAssert.Contains(SkillSection("kit/skills/dmc-resume-campaign/SKILL.md", 2), "`legacy:`");
        StringAssert.Contains(Read("kit/skills/dmc-close-campaign/SKILL.md"), "`legacy due:`");
    }
}
