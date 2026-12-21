namespace Dmc.Tests.Toolkit;

/// <summary>
/// The prompt checks of the sequel import (spec 011 PR 2, contracts/prompts.md): <c>dmc-new-campaign</c>'s § 1c runs the
/// <c>dmc campaign sequel</c> forms and keeps its progress, and the rule for a carried character's sheet lives once, in
/// <c>dmc-character-sheet-update</c>.
/// </summary>
public sealed partial class ToolkitTests
{
    /// <summary>The new-campaign skill.</summary>
    const string NewCampaignSkill = "kit/skills/dmc-new-campaign/SKILL.md";

    /// <summary>The character-sheet skill.</summary>
    const string SheetSkill = "kit/skills/dmc-character-sheet-update/SKILL.md";

    /// <summary>The text of the new-campaign skill's § 1c, up to § 2.</summary>
    static string SequelSection()
    {
        string text = Read(NewCampaignSkill);
        int start = At(text, "## 1c. A sequel", NewCampaignSkill), end = At(text, "## 2. Session zero", NewCampaignSkill);
        Assert.IsGreaterThan(At(text, "## 1b.", NewCampaignSkill), start, "§ 1c comes after § 1b");
        return text[start..end];
    }

    /// <summary>§ 1c runs the five forms of <c>dmc campaign sequel</c>, writes the digest and keeps its progress in <c>import/progress.md</c>.</summary>
    [TestMethod]
    public void TheSequelSectionRunsTheFiveForms()
    {
        string section = SequelSection();
        StringAssert.Contains(section, "dmc campaign sequel");
        foreach (string form in new[] { "--start", "--list", "--check", "--sample", "--round", "--place" })
            StringAssert.Contains(section, form);
        StringAssert.Contains(section, "import/progress.md");
        StringAssert.Contains(section, "digests/");
        StringAssert.Contains(section, "§ 1b", "the parts and subagents follow § 1b, which § 1c points to");
        StringAssert.Contains(section, "only after the sample passes");
    }

    /// <summary>Plan 397: § 1c says <c>--start</c> copies the place records, and has them checked and changed only for what happened since.</summary>
    [TestMethod]
    public void TheSequelSectionChecksTheCopiedPlaces()
    {
        string section = SequelSection();
        StringAssert.Contains(section, "its place records (into `places/`)");
        StringAssert.Contains(section, "run `dmc records check <folder>`, settle each `way-` finding with the player");
    }

    /// <summary>
    /// What the live run of T073 found: the Carried line and a person's heading take the closed campaign's sheet titles, the
    /// names the sample matches (DMC wrote "Sela" for "Sela Frostborn"); and the accounting and the sample's comparison read
    /// lines, never a whole file of the closed campaign or the digest (DMC read five whole files into the conversation).
    /// </summary>
    [TestMethod]
    public void TheSequelSectionNamesSheetTitlesAndReadsOnlyLines()
    {
        string section = SequelSection();
        StringAssert.Contains(section, "Carried line as the closed campaign's sheets title them");
        StringAssert.Contains(section, "a person's heading being the title of their sheet");
        StringAssert.Contains(section, "never read a whole file of the closed campaign or of the digest into this conversation");
        StringAssert.Contains(section, "dmc recall <folder> <words>");
    }

    /// <summary>
    /// What the convergence of spec 011's PR 2 found missing (T095 to T098): the brief's lines keep their session and name
    /// their campaign (FR-007); the leave-out list is whole (FR-014); the fallback without subagents is named (FR-006); and
    /// a sheet states the history's version, with its reason, where a default disagrees (FR-008). The code review of PR #197 widened the first to every part of the brief, completed the list with FR-014's folders, and gave the sample its fallback without subagents too.
    /// </summary>
    [TestMethod]
    public void TheImportSaysWhatTheSpecAsks()
    {
        string section = SequelSection();
        StringAssert.Contains(section, "Every line of the brief, whichever part writes it, keeps its `sN` or `sN.M` and names the campaign it came from");
        StringAssert.Contains(section, "dice bookkeeping in the logs, maps, `import/`, `exports/`, module text, or whatever the closing save named as not canon");
        StringAssert.Contains(section, "Without subagents, do one part per session yourself, as § 1b says");
        StringAssert.Contains(section, "Without subagents, answer them yourself in a new session (after `/clear`), reading only the digest");
        StringAssert.Contains(Read(SheetSkill), "Where they contradict a default (a trait lost or never had), the field says so in their words, with the reason");
    }

    /// <summary>
    /// Plan 357 (issue #198): a part retyped every line it copied, so the import took hours; now it writes a placement file
    /// and <c>dmc campaign sequel --place</c> copies the lines and keeps the files under the cap. A part never edits a digest
    /// file, so it no longer moves subjects itself (the rehearsal's earlier fix, which this replaces); it still finds the
    /// heading an earlier part placed a subject under, and never reads the whole digest.
    /// </summary>
    [TestMethod]
    public void EachPartPlacesItsLinesWithoutEditingTheDigest()
    {
        string section = SequelSection();
        StringAssert.Contains(section, "It writes no digest file: it writes `import/part-<N>.tsv`");
        StringAssert.Contains(section, "runs `dmc campaign sequel <folder> --place import/part-<N>.tsv`, fixing each `refused:` line until it passes");
        StringAssert.Contains(section, "(the format: `dmc campaign --help`)");
        StringAssert.Contains(section, "placed as `text`");
        StringAssert.Contains(section, "A subject an earlier part placed keeps its heading: find it with `dmc lookup <folder> <heading>`", "the code review's finding: a later part reuses a heading");
        StringAssert.Contains(section, "a `too large:` file of one subject is cut by merging or dropping its superseded lines, never split");
        Assert.DoesNotContain("moves whole subjects", section, "dmc moves subjects for size");
        Assert.DoesNotContain("what earlier parts wrote before adding to it", section, "a part never reads the whole digest");
    }

    /// <summary>The skill's description says it starts a sequel, so the player's words find it.</summary>
    [TestMethod]
    public void TheNewCampaignSkillSaysItStartsASequel()
    {
        string description = Read(NewCampaignSkill).Split('\n').Single(l => l.StartsWith("description:", StringComparison.Ordinal));
        StringAssert.Contains(description, "continue a closed campaign as a sequel");
    }

    /// <summary>
    /// The sheet rule for a character from a linked campaign lives in <c>dmc-character-sheet-update</c>; § 1c names that skill
    /// and does not restate the rule.
    /// </summary>
    [TestMethod]
    public void TheCarriedCharactersRuleLivesInTheSheetSkill()
    {
        string sheet = Read(SheetSkill);
        StringAssert.Contains(sheet, "A character from a linked campaign");
        StringAssert.Contains(sheet, "digests/");
        Assert.IsTrue(sheet.Contains("dmc recall", StringComparison.Ordinal) || sheet.Contains("dmc lookup", StringComparison.Ordinal), SheetSkill);
        StringAssert.Contains(sheet, "For every character, linked or not, use species or class defaults only where the files and play say nothing"); // widened to every character, spec 016 FR-006

        string section = SequelSection();
        StringAssert.Contains(section, "dmc-character-sheet-update");
        Assert.DoesNotContain("species or class defaults", section, "the rule has one home");
    }
}
