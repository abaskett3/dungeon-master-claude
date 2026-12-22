using Dmc.Campaign;

namespace Dmc.Tests.Campaign;

/// <summary>
/// <see cref="CarryOver"/> (plan 399, issue #405): the places, people and links a sequel's own files leave out of its
/// digests, on files made here. The command that prints them is tested in <see cref="WorldCarriedTests"/>, and the
/// migration's check with its fixture in <c>MigrationGoldenTests</c>.
/// </summary>
[TestClass]
public sealed class CarryOverTests
{
    /// <summary>A campaign's files as <see cref="CarryOver.Files"/> reads them.</summary>
    readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    /// <summary>Puts a minor table of rows in the files.</summary>
    /// <param name="rows">Each row's name and <c>met</c>.</param>
    void Rows(params (string Name, string Met)[] rows) =>
        _files["records/minor-npcs.json"] = $$"""{ "minor": [{{string.Join(", ", rows.Select(r => $$"""{ "name": "{{r.Name}}", "role": "someone", "met": "{{r.Met}}", "source": "setup" }"""))}}] }""";

    /// <summary>Puts a person's record in the files.</summary>
    /// <param name="person">Their name.</param>
    /// <param name="knows">A line of their Relationships.</param>
    void Record(string person, string knows = "nobody yet") => _files[$"records/{person.ToLowerInvariant().Replace(' ', '-')}.json"] =
        $$"""{ "person": "{{person}}", "sheet": "npc-x.md", "rows": [], "lists": [{ "list": "Relationships", "text": "{{knows}}", "section": "Relationships", "source": "setup" }] }""";

    /// <summary>The lines of the gaps nothing settles.</summary>
    string[] Open() => [.. CarryOver.Find(_files).Open.Select(g => g.Line)];

    /// <summary>A place three sessions name, over all the digests together, needs a record; one that two name does not.</summary>
    [TestMethod]
    public void APlaceOfThreeSessionsNeedsARecord()
    {
        _files["digests/old/places.md"] = "# Places\n\n## The Heron, Reed Lane\n\n- An inn. (s1.1)\n- Its door. (s1.4)\n- Its cellar. (s2)\n\n## The ford\n\n- Shallow. (s1, s2)\n";
        _files["digests/older/places.md"] = "# Places\n\n## the Heron, Reed Lane (the inn)\n\n- Built of oak. (s1.1)\n";
        CollectionAssert.AreEqual(new[] { "no-place: The Heron, Reed Lane (3 sessions, no place record): digests/old/places.md:5-7, digests/older/places.md:5" }, Open());
        _files["places/heron.json"] = """{ "name": "The Heron", "here": [] }""";
        Assert.IsEmpty(Open(), "a record of the name before the comma is that place's");
        _files["places/heron.json"] = """{ "name": "Nan's house", "aliases": ["the heron, reed lane"], "here": [] }""";
        Assert.IsEmpty(Open(), "an alias names it too");
    }

    /// <summary>A row that says only when someone was met is thin when a digest has a heading for them; one that says what happened is not.</summary>
    [TestMethod]
    public void ARowThatSaysOnlyWhenIsThin()
    {
        _files["digests/old-road/people.md"] = "# People\n\n## Nan Sedge\n\n- Keeps the inn. (s1)\n\n## Tob\n\n- Ferries barrels. (s1)\n\n## Ash\n\n- Sings. (s1)\n";
        Rows(("Nan Sedge", "old-road s1.2 (named only)"), ("Tob", "old-road s1; ferried Wren over for nothing"), ("Ash", ""), ("Nobody", "old-road s3"));
        CollectionAssert.AreEqual(new[]
        {
            "thin-row: Nan Sedge (met: old-road s1.2 (named only)): digests/old-road/people.md:5",
            "thin-row: Ash (met: nothing): digests/old-road/people.md:13",
        }, Open());
    }

    /// <summary>Two people whom twenty digest lines name together are linked when either one's file names the other; a line nearest one of them comes first.</summary>
    [TestMethod]
    public void TwoPeopleOftenTogetherNeedALink()
    {
        string Lines(int count) => "# World\n\n## Lore\n\n" + string.Concat(Enumerable.Range(1, count).Select(i => $"- Mara and Nan met by the river, {new string('x', i)}. (s1)\n"));
        Record("Mara Quill");
        Rows(("Nan Sedge", "old s1; she once hid someone in the cellar"));
        _files["digests/old/people.md"] = "# People\n\n## Nan Sedge\n\n- Mara owes her a night's sleep and a great deal more than that. (s2)\n";
        _files["digests/old/world.md"] = Lines(18);
        Assert.IsEmpty(Open(), "nineteen lines are not enough");
        _files["digests/old/world.md"] = Lines(19);
        var open = Open();
        Assert.HasCount(1, open);
        StringAssert.StartsWith(open[0], "no-link: Mara Quill + Nan Sedge (20 lines name both, neither file does): digests/old/people.md:5, digests/old/world.md:5, ");
        Rows(("Nan Sedge", "old s1; she hid Mara in the cellar"));
        Assert.IsEmpty(Open(), "the row names the person of the record");
        Rows(("Nan Sedge", "old s1; she once hid someone in the cellar"));
        Record("Mara Quill", "Nan hid her once.");
        Assert.IsEmpty(Open(), "the record names the person of the row");
    }

    /// <summary>A family's surname names none of its people, so two of them are not taken for linked by it, nor is a line that says only it.</summary>
    [TestMethod]
    public void ASharedSurnameNamesNobody()
    {
        Record("Mara Quill", "the Quill family is large.");
        Rows(("Odo Quill", "old s1; sold her a boat once"), ("Nan Sedge", "old s1; knew the Quill boats well"));
        _files["digests/old/world.md"] = "# World\n\n## Lore\n\n" + string.Concat(Enumerable.Range(1, 20).Select(i => $"- Mara and Odo sailed, day {i}. (s1)\n"))
            + string.Concat(Enumerable.Range(1, 20).Select(i => $"- Nan sold rope to a Quill, day {i}. (s1)\n"));
        var open = Open();
        Assert.HasCount(1, open, string.Join("\n", open));
        StringAssert.StartsWith(open[0], "no-link: Mara Quill + Odo Quill (20 lines");
    }

    /// <summary>A settled line takes its gap off the list, in any case, and is counted; a bad line is a problem, and one that settles nothing is not.</summary>
    [TestMethod]
    public void ASettledGapIsCountedAndABadLineIsNamed()
    {
        _files["digests/old/places.md"] = "# Places\n\n## The cellar\n\n- Dark. (s1, s2, s3)\n";
        _files["digests/settled.tsv"] = "# what the world no longer needs\nno-place\tthe Cellar\ta room of the Heron\nno-place\tThe attic\tgone\n";
        var found = CarryOver.Find(_files);
        Assert.IsEmpty(found.Open);
        Assert.IsEmpty(found.Problems);
        Assert.AreEqual(1, found.Settled);
        _files["digests/settled.tsv"] = "no-place\tThe cellar\nno-room\tThe cellar\tgone\n";
        found = CarryOver.Find(_files);
        Assert.HasCount(1, found.Open);
        Assert.HasCount(2, found.Problems, string.Join("\n", found.Problems));
        foreach (string problem in found.Problems)
            StringAssert.Contains(problem, "digests/settled.tsv");
    }

    /// <summary>A campaign with no digest leaves nothing behind, whatever its rows say.</summary>
    [TestMethod]
    public void ACampaignWithNoDigestHasNoGap()
    {
        Rows(("Nan Sedge", "s1"));
        Assert.IsEmpty(Open());
    }
}
