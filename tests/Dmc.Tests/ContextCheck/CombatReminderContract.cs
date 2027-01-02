using System.Text.Json.Nodes;
using Dmc.ContextCheck;
using Dmc.Size;
using Dmc.Tests.Support;

namespace Dmc.Tests.ContextCheck;

/// <summary>
/// The combat line <c>dmc context-check</c> prints while a combat runs (plan 408, issue #420), in this process and through
/// the published binary.
/// </summary>
public abstract class CombatReminderContract
{
    /// <summary>A running combat's first lines, with no objective.</summary>
    const string Round = "- **Round**: 2\n- **Current turn**: Wren: nothing used\n";

    /// <summary>The test's DMC folder.</summary>
    string _folder = "";

    /// <summary>Run <c>dmc context-check</c> with this on stdin.</summary>
    protected abstract ProcessResult ContextCheck(string stdin);

    /// <summary>A DMC folder with one active campaign.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "dmc-combat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_folder, "adventures", "c"));
        Directory.CreateDirectory(Path.Combine(_folder, ".dmc"));
        File.WriteAllText(Path.Combine(_folder, ".dmc", "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(_folder, "adventures", ".active-campaign"), "c\n");
    }

    [TestCleanup]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>What the hook prints for a prompt with this in the Combat tracker.</summary>
    string Hook(string tracker, string prompt = "I hold the door.")
    {
        File.WriteAllText(Path.Combine(_folder, "adventures", "c", "game-state.md"), "# Game state\n\n## Combat tracker\n\n" + tracker + "\n## Quests\n");
        var result = ContextCheck(new JsonObject { ["cwd"] = _folder, ["prompt"] = prompt }.ToJsonString());
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        return result.Stdout.Trim();
    }

    /// <summary>The objective prints with what to do when it is met, on a message in the fiction and on the resume.</summary>
    [TestMethod]
    public void ARunningCombatPrintsItsObjective()
    {
        const string objective = "- **Objective**: turn the ice aside; lost if it reaches the posts\n";
        string line = "Combat objective: turn the ice aside; lost if it reaches the posts. " + CombatReminder.WhenMet;
        Assert.AreEqual(line, Hook(Round + objective));
        Assert.AreEqual(line, Hook(Round + objective.Replace("**:", ":**")), "the colon inside the bold");
        Assert.AreEqual(line, Hook(Round + objective, "/dmc-resume-campaign"));
        Assert.AreEqual(line, Hook(Round + objective, "/dmc-resume-campaign c"));
        Assert.AreEqual(OocReminder.Line + "\n" + line, Hook(Round + objective, "I swing at the troll ((is he bloodied?))").ReplaceLineEndings("\n"), "an action with an aside is play");
    }

    /// <summary>A combat with no Objective line, or an empty one, asks for it.</summary>
    [TestMethod]
    public void ACombatWithNoObjectiveAsksForOne()
    {
        Assert.AreEqual(CombatReminder.Missing, Hook(Round));
        Assert.AreEqual(CombatReminder.Missing, Hook(Round + "- **Objective**:\n"));
    }

    /// <summary>Nothing prints outside a combat, for the template's commented block, out of character, or for another command.</summary>
    [TestMethod]
    public void NothingPrintsOtherwise()
    {
        Assert.AreEqual("", Hook("No combat in progress.\n"));
        Assert.AreEqual("", Hook("<!--\n" + Round + "-->\n\nNo combat in progress.\n"));
        Assert.AreEqual(OocReminder.Line, Hook(Round, "ooc why is he not dead?"), "only the out-of-character line");
        Assert.AreEqual(OocReminder.Line, Hook(Round, "((why is he\nnot dead?)) "), "a message that is one aside");
        Assert.AreEqual("", Hook(Round, "/dmc-resume-campaign other"), "a resume of another campaign");
        Assert.AreEqual("", Hook(Round, "/dmc-campaign-full-save"));
    }

    /// <summary>A closed campaign, or no active one, prints nothing.</summary>
    [TestMethod]
    public void AClosedOrMissingCampaignPrintsNothing()
    {
        File.WriteAllText(Path.Combine(_folder, "adventures", "c", ".closed"), "");
        Assert.AreEqual("", Hook(Round));
        File.Delete(Path.Combine(_folder, "adventures", "c", ".closed"));
        File.Delete(Path.Combine(_folder, "adventures", ".active-campaign"));
        Assert.AreEqual("", Hook(Round));
    }

    /// <summary>A long objective is cut.</summary>
    [TestMethod]
    public void ALongObjectiveIsCut() =>
        Assert.AreEqual($"Combat objective: {new string('x', CombatReminder.MostObjective)}... {CombatReminder.WhenMet}", Hook(Round + "- **Objective**: " + new string('x', 900) + "\n"));
}

/// <summary>The combat line's tests against the library code, in this process.</summary>
[TestClass]
public sealed class CombatReminderInProcessTests : CombatReminderContract
{
    /// <summary>Runs <c>dmc context-check</c> in this process.</summary>
    protected override ProcessResult ContextCheck(string stdin) => DmcRunner.InProcess(["context-check"], stdin);

    /// <summary>A name on the Objective line is not someone present; a combatant still is.</summary>
    [TestMethod]
    public void ANameOnTheObjectiveLineIsNotPresent()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "## Combat tracker\n\n- **Round**: 1\n- **Objective**: save Nib\n\n| Init | Combatant |\n|---|---|\n| 12 | Wren |\n");
            string present = ReadSet.PresentText(Measurement.ReadLines(path));
            Assert.DoesNotContain("Nib", present);
            Assert.Contains("Wren", present);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

/// <summary>The combat line's tests against the published <c>dmc</c> binary, in a subprocess.</summary>
[TestClass]
public sealed class CombatReminderBlackBoxTests : CombatReminderContract
{
    /// <summary>Runs <c>dmc context-check</c> as the published binary, in a subprocess.</summary>
    protected override ProcessResult ContextCheck(string stdin) => DmcRunner.BlackBox(["context-check"], stdin);
}
