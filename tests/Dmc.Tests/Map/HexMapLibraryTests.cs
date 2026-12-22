using System.Xml.Linq;
using Dmc.Maps;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// Hex maps (plan 070, issue #373), in this process: the geometry (<see cref="HexGrid"/>), what the checker accepts and
/// refuses with <c>"hex": true</c>, distances in hexes, auras, and the picture. Square maps are covered, unchanged, by
/// the other map tests.
/// </summary>
[TestClass]
public sealed class HexMapLibraryTests
{
    /// <summary>The goblin hall as a hex map, with the given keys replaced.</summary>
    static MapModel Hexed(params (string Key, object? Value)[] changes) => Checked([("hex", true), .. changes]);

    /// <summary>An open floor of the given size, for footprints and auras away from the hall's walls.</summary>
    static (string, object?) Floor(int cols, int rows) => ("grid", Arr(Enumerable.Repeat(new string('.', cols), rows).ToArray()));

    /// <summary>Asserts that the hall as a hex map with these keys replaced is refused with a message holding <paramref name="expected"/>.</summary>
    static void Refused(string expected, params (string, object?)[] changes)
    {
        var caught = Assert.ThrowsExactly<DmcException>(() => Hexed(changes));
        StringAssert.Contains(caught.Message, expected);
    }

    /// <summary>Every cell converts to axial coordinates and back to itself.</summary>
    [TestMethod]
    public void AxialCoordinatesRoundTrip()
    {
        for (int row = 0; row < 6; row++)
        {
            for (int col = 0; col < 6; col++)
            {
                var (q, r) = HexGrid.ToAxial((col, row));
                Assert.AreEqual((col, row), HexGrid.FromAxial(q, r));
            }
        }
    }

    /// <summary>Six neighbours one step away on a shifted and an unshifted row, and longer distances counted in hex steps.</summary>
    [TestMethod]
    public void EveryHexHasSixNeighboursOneStepAway()
    {
        // Row 2 (from 0) is not shifted, row 3 is: the neighbours above and below differ by the row's shift.
        foreach (var (centre, neighbours) in new[]
        {
            ((3, 2), new[] { (2, 2), (4, 2), (2, 1), (3, 1), (2, 3), (3, 3) }),
            ((3, 3), new[] { (2, 3), (4, 3), (3, 2), (4, 2), (3, 4), (4, 4) }),
        })
        {
            foreach (var n in neighbours)
                Assert.AreEqual(1, HexGrid.Distance(centre, n), $"{centre} to {n}");
            Assert.AreEqual(2, HexGrid.Distance(centre, (centre.Item1, centre.Item2 + 2)));
        }
        Assert.AreEqual(0, HexGrid.Distance((3, 3), (3, 3)));
        Assert.AreEqual(5, HexGrid.Distance((0, 0), (5, 0)));
        Assert.AreEqual(4, HexGrid.Distance((0, 0), (2, 4))); // down four rows drifts two columns for free
    }

    /// <summary>Sizes 1 to 4 cover 1, 3, 7 and 12 distinct hexes on rows of both parities, in the shapes the format describes.</summary>
    [TestMethod]
    public void BigCreaturesCover3And7And12Hexes()
    {
        foreach (var (size, count) in new[] { (1, 1), (2, 3), (3, 7), (4, 12) })
        {
            Assert.AreEqual(count, HexGrid.Count(size));
            foreach (string at in new[] { "C2", "C3" }) // anchors on an even and an odd row
            {
                var token = Hexed(Floor(8, 8), ("tokens", Tokens(Spec(at, ("size", size))))).Tokens[0];
                Assert.HasCount(count, token.Cells, $"size {size} at {at}");
                Assert.AreEqual(count, token.Cells.Distinct().Count());
            }
        }
        // A Large creature is a triangle: the anchor, its east neighbour and the hex below between them. C2's row is
        // shifted and the row below is not, so that hex is D3.
        var large = Hexed(Floor(8, 8), ("tokens", Tokens(Spec("C2", ("size", 2))))).Tokens[0];
        CollectionAssert.AreEquivalent(new[] { (2, 1), (3, 1), (3, 2) }, large.Cells.ToArray());
        // A Huge one is a hex and its ring: every hex is within one step of the middle.
        var huge = Hexed(Floor(8, 8), ("tokens", Tokens(Spec("C2", ("size", 3))))).Tokens[0];
        var middle = huge.Cells.Single(c => huge.Cells.Count(o => HexGrid.Distance(c, o) == 1) == 6);
        Assert.IsTrue(huge.Cells.All(c => HexGrid.Distance(middle, c) <= 1));
    }

    /// <summary>A Huge ring anchored in column A is refused where its middle row would reach left of the map, and fits where it does not.</summary>
    [TestMethod]
    public void AHugeCreatureInColumnAFitsOnlyWhereItsRingDoes()
    {
        // On row 1 (from 0, not shifted) the ring's middle row reaches left of column A; on row 2 it does not.
        var caught = Assert.ThrowsExactly<DmcException>(() => Hexed(Floor(8, 8), ("tokens", Tokens(Spec("A1", ("size", 3))))));
        StringAssert.Contains(caught.Message, "runs off the map");
        Assert.HasCount(7, Hexed(Floor(8, 8), ("tokens", Tokens(Spec("A2", ("size", 3))))).Tokens[0].Cells);
    }

    /// <summary>A footprint on a wall, two footprints sharing a hex, and a bad size are refused as on squares.</summary>
    [TestMethod]
    public void WallsAndOtherCreaturesStillBlock()
    {
        Refused("is a wall", ("tokens", Tokens(Spec("C3", ("size", 3)))));   // the ring's bottom row is the hall's wall
        Refused("are both on", ("tokens", Tokens(Spec("C2", ("size", 2)), Spec("D3"))));
        Refused("1, 3, 7 or 12 hexes", ("tokens", Tokens(Spec("C2", ("size", 5)))));
    }

    /// <summary><c>hex</c> must be a boolean, is refused at a mile scale, and is false by default.</summary>
    [TestMethod]
    public void HexIsABooleanAndNotForOverlandMaps()
    {
        Refused("\"hex\" must be true or false", ("hex", "yes"));
        Refused("\"hex\" must be true or false", ("hex", 1));
        Refused("an overland map is drawn in squares", ("cell_ft", 5280));
        Assert.IsTrue(Hexed(("cell_ft", 30)).Hex);
        Assert.IsFalse(Checked(("hex", false)).Hex);
        Assert.IsFalse(Checked().Hex);
    }

    /// <summary>A scene inherits its place's <c>hex</c> and may repeat it, but may not change it either way.</summary>
    [TestMethod]
    public void ASceneCannotChangeItsPlacesGrid()
    {
        string folder = Path.Combine(Path.GetTempPath(), "dmc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string live = Path.Combine(folder, "live.json");
            var place = Place();
            place["hex"] = true;
            WriteFile(folder, "hall.json", place);
            WriteFile(folder, "live.json", Obj(("base", "hall"), ("tokens", SceneTokens())));
            Assert.IsTrue(MapChecker.Check(MapChecker.LoadMap(live)).Hex); // a scene inherits it
            WriteFile(folder, "live.json", Obj(("base", "hall"), ("hex", true), ("tokens", SceneTokens())));
            Assert.IsTrue(MapChecker.Check(MapChecker.LoadMap(live)).Hex); // and may repeat it
            WriteFile(folder, "live.json", Obj(("base", "hall"), ("hex", false), ("tokens", SceneTokens())));
            var caught = Assert.ThrowsExactly<DmcException>(() => MapChecker.LoadMap(live));
            StringAssert.Contains(caught.Message, "a scene cannot change its place's grid");

            WriteFile(folder, "hall.json", Place()); // a square place
            WriteFile(folder, "live.json", Obj(("base", "hall"), ("hex", true), ("tokens", SceneTokens())));
            caught = Assert.ThrowsExactly<DmcException>(() => MapChecker.LoadMap(live));
            StringAssert.Contains(caught.Message, "is drawn on squares");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// The walls on a line across hexes (plan 398). C1 to C3 runs straight down the edge that B2 and C2 share: one wall
    /// beside it is only touched, two leave no gap.
    /// </summary>
    [TestMethod]
    public void WallsOnALineAcrossHexes()
    {
        static string Walls(string from, string to, params string[] grid)
        {
            var m = Hexed(("grid", Arr(grid)));
            return Distances.MeasureText(m, Cells.Parse(from, m.Cols, m.Rows, "from"), Cells.Parse(to, m.Cols, m.Rows, "to")).Split("line, ")[1];
        }
        Assert.AreEqual("through walls: C1)", Walls("A1", "E1", "..#..", ".....", "....."));
        Assert.AreEqual("through walls: A2, B3)", Walls("A1", "C5", ".....", "##...", ".#...", ".....", "....."));
        Assert.AreEqual("no wall on it)", Walls("C1", "C3", ".....", "..#..", "....."));
        Assert.AreEqual("no wall on it)", Walls("C1", "C3", ".....", ".#...", "....."));
        Assert.AreEqual("through walls: B2, C2)", Walls("C1", "C3", ".....", ".##..", "....."));
    }

    /// <summary><c>--measure</c> and the distance list count hexes, and differ from squares where hex geometry does.</summary>
    [TestMethod]
    public void DistancesAreCountedInHexes()
    {
        var hexes = Hexed(Floor(6, 5));
        Assert.AreEqual("A1 to F1: 5 hexes, 25 ft (straight line, no wall on it)", Distances.MeasureText(hexes, (0, 0), (5, 0)));
        Assert.AreEqual("A1 to C5: 4 hexes, 20 ft (straight line, no wall on it)", Distances.MeasureText(hexes, (0, 0), (2, 4)));
        Assert.AreEqual("A1 to B1: 1 hex, 5 ft (straight line, no wall on it)", Distances.MeasureText(hexes, (0, 0), (1, 0)));
        Assert.AreEqual("A1 to A1: same hex (within 30 ft)", Distances.MeasureText(Hexed(Floor(6, 5), ("cell_ft", 30)), (0, 0), (0, 0)));
        // The same two cells on squares: four rows down is four squares too, but C5 to F1 differs.
        Assert.AreEqual("C5 to F1: 4 squares, 20 ft (straight line, no wall on it)", Distances.MeasureText(Checked(Floor(6, 5)), (2, 4), (5, 0)));
        Assert.AreEqual("C5 to F1: 5 hexes, 25 ft (straight line, no wall on it)", Distances.MeasureText(hexes, (2, 4), (5, 0)));
        var lines = Distances.DistanceLines(Hexed(("tokens", SceneTokens())));
        StringAssert.Contains(lines[1], "15 ft"); // B2 to E2: three hexes along the row
    }

    /// <summary>An aura covers every hex within its reach (19 hexes at two steps) and names only the creatures inside it.</summary>
    [TestMethod]
    public void AnAuraCoversEveryHexWithinReach()
    {
        var m = Hexed(Floor(9, 9), ("tokens", Arr(
            Obj(("id", "R"), ("at", "E5"), ("aura", Obj(("ft", 10), ("name", "rime")))),
            Obj(("id", "1"), ("at", "G5")),
            Obj(("id", "2"), ("at", "H5")))));
        var aura = m.Tokens[0].AuraCells(m.Cols, m.Rows, m.CellFt);
        Assert.HasCount(19, aura); // a hex and two rings: 1 + 6 + 12
        Assert.IsTrue(aura.All(c => HexGrid.Distance((4, 4), c) <= 2));
        string line = Distances.AuraLines(m)[1];
        StringAssert.Contains(line, "1 ");
        Assert.DoesNotContain("2 ", line.Split(":  ")[1]);
    }

    /// <summary>The picture of a hex map has hex tiles, the hex scale and sizes, is shorter than the square one, and renders to a PNG of its size.</summary>
    [TestMethod]
    public void AHexMapIsDrawnInHexes()
    {
        var m = Hexed(("tokens", Arr(
            Obj(("id", "@"), ("name", "Thorin"), ("kind", "pc"), ("at", "B2")),
            Obj(("id", "O"), ("name", "Ogre"), ("at", "F2"), ("size", 2), ("aura", Obj(("ft", 5), ("name", "stench")))))));
        string svg = SvgDrawing.Render(m);
        var root = XElement.Parse(svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.IsGreaterThan(m.Cols * m.Rows - 1, root.Descendants(ns + "polygon").Count()); // every tile, and the aura
        string text = SvgText(svg);
        StringAssert.Contains(text, "1 hex = 5 ft");
        StringAssert.Contains(text, "(3 hexes)");
        // Five rows of hexes are shorter than five squares, and odd rows make the grid half a hex wider.
        var square = XElement.Parse(SvgDrawing.Render(Checked(("tokens", SceneTokens()))));
        Assert.IsLessThan(double.Parse((string)square.Attribute("height")!), double.Parse((string)root.Attribute("height")!));
        var (png, width, height) = MapPng.Render(svg);
        Assert.IsGreaterThan(0, png.Length);
        Assert.AreEqual(double.Parse((string)root.Attribute("width")!), width);
        Assert.AreEqual(double.Parse((string)root.Attribute("height")!), height);
    }

    /// <summary>A view on a hex map draws only its columns and rows.</summary>
    [TestMethod]
    public void AViewOnAHexMapKeepsEachRowsShift()
    {
        var whole = SvgDrawing.Render(Hexed(Floor(10, 10)));
        var view = SvgDrawing.Render(Hexed(Floor(10, 10), ("view", Obj(("cols", "C-F"), ("rows", "4-7")))));
        StringAssert.Contains(SvgText(view), "D");
        Assert.DoesNotContain(" A ", SvgText(view));
        Assert.IsLessThan(whole.Length, view.Length);
    }

    /// <summary>
    /// A creature's circle stays inside its own hexes (code review of PR #376): no point of it is nearer the centre of a
    /// hex it does not cover than that hex's inner circle.
    /// </summary>
    [TestMethod]
    public void ABigCreaturesCircleStaysInsideItsHexes()
    {
        foreach (int size in new[] { 1, 2, 3, 4 })
        {
            var m = Hexed(Floor(9, 9), ("tokens", Tokens(Spec("D3", ("size", size)))));
            var root = XElement.Parse(SvgDrawing.Render(m));
            XNamespace ns = "http://www.w3.org/2000/svg";
            var circle = root.Descendants(ns + "circle").First(c => (string?)c.Attribute("fill") == MapRules.Kinds.First(k => k.Kind == "neutral").Color);
            double cx = double.Parse((string)circle.Attribute("cx")!), cy = double.Parse((string)circle.Attribute("cy")!);
            double r = double.Parse((string)circle.Attribute("r")!);
            var tile = root.Descendants(ns + "polygon").First(); // A1's hex: its points fix where the grid starts
            var first = ((string)tile.Attribute("points")!).Split(' ')[0].Split(',').Select(double.Parse).ToArray();
            double gx = first[0] - SvgDrawing.Cell / 2.0, gy = first[1];  // A1's top corner is half a hex right of the grid's left edge
            for (int row = 0; row < m.Rows; row++)
            {
                for (int col = 0; col < m.Cols; col++)
                {
                    if (m.Tokens[0].Cells.Contains((col, row)))
                        continue;
                    var (bx, by) = SvgDrawing.CellBox(col, row, true);
                    double hx = gx + bx + SvgDrawing.Cell / 2.0, hy = gy + by + SvgDrawing.Cell / 2.0;
                    double apart = Math.Sqrt((hx - cx) * (hx - cx) + (hy - cy) * (hy - cy));
                    Assert.IsGreaterThanOrEqualTo(SvgDrawing.Cell / 2.0 - 0.5, apart - r, $"size {size}: {Cells.CellName(col, row)}");
                }
            }
        }
    }

    /// <summary>Above 5 ft a creature covers one hex, so the panel gives its size, not a count of hexes (code review of PR #376).</summary>
    [TestMethod]
    public void OnA30FtHexMapTheKeyDoesNotCountHexes()
    {
        string text = SvgText(SvgDrawing.Render(Hexed(("cell_ft", 30), ("tokens", Tokens(Spec("C2", ("size", 3)))))));
        StringAssert.Contains(text, "(size 3)");
        Assert.DoesNotContain("7 hexes", text);
    }
}
