using System.Text.Json.Nodes;
using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// An arm's overlay in fork mode (spec 050 plan R7, task T023): a <c>&lt;point&gt;/</c> tree for each fork point, laid
/// over the copy after the restore, with a <c>.remove</c> list of files it takes away; checked and locked at
/// <c>prepare</c>. Nothing here starts a model.
/// </summary>
[TestClass]
public sealed class OverlayTests
{
    /// <summary>Gives the treatment arm an overlay: at p1 a new state file and <c>a.md</c> removed, at p2 the new file only.</summary>
    /// <param name="f">The fixtures.</param>
    /// <returns>The overlay folder.</returns>
    static string AddOverlay(SlipTestFixtures f)
    {
        string folder = Path.Combine(f.Work, "overlay", "treatment");
        Write(folder, "p1/adventures/c/state.json", "p1 state");
        Write(folder, "p1/.remove", "# what the migration took away\nadventures/c/a.md\n");
        Write(folder, "p2/adventures/c/state.json", "p2 state");
        SetOverlay(f, new JsonObject { ["treatment"] = "overlay/treatment" });
        return folder;
    }

    /// <summary>Writes a file under a folder, making its folders.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="relative">The path under it, with <c>/</c>.</param>
    /// <param name="text">What it holds.</param>
    static void Write(string folder, string relative, string text)
    {
        string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    /// <summary>Sets <c>overlay</c> in <c>trial.json</c>.</summary>
    /// <param name="f">The fixtures.</param>
    /// <param name="overlay">The value.</param>
    static void SetOverlay(SlipTestFixtures f, JsonNode overlay)
    {
        string path = Path.Combine(f.Work, "trial.json");
        var trial = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        trial["overlay"] = overlay;
        File.WriteAllText(path, trial.ToJsonString());
    }

    [TestMethod]
    public void AnArmWithAnOverlayPlaysFromItsTreeAtEachPointAndTheOtherArmDoesNot()
    {
        using var f = new SlipTestFixtures();
        AddOverlay(f);
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var fake = new FakeClaude(f.ClaudeHome);
        var (code, _, error) = f.Run(fake, "run");
        Assert.AreEqual(0, code, error);

        Assert.HasCount(4, fake.Calls);
        var treated = fake.Calls.Where(c => c.Files.ContainsKey("adventures/c/state.json")).ToList();
        Assert.HasCount(2, treated, "one treatment call a point");
        var atP1 = treated.Single(c => c.Message == SlipTestFixtures.ForkText);
        Assert.AreEqual("p1 state", atP1.Files["adventures/c/state.json"]);
        Assert.IsFalse(atP1.Files.ContainsKey("adventures/c/a.md"), "the tree's .remove took a.md away");
        var atP2 = treated.Single(c => c.Message != SlipTestFixtures.ForkText);
        Assert.AreEqual("p2 state", atP2.Files["adventures/c/state.json"]);
        Assert.AreEqual("start", atP2.Files["adventures/c/a.md"]);
        Assert.IsFalse(fake.Calls.Any(c => c.Files.ContainsKey("adventures/c/.remove")), "the remove list is not laid over the copy");

        var control = fake.Calls.Except(treated).ToList();
        Assert.HasCount(2, control);
        Assert.IsTrue(control.Single(c => c.Message == SlipTestFixtures.ForkText).Files["adventures/c/a.md"] == "middle",
            "the control plays from the restore alone");
    }

    [TestMethod]
    public void AnOverlayFileThatChangesAfterPrepareStopsTheRun()
    {
        using var f = new SlipTestFixtures();
        string folder = AddOverlay(f);
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        File.WriteAllText(Path.Combine(folder, "p2", "adventures", "c", "state.json"), "changed");
        var (code, _, error) = f.Run(new FakeClaude(f.ClaudeHome), "run");
        Assert.AreEqual(1, code);
        StringAssert.Contains(error, "overlay/treatment/p2/adventures/c/state.json changed after prepare locked it");
    }

    [TestMethod]
    public void AnOverlayWithAPointMissingOrAPathOutsideAdventuresIsRefusedWithOneLine()
    {
        using var f = new SlipTestFixtures();
        string folder = AddOverlay(f);
        Directory.Delete(Path.Combine(folder, "p2"), recursive: true);
        string error = f.Run(null, "prepare").Error;
        StringAssert.Contains(error, "overlay of arm treatment: no p2/ in");
        Assert.AreEqual(1, error.Trim().Split('\n').Length, error);

        Write(folder, "p2/CLAUDE.md", "other rules");
        StringAssert.Contains(f.Run(null, "prepare").Error, "overlay of arm treatment: p2/CLAUDE.md is not under adventures/");
        File.Delete(Path.Combine(folder, "p2", "CLAUDE.md"));
        Write(folder, "p2/.remove", "adventures/../CLAUDE.md\n");
        StringAssert.Contains(f.Run(null, "prepare").Error, "overlay of arm treatment: p2/adventures/../CLAUDE.md is not under adventures/");
        Assert.IsFalse(File.Exists(Path.Combine(f.Work, "lock.json")));
    }

    [TestMethod]
    public void AnOverlayNamesAKnownArmInForkMode()
    {
        using var f = new SlipTestFixtures();
        Directory.CreateDirectory(Path.Combine(f.Work, "overlay", "x"));
        SetOverlay(f, new JsonObject { ["oracle"] = "overlay/x" });
        StringAssert.Contains(f.Run(null, "prepare").Error, "overlay names arm oracle, which arms does not list");
        SetOverlay(f, new JsonObject { ["treatment"] = "overlay/none" });
        StringAssert.Contains(f.Run(null, "prepare").Error, "overlay of arm treatment: no folder at");
        SetOverlay(f, "overlay/x");
        StringAssert.Contains(f.Run(null, "prepare").Error, "overlay must map an arm to a folder");
    }
}
