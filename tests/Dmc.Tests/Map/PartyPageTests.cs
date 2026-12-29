using Dmc.Maps;
using Dmc.Tests.Support;
using static Dmc.Tests.Sheets.SheetFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// <c>maps/live-party.js</c>, the map page's party cards, the sheet under them and the Sheets tab (plan 394, issue #395;
/// plan 396, issue #401), built from the <c>dmc sheet</c> fixture campaign, whose every field that must not be shown holds
/// a word starting <see cref="Spoiler"/>: what it holds (fields, resources as pips and chips, stat tiles, one sheet per
/// member), what it never holds, a party with no sheets, a sheet off its template, and when it is built again.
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

    /// <summary>The sheets as the payload holds them, one HTML string each.</summary>
    static List<string> Sheets(Dmc.Maps.PyDict data) => [.. ((List<object?>)data["sheets"]!).Cast<string>()];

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
        var sheets = Sheets(data);
        Assert.HasCount(3, sheets, "Ana, Bram and Cora, one sheet each");
        Assert.IsTrue(sheets.All(s => s.Split("<section class=\"sheet\">").Length == 2));
        Assert.DoesNotContain("exported", string.Concat(sheets), "a live page has no export date");
        Assert.IsEmpty((List<object?>)data["notShown"]!);
        Assert.IsEmpty((List<object?>)data["partial"]!);
        CollectionAssert.AreEqual(new object?[] { 0L, 1L, 2L }, members.Select(m => m["sheet"]).ToArray(), "each card points at its own sheet");
        Assert.IsTrue(members.All(m => (bool)m["failed"]! == false));
        CollectionAssert.AreEqual(new object[] { "Ana Reed", "Ana Reed", "pc-ana" }, (List<object?>)ana["names"]!);
        CollectionAssert.AreEqual(new object[] { true, false, false }, members.Select(m => m["pc"]).ToArray());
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

        // live-data.js (plan 396) is built from the map file alone, so nothing of game-state.md or the sheets reaches it
        string map = Path.Combine(Campaign, "maps", MapRedraw.LiveFile);
        File.WriteAllText(map, "{\"title\": \"Yard\", \"grid\": [\"....\", \"....\"], \"tokens\": [{\"id\": \"@\", \"name\": \"Ana\", \"kind\": \"pc\", \"at\": \"A1\"}]}");
        MapRedraw.Draw(map, png: false);
        Assert.DoesNotContain(Spoiler, File.ReadAllText(Path.Combine(Campaign, "maps", MapRedraw.DataFile)));
    }

    [TestMethod]
    public void APartyWithNoSheetsStillHasItsCards()
    {
        Directory.Delete(Path.Combine(Campaign, "character-sheets"), recursive: true);
        Directory.Delete(Path.Combine(Campaign, "records"), recursive: true);
        var data = Build();
        Assert.HasCount(3, Members(data), "Shared supplies has no field of the template, so no card");
        Assert.IsEmpty(Sheets(data));
        Assert.IsTrue(Members(data).All(m => m["sheet"] is null && (bool)m["failed"]! == false && ((List<object?>)m["tiles"]!).Count == 0 && m["ac"] is null));
    }

    [TestMethod]
    public void ASheetWithALayoutProblemIsShownAndMarked()
    {
        // Plan 404: a blank field, a label and a section the template does not have. Nothing of the last two is on the page.
        Edit(_root, "character-sheets/pc-ana.md", "- **Speed**: 30 ft", "- **Speed**:\n- **Growth**: SPOILER-LABEL");
        File.AppendAllText(Path.Combine(Campaign, "character-sheets", "pc-ana.md"), "\n## Secrets\n\n- SPOILER-SECTION\n");
        var data = Build();
        Assert.HasCount(3, Sheets(data));
        CollectionAssert.AreEqual(new object[] { 0L }, (List<object?>)data["partial"]!, "Ana's sheet alone is marked");
        Assert.IsEmpty((List<object?>)data["notShown"]!);
        var ana = Members(data)[0];
        Assert.AreEqual(0L, ana["sheet"]);
        Assert.AreEqual(false, ana["failed"]);
        var tiles = ((List<object?>)ana["tiles"]!).Cast<Dmc.Maps.PyDict>().Select(t => (string)t["label"]!).ToList();
        CollectionAssert.Contains(tiles, "AC");
        CollectionAssert.DoesNotContain(tiles, "Speed", "a blank field gives no tile");
        Assert.DoesNotContain(Spoiler, File.ReadAllText(DataPath));
    }

    [TestMethod]
    public void AFileThatIsNoSheetIsNamedNotShown()
    {
        File.WriteAllText(Path.Combine(Campaign, "character-sheets", "pc-ana.md"), "# Ana Reed\n\nnot a sheet at all\n");
        File.WriteAllText(Path.Combine(Campaign, "character-sheets", "npc-bram.md"), "# Bram\n\n## Notes\n\n- follows no template\n");
        var data = Build();
        CollectionAssert.AreEqual(new object[] { "Ana Reed", "Bram" }, (List<object?>)data["notShown"]!);
        Assert.HasCount(1, Sheets(data), "Cora");
        Assert.IsEmpty((List<object?>)data["partial"]!);
        var members = Members(data);
        Assert.HasCount(3, members, "Ana's and Bram's cards still show");
        Assert.IsTrue(members.Take(2).All(m => m["sheet"] is null && (bool)m["failed"]! && ((List<object?>)m["tiles"]!).Count == 0));
        Assert.AreEqual(0L, members[2]["sheet"]);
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

    /// <summary>The parts of a resource field of a member (plan 396): each part's text, and its pips left and max, or nulls for a chip.</summary>
    static List<(string Text, object? Left, object? Max)> Parts(Dmc.Maps.PyDict member, string field) =>
        [.. ((List<object?>)member["parts"]!).Cast<Dmc.Maps.PyDict>().Where(p => (string)p["field"]! == field)
            .SelectMany(p => ((List<object?>)p["items"]!).Cast<Dmc.Maps.PyDict>()).Select(i => ((string)i["text"]!, i["left"], i["max"]))];

    [TestMethod]
    public void ResourcesAreCutIntoPipsAndChipsWithNothingLost()
    {
        Edit(_root, "game-state.md", "- **Spell slots left**: 1st 1 / 2", "- **Spell slots left**: 1st 1 / 2, 2nd 0 / 1 (Shield, Misty Step); 9th 1 / 20");
        Edit(_root, "game-state.md", "- **Class resources**: none", "- **Class resources**: Second Wind 3 / 3; Action Surge 1 / 1, Cold Breath ready; Hit Dice 5d6 / 8d6");
        var members = Members(Build());
        var ana = members[0];
        CollectionAssert.AreEqual(new (string, object?, object?)[] { ("1st", 1L, 2L), ("2nd (Shield, Misty Step)", 0L, 1L), ("9th 1 / 20", null, null) },
            Parts(ana, "Spell slots left"), "a bracket keeps its commas; more than 12 is a chip");
        CollectionAssert.AreEqual(new (string, object?, object?)[]
            {
                ("Second Wind", 3L, 3L), ("Action Surge", 1L, 1L), ("Cold Breath ready", null, null), ("Hit Dice 5d6 / 8d6", null, null),
            }, Parts(ana, "Class resources"), "dice are not a count");
        Assert.IsEmpty(Parts(members[1], "Spell slots left"), "\"none\" has no parts; the field still shows as text");
        Assert.IsTrue(((List<object?>)members[1]["fields"]!).Cast<List<object?>>().Any(f => (string)f[0]! == "Spell slots left"));
    }

    [TestMethod]
    public void TheTilesComeFromTheSheetsOwnFieldsOrThePlayCard()
    {
        var members = Members(Build());
        static List<(string, object?, string)> Tiles(Dmc.Maps.PyDict m) =>
            [.. ((List<object?>)m["tiles"]!).Cast<Dmc.Maps.PyDict>().Select(t => ((string)t["label"]!, t["value"], (string)t["rest"]!))];
        CollectionAssert.AreEqual(new (string, object?, string)[]
        {
            ("AC", "16", "(chain mail)"), ("Max HP", "24", ""), ("Speed", "30", "ft"), ("Initiative", "+2", ""), ("Passive Perception", "13", ""),
        }, Tiles(members[0]), "a PC's own fields, the first number of each");
        Assert.AreEqual("16", members[0]["ac"]);
        CollectionAssert.AreEqual(new (string, object?, string)[] { ("AC", "14", ""), ("Max HP", "30", ""), ("Speed", "25 ft", "") },
            Tiles(members[1]), "a companion's play card");
        Assert.AreEqual("14", members[1]["ac"]);
    }

    [TestMethod]
    public void ACompanionsStatBlockGivesItsTilesBeforeThePlayCard()
    {
        Edit(_root, "character-sheets/npc-bram.md", "- **Based on**: veteran", "- **Based on**: veteran\n- **AC**: 17 (plate)\n- **Max HP**: 52\n- **Speed**: on the play card");
        var tiles = ((List<object?>)Members(Build())[1]["tiles"]!).Cast<Dmc.Maps.PyDict>().Select(t => ((string)t["label"]!, t["value"])).ToList();
        CollectionAssert.AreEqual(new (string, object?)[] { ("AC", "17"), ("Max HP", "52") }, tiles,
            "a stat block field that only points at the play card gives no tile");
    }

    [TestMethod]
    public void APlayCardWithNoNumberToReadGivesOneTileOfItsText()
    {
        Edit(_root, "character-sheets/npc-bram.md", "AC 14, HP 30, speed 25 ft, Con +4, darkvision 60 ft", "tough as a door, quick on his feet");
        var bram = Members(Build())[1];
        var tile = ((List<object?>)bram["tiles"]!).Cast<Dmc.Maps.PyDict>().Single();
        Assert.IsNull(tile["value"], "never a guessed number");
        Assert.AreEqual("tough as a door, quick on his feet", tile["rest"]);
        Assert.IsNull(bram["ac"]);
    }

    [TestMethod]
    public void AFieldsSubItemsAreKeptApartFromItsValue()
    {
        Edit(_root, "game-state.md", "- **Gold**: 14 gp, 6 sp", "- **Gold**: 14 gp, 6 sp\n  - s3: paid the ferry 2 sp");
        var fields = ((List<object?>)Members(Build())[0]["fields"]!).Cast<List<object?>>().ToList();
        var gold = fields.Single(f => (string)f[0]! == "Gold");
        Assert.AreEqual("<p>14 gp, 6 sp</p>", gold[1]);
        Assert.Contains("paid the ferry 2 sp", (string)gold[2]!);
        Assert.AreEqual("", fields.Single(f => (string)f[0]! == "HP")[2]);
    }
}
