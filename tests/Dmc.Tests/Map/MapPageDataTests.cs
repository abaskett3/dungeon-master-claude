using Dmc.Maps;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// The <c>map</c> entry of <c>live-data.js</c> (plan 396, issue #401): what the page lists around the cropped picture,
/// built from the checked map: the creatures with their cells, the turn order and current turn, the edge captions, the
/// scale and compass, the key, the creatures outside a view, and every text escaped.
/// </summary>
[TestClass]
public sealed class MapPageDataTests
{
    /// <summary>The <c>map</c> entry of <see cref="MapPage.Data"/> for a map, read back from the file's text.</summary>
    static PyDict Lists(MapModel m)
    {
        string text = MapPage.Data(new DateTime(2026, 1, 5, 12, 0, 0), m, SvgDrawing.Render(m));
        Assert.StartsWith("dmcMap({", text);
        var data = (PyDict)PyJson.Parse(text["dmcMap(".Length..^3])!;
        return (PyDict)data["map"]!;
    }

    /// <summary>The creatures as the entry holds them.</summary>
    static List<PyDict> Tokens(PyDict lists) => [.. ((List<object?>)lists["tokens"]!).Cast<PyDict>()];

    [TestMethod]
    public void TheCreaturesTurnOrderAndKeyAreListed()
    {
        var m = Checked(("tokens", Arr(
                Obj(("id", "@"), ("name", "Thorin"), ("kind", "pc"), ("at", "B2")),
                Obj(("id", "1"), ("name", "Goblin boss"), ("kind", "enemy"), ("at", "E2"), ("note", "bloodied"), ("down", true)))),
            ("initiative", Arr("Goblin boss", "Thorin")), ("current", "Thorin"),
            ("north", "left"), ("edges", Obj(("top", "The road"))));
        var lists = Lists(m);
        var tokens = Tokens(lists);
        CollectionAssert.AreEqual(new[] { "@", "1" }, tokens.Select(t => (string)t["id"]!).ToArray());
        var boss = tokens[1];
        Assert.AreEqual("Goblin boss", boss["name"]);
        Assert.AreEqual("enemy", boss["kind"]);
        Assert.AreEqual("#d0342c", boss["color"]);
        Assert.AreEqual("E2", boss["cell"]);
        Assert.AreEqual("E2  ·  bloodied", boss["line"]);
        Assert.AreEqual(true, boss["down"]);
        Assert.AreEqual(true, boss["drawn"]);
        CollectionAssert.AreEqual(new object[] { "1", "@" }, (List<object?>)lists["turn"]!);
        Assert.AreEqual("@", lists["current"]);
        Assert.AreEqual("The road", ((PyDict)lists["edges"]!)["top"]);
        Assert.AreEqual("1 square = 5 ft", lists["scale"]);
        Assert.AreEqual(MapRules.NorthTurn["left"], Convert.ToInt32(lists["north"]));
        var key = ((List<object?>)lists["key"]!).Cast<PyDict>().ToList();
        CollectionAssert.AreEqual(new[] { "wall", "door", "stairs down", "pillar" }, key.Select(k => (string)k["name"]!).ToArray(),
            "every symbol but plain floor, in the order of their symbols");
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\"", (string)key[0]["swatch"]!);
    }

    [TestMethod]
    public void OutsideAFightThereIsNoTurnOrder()
    {
        var lists = Lists(Checked(("tokens", SceneTokens())));
        Assert.IsEmpty((List<object?>)lists["turn"]!);
        Assert.IsNull(lists["current"]);
        Assert.IsEmpty((PyDict)lists["edges"]!);
    }

    [TestMethod]
    public void ACreatureOutsideTheViewIsListedAsNotDrawn()
    {
        var m = Checked(("tokens", SceneTokens()), ("view", Obj(("cols", "C-F"), ("rows", "2-4"))),
            ("edges", Obj(("left", "Lane"), ("right", "River"))));
        var tokens = Tokens(Lists(m));
        Assert.AreEqual(false, tokens.Single(t => (string)t["id"]! == "@")["drawn"], "Thorin on B2 is left of the view");
        Assert.AreEqual(true, tokens.Single(t => (string)t["id"]! == "1")["drawn"]);
        Assert.IsEmpty((PyDict)Lists(m)["edges"]!, "the view reaches neither the left nor the right edge");
    }

    [TestMethod]
    public void ACreatureFoldedIntoACrowdedCellsBadgeIsMarked()
    {
        var crowd = Enumerable.Range(1, SvgDrawing.ShownInACell + 2)
            .Select(n => (object?)Obj(("id", n.ToString()), ("name", "Rat " + n), ("kind", "enemy"), ("at", "B2"))).ToList();
        var m = Checked(("cell_ft", 30), ("tokens", crowd));
        var tokens = Tokens(Lists(m));
        Assert.IsTrue(tokens.All(t => (bool)t["drawn"]!));
        Assert.IsTrue(tokens.Any(t => (bool)t["badge"]!), "some are in the +N badge");
        Assert.IsFalse((bool)tokens[0]["badge"]!, "the first is drawn in its own place");
        string svg = SvgDrawing.Render(m);
        foreach (var t in tokens.Where(t => (bool)t["badge"]!))
            Assert.DoesNotContain($"data-token=\"{t["id"]}\"", svg, "a folded creature has no token of its own to ring");
    }

    [TestMethod]
    public void EveryTextIsEscaped()
    {
        var m = Checked(("notes", "<b>loud</b> & \"quoted\""),
            ("tokens", Arr(Obj(("id", "<"), ("name", "<script>x</script>"), ("kind", "enemy"), ("at", "B2"), ("note", "a & b")))),
            ("edges", Obj(("top", "<i>north</i>"))));
        var lists = Lists(m);
        Assert.AreEqual("&lt;b&gt;loud&lt;/b&gt; &amp; &quot;quoted&quot;", lists["notes"]);
        var token = Tokens(lists)[0];
        Assert.AreEqual("&lt;", token["id"]);
        Assert.AreEqual("&lt;script&gt;x&lt;/script&gt;", token["name"]);
        Assert.AreEqual("B2  ·  a &amp; b", token["line"]);
        Assert.AreEqual("&lt;i&gt;north&lt;/i&gt;", ((PyDict)lists["edges"]!)["top"]);
    }
}
