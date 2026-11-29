using System.Text.Json.Nodes;
using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// Spec 044: a fork-mode arm may be a kit folder, laid over the copy's generated files before each of its runs, with
/// its rules and skills given to the history the run resumes, and checked by the pilot. Invented files only.
/// </summary>
[TestClass]
public sealed class KitArmTests
{
    /// <summary>The DMC folder's own skill text.</summary>
    const string Released = "---\nname: dmc-save\ndescription: Save.\n---\n\n# Save\n\nWrite the lines.\n";

    /// <summary>The kit's version of the same skill.</summary>
    const string Changed = "---\nname: dmc-save\ndescription: Save.\n---\n\n# Save\n\nWrite only lines with a source.\n";

    /// <summary>
    /// Gives the fixture's DMC folder a generated <c>dmc-save</c> skill and settings, and the trial a kit arm
    /// <c>treatment</c> (rules, settings and the changed skill) beside the control's rules file.
    /// </summary>
    /// <param name="f">The fixtures.</param>
    static string WriteKitTrial(SlipTestFixtures f)
    {
        Directory.CreateDirectory(Path.Combine(f.Folder, ".claude", "skills", "dmc-save"));
        File.WriteAllText(Path.Combine(f.Folder, ".claude", "skills", "dmc-save", "SKILL.md"), Released);
        Directory.CreateDirectory(Path.Combine(f.Folder, ".claude", "skills", "dmc-other"));
        File.WriteAllText(Path.Combine(f.Folder, ".claude", "skills", "dmc-other", "SKILL.md"), "---\nname: dmc-other\n---\nOther.\n");
        File.WriteAllText(Path.Combine(f.Folder, ".claude", "settings.json"), "{\"released\":true}");
        string kit = Path.Combine(f.Work, "arms", "kit");
        Directory.CreateDirectory(Path.Combine(kit, "skills", "dmc-save"));
        File.WriteAllText(Path.Combine(kit, "dm-rules.md"), "# Kit rules\n");
        File.WriteAllText(Path.Combine(kit, "settings.json"), "{\"kit\":true}");
        File.WriteAllText(Path.Combine(kit, "skills", "dmc-save", "SKILL.md"), Changed);
        f.WriteTrial(arms: new JsonObject { ["control"] = "arms/control.md", ["treatment"] = "arms/kit" });
        return kit;
    }

    /// <summary>A skill load as Claude Code records it.</summary>
    /// <param name="folder">The folder the session runs in.</param>
    /// <param name="body">The skill's body.</param>
    static string LoadText(string folder, string body) => $"{ArmKit.SkillHeader}{Path.Combine(folder, ".claude", "skills", "dmc-save")}\n\n{body}";

    /// <summary>A kit arm's runs see its rules, settings and skills in the copy, a skill it leaves out as the DMC folder has it, and the other arm's runs see the DMC folder's files (FR-002).</summary>
    [TestMethod]
    public void AKitArmsRunsSeeItsKitInTheCopyAndTheOtherArmsSeeTheDmcFolders()
    {
        using var f = new SlipTestFixtures();
        WriteKitTrial(f);
        var seen = new List<(string Rules, string Skill, string Other, string Settings)>();
        var fake = new FakeClaude(f.ClaudeHome)
        {
            OnRun = cwd => seen.Add((
                File.ReadAllText(Path.Combine(cwd, "CLAUDE.md")),
                File.ReadAllText(Path.Combine(cwd, ".claude", "skills", "dmc-save", "SKILL.md")),
                File.ReadAllText(Path.Combine(cwd, ".claude", "skills", "dmc-other", "SKILL.md")),
                File.ReadAllText(Path.Combine(cwd, ".claude", "settings.json")))),
        };
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var (code, output, error) = f.Run(fake, "run");
        Assert.AreEqual(0, code, error);
        Assert.HasCount(4, seen);
        Assert.HasCount(2, seen.Where(s => s is { Rules: "# Kit rules\n", Skill: Changed, Settings: "{\"kit\":true}" }));
        Assert.HasCount(2, seen.Where(s => s is { Rules: "# Control rules\n", Skill: Released, Settings: "{\"released\":true}" }));
        Assert.IsTrue(seen.All(s => s.Other.Contains("Other.", StringComparison.Ordinal)), "a skill the kit leaves out stays the DMC folder's");
        StringAssert.Contains(output, "treatment 1:");
        Assert.HasCount(2, output.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Contains(" treatment ", StringComparison.Ordinal) && l.EndsWith(", 0 skill loads replaced", StringComparison.Ordinal)));
    }

    /// <summary>A kit arm's base log gives each recorded load of a kit skill the kit's body, keeping its header and ARGUMENTS line, and the run's line counts them (FR-003).</summary>
    [TestMethod]
    public void TheHistorysSkillLoadsGetTheKitsSkillWithTheirHeaderAndArgumentsKept()
    {
        using var f = new SlipTestFixtures();
        var log = f.PlayLog();
        int fork = log.FindIndex(r => LogFile.Text(r, "uuid") == SlipTestFixtures.ForkMessage);
        var load = SlipTestFixtures.Typed("u-load", LoadText(f.Folder, ArmKit.Body(Released)) + "\n\nARGUMENTS: quick", SlipTestFixtures.T1, f.Folder, SlipTestFixtures.Session);
        load["isMeta"] = true;
        var other = SlipTestFixtures.Typed("u-other", $"{ArmKit.SkillHeader}{Path.Combine(f.Folder, ".claude", "skills", "dmc-other")}\n\nOther.", SlipTestFixtures.T1, f.Folder, SlipTestFixtures.Session);
        other["isMeta"] = true;
        log.InsertRange(fork, [load, other]);
        var file = new LogFile(f.LogPath, SlipTestFixtures.Linked(log));
        var skills = new Dictionary<string, string> { ["dmc-save"] = ArmKit.Body(Changed) };
        var result = LogRewriter.Rewrite(file, fork + 2, "new-id", f.Folder, f.Copy, "# Kit rules\n", skills);

        Assert.AreEqual(1, result.SkillsReplaced);
        var records = result.Lines.Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        string text = LogFile.MessageText(records.Single(r => LogFile.Text(r, "uuid") == "u-load"))!;
        Assert.AreEqual(LoadText(f.Copy, ArmKit.Body(Changed)) + "\n\nARGUMENTS: quick", text);
        Assert.AreEqual($"{ArmKit.SkillHeader}{Path.Combine(f.Copy, ".claude", "skills", "dmc-other")}\n\nOther.", LogFile.MessageText(records.Single(r => LogFile.Text(r, "uuid") == "u-other")));
    }

    /// <summary>The pilot's rules check fails a kit arm whose fork log holds a load of one of its skills that is not the kit's, naming the skill (FR-004).</summary>
    [TestMethod]
    public void ThePilotsRulesCheckFailsWhenASkillLoadIsNotTheKits()
    {
        using var f = new SlipTestFixtures();
        WriteKitTrial(f);
        f.Run(null, "prepare");
        // The fork turn loads the skill from the copy, as Claude Code reads it: the kit's in the kit arm.
        var fake = new FakeClaude(f.ClaudeHome) { Load = cwd => LoadText(cwd, ArmKit.Body(File.ReadAllText(Path.Combine(cwd, ".claude", "skills", "dmc-save", "SKILL.md")))) };
        f.Run(fake, "run", "--pilot");
        var (code, output, _) = f.Run(null, "pilot");
        StringAssert.Contains(output, "rules        4     4           0     0", output);

        var stale = new FakeClaude(f.ClaudeHome) { Load = cwd => LoadText(cwd, ArmKit.Body(Released)) };
        foreach (string dir in new[] { "runs" })
            Directory.Delete(Path.Combine(f.Work, dir), recursive: true);
        File.Delete(Path.Combine(f.Work, "runs.tsv"));
        f.Run(stale, "run", "--pilot");
        (code, output, _) = f.Run(null, "pilot");
        Assert.AreEqual(1, code);
        StringAssert.Contains(output, "rules p1 treatment 1: fail: skill dmc-save not the arm's");
    }

    /// <summary>A kit folder with something that is not a kit part, a part of the wrong kind, a skill that places its arguments, or no rules is refused (FR-001).</summary>
    [TestMethod]
    public void AKitFolderNeedsItsRulesAndOnlyTheKitsParts()
    {
        using var f = new SlipTestFixtures();
        string kit = WriteKitTrial(f);
        File.WriteAllText(Path.Combine(kit, "notes.txt"), "x");
        StringAssert.Contains(f.Run(null, "prepare").Error, "notes.txt, which is not part of a kit");
        File.Delete(Path.Combine(kit, "notes.txt"));
        File.Delete(Path.Combine(kit, "settings.json"));
        Directory.CreateDirectory(Path.Combine(kit, "settings.json"));
        StringAssert.Contains(f.Run(null, "prepare").Error, "the kit's settings.json is a folder");
        Directory.Delete(Path.Combine(kit, "settings.json"));
        File.WriteAllText(Path.Combine(kit, "skills", "dmc-save", "SKILL.md"), Changed + "Save as $ARGUMENTS.\n");
        StringAssert.Contains(f.Run(null, "prepare").Error, "the kit's skill dmc-save places its arguments");
        File.WriteAllText(Path.Combine(kit, "skills", "dmc-save", "SKILL.md"), Changed);
        File.Delete(Path.Combine(kit, "dm-rules.md"));
        StringAssert.Contains(f.Run(null, "prepare").Error, "has no dm-rules.md");
    }

    /// <summary>The runner's kit table is the one <c>dmc install</c> follows, so a kit arm has every part play has.</summary>
    [TestMethod]
    public void TheKitTableIsDmcInstallsTable()
    {
        CollectionAssert.AreEqual(
            Dmc.Kit.GeneratedFiles.Table.Select(t => $"{t.Source} {t.Target}").ToList(),
            ArmKit.Table.Select(t => $"kit/{t.Source} {t.Target}").ToList());
    }

    /// <summary>A skill's body is its text after the front matter, with line ends as \n and trimmed.</summary>
    [TestMethod]
    public void ASkillsBodyIsTheTextAfterItsFrontMatter()
    {
        Assert.AreEqual("# Save\n\nWrite the lines.", ArmKit.Body(Released));
        Assert.AreEqual("# Save\n\nWrite the lines.", ArmKit.Body(Released.Replace("\n", "\r\n", StringComparison.Ordinal)));
        Assert.AreEqual("No front matter.", ArmKit.Body("No front matter.\n"));
    }
}
