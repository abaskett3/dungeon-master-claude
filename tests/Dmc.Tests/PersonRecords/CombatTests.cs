using Dmc.Campaign;
using Dmc.PersonRecords;
using Dmc.Sheets;
using Dmc.Tests.Support;

namespace Dmc.Tests.PersonRecords;

/// <summary>A record's <c>combat</c> (plan 405, issue #417): its rules, what it prints, and what it replaces.</summary>
[TestClass]
public sealed class CombatTests
{
    /// <summary>The problems of a <c>combat</c>.</summary>
    static IReadOnlyList<string> Problems(string combat) => CombatFixtures.Read(CombatFixtures.Ana(combat)).Combat!.Problems;

    [TestMethod]
    public void TheFixturesReadWithNoProblem()
    {
        Assert.IsEmpty(Problems(CombatFixtures.AnaCombat));
        Assert.IsEmpty(Problems(CombatFixtures.BramCombat));
        Assert.IsEmpty(Problems("{ \"ac\": \"14\", \"maxHp\": 9 }"), "the rest is optional, and a number may be text");
        Assert.AreEqual("-1", CombatFixtures.Read(CombatFixtures.Ana("{ \"ac\": 14, \"maxHp\": 9, \"initiative\": \"−1\" }")).Combat!.Initiative, "a minus sign is a minus");
    }

    [TestMethod]
    [DataRow("[]", "must be an object")]
    [DataRow("{ \"maxHp\": 9 }", "no \"ac\"")]
    [DataRow("{ \"ac\": 14 }", "no \"maxHp\"")]
    [DataRow("{ \"ac\": \"14 (leather)\", \"maxHp\": 9 }", "\"ac\" must be one whole number")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"armour\": 1 }", "armour")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"initiative\": \"+2, with advantage\" }", "\"initiative\" must be one signed number")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"saves\": { \"LUCK\": \"+2\" } }", "LUCK")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"saves\": { \"WIS\": \"good\" } }", "saves WIS must be one signed number")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"stats\": [[\"Spell save DC\"]] }", "stats 1 must be a label and its value")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"notes\": \"one\" }", "\"notes\" must be a list")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"attacks\": [{ \"roll\": \"+5\" }] }", "attacks 1 has no name")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"attacks\": [{ \"name\": \"Mace\", \"hit\": \"+5\" }] }", "attacks 1: ")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"abilities\": [{ \"name\": \"Parry\", \"when\": \"Sometimes\", \"text\": \"x\" }] }", "abilities 1 when \"Sometimes\" must be one of Action")]
    [DataRow("{ \"ac\": 14, \"maxHp\": 9, \"spells\": [{ \"text\": \"Bless\" }] }", "spells 1 has no level")]
    public void EachBreakIsNamed(string combat, string expected) =>
        Assert.IsTrue(Problems(combat).Any(p => p.Contains(expected, StringComparison.Ordinal)), string.Join("\n", Problems(combat)));

    [TestMethod]
    public void ATextLongerThanItsPlaceIsNamed()
    {
        string Ability(int length) => "{ \"ac\": 14, \"maxHp\": 9, \"abilities\": [{ \"name\": \"Parry\", \"when\": \"Reaction\", \"text\": \"" + new string('x', length) + "\" }] }";
        Assert.IsEmpty(Problems(Ability(160)));
        Assert.AreEqual("abilities 1 text is 161 characters, and may be 160: say only what the fight needs", Problems(Ability(161)).Single());
    }

    /// <summary>The printed sheets of a PC and a companion have every label of their template's combat parts, so the sheet's check finds nothing wrong in them.</summary>
    [TestMethod]
    public void TheSheetPrintsItsNumbersUnderTheTemplatesLabels()
    {
        string pc = string.Join("\n", RecordSheet.Print(CombatFixtures.Read(CombatFixtures.Ana()), sources: false));
        foreach (string line in new[] { "- **Class and level**: Cleric 7, Light Domain", "- **Armor Class**: 17; AC 18 with Bram within 5 ft", "- **Max HP**: 47", "- **Initiative**: -1",
                     "| Save | +2 | -1 | +2 | +0 | +7 | +4 |", "| Mace | +5 to hit | 1d6+2 bludgeoning | 5 ft |", "- **Cantrips**: Guidance, Light, Sacred Flame" })
            StringAssert.Contains(pc, line);

        string npc = string.Join("\n", RecordSheet.Print(CombatFixtures.Read(CombatFixtures.Bram()), sources: false));
        foreach (string line in new[] { "- **AC, max HP, speed, saves, senses**: Fighter 7, Battle Master; AC 19; HP 68; speed 30 ft; saves STR +7",
                     "- **Attacks**: Longsword +7 to hit, 1d8+6 slashing, 5 ft, Sap", "- **Items used in play**: none", "- **Spells or special abilities**: Maneuver DC 15, Attacks 2, Critical hit 19 or 20" })
            StringAssert.Contains(npc, line);
        StringAssert.Contains(npc, "Parry (Reaction, uses Superiority dice): Reduce melee damage by d8+2.");
    }

    [TestMethod]
    public void TheSheetsCheckReadsTheNumbersOfCombat()
    {
        string root = Dmc.Tests.Sheets.SheetFixtures.NewDmcFolder();
        try
        {
            CombatFixtures.Write(Path.Combine(root, "adventures", Dmc.Tests.Sheets.SheetFixtures.Name));
            var findings = SheetCheck.Run(SheetExport.Party(root, Dmc.Tests.Sheets.SheetFixtures.Name).Sheets);
            string[] combat = ["Combat", "Armor Class", "Max HP", "Initiative", "Speed", "Senses", "Attacks", "Save", "Class and level", "Cantrips", "Items used", "Spells or special", "AC, max HP", "Recharge"];
            var wrong = findings.Findings.Concat(findings.Warnings).Where(f => combat.Any(c => f.Contains(c, StringComparison.Ordinal))).ToList();
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }
        finally
        {
            DmcFolders.Delete(root);
        }
    }

    [TestMethod]
    public void AFactOrListCombatReplacesIsNamedAndOthersAreNot()
    {
        string json = CombatFixtures.Bram().Replace("\"lists\": [", """
            "lists": [
              { "list": "Attacks", "text": "longsword +7", "card": true, "source": "setup" },
              { "list": "Looks", "text": "broad", "card": true, "source": "setup" },
            """, StringComparison.Ordinal).Replace("\"facts\": [", "\"facts\": [ { \"key\": \"AC\", \"value\": \"19\", \"section\": \"Stat block\", \"source\": \"setup\" },", StringComparison.Ordinal);
        CollectionAssert.AreEquivalent(new[] { "AC", "Attacks" }, Combat.Replaced(CombatFixtures.Read(json)));
        Assert.IsEmpty(Combat.Replaced(CombatFixtures.Read(json.Replace(CombatFixtures.BramCombat, "null", StringComparison.Ordinal).Replace("\"combat\": null,", "", StringComparison.Ordinal))), "no combat replaces nothing");
        Assert.AreEqual(1, RecordSheet.Print(CombatFixtures.Read(json), sources: false).Count(l => l.StartsWith("- **Attacks**", StringComparison.Ordinal)), "the sheet prints each once");
    }

    [TestMethod]
    public void TheSequelsDigestKeepsTheNumbers()
    {
        var units = SequelDigest.RecordUnits(CombatFixtures.Ana()).Select(u => u.Unit).ToList();
        Assert.IsTrue(units.Any(u => u.Contains("Armor Class", StringComparison.Ordinal) && u.Contains("17", StringComparison.Ordinal)), string.Join("\n", units));
        Assert.IsTrue(units.Any(u => u.Contains("Mace", StringComparison.Ordinal)), string.Join("\n", units));
    }
}
