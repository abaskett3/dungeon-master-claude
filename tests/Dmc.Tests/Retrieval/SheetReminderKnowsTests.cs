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
            "- The weir floods at the new moon (s2).", "### Told to the PC", "- Nothing yet.", "", "## Secrets", "", "- never printed"));
        CollectionAssert.AreEqual(new[] { "- The weir floods at the new moon (s2).", "### Told to the PC", "- Nothing yet." }, knows);
        Assert.AreEqual(0, left);
    }

    /// <summary>A sheet with no such section, or an empty one, has no lines.</summary>
    [TestMethod]
    public void NoSectionOrAnEmptyOneHasNoLines()
    {
        Assert.HasCount(0, SheetReminder.KnowsLines(Sheet("# Oswin Reed", "", "- **Looks**: wet boots")).Knows);
        Assert.HasCount(0, SheetReminder.KnowsLines(Sheet("# Oswin Reed", "", "## What they know", "", "<!-- Information. -->", "", "## Secrets")).Knows);
    }

    /// <summary>Over the person's cap, the latest lines are kept in the sheet's order and the earlier ones counted.</summary>
    [TestMethod]
    public void OverTheCapTheLatestLinesAreKept()
    {
        var lines = new List<string> { "# Oswin Reed", "", "## What they know", "" };
        lines.AddRange(Enumerable.Range(1, 30).Select(i => $"- Fact {i:00}: {new string('k', 80)}"));
        var (knows, left) = SheetReminder.KnowsLines(Sheet([.. lines]));
        Assert.IsGreaterThan(0, left);
        Assert.AreEqual(30, knows.Count + left);
        StringAssert.StartsWith(knows[^1], "- Fact 30");
        StringAssert.StartsWith(knows[0], $"- Fact {left + 1:00}");
        Assert.IsLessThanOrEqualTo(SheetReminder.KnowsCapBytes, knows.Sum(Recall.Bytes) + Recall.Bytes("## What they know") + Recall.Bytes($"({left} earlier lines: read the sheet)"));
    }

    /// <summary>Everyone's field lines come before anyone's knowledge: a long knowledge block does not keep out the next person's looks.</summary>
    [TestMethod]
    public void FieldLinesComeFirstThenKnowledgeWhileItFits()
    {
        var hala = new SheetReminder.Person("npc-hala.md", "Hala", 0, ["- **Looks**: silver"], ["- " + new string('k', 300)]);
        var tam = new SheetReminder.Person("npc-tam.md", "Tam", 1, ["- **Looks**: flour"], ["- short"]);
        var all = SheetReminder.Lines([hala, tam], "abcd1234");
        Assert.HasCount(7, all);
        StringAssert.EndsWith(all[0], "): Hala; Tam");
        CollectionAssert.AreEqual(new[] { "character-sheets/npc-hala.md | - **Looks**: silver", "character-sheets/npc-hala.md | ## What they know" }, all.Skip(1).Take(2).ToList());

        // Room for both people's looks and Tam's short knowledge, not Hala's long one.
        int cap = System.Text.Encoding.UTF8.GetByteCount(string.Join("\n", all) + "\n") - 200;
        var cut = SheetReminder.Lines([hala, tam], "abcd1234", cap);
        CollectionAssert.AreEqual(new[]
        {
            all[0],
            "character-sheets/npc-hala.md | - **Looks**: silver",
            "character-sheets/npc-tam.md | - **Looks**: flour",
            "character-sheets/npc-tam.md | ## What they know",
            "character-sheets/npc-tam.md | - short",
        }, cut);
    }

    /// <summary>A person with knowledge and no field lines is shown when the knowledge fits.</summary>
    [TestMethod]
    public void APersonWithOnlyKnowledgeIsShown()
    {
        var oswin = new SheetReminder.Person("npc-oswin.md", "Oswin", 0, [], ["- The weir floods."]);
        CollectionAssert.AreEqual(new[] { "character-sheets/npc-oswin.md | ## What they know", "character-sheets/npc-oswin.md | - The weir floods." },
            SheetReminder.Lines([oswin], "abcd1234").Skip(1).ToList());
    }
}
