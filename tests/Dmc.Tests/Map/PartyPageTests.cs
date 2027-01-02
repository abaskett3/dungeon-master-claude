using Dmc.Maps;
using Dmc.Tests.PersonRecords;
using Dmc.Tests.Support;
using static Dmc.Tests.Sheets.SheetFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// <c>maps/live-party.js</c>, the map page's party cards, the combat sheet under them and the Sheets tab (plans 394, 396 and
/// 405), built from <see cref="CombatFixtures"/>, whose every text that is not combat holds a word starting
/// <see cref="Spoiler"/>: what each part holds, the live counts, what the page never holds, a member with no
/// <c>combat</c>, and when it is built again.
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

    /// <summary>A new DMC folder with the two members of the fixture.</summary>
    [TestInitialize]
    public void MakeRoot()
    {
        _root = NewDmcFolder();
        Directory.CreateDirectory(Path.Combine(Campaign, "maps"));
        CombatFixtures.Write(Campaign);
    }

    /// <summary>Deletes the DMC folder.</summary>
    [TestCleanup]
    public void RemoveRoot() => DmcFolders.Delete(_root);

    /// <summary>Builds the data file and returns its payload, read back as JSON.</summary>
    PyDict Build()
    {
        PartyPage.Write(_root, Name);
        string text = File.ReadAllText(DataPath);
        Assert.StartsWith("dmcParty({\"page\": \"" + MapPage.Version + "\"", text);
        Assert.EndsWith(");\n", text);
        return (PyDict)PyJson.Parse(text["dmcParty(".Length..^3])!;
    }

    /// <summary>A list of the payload.</summary>
    static List<object?> List(object? value) => (List<object?>)value!;

    /// <summary>The party's members as the payload holds them.</summary>
    static List<PyDict> Members(PyDict data) => [.. List(data["party"]).Cast<PyDict>()];

    /// <summary>A member's sheet.</summary>
    static PyDict Sheet(PyDict member) => (PyDict)member["sheet"]!;

    /// <summary>A part of the payload as JSON, to compare it whole.</summary>
    static string Json(object? value) => PyJson.Dumps(value);

    /// <summary>Writes a record of the campaign.</summary>
    void Put(string file, string json) => File.WriteAllText(Path.Combine(Campaign, "records", file), json);

    [TestMethod]
    public void EachMemberHasACardWithTheirHpAndAc()
    {
        var data = Build();
        var members = Members(data);
        CollectionAssert.AreEqual(new[] { "Ana Reed", "Bram" }, members.Select(m => (string)m["name"]!).ToArray(), "Shared supplies is no member");
        Assert.AreEqual("[31, 47, 5]", Json(members[0]["hp"]));
        Assert.AreEqual(17L, members[0]["ac"]);
        Assert.AreEqual(47L, members[0]["maxHp"]);
        Assert.AreEqual("[\"Ana Reed\", \"Ana Reed\", \"pc-ana\"]", Json(members[0]["names"]));
        CollectionAssert.AreEqual(new object[] { true, false }, members.Select(m => m["pc"]).ToArray());
        Assert.Contains("3 Harvestmoon, late afternoon", (string)data["asOf"]!);
    }

    [TestMethod]
    public void TheSheetHoldsEachNumberInItsPlace()
    {
        var ana = Sheet(Members(Build())[0]);
        Assert.AreEqual(true, ana["written"]);
        Assert.AreEqual("Cleric 7, Light Domain", ana["class"]);
        Assert.AreEqual("[[\"Conditions\", \"prone\"]]", Json(ana["state"]), "a field that says nothing is left off");
        Assert.AreEqual("[[\"AC\", \"17\"], [\"Initiative\", \"-1\"], [\"Speed\", \"30 ft\"], [\"Spell save DC\", \"15\"], [\"Spell attack\", \"+7\"]]", Json(ana["tiles"]));
        Assert.AreEqual("[[\"STR\", \"+2\", \"+2\", false], [\"DEX\", \"-1\", \"-1\", false], [\"CON\", \"+2\", \"+2\", false], [\"INT\", \"+0\", \"+0\", false], [\"WIS\", \"+4\", \"+7\", true], [\"CHA\", \"+1\", \"+4\", true]]",
            Json(ana["abilities"]));
        string facts = Json(ana["facts"]);
        foreach (string fact in new[] { "<strong>Resists</strong> poison", "<strong>Darkvision</strong> 60 ft", "<strong>AC 18</strong> with Bram within 5 ft", "<strong>Passive Perception</strong> 14" })
            Assert.Contains(fact, facts);
        Assert.AreEqual("[\"Sacred Flame\", \"DEX save 15\", \"2d8 radiant\", \"60 ft\", \"Ignores cover\", null]", Json(List(ana["attacks"])[1]));
        Assert.AreEqual(1, List(ana["items"]).Count);

        var bram = Sheet(Members(Build())[1]);
        Assert.AreEqual("[]", Json(bram["state"]), "\"none\" with words after it is still none");
        Assert.AreEqual("[\"Initiative\", \"\u2013\"]", Json(List(bram["tiles"])[1]).Replace("\\u2013", "\u2013"), "a number nobody wrote is a dash, never a guess");
        Assert.Contains("<strong>Critical hit</strong> 19 or 20", Json(bram["facts"]), "a third stat joins the line");
    }

    [TestMethod]
    public void TheCountsAreGameStatesOwn()
    {
        var ana = Sheet(Members(Build())[0]);
        Assert.AreEqual("[1, 1]", Json(List(List(ana["attacks"])[2])[5]), "ready");
        CollectionAssert.AreEqual(new[] { "\"At will\"", "[3, 4]", "[0, 3]", "[0, 1]" }, List(ana["spells"]).Select(s => Json(List(s)[1])).ToArray(), "cantrips, slots, spent; out-of-combat spells are left off");
        var sections = List(ana["sections"]).Cast<PyDict>().ToList();
        CollectionAssert.AreEqual(new[] { "Action", "Reaction" }, sections.Select(s => (string)s["title"]!).ToArray());
        Assert.AreEqual("[\"Channel Divinity\", [1, 2], [[\"Divine Spark\", \"30 ft: heal 1d8+4.\"], [\"Turn Undead\", \"30 ft: WIS save 15 or frightened.\"]]]", Json(List(sections[0]["blocks"])[0]), "one resource at one time is one block");
        Assert.AreEqual("[[\"Lay of the Land\", [2, 2]]]", Json(ana["others"]), "a resource nothing spends still shows");

        var dice = (PyDict)List(Sheet(Members(Build())[1])["sections"])[0]!;
        Assert.AreEqual("Superiority dice (d8)", dice["title"], "one resource at several times is a section of its own");
        Assert.AreEqual("[4, 5]", Json(dice["count"]));
        CollectionAssert.AreEqual(new[] { "Parry", "Precision Attack" }, List(dice["rows"]).Select(r => (string)List(r)[0]!).ToArray(), "in the order of their times");

        Edit(_root, "game-state.md", "Channel Divinity 1 / 2", "Channel Divinity 0 / 2");
        Assert.Contains("[\"Channel Divinity\", [0, 2]", Json(Sheet(Members(Build())[0])["sections"]), "the page follows the file");
    }

    [TestMethod]
    public void NothingThatIsNotCombatReachesThePage()
    {
        string state = PathOf(_root, "game-state.md");
        File.AppendAllText(state, "\n### With the party, not in it\n\n- the miller's boy: SPOILER-GUEST\n\n## Combat tracker\n\n| Init | Combatant | HP |\n|---|---|---|\n| 12 | SPOILER-FOE | 40/40 |\n");
        Build();
        Assert.DoesNotContain(Spoiler, File.ReadAllText(DataPath));

        // live-data.js (plan 396) is built from the map file alone, so nothing of game-state.md or the records reaches it
        string map = Path.Combine(Campaign, "maps", MapRedraw.LiveFile);
        File.WriteAllText(map, "{\"title\": \"Yard\", \"grid\": [\"....\", \"....\"], \"tokens\": [{\"id\": \"@\", \"name\": \"Ana\", \"kind\": \"pc\", \"at\": \"A1\"}]}");
        MapRedraw.Draw(map, png: false);
        Assert.DoesNotContain(Spoiler, File.ReadAllText(Path.Combine(Campaign, "maps", MapRedraw.DataFile)));
    }

    /// <summary>A record with no readable <c>combat</c>, or no record at all: the card, the state and the counts still show, and the gap says what to do.</summary>
    [TestMethod]
    public void AMemberWithNoCombatKeepsTheirCardAndIsAGap()
    {
        Put("bram.json", CombatFixtures.Bram(combat: null));
        File.WriteAllText(Path.Combine(Campaign, ".standard"), "23\n");
        var bram = Members(Build())[1];
        Assert.IsNull(bram["ac"]);
        Assert.AreEqual(false, Sheet(bram)["written"]);
        Assert.AreEqual("[[\"superiority dice (d8)\", [4, 5]], [\"Second Wind\", [2, 3]]]", Json(Sheet(bram)["others"]));
        Assert.AreEqual("Bram: records/bram.json has no combat", PartyPage.Gaps(_root, Name).Single());

        Put("bram.json", CombatFixtures.Bram("{ \"maxHp\": 68 }"));
        Assert.StartsWith("Bram: records/bram.json combat: no \"ac\"", PartyPage.Gaps(_root, Name).Single());
        File.Delete(PathOf(_root, "records/bram.json"));
        Assert.AreEqual("Bram: no one sheet has this name as its title", PartyPage.Gaps(_root, Name).Single());
        Assert.HasCount(2, Members(Build()));

        File.WriteAllText(Path.Combine(Campaign, ".standard"), "22\n");
        Assert.IsEmpty(PartyPage.Gaps(_root, Name), "a campaign that has not been migrated has no gaps to report");
    }

    /// <summary>A shared block with gold on it is no member: no card, and nothing for the hook to report (code review of plan 405).</summary>
    [TestMethod]
    public void ASharedBlockWithGoldIsNoMember()
    {
        Edit(_root, "game-state.md", "- **Rations**: 6 days", "- **Gold**: 120 gp\n- **Consumables**: rope");
        File.WriteAllText(Path.Combine(Campaign, ".standard"), "23\n");
        Assert.HasCount(2, Members(Build()));
        Assert.IsEmpty(PartyPage.Gaps(_root, Name));
    }

    /// <summary>Two abilities of one name that spend nothing each stand alone, and never stop the page (code review of plan 405).</summary>
    [TestMethod]
    public void TwoAbilitiesOfOneNameStandAlone()
    {
        const string twice = "{ \"name\": \"Polearm Master\", \"when\": \"Reaction\", \"text\": \"One.\" }, { \"name\": \"Polearm Master\", \"when\": \"Reaction\", \"text\": \"Two.\" }, { \"name\": \"Polearm Master\", \"when\": \"Action\", \"text\": \"Three.\" }";
        Put("bram.json", CombatFixtures.Bram("{ \"ac\": 19, \"maxHp\": 68, \"abilities\": [" + twice + "] }"));
        var sections = List(Sheet(Members(Build())[1])["sections"]).Cast<PyDict>().ToList();
        CollectionAssert.AreEqual(new[] { 1, 2 }, sections.Select(s => List(s["blocks"]).Count).ToArray());
    }

    [TestMethod]
    [DataRow("Action Surge ready", 1L)]
    [DataRow("Action Surge not used", 1L)]
    [DataRow("Action Surge not yet spent", 1L)]
    [DataRow("Action Surge used", 0L)]
    [DataRow("Action Surge not ready", 0L)]
    [DataRow("Action Surge not yet ready (dawn)", 0L)]
    public void AWordForACountMeansWhatItSays(string part, long left)
    {
        var resource = Resource.Parse(Resource.Class, part).Single();
        Assert.AreEqual("Action Surge", resource.Name);
        Assert.AreEqual(left, resource.Left);
        Assert.AreEqual(1L, resource.Max);
    }

    [TestMethod]
    public void ALevelWithNoOrdinalFindsItsSlotsByName()
    {
        Edit(_root, "game-state.md", "1st 3 / 4, 2nd 0 / 3", "Level 1 3 / 4; Level 2 0 / 3");
        Put("ana-reed.json", CombatFixtures.Ana().Replace("\"level\": \"1st\"", "\"level\": \"Level 1\"", StringComparison.Ordinal).Replace("\"level\": \"2nd\"", "\"level\": \"Level 2\"", StringComparison.Ordinal));
        var ana = Sheet(Members(Build())[0]);
        CollectionAssert.AreEqual(new[] { "[3, 4]", "[0, 3]" }, List(ana["spells"]).Skip(1).Take(2).Select(s => Json(List(s)[1])).ToArray());
    }

    [TestMethod]
    public void AUseThatNamesNoResourceIsAFinding()
    {
        File.WriteAllText(Path.Combine(Campaign, ".standard"), "23\n");
        Assert.IsEmpty(PartyPage.Findings(_root, Name));
        Edit(_root, "game-state.md", "Second Wind 2 / 3", "Wind 2 / 3");
        Assert.AreEqual("uses-nothing: records/bram.json combat uses \"Second Wind\", which is not in Bram's Class resources or Spell slots left: give both the same name", PartyPage.Findings(_root, Name).Single());
    }

    [TestMethod]
    public void ItIsBuiltAgainOnlyWhenAPartyFileOrThePageChanged()
    {
        Assert.IsTrue(PartyPage.Stale(Campaign), "no file yet");
        Build();
        Assert.IsFalse(PartyPage.Stale(Campaign));
        foreach (string file in new[] { "game-state.md", "records/bram.json" })
        {
            File.SetLastWriteTimeUtc(DataPath, DateTime.UtcNow.AddSeconds(-10));
            File.SetLastWriteTimeUtc(PathOf(_root, file), DateTime.UtcNow);
            Assert.IsTrue(PartyPage.Stale(Campaign), file);
            Build();
            Assert.IsFalse(PartyPage.Stale(Campaign), file + ", built again");
        }
        File.WriteAllText(DataPath, File.ReadAllText(DataPath).Replace(MapPage.Version, "older", StringComparison.Ordinal));
        Assert.IsTrue(PartyPage.Stale(Campaign), "built for another version of the page");
    }

    [TestMethod]
    public void TheSamePartyGivesTheSameFile()
    {
        Build();
        byte[] before = File.ReadAllBytes(DataPath);
        Edit(_root, "game-state.md", "SPOILER-GOLD", "9 gp");
        Build();
        CollectionAssert.AreEqual(before, File.ReadAllBytes(DataPath), "gold is not on the page");
        Edit(_root, "game-state.md", "31 / 47 (temp 5)", "5 / 47");
        Assert.AreEqual("[5, 47, 0]", Json(Members(Build())[0]["hp"]));
    }

    [TestMethod]
    public void ResourcesAreCutIntoPipsAndChipsWithNothingLost()
    {
        Edit(_root, "game-state.md", "1st 3 / 4, 2nd 0 / 3", "1st 1 / 2, 2nd 0 / 1 (Shield, Misty Step); 9th 1 / 20");
        Edit(_root, "game-state.md", "superiority dice (d8) 4 / 5; Second Wind 2 / 3", "Second Wind 3 / 3; Action Surge 1 / 1, Cold Breath not ready; Hit Dice 5d6 / 8d6");
        var members = Members(Build());
        List<(string, object?, object?)> Parts(PyDict member, string field) =>
            [.. List(member["parts"]).Cast<PyDict>().Where(p => (string)p["field"]! == field).SelectMany(p => List(p["items"]).Cast<PyDict>()).Select(i => ((string)i["text"]!, i["left"], i["max"]))];
        CollectionAssert.AreEqual(new (string, object?, object?)[] { ("1st", 1L, 2L), ("2nd (Shield, Misty Step)", 0L, 1L), ("9th 1 / 20", null, null) },
            Parts(members[0], "Spell slots left"), "a bracket keeps its commas; more than 12 is a chip");
        CollectionAssert.AreEqual(new (string, object?, object?)[] { ("Second Wind", 3L, 3L), ("Action Surge", 1L, 1L), ("Cold Breath", 0L, 1L), ("Hit Dice 5d6 / 8d6", null, null) },
            Parts(members[1], "Class resources"), "dice are not a count");
        Assert.IsEmpty(Parts(members[1], "Spell slots left"), "\"none\" has no parts");
    }
}
