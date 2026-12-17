using Dmc.Maps;
using Dmc.Tests.Support;
using static Dmc.Tests.Sheets.SheetFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// <c>maps/live-party.js</c>, the map page's Party and Sheets tabs (plan 394, issue #395), built from the <c>dmc sheet</c>
/// fixture campaign, whose every field that must not be shown holds a word starting <see cref="Spoiler"/>: what it holds,
/// what it never holds, a party with no sheets, a sheet off its template, and when it is built again.
/// </summary>
[TestClass]
public sealed class PartyPageTests
{
    /// <summary>The temporary DMC folder holding the fixture campaign.</summary>
    string _root = "";

    /// <summary>The fixture campaign's folder.</summary>
    string Campaign => Path.Combine(_root, "adventures", Name);

    /// <summary>The data file's path.</summary>
    string DataPath => Path.Combine(Campaign, "maps", PartyPage.DataFile);

    /// <summary>Copies the fixture campaign into a new DMC folder.</summary>
    [TestInitialize]
    public void MakeRoot()
    {
        _root = NewDmcFolder();
        Directory.CreateDirectory(Path.Combine(Campaign, "maps"));
    }

    /// <summary>Deletes the DMC folder.</summary>
    [TestCleanup]
    public void RemoveRoot() => DmcFolders.Delete(_root);

    /// <summary>Builds the data file and returns its payload, read back as JSON.</summary>
    Dmc.Maps.PyDict Build()
    {
        PartyPage.Write(_root, Name);
        string text = File.ReadAllText(DataPath);
        Assert.StartsWith("dmcParty({", text);
        Assert.EndsWith(");\n", text);
        return (Dmc.Maps.PyDict)PyJson.Parse(text["dmcParty(".Length..^3])!;
    }

    /// <summary>The party's members as the payload holds them.</summary>
    static List<Dmc.Maps.PyDict> Members(Dmc.Maps.PyDict data) => [.. ((List<object?>)data["party"]!).Cast<Dmc.Maps.PyDict>()];

    [TestMethod]
    public void EachPartyBlockGivesACardWithTheTemplateFieldsAndItsHp()
    {
        var data = Build();
        var members = Members(data);
        CollectionAssert.AreEqual(new[] { "Ana Reed", "Bram", "Cora" }, members.Select(m => (string)m["name"]!).ToArray());
        var ana = members[0];
        CollectionAssert.AreEqual(new object[] { 21L, 24L, 0L }, (List<object?>)ana["hp"]!);
        var fields = ((List<object?>)ana["fields"]!).Cast<List<object?>>().ToList();
        Assert.HasCount(11, fields);
        Assert.AreEqual("Gold", fields[9][0]);
        Assert.AreEqual("<p>14 gp, 6 sp</p>", fields[9][1]);
        Assert.Contains("3 Harvestmoon, late afternoon", (string)data["asOf"]!);
        string sheets = (string)data["sheets"]!;
        Assert.AreEqual(3, sheets.Split("<section class=\"sheet\">").Length - 1, "Ana, Bram and Cora");
        Assert.DoesNotContain("exported", sheets, "a live page has no export date");
        Assert.IsEmpty((List<object?>)data["notShown"]!);
    }

    [TestMethod]
    public void NothingASheetLeavesOutReachesThePage()
    {
        Edit(_root, "game-state.md", "- the miller's boy: fine", "- the miller's boy: SPOILER-GUEST");
        Edit(_root, "game-state.md", "No fight in progress.", "- **Round**: 1\n\n| Init | Combatant | HP |\n|---|---|---|\n| 12 | SPOILER-FOE | 40/40 |");
        Edit(_root, "game-state.md", "- **Rations**: 6 days", "- **Rations**: 6 days\n- **Note**: SPOILER-NOTE");
        Build();
        string text = File.ReadAllText(DataPath);
        Assert.DoesNotContain(Spoiler, text);
        Assert.DoesNotContain("miller", text, "With the party, not in it, and the Present line are never read");
    }

    [TestMethod]
    public void APartyWithNoSheetsStillHasItsCards()
    {
        Directory.Delete(Path.Combine(Campaign, "character-sheets"), recursive: true);
        Directory.Delete(Path.Combine(Campaign, "records"), recursive: true);
        var data = Build();
        Assert.HasCount(3, Members(data), "Shared supplies has no field of the template, so no card");
        Assert.AreEqual("", data["sheets"]);
    }

    [TestMethod]
    public void ASheetOffItsTemplateIsNamedNotShown()
    {
        Edit(_root, "character-sheets/pc-ana.md", "- **Speed**: 30 ft", "- **Speed**:");
        var data = Build();
        CollectionAssert.AreEqual(new object[] { "Ana Reed" }, (List<object?>)data["notShown"]!);
        string sheets = (string)data["sheets"]!;
        Assert.AreEqual(2, sheets.Split("<section class=\"sheet\">").Length - 1, "Bram and Cora");
        Assert.DoesNotContain("Ana Reed", sheets);
        Assert.HasCount(3, Members(data), "Ana's card still shows");
    }

    [TestMethod]
    public void ItIsBuiltAgainOnlyWhenAPartyFileChanged()
    {
        Assert.IsTrue(PartyPage.Stale(Campaign), "no file yet");
        Build();
        Assert.IsFalse(PartyPage.Stale(Campaign));

        foreach (string file in new[] { "game-state.md", "character-sheets/npc-bram.md", "records/bram.json" })
        {
            File.SetLastWriteTimeUtc(DataPath, DateTime.UtcNow.AddSeconds(-10));
            File.SetLastWriteTimeUtc(PathOf(_root, file), DateTime.UtcNow);
            Assert.IsTrue(PartyPage.Stale(Campaign), file);
            Build();
            Assert.IsFalse(PartyPage.Stale(Campaign), file + ", built again");
        }
    }

    [TestMethod]
    public void TheSamePartyGivesTheSameFile()
    {
        Build();
        byte[] before = File.ReadAllBytes(DataPath);
        Edit(_root, "game-state.md", "- **Conditions** (weather, light): rain", "- **Conditions** (weather, light): clear");
        Build();
        CollectionAssert.AreEqual(before, File.ReadAllBytes(DataPath), "the Scene's weather is not on the page");
        Edit(_root, "game-state.md", "- **HP**: 21 / 24 (temp 0)", "- **HP**: 5 / 24 (temp 3)");
        var data = Build();
        CollectionAssert.AreNotEqual(before, File.ReadAllBytes(DataPath));
        CollectionAssert.AreEqual(new object[] { 5L, 24L, 3L }, (List<object?>)Members(data)[0]["hp"]!);
    }
}
