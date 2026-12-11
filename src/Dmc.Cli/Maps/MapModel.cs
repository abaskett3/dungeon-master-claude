namespace Dmc.Maps;

/// <summary>One kind of symbol in the grid, resolved: what it is drawn as, what the key calls it, and any colour.</summary>
/// <param name="Terrain">One of <see cref="MapRules.Terrains"/>.</param>
/// <param name="Name">The name shown in the key.</param>
/// <param name="Color">A colour from the legend entry, or null for the terrain's own.</param>
public sealed record LegendEntry(string Terrain, string Name, string? Color);

/// <summary>A creature on the map, checked.</summary>
/// <param name="Id">One or two characters, unique on the map: what is drawn on the creature.</param>
/// <param name="Name">The name in the key and the tooltip; the id when the file gives none.</param>
/// <param name="Kind">One of <see cref="MapRules.Kinds"/>: <c>pc</c>, <c>party</c>, <c>enemy</c> or <c>neutral</c>.</param>
/// <param name="Size">The declared width in cells (1 to 4); the panel shows it.</param>
/// <param name="SizeText">The size as Python would print it (<c>2</c>, or <c>2.0</c> if the file wrote it that way).</param>
/// <param name="Span">Cells across on this map: <paramref name="Size"/> at 5 ft, 1 on any bigger scale.</param>
/// <param name="Col">The column of its top-left cell, from 0 at the left.</param>
/// <param name="Row">The row of its top-left cell, from 0 at the top.</param>
/// <param name="Cells">Every cell it covers, row by row from the top-left one.</param>
/// <param name="Note">A note shown in the key and the tooltip; empty if none.</param>
/// <param name="Down">True for a creature that is down, which is drawn faded with a line through it.</param>
/// <param name="Aura">An area that moves with the creature (spec 016 FR-025), or null for none.</param>
public sealed record Token(string Id, string Name, string Kind, int Size, string SizeText, int Span, int Col, int Row,
    IReadOnlyList<(int Col, int Row)> Cells, string Note, bool Down, Aura? Aura = null)
{
    /// <summary>The cells the aura covers, clipped to the map: every cell within its reach of the creature's own cells, the 5e way; none without an aura.</summary>
    /// <param name="cols">The map's width in cells.</param>
    /// <param name="rows">The map's height in cells.</param>
    /// <param name="cellFt">Feet in one square.</param>
    public (int Col0, int Row0, int Col1, int Row1)? AuraArea(int cols, int rows, int cellFt)
    {
        if (Aura is null)
            return null;
        int reach = Aura.Ft / cellFt;
        return (Math.Max(0, Col - reach), Math.Max(0, Row - reach),
                Math.Min(cols - 1, Col + Span - 1 + reach), Math.Min(rows - 1, Row + Span - 1 + reach));
    }

    /// <summary>
    /// The hexes an aura covers on a hex map (plan 069), clipped to the map: every hex within its reach, counted in hex
    /// steps, of any of the creature's own hexes; empty without an aura. A square map uses <see cref="AuraArea"/>.
    /// </summary>
    /// <param name="cols">The map's width in cells.</param>
    /// <param name="rows">The map's height in cells.</param>
    /// <param name="cellFt">Feet in one hex.</param>
    public IReadOnlyList<(int Col, int Row)> AuraCells(int cols, int rows, int cellFt)
    {
        if (Aura is null)
            return [];
        int reach = Aura.Ft / cellFt;
        var inside = new List<(int, int)>();
        int r0 = Math.Max(0, Cells.Min(p => p.Row) - reach), r1 = Math.Min(rows - 1, Cells.Max(p => p.Row) + reach);
        int c0 = Math.Max(0, Cells.Min(p => p.Col) - reach - 1), c1 = Math.Min(cols - 1, Cells.Max(p => p.Col) + reach + 1);
        for (int r = r0; r <= r1; r++)
        {
            for (int c = c0; c <= c1; c++)
            {
                if (Cells.Any(p => HexGrid.Distance(p, (c, r)) <= reach))
                    inside.Add((c, r));
            }
        }
        return inside;
    }
}

/// <summary>An area around a creature that moves with it, such as the cold of a rime stone (spec 016 FR-025).</summary>
/// <param name="Ft">Its reach in feet from the creature's edge: a positive multiple of the map's <c>cell_ft</c>.</param>
/// <param name="Name">What it is, shown in the key and the distance list.</param>
public sealed record Aura(int Ft, string Name);

/// <summary>The part of a map drawn (spec 016 FR-025): a range of columns and rows, which keeps the place's own cell names.</summary>
/// <param name="Col0">The first column drawn, from 0 at the left.</param>
/// <param name="Row0">The first row drawn, from 0 at the top.</param>
/// <param name="Col1">The last column drawn.</param>
/// <param name="Row1">The last row drawn.</param>
public sealed record MapView(int Col0, int Row0, int Col1, int Row1)
{
    /// <summary>Whether a cell is drawn.</summary>
    /// <param name="col">The cell's column.</param>
    /// <param name="row">The cell's row.</param>
    public bool Holds(int col, int row) => col >= Col0 && col <= Col1 && row >= Row0 && row <= Row1;
}

/// <summary>A caption on a cell.</summary>
/// <param name="Col">The column, from 0 at the left.</param>
/// <param name="Row">The row, from 0 at the top.</param>
/// <param name="Text">The caption.</param>
public sealed record Label(int Col, int Row, string Text);

/// <summary>A map that has passed <see cref="MapChecker.Check"/>, in the form the drawing code uses.</summary>
/// <param name="Title">The title; "Map" when the file gives none.</param>
/// <param name="Notes">Free text about the map shown under it; empty if none.</param>
/// <param name="Grid">Each row as code points (a grid cell is one Python character).</param>
/// <param name="Cols">The width in cells, the same for every row.</param>
/// <param name="Rows">The height in cells.</param>
/// <param name="Legend">Every symbol the grid uses, in code point order.</param>
/// <param name="CellFt">Feet in one square: one of <see cref="MapRules.Scales"/>.</param>
/// <param name="ScaleNote">Text about the scale that the file adds to the one drawn from <paramref name="CellFt"/>; empty if none.</param>
/// <param name="North">"up", "right", "down", "left", or null when no direction is established.</param>
/// <param name="Tokens">The creatures, in the order the file lists them.</param>
/// <param name="Labels">The captions, in the order the file lists them.</param>
/// <param name="Edges">Captions for the top, bottom, left and right, only the ones that say something.</param>
/// <param name="Initiative">
/// The turn order of a fight: the tokens, in the order they act, each found by the id or name the file gave it.
/// Empty when the file has no <c>"initiative"</c>, and then nothing is drawn for it.
/// </param>
/// <param name="Current">The creature whose turn it is, one of <paramref name="Initiative"/>, or null.</param>
/// <param name="View">The part of the map drawn, or null for all of it. Tokens, labels and distances keep their cells on the whole map.</param>
/// <param name="Hex">
/// True for a hex map (<c>"hex": true</c>, plan 069): pointy-top hexes with odd rows, counted from 0, shifted half a hex
/// right. False for squares, the default.
/// </param>
public sealed record MapModel(string Title, string Notes, int[][] Grid, int Cols, int Rows,
    SortedDictionary<int, LegendEntry> Legend, int CellFt, string ScaleNote, string? North,
    IReadOnlyList<Token> Tokens, IReadOnlyList<Label> Labels, IReadOnlyDictionary<string, string> Edges,
    IReadOnlyList<Token>? Initiative = null, Token? Current = null, MapView? View = null, bool Hex = false);

/// <summary>The fixed rules of the map format: scales, symbols, terrains and kinds of creature.</summary>
public static class MapRules
{
    /// <summary>The standard map scales in feet per square: 5 ft, 30 ft, and 1, 6 and 60 miles.</summary>
    public static IReadOnlyList<int> Scales { get; } = [5, 30, 5280, 31680, 316800];

    /// <summary>Feet in a mile. A scale of one mile or more per square is an overland map.</summary>
    public const int Mile = 5280;

    /// <summary>The built-in symbols: terrain and default name.</summary>
    public static IReadOnlyDictionary<int, (string Terrain, string Name)> Builtin { get; } =
        new Dictionary<int, (string, string)>
        {
            ['#'] = ("wall", "wall"),
            ['.'] = ("floor", "floor"),
            ['+'] = ("door", "door"),
            ['='] = ("window", "window"),
            ['~'] = ("water", "water"),
            ['^'] = ("hazard", "hazard"),
            ['>'] = ("stairs_down", "stairs down"),
            ['<'] = ("stairs_up", "stairs up"),
            ['T'] = ("tree", "tree"),
            ['o'] = ("pillar", "pillar"),
            ['_'] = ("cover", "low cover"),
            [','] = ("difficult", "difficult terrain"),
            ['?'] = ("unknown", "not yet seen"),
        };

    /// <summary>The terrains a legend entry may say its symbol is: the built-in ones, and <c>feature</c> for a symbol that is none of them.</summary>
    public static IReadOnlySet<string> Terrains { get; } = new HashSet<string>
    {
        "wall", "floor", "door", "window", "water", "hazard", "stairs_down", "stairs_up", "tree", "pillar", "cover",
        "difficult", "unknown", "feature",
    };

    /// <summary>
    /// Kinds of creature, in the order the error message lists them, with their colour. <c>party</c> is any party
    /// member other than the PC (spec 055, the play rules' vocabulary).
    /// </summary>
    public static IReadOnlyList<(string Kind, string Color)> Kinds { get; } =
        [("pc", "#2f6fed"), ("party", "#2e9e5b"), ("enemy", "#d0342c"), ("neutral", "#7d8590")];

    /// <summary>
    /// The kind a map written before spec 055 used for a party member, read as <c>party</c> so an older map still draws
    /// until migration 014 renames it.
    /// </summary>
    public const string OldPartyKind = "ally";

    /// <summary>How far to turn the compass arrow for each direction that "up" can be.</summary>
    public static IReadOnlyDictionary<string, int> NorthTurn { get; } =
        new Dictionary<string, int> { ["up"] = 0, ["right"] = 90, ["down"] = 180, ["left"] = 270 };

    /// <summary>True for a scale of a mile or more per square, where distances are miles and straight lines, not squares.</summary>
    /// <param name="cellFt">Feet in one square.</param>
    public static bool IsOverland(int cellFt) => cellFt >= Mile;

    /// <summary>Any square bigger than a creature's 5 ft: tokens share cells and size counts as 1.</summary>
    public static bool IsCoarse(int cellFt) => cellFt > 5;
}

/// <summary>
/// The geometry of a hex map (plan 069), in cells, with no pixels: pointy-top hexes in rows, every odd row (counted
/// from 0) shifted half a hex to the right, so a cell keeps its square name (<c>E4</c>). Each hex has six neighbours,
/// all 5 ft away on a 5 ft map.
/// </summary>
public static class HexGrid
{
    /// <summary>A cell's axial coordinates (q, r): r is the row, and q counts hexes along it so that neighbours differ by one step.</summary>
    /// <param name="cell">The cell, column and row from 0.</param>
    public static (int Q, int R) ToAxial((int Col, int Row) cell) => (cell.Col - (cell.Row - (cell.Row & 1)) / 2, cell.Row);

    /// <summary>The cell at axial coordinates (q, r): the reverse of <see cref="ToAxial"/>.</summary>
    /// <param name="q">The axial q.</param>
    /// <param name="r">The axial r, which is the row.</param>
    public static (int Col, int Row) FromAxial(int q, int r) => (q + (r - (r & 1)) / 2, r);

    /// <summary>The fewest steps from one hex to the other through neighbours.</summary>
    /// <param name="a">One cell.</param>
    /// <param name="b">The other.</param>
    public static int Distance((int Col, int Row) a, (int Col, int Row) b)
    {
        var (q1, r1) = ToAxial(a);
        var (q2, r2) = ToAxial(b);
        int dq = q1 - q2, dr = r1 - r2;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>Hex steps between the nearest pair of cells of two creatures.</summary>
    /// <param name="a">The cells of one creature. Must not be empty.</param>
    /// <param name="b">The cells of the other. Must not be empty.</param>
    public static int Between(IEnumerable<(int Col, int Row)> a, IEnumerable<(int Col, int Row)> b)
    {
        var bList = b.ToList();
        return a.Min(p => bList.Min(q => Distance(p, q)));
    }

    /// <summary>How many hexes a creature of each size covers at 5 ft: 1, 3, 7 and 12 (DMG 2024, p. 44).</summary>
    /// <param name="size">The declared size, 1 to 4.</param>
    public static int Count(int size) => size switch { 2 => 3, 3 => 7, 4 => 12, _ => 1 };

    /// <summary>
    /// The hexes a creature covers, with <paramref name="col"/>, <paramref name="row"/> the left hex of its top row:
    /// size 1 is that hex; 2 a triangle (it, its east neighbour, and the hex below between them); 3 a hex and its ring
    /// of six (rows of 2, 3 and 2); 4 twelve hexes, three in each of four rows. A lower row may reach one column further
    /// left than the anchor, so a cell may have a column of -1; the checker refuses it as off the map.
    /// </summary>
    /// <param name="col">The anchor's column.</param>
    /// <param name="row">The anchor's row.</param>
    /// <param name="size">The declared size, 1 to 4.</param>
    public static List<(int Col, int Row)> Footprint(int col, int row, int size)
    {
        var (q, r) = ToAxial((col, row));
        (int, int)[] steps = size switch
        {
            2 => [(0, 0), (1, 0), (0, 1)],
            3 => [(0, 0), (1, 0), (-1, 1), (0, 1), (1, 1), (-1, 2), (0, 2)],
            _ => [(0, 0)],
        };
        if (size == 4)
        {
            var cells = new List<(int, int)>();
            for (int dy = 0; dy < 4; dy++)
            {
                for (int dx = 0; dx < 3; dx++)
                    cells.Add((col + dx, row + dy));
            }
            return cells;
        }
        return steps.Select(s => FromAxial(q + s.Item1, r + s.Item2)).ToList();
    }
}
