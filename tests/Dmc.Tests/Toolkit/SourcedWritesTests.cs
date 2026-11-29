namespace Dmc.Tests.Toolkit;

/// <summary>
/// The prompt changes of spec 041 (issue #262): the steps that wrote campaign lines no play and no player message gave.
/// Each test holds one step's rule, so a later edit that drops it fails here: a carried character gets no ability from
/// species defaults (FR-001), a yes is not the player's words (FR-002), a question about a line shows it whole with every
/// finding (FR-003), a changed fact is changed in every line that holds it (FR-004), the full save moves whole entries to
/// fit and never rewords (FR-005), a routine order is carried out when its time has passed (FR-006), and a migration step
/// copies words and never turns one kind of fact into another (FR-007).
/// </summary>
public sealed partial class ToolkitTests
{
    /// <summary>The full-save skill.</summary>
    const string FullSaveSkill = "kit/skills/dmc-campaign-full-save/SKILL.md";

    /// <summary>A character the files already hold gets no ability, speed, sense, resistance or immunity from a default (FR-001).</summary>
    [TestMethod]
    public void ACarriedCharacterGetsNoAbilityFromSpeciesDefaults()
    {
        string sheet = Read(SheetSkill);
        StringAssert.Contains(sheet, "and only for a character new to the files");
        StringAssert.Contains(sheet, "A character with a history in the files before this sheet");
        StringAssert.Contains(sheet, "never give them an ability, speed, sense, resistance or immunity from species or class defaults");
        StringAssert.Contains(sheet, "write what they lack as a limit (`Cannot fly yet`), or ask the player");
        StringAssert.Contains(Read("kit/dm-rules.md"), "A species or class never says what an established character can do");
    }

    /// <summary>A yes to DMC's words is not a quotation of the player, and no note credits the player with it (FR-002).</summary>
    [TestMethod]
    public void AYesToOfferedWordsIsNotThePlayersWords()
    {
        string format = Read("kit/skills/dmc-character-sheet-update/records-format.md");
        StringAssert.Contains(format, "A yes to words you offered is not their words: keep the source the line had (its scene, or `inference`)");
        StringAssert.Contains(format, "never write a note that credits the player with it");
    }

    /// <summary>A question to the player about a line quotes the whole line and every finding on it (FR-003).</summary>
    [TestMethod]
    public void AQuestionAboutALineShowsItWholeWithEveryFinding()
    {
        StringAssert.Contains(Read(FullSaveSkill), "quote the whole line and every finding on it, not one of them");
    }

    /// <summary>A changed fact is found with recall and changed in every line that still holds it (FR-004).</summary>
    [TestMethod]
    public void AChangedFactIsChangedInEveryLineThatHoldsIt()
    {
        string sheet = Read(SheetSkill);
        StringAssert.Contains(sheet, "find every other line of this campaign that still holds it with `dmc recall <campaign> <its words>`");
        StringAssert.Contains(sheet, "change each in the same turn; never a linked or closed campaign's");
    }

    /// <summary>The full save fits a sheet to its budget by moving whole entries, never by rewording one (FR-005).</summary>
    [TestMethod]
    public void TheFullSaveMovesWholeEntriesAndNeverRewordsToFit()
    {
        string save = Read(FullSaveSkill);
        StringAssert.Contains(save, "each part keeping its words and source");
        StringAssert.Contains(save, "by moving whole entries, never by rewording or shortening one");
        StringAssert.Contains(save, "if nothing can move, ask the player");
        StringAssert.Contains(save, "on a sheet, whole entries moved, never one reworded, as step 2 says");
    }

    /// <summary>A routine order is carried out when its time has passed, not kept as pending (FR-006).</summary>
    [TestMethod]
    public void ARoutineOrderIsCarriedOutWhenItsTimeHasPassed()
    {
        StringAssert.Contains(Read("kit/skills/dmc-update-game-state/SKILL.md"),
            "from what is settled (a price in canon, an agreed deal, a roll made then), or ask the player for an amount nothing settles, and delete it, here and wherever else it is carried (a session log's loose ends, the Arc plan in `story/dm-notes.md`); never keep it as pending, or offer it back to the player as a task");
        StringAssert.Contains(Read(FullSaveSkill), "A routine order (no roll or choice on the way) whose time has passed is carried out, as `dmc-update-game-state` says, not kept as pending in any file that carries it");
    }

    /// <summary>A migration step that fills a line copies words exactly and never turns one kind of fact into another (FR-007).</summary>
    [TestMethod]
    public void AMigrationStepCopiesWordsAndKeepsEachFactsKind()
    {
        string migrate = Read("kit/skills/dmc-migrate-campaign/SKILL.md").Replace("\n", " ");
        StringAssert.Contains(migrate, "A step that fills a line from other lines copies their words exactly, with the source each gives");
        StringAssert.Contains(migrate, "never becomes a line of another kind (a name they use), and a line no file holds is not written");
        StringAssert.Contains(migrate, "Before writing a new line, check it against the same sheet's other lines (its History, a limit, a ruling); on a conflict, ask the player");
    }

    /// <summary>A play card copies each line's words only once recall shows no later ruling changed it (FR-010).</summary>
    [TestMethod]
    public void APlayCardCopiesOnlyLinesNoLaterRulingChanged()
    {
        StringAssert.Contains(Read(SheetSkill), "when the character joins the party or the player asks, copying each line's words once `dmc recall` shows no later ruling or History entry changed it");
    }

    /// <summary>
    /// The words people use for a person go in their record, only as said in play or by the player, never DMC's own words
    /// out of character; nothing tells DMC to write canon's <c>(also: …)</c> register, which migration 010 removed (FR-011).
    /// </summary>
    [TestMethod]
    public void NamesGoInTheRecordAndNeverFromDmcsOwnWords()
    {
        string save = Read(FullSaveSkill);
        StringAssert.Contains(save, "only words said in play or by the player, never your own words out of character");
        Assert.DoesNotContain("(also:", save, "migration 010 removed canon's (also: …) register");
        Assert.DoesNotContain("(also:", Read("kit/dm-rules.md"), "migration 010 removed canon's (also: …) register");
    }
}
