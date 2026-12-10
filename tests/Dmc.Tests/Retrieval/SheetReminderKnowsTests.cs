using Dmc.PersonRecords;
using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// Spec 052: how the hook's sheet lines take a person's "What they know" lines (<see cref="SheetReminder.KnowsLines"/>)
/// and fit them after everyone's field lines (<see cref="SheetReminder.Lines"/>). Invented text only.
/// </summary>
[TestClass]
public sealed class SheetReminderKnowsTests
{
    /// <summary>A sheet's lines, measured as the hook reads them.</summary>
    static List<Dmc.Size.Line> Sheet(params string[] lines) => RecordSheet.Measured(lines);

    /// <summary>The section's lines with text, outside comments, up to the next section; a deeper heading is part of it.</summary>
    [TestMethod]
    public void TheSectionsLinesAreTakenUpToTheNextSection()
    {
        var (knows, left) = SheetReminder.KnowsLines(Sheet(
            "# Oswin Reed", "", "- **Looks**: wet boots", "", "## What they know", "", "<!-- Information they hold. -->",
            "- The weir floods at the new moon (s2).", "### Told to the PC", "- Nothing yet.", "", "## Secrets", "", "- never printed"), "npc-oswin.md");
        CollectionAssert.AreEqual(new[] { "- The weir floods at the new moon (s2).", "### Told to the PC", "- Nothing yet." }, knows);
        Assert.AreEqual(0, left);
    }

    /// <summary>A sheet with no such section, or an empty one, has no lines.</summary>
    [TestMethod]
    public void NoSectionOrAnEmptyOneHasNoLines()
    {
        Assert.HasCount(0, SheetReminder.KnowsLines(Sheet("# Oswin Reed", "", "- **Looks**: wet boots"), "npc-oswin.md").Knows);
        Assert.HasCount(0, SheetReminder.KnowsLines(Sheet("# Oswin Reed", "", "## What they know", "", "<!-- Information. -->", "", "## Secrets"), "npc-oswin.md").Knows);
    }

    /// <summary>Over the person's cap, the latest lines are kept in the sheet's order and the earlier ones counted.</summary>
    [TestMethod]
    public void OverTheCapTheLatestLinesAreKept()
    {
        var lines = new List<string> { "# Oswin Reed", "", "## What they know", "" };
        lines.AddRange(Enumerable.Range(1, 30).Select(i => $"- Fact {i:00}: {new string('k', 80)}"));
        var (knows, left) = SheetReminder.KnowsLines(Sheet([.. lines]), "npc-oswin.md");
        Assert.IsGreaterThan(0, left);
        Assert.AreEqual(30, knows.Count + left);
        StringAssert.StartsWith(knows[^1], "- Fact 30");
        StringAssert.StartsWith(knows[0], $"- Fact {left + 1:00}");
        const string Prefix = "character-sheets/npc-oswin.md | ";
        var printed = new[] { "## What they know", $"({left} earlier lines: read the sheet)" }.Concat(knows);
        Assert.IsLessThanOrEqualTo(SheetReminder.KnowsCapBytes, printed.Sum(l => Recall.Bytes(Prefix + l)), "the cap counts each line as printed");
    }

    /// <summary>A section that fits whole prints whole, with no count line reserved (the code review of PR #328).</summary>
    [TestMethod]
    public void ASectionThatFitsWholeKeepsEveryLine()
    {
        var lines = new List<string> { "# Oswin Reed", "", "## What they know", "" };
        lines.AddRange(Enumerable.Range(1, 10).Select(i => $"- Fact {i:00}: {new string('k', 64)}"));
        var (knows, left) = SheetReminder.KnowsLines(Sheet([.. lines]), "npc-oswin.md");
        Assert.AreEqual(0, left);
        Assert.HasCount(10, knows);
    }

    /// <summary>A latest line too long for the cap is kept cut short, so the newest knowledge never vanishes (the code review of PR #328).</summary>
    [TestMethod]
    public void ALatestLineTooLongForTheCapIsCutShort()
    {
        var (knows, left) = SheetReminder.KnowsLines(Sheet("# Oswin Reed", "", "## What they know", "", "- old", "- New: " + new string('k', 2_000)), "npc-oswin.md");
        Assert.AreEqual(1, left);
        Assert.HasCount(1, knows);
        StringAssert.StartsWith(knows[0], "- New: kkk");
        StringAssert.EndsWith(knows[0], "…");
        Assert.IsLessThanOrEqualTo(SheetReminder.KnowsCapBytes,
            new[] { "## What they know", "(1 earlier line: read the sheet)", knows[0] }.Sum(l => Recall.Bytes("character-sheets/npc-oswin.md | " + l)));
    }

    /// <summary>Everyone's field lines come before anyone's knowledge: a long knowledge block does not keep out the next person's looks.</summary>
    [TestMethod]
    public void FieldLinesComeFirstThenKnowledgeWhileItFits()
    {
        var hala = new SheetReminder.Person("npc-hala.md", "Hala", 0, ["- **Looks**: silver"], ["- " + new string('k', 300)]);
        var tam = new SheetReminder.Person("npc-tam.md", "Tam", 1, ["- **Looks**: flour"], ["- short"]);
        var all = SheetReminder.Lines([hala, tam], "abcd1234");
        Assert.HasCount(8, all);
        StringAssert.EndsWith(all[0], "): Hala; Tam");
        CollectionAssert.AreEqual(new[] { SheetReminder.KnowsRule, "character-sheets/npc-hala.md | - **Looks**: silver", "character-sheets/npc-hala.md | ## What they know" }, all.Skip(1).Take(3).ToList());

        // Room for both people's looks and Tam's short knowledge, not Hala's long one.
        int cap = System.Text.Encoding.UTF8.GetByteCount(string.Join("\n", all) + "\n") - 200;
        var cut = SheetReminder.Lines([hala, tam], "abcd1234", cap);
        CollectionAssert.AreEqual(new[]
        {
            all[0],
            SheetReminder.KnowsRule,
            "character-sheets/npc-hala.md | - **Looks**: silver",
            "character-sheets/npc-tam.md | - **Looks**: flour",
            "character-sheets/npc-tam.md | ## What they know",
            "character-sheets/npc-tam.md | - short",
        }, cut);
    }

    /// <summary>
    /// A person whose field lines do not fit gets no knowledge either, so they stay out of the header and a later message
    /// shows their looks and voice (the code review of PR #328).
    /// </summary>
    [TestMethod]
    public void APersonWhoseFieldLinesDoNotFitGetsNoKnowledge()
    {
        var hala = new SheetReminder.Person("npc-hala.md", "Hala", 0, ["- **Looks**: " + new string('s', 600)], ["- short"]);
        var lines = SheetReminder.Lines([hala], "abcd1234", 400);
        Assert.HasCount(0, lines);
    }

    /// <summary>A person with knowledge and no field lines is shown when the knowledge fits.</summary>
    [TestMethod]
    public void APersonWithOnlyKnowledgeIsShown()
    {
        var oswin = new SheetReminder.Person("npc-oswin.md", "Oswin", 0, [], ["- The weir floods."]);
        CollectionAssert.AreEqual(new[] { SheetReminder.KnowsRule, "character-sheets/npc-oswin.md | ## What they know", "character-sheets/npc-oswin.md | - The weir floods." },
            SheetReminder.Lines([oswin], "abcd1234").Skip(1).ToList());
    }

    /// <summary>
    /// The rule that a person knows only their lines and what they saw or were told follows the header once when any
    /// knowledge prints, and not at all when none does (#253, after the #335 replay's moment 3).
    /// </summary>
    [TestMethod]
    public void TheKnowsRulePrintsOnceAndOnlyWithKnowledge()
    {
        var hala = new SheetReminder.Person("npc-hala.md", "Hala", 0, ["- **Looks**: silver"], ["- The vault."]);
        var kibil = new SheetReminder.Person("npc-kibil.md", "Kibil", 1, ["- **Looks**: soot"], ["- Pinebrook."]);
        var tam = new SheetReminder.Person("npc-tam.md", "Tam", 2, ["- **Looks**: flour"], []);
        var both = SheetReminder.Lines([hala, kibil], "abcd1234");
        Assert.AreEqual(1, both.Count(l => l == SheetReminder.KnowsRule));
        Assert.AreEqual(SheetReminder.KnowsRule, both[1]);
        Assert.IsFalse(SheetReminder.Lines([tam], "abcd1234").Contains(SheetReminder.KnowsRule));
    }
}
