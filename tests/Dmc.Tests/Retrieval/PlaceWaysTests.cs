using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// The checks of the ways between places (plan 397, issue #182), <see cref="PlaceWays"/>: directions that cannot all be
/// true, ways written on both records, and what an edit may change.
/// </summary>
[TestClass]
public sealed class PlaceWaysTests
{
    /// <summary>A way.</summary>
    static PlaceRecords.Neighbour Way(string place, string direction, string travel = "", string source = "s3") => new(place, direction, travel, source);

    /// <summary>A place record with a file name, a name and its ways.</summary>
    static (string File, PlaceRecords.Record Record) Place(string file, string name, params PlaceRecords.Neighbour[] ways) =>
        Named(file, name, [], ways);

    /// <summary>A place record with aliases.</summary>
    static (string File, PlaceRecords.Record Record) Named(string file, string name, string[] aliases, params PlaceRecords.Neighbour[] ways) =>
        (file + ".json", new PlaceRecords.Record(name, aliases, null, null, ways, [], [], null));

    /// <summary>Two records that each put the other to the south cannot both be true; each is named with its record and source, and it is a way written twice too.</summary>
    [TestMethod]
    public void TwoRecordsThatBothSaySouthConflict()
    {
        var findings = PlaceWays.Findings([Place("pinebrook", "Pinebrook", Way("Riverhold", "south")), Place("riverhold", "Riverhold", Way("Pinebrook", "south", source: "s9"))]);
        CollectionAssert.AreEqual(new[]
        {
            "way-conflict: these cannot all be true: Riverhold is south from Pinebrook (places/pinebrook.json, s3); Pinebrook is south from Riverhold (places/riverhold.json, s9): what play set down first stands; if play said both, ask the player",
            "way-twice: the way between Pinebrook and Riverhold is in places/pinebrook.json (\"south\", s3) and in places/riverhold.json (\"south\", s9): keep one, the older if they differ, and delete the other",
        }, findings);
    }

    /// <summary>A contradiction that only shows through a third place is found once, whichever way each record words it.</summary>
    [TestMethod]
    [DataRow("north", "north", "north", true)]
    [DataRow("north", "north", "south", false)]
    [DataRow("North-East", "due north", "northwest", true)]
    [DataRow("east", "east", "south-east", true)]
    [DataRow("up", "up", "up", true)]
    [DataRow("north", "east", "north", false)]
    [DataRow("north", "up the ridge", "north", false)]
    [DataRow("south (the vault's door)", "south", "south", false)]
    public void ALoopThroughThreePlacesConflicts(string first, string second, string third, bool conflict)
    {
        var findings = PlaceWays.Findings([Place("a", "Alder", Way("Birch", first)), Place("b", "Birch", Way("Cedar", second)), Place("c", "Cedar", Way("Alder", third))]);
        Assert.HasCount(conflict ? 1 : 0, findings, string.Join("\n", findings));
        Assert.IsTrue(findings.All(f => f.StartsWith("way-conflict: ", StringComparison.Ordinal)));
    }

    /// <summary>A neighbour is matched by name or alias, whole, ignoring case and a leading "the"; a name of two records, of none, or only the start of a longer one matches nothing.</summary>
    [TestMethod]
    [DataRow("the Undercroft", true)]
    [DataRow("founders' hall", true)]
    [DataRow("the mill", false)]
    [DataRow("the undercroft stair", false)]
    [DataRow("Crow's Bend", false)]
    public void ANeighbourIsMatchedByItsWholeName(string name, bool found)
    {
        var findings = PlaceWays.Findings([
            Named("crypts", "The crypts", ["the mill"], Way(name, "", "three steps down")),
            Named("undercroft", "Undercroft", ["the founders' hall", "the mill"], Way("crypts", "south", "three steps up")),
        ]);
        Assert.HasCount(found ? 1 : 0, findings, string.Join("\n", findings));
        if (found)
            StringAssert.StartsWith(findings[0], "way-twice: the way between The crypts and Undercroft is in places/crypts.json (\"three steps down\", s3)");
    }

    /// <summary>A direction on one record and only a travel on the other are two facts, each written once.</summary>
    [TestMethod]
    public void ADirectionAndATravelOnTwoRecordsAreNotTwice() =>
        Assert.IsEmpty(PlaceWays.Findings([Place("a", "Alder", Way("Birch", "north")), Place("b", "Birch", Way("Alder", "", "a day on foot"))]));

    /// <summary>An edit is refused for a finding it brings, and never for one that was there before it, whatever else it changes.</summary>
    [TestMethod]
    public void AnEditIsRefusedOnlyForAFindingItBrings()
    {
        var riverhold = Place("riverhold", "Riverhold", Way("Pinebrook", "south"));
        var before = Place("pinebrook", "Pinebrook").Record;
        var twice = Place("pinebrook", "Pinebrook", Way("Riverhold", "north"));
        StringAssert.StartsWith(PlaceWays.CheckEdit([twice, riverhold], "pinebrook.json", before, _ => false), "way-twice: ");
        StringAssert.StartsWith(PlaceWays.CheckEdit([twice, riverhold], "pinebrook.json", null, _ => false), "way-twice: ", "a new record brings all it holds");
        var reworded = Place("pinebrook", "Pinebrook", Way("Riverhold", "north", source: "s3, s4"), Way("Alder", "east"));
        Assert.IsNull(PlaceWays.CheckEdit([reworded, riverhold], "pinebrook.json", twice.Record, _ => false), "the way was twice before");
        Assert.IsNull(PlaceWays.CheckEdit([twice, riverhold, Place("alder", "Alder")], "alder.json", null, _ => false), "two other records' finding");
        Assert.IsNull(PlaceWays.CheckEdit([Place("pinebrook", "Pinebrook"), riverhold], "pinebrook.json", twice.Record, _ => false), "deleting the copy is the fix");
    }

    /// <summary>A plain direction stays: another word in its place needs a new source that notes the old one; more detail, or a way that goes, does not.</summary>
    [TestMethod]
    [DataRow("south", "s3", true)]
    [DataRow("south", "s15", true)]
    [DataRow("south", "s15 (was s3)", false)]
    [DataRow("east, then south", "s15", true)]
    [DataRow("north, along the river", "s3", false)]
    [DataRow("north-east", "s15", false)]
    [DataRow("due north", "s15", false)]
    [DataRow("south, past the north bridge", "s3", true)]
    [DataRow("northern road, then south", "s3", true)]
    [DataRow("", "s15", false)]
    public void AChangedDirectionNotesTheOldOne(string direction, string source, bool refused)
    {
        var before = Place("pinebrook", "Pinebrook", Way("Riverhold", "north", "a day")).Record;
        string? refusal = PlaceWays.CheckEdit([Place("pinebrook", "Pinebrook", Way("the Riverhold", direction, "a day", source))], "pinebrook.json", before, _ => false);
        Assert.AreEqual(refused ? $"places/pinebrook.json: Riverhold was north (s3) and is now {direction} ({source}): a place stays where play put it, and a change the player agreed to notes the old one in its source, \"s15 (was s3)\"" : null, refusal);
    }

    /// <summary>A neighbour written by its alias in the same edit is still the same place.</summary>
    [TestMethod]
    public void AWayRenamedToAnAliasIsTheSameWay()
    {
        var before = Place("pinebrook", "Pinebrook", Way("Riverhold", "north")).Record;
        Assert.IsNotNull(PlaceWays.CheckEdit([Place("pinebrook", "Pinebrook", Way("the city", "south")), Named("riverhold", "Riverhold", ["the city"])], "pinebrook.json", before, _ => false));
    }

    /// <summary>A rewind puts back the fact a source's note names; another source, or a scene whose number only starts the same, is a new change.</summary>
    [TestMethod]
    [DataRow("s3", false)]
    [DataRow("s1", true)]
    [DataRow("s15", true)]
    public void ARewindPutsBackTheNotedDirection(string source, bool refused)
    {
        var before = Place("pinebrook", "Pinebrook", Way("Riverhold", "south", source: "s15 (was s3, s12)")).Record;
        Assert.AreEqual(refused, PlaceWays.CheckEdit([Place("pinebrook", "Pinebrook", Way("Riverhold", "north", source: source))], "pinebrook.json", before, _ => false) is not null);
    }

    /// <summary>
    /// Every refusal, whichever finding it gives, names each direction the edit changed, so putting them all back is known
    /// from the log and stands; a later change the log does not hold is refused, the old refusal notwithstanding.
    /// </summary>
    [TestMethod]
    public void PuttingBackARefusedEditStands()
    {
        var birch = Place("b", "Birch", Way("Cedar", "north"));
        var alder = Place("a", "Alder", Way("Birch", "north"));
        var dell = Place("d", "Dell");
        var good = Place("c", "Cedar", Way("Alder", "south"), Way("Dell", "up the ridge"));
        var moved = Place("c", "Cedar", Way("Alder", "north"), Way("Dell", "down"));
        string? refusal = PlaceWays.CheckEdit([alder, birch, moved, dell], "c.json", good.Record, _ => false);
        StringAssert.StartsWith(refusal, "way-conflict: ");
        StringAssert.EndsWith(refusal, " (places/c.json: Alder was south (s3) and is now north (s3); places/c.json: Dell was up the ridge (s3) and is now down (s3))");
        bool Log(string text) => refusal!.Contains(text, StringComparison.Ordinal);
        Assert.IsNull(PlaceWays.CheckEdit([alder, birch, good, dell], "c.json", moved.Record, Log));
        Assert.IsNotNull(PlaceWays.CheckEdit([alder, birch, good, dell], "c.json", moved.Record, _ => false));
        var noted = Place("c", "Cedar", Way("Alder", "north", source: "s15 (was s3)"));
        Assert.IsNotNull(PlaceWays.CheckEdit([Place("c", "Cedar", Way("Alder", "south", source: "s15 (was s3)")), alder], "c.json", noted.Record, Log), "the change was agreed since");
    }

    /// <summary>A source that noted an earlier change does not cover the next one.</summary>
    [TestMethod]
    public void AnOldNoteDoesNotCoverANewChange()
    {
        var before = Place("pinebrook", "Pinebrook", Way("Riverhold", "north", source: "s15 (was s3)")).Record;
        Assert.IsNotNull(PlaceWays.CheckEdit([Place("pinebrook", "Pinebrook", Way("Riverhold", "south", source: "s15 (was s3)"))], "pinebrook.json", before, _ => false));
    }
}
