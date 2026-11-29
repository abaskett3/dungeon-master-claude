using System.Text.Json.Nodes;
using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// Spec 044: a fork-mode arm may have its own <c>dmc</c>, put first on the PATH of its runs, with a trace hook the pilot
/// reads to confirm the hooks' shell found it. Invented files only; the stand-in for Claude Code writes the trace.
/// </summary>
[TestClass]
public sealed class DmcArmTests
{
    /// <summary>The control's dmc version.</summary>
    const string Released = "dmc 0.4.3";

    /// <summary>The treatment's dmc version.</summary>
    const string Changed = "dmc 0.5.0-dev";

    /// <summary>Gives each arm of the fixture's trial a dmc folder with a program in it, and the stand-in each one's version.</summary>
    /// <param name="f">The fixtures.</param>
    /// <param name="fake">The stand-in.</param>
    /// <returns>The control's and the treatment's dmc folders.</returns>
    static (string Control, string Treatment) WriteDmcTrial(SlipTestFixtures f, FakeClaude fake)
    {
        string control = Path.Combine(f.Work, "dmc", "released"), treatment = Path.Combine(f.Work, "dmc", "new");
        foreach (string dir in new[] { control, treatment })
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ArmDmc.ProgramName), "");
        }
        fake.DmcVersions[control] = Released;
        fake.DmcVersions[treatment] = Changed;
        SetDmc(f, new JsonObject { ["control"] = "dmc/released", ["treatment"] = "dmc/new" });
        return (control, treatment);
    }

    /// <summary>Sets <c>dmc</c> of the fixture's <c>trial.json</c>.</summary>
    /// <param name="f">The fixtures.</param>
    /// <param name="dmc">The map, or null to remove it.</param>
    static void SetDmc(SlipTestFixtures f, JsonObject? dmc)
    {
        string path = Path.Combine(f.Work, "trial.json");
        var trial = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        trial["dmc"] = dmc;
        File.WriteAllText(path, trial.ToJsonString());
    }

    /// <summary>Each arm's runs have its dmc first on their PATH and its version on the run's line, and the pilot's dmc check passes when every hook found it (FR-006, FR-007).</summary>
    [TestMethod]
    public void EachArmsRunsHaveItsDmcFirstOnThePathAndThePilotConfirmsIt()
    {
        using var f = new SlipTestFixtures();
        var fake = new FakeClaude(f.ClaudeHome);
        var (control, treatment) = WriteDmcTrial(f, fake);
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var (code, output, error) = f.Run(fake, "run", "--pilot");
        Assert.AreEqual(0, code, error);

        CollectionAssert.AreEquivalent(new[] { control, treatment, control, treatment }, fake.Calls.Select(c => c.Call.Dmc).ToList());
        Assert.IsTrue(fake.LocalSettings.All(s => s is not null && s.Contains("command -v dmc", StringComparison.Ordinal)), "each run's local settings hold the trace hook");
        StringAssert.Contains(output, $"p1 control 1:");
        Assert.HasCount(2, output.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Contains(" treatment ", StringComparison.Ordinal) && l.EndsWith($", {Changed}", StringComparison.Ordinal)));
        Assert.IsFalse(File.Exists(ContextHook.SettingsPath(f.Copy)), "the trace hook is gone after the run");

        (code, output, _) = f.Run(null, "pilot");
        Assert.AreEqual(0, code, output);
        StringAssert.Contains(output, "dmc          4     4           0     0");
    }

    /// <summary>The pilot's dmc check fails a run whose hooks found another dmc than the arm's, naming both versions (FR-007).</summary>
    [TestMethod]
    public void ThePilotsDmcCheckFailsWhenAHookFoundAnotherDmc()
    {
        using var f = new SlipTestFixtures();
        var fake = new FakeClaude(f.ClaudeHome) { HookDmc = _ => FakeClaude.InstalledDmc };
        WriteDmcTrial(f, fake);
        f.Run(null, "prepare");
        f.Run(fake, "run", "--pilot");
        var (code, output, _) = f.Run(null, "pilot");
        Assert.AreEqual(1, code);
        StringAssert.Contains(output, $"dmc p1 treatment 1: fail: a hook ran {FakeClaude.InstalledDmc}, not {Changed}");
    }

    /// <summary>With the trace hook, a blank hook record in the replay does not shift the others, so the hook check still passes (FR-007).</summary>
    [TestMethod]
    public void TheTraceHooksBlankRecordDoesNotFailTheHookCheck()
    {
        var original = new[] { SlipTestFixtures.Hook("Scene: the stairs.", "s") };
        var replay = new[] { SlipTestFixtures.Hook("", "s"), SlipTestFixtures.Hook("Scene: the stairs.", "s") };
        Assert.AreEqual(Outcome.Fail, PilotCheck.CheckHooks(original, replay, []).Item1);
        Assert.AreEqual(Outcome.Pass, PilotCheck.CheckHooks(original, replay, [], traced: true).Item1);
    }

    /// <summary>A rebuilt dmc program after prepare is refused, as a changed locked file is.</summary>
    [TestMethod]
    public void ARebuiltDmcAfterPrepareIsRefused()
    {
        using var f = new SlipTestFixtures();
        var fake = new FakeClaude(f.ClaudeHome);
        var (_, treatment) = WriteDmcTrial(f, fake);
        f.Run(null, "prepare");
        File.WriteAllText(Path.Combine(treatment, ArmDmc.ProgramName), "rebuilt");
        StringAssert.Contains(f.Run(fake, "run", "--pilot").Error, "changed after prepare locked it");
    }

    /// <summary>An arm's dmc that does not start stops the run before any model call (FR-006).</summary>
    [TestMethod]
    public void ADmcThatDoesNotStartStopsTheRun()
    {
        using var f = new SlipTestFixtures();
        var fake = new FakeClaude(f.ClaudeHome);
        var (_, treatment) = WriteDmcTrial(f, fake);
        fake.DmcVersions.Remove(treatment);
        f.Run(null, "prepare");
        var (code, _, error) = f.Run(fake, "run", "--pilot");
        Assert.AreNotEqual(0, code);
        StringAssert.Contains(error, "arm treatment:");
        StringAssert.Contains(error, "--version does not run");
        Assert.IsEmpty(fake.Calls);
    }

    /// <summary>A dmc map naming an unknown arm, or naming a folder with no program, is refused (FR-006).</summary>
    [TestMethod]
    public void ADmcFolderNeedsAKnownArmAndItsProgram()
    {
        using var f = new SlipTestFixtures();
        SetDmc(f, new JsonObject { ["control"] = "dmc/none" });
        StringAssert.Contains(f.Run(null, "prepare").Error, $"no {ArmDmc.ProgramName} in");
        SetDmc(f, new JsonObject { ["other"] = "dmc/none" });
        StringAssert.Contains(f.Run(null, "prepare").Error, "dmc names arm other, which arms does not list");
    }

    /// <summary>
    /// Fresh mode (spec 045): each arm's base session and runs have its dmc first on their PATH and the trace hook, an
    /// overlay's own local settings are kept beside the hook and put back after each call, and the pilot's dmc row checks
    /// the base sessions as well as the runs.
    /// </summary>
    [TestMethod]
    public void FreshModeGivesEachArmsBaseAndRunsItsDmcAndThePilotChecksThem()
    {
        using var f = new SlipTestFixtures();
        foreach (string arm in new[] { "a", "b" })
            Directory.CreateDirectory(Path.Combine(f.Work, "overlays", arm, ".claude"));
        const string overlaySettings = "{\"overlay\":\"b\"}";
        File.WriteAllText(Path.Combine(f.Work, "overlays", "b", ".claude", "settings.local.json"), overlaySettings);
        f.WriteTrial(mode: "fresh", arms: new JsonObject { ["a"] = "overlays/a", ["b"] = "overlays/b" });
        var trial = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Work, "trial.json")))!.AsObject();
        trial["pass"] = new JsonObject { ["arm"] = "b", ["against"] = "a", ["below"] = 0 };
        File.WriteAllText(Path.Combine(f.Work, "trial.json"), trial.ToJsonString());
        var fake = new FakeClaude(f.ClaudeHome);
        string a = Path.Combine(f.Work, "dmc", "a"), b = Path.Combine(f.Work, "dmc", "b");
        foreach (string dir in new[] { a, b })
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ArmDmc.ProgramName), "");
        }
        fake.DmcVersions[a] = Released;
        fake.DmcVersions[b] = Changed;
        SetDmc(f, new JsonObject { ["a"] = "dmc/a", ["b"] = "dmc/b" });
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var (code, output, error) = f.Run(fake, "run", "--pilot");
        Assert.AreEqual(0, code, error);

        Assert.HasCount(6, fake.Calls);
        CollectionAssert.AreEquivalent(new[] { a, b }, fake.Calls.Where(c => c.Call.Resume is null).Select(c => c.Call.Dmc).ToList());
        Assert.IsTrue(fake.Calls.All(c => c.Call.Dmc is not null));
        Assert.IsTrue(fake.LocalSettings.All(s => s is not null && s.Contains("command -v dmc", StringComparison.Ordinal)), "every call has the trace hook");
        Assert.HasCount(3, fake.LocalSettings.Where(s => s!.Contains("\"overlay\"", StringComparison.Ordinal)), "the overlay's settings stay beside the hook in arm b's calls");
        StringAssert.Contains(output, $"base b: ");
        Assert.IsTrue(output.Split('\n').Any(l => l.StartsWith("base b: ", StringComparison.Ordinal) && l.TrimEnd('\r').EndsWith($", {Changed}", StringComparison.Ordinal)));
        // The last call's arm decides what the copy's local settings are after it: the overlay's for b, none for a.
        string copySettings = ContextHook.SettingsPath(f.Copy);
        if (fake.Calls[^1].Call.Dmc == b)
            Assert.AreEqual(overlaySettings, File.ReadAllText(copySettings));
        else
            Assert.IsFalse(File.Exists(copySettings));

        // A hook a stopped call left is gone before the next call: the next run starts from the DMC folder's settings.
        File.WriteAllText(copySettings, "{\"stale\":true}");
        File.Delete(Path.Combine(f.Work, "runs.tsv"));
        Directory.Delete(Path.Combine(f.Work, "runs"), recursive: true);
        var again = new FakeClaude(f.ClaudeHome);
        again.DmcVersions[a] = Released;
        again.DmcVersions[b] = Changed;
        Assert.AreEqual(0, f.Run(again, "run", "--pilot").Code);
        Assert.IsTrue(again.LocalSettings.All(s => !s!.Contains("stale", StringComparison.Ordinal)), "no call saw the stale settings");

        // Both bases ran again (runs.tsv was removed), so the row holds 2 bases and 4 runs.
        (code, output, _) = f.Run(null, "pilot");
        StringAssert.Contains(output, "dmc          6     6           0     0", output);
    }

    /// <summary>In fresh mode, an overlay's local settings that are not a JSON object are refused before any call, as the trace hook goes in them (spec 045).</summary>
    [TestMethod]
    public void AFreshOverlaysBadLocalSettingsAreRefusedBeforeAnyCall()
    {
        using var f = new SlipTestFixtures();
        Directory.CreateDirectory(Path.Combine(f.Work, "overlays", "a", ".claude"));
        File.WriteAllText(Path.Combine(f.Work, "overlays", "a", ".claude", "settings.local.json"), "[]");
        f.WriteTrial(mode: "fresh", arms: new JsonObject { ["a"] = "overlays/a" });
        var trial = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Work, "trial.json")))!.AsObject();
        trial.Remove("pass");
        File.WriteAllText(Path.Combine(f.Work, "trial.json"), trial.ToJsonString());
        Directory.CreateDirectory(Path.Combine(f.Work, "dmc", "a"));
        File.WriteAllText(Path.Combine(f.Work, "dmc", "a", ArmDmc.ProgramName), "");
        SetDmc(f, new JsonObject { ["a"] = "dmc/a" });
        StringAssert.Contains(f.Run(null, "prepare").Error, "is not a JSON object, so the slip test's hooks cannot be added to it");
    }

    /// <summary>A trace with no hook line, none at all, another version or another folder fails the check; a folder put first on a PATH comes before the rest.</summary>
    [TestMethod]
    public void ATraceWithNoHookLineFailsAndAFolderGoesFirstOnThePath()
    {
        using var f = new SlipTestFixtures();
        string trace = Path.Combine(f.Work, "t.dmc.txt");
        CollectionAssert.AreEqual(new[] { "no dmc trace" }, ArmDmc.Check(trace));
        ArmDmc.StartTrace(trace, Released, "/x");
        CollectionAssert.AreEqual(new[] { "no hook ran dmc" }, ArmDmc.Check(trace));
        File.AppendAllText(trace, $"at /x/dmc\n{ArmDmc.RanMark}{Released}\n");
        Assert.IsEmpty(ArmDmc.Check(trace));
        File.AppendAllText(trace, $"at \n{ArmDmc.RanMark}\n");
        CollectionAssert.AreEqual(new[] { $"a hook ran no dmc, not {Released}" }, ArmDmc.Check(trace));

        // The same version from another folder (the installed dmc of the same release) fails on its path.
        ArmDmc.StartTrace(trace, Released, "/x");
        File.AppendAllText(trace, $"at /usr/local/bin/dmc\n{ArmDmc.RanMark}{Released}\n");
        CollectionAssert.AreEqual(new[] { "a hook found dmc outside the arm's folder" }, ArmDmc.Check(trace));

        // Git Bash on Windows names a drive /c/; the arm's folder is C:\.
        Assert.AreEqual(ArmDmc.Comparable(@"C:\Work\dmc"), ArmDmc.Comparable("/c/Work/dmc/"));

        Assert.AreEqual($"a{Path.PathSeparator}b", ClaudeRunner.WithFirst("a", "b"));
        Assert.AreEqual("a", ClaudeRunner.WithFirst("a", null));
    }
}
