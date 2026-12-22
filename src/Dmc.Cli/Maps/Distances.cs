namespace Dmc.Maps;

/// <summary>
/// Distances between creatures and cells. At 5 ft and 30 ft they count squares the 5e way (a diagonal step costs
/// the same as a straight one), or on a hex map the fewest steps between hexes (plan 070). On a mile-scale map they are the true straight line between cell centres. Above
/// 5 ft a square is bigger than a creature, so they are approximate.
/// </summary>
public static class Distances
{
    /// <summary>
    /// Squares between the nearest pair of cells of two creatures, counted the 5e way: the larger of the column and
    /// row differences. A creature that covers several cells is as near as its nearest cell.
    /// </summary>
    /// <param name="a">The cells of one creature. Must not be empty.</param>
    /// <param name="b">The cells of the other. Must not be empty.</param>
    public static int SquaresBetween(IEnumerable<(int Col, int Row)> a, IEnumerable<(int Col, int Row)> b)
    {
        var bList = b.ToList();
        return a.Min(p => bList.Min(q => Math.Max(Math.Abs(p.Col - q.Col), Math.Abs(p.Row - q.Row))));
    }

    /// <summary>True straight-line distance in squares between the nearest cell centres.</summary>
    public static double StraightSquares(IEnumerable<(int Col, int Row)> a, IEnumerable<(int Col, int Row)> b)
    {
        var bList = b.ToList();
        return a.Min(p => bList.Min(q =>
        {
            double dx = p.Col - q.Col, dy = p.Row - q.Row;
            return Math.Sqrt(dx * dx + dy * dy);
        }));
    }

    /// <summary>A distance in squares as text: feet on a foot-scale map, whole miles on an overland one.</summary>
    /// <param name="squares">The distance in squares.</param>
    /// <param name="cellFt">Feet in one square, from <see cref="MapRules.Scales"/>.</param>
    /// <returns>For example "30 ft", or "1 mile" / "6 miles" (miles round half to even).</returns>
    public static string FormatDistance(double squares, int cellFt)
    {
        if (MapRules.IsOverland(cellFt))
        {
            long miles = (long)Math.Round(squares * cellFt / MapRules.Mile, MidpointRounding.ToEven);
            return $"{miles} mile" + (miles == 1 ? "" : "s");
        }
        return $"{Py.G((long)(squares * cellFt))} ft";
    }

    /// <summary>
    /// Cells apart: Chebyshev on a foot-scale map (the 5e rule), hex steps on a hex map, a straight line on an overland one.
    /// </summary>
    /// <param name="a">The cells of one creature.</param>
    /// <param name="b">The cells of the other.</param>
    /// <param name="cellFt">Feet in one cell.</param>
    /// <param name="hex">True on a hex map, which is never overland.</param>
    public static double SquaresApart(IReadOnlyList<(int Col, int Row)> a, IReadOnlyList<(int Col, int Row)> b, int cellFt, bool hex = false) =>
        hex ? HexGrid.Between(a, b) : MapRules.IsOverland(cellFt) ? StraightSquares(a, b) : SquaresBetween(a, b);

    /// <summary>A distance as text. Above 5 ft a cell is bigger than a creature, so it is "about", and one cell is "same square" (or "same hex").</summary>
    /// <param name="squares">The distance in cells.</param>
    /// <param name="cellFt">Feet in one cell.</param>
    /// <param name="hex">True on a hex map.</param>
    public static string DistanceText(double squares, int cellFt, bool hex = false)
    {
        if (!MapRules.IsCoarse(cellFt))
            return FormatDistance(squares, cellFt);
        if (squares == 0)
            return $"same {(hex ? "hex" : "square")} (within {FormatDistance(1, cellFt)})";
        return "about " + FormatDistance(squares, cellFt);
    }

    /// <summary>The distance between two creatures as text: <see cref="SquaresApart"/> run through <see cref="DistanceText"/>.</summary>
    /// <param name="a">The cells of one creature.</param>
    /// <param name="b">The cells of the other.</param>
    /// <param name="cellFt">Feet in one cell.</param>
    /// <param name="hex">True on a hex map.</param>
    public static string Distance(IReadOnlyList<(int Col, int Row)> a, IReadOnlyList<(int Col, int Row)> b, int cellFt, bool hex = false) =>
        DistanceText(SquaresApart(a, b, cellFt, hex), cellFt, hex);

    /// <summary>
    /// The wall cells on the straight line between the centres of two cells, the two cells themselves left out, in order
    /// from the first (plan 398). A wall the line only touches, at a corner or along an edge, is not on it, unless it
    /// passes between two walls that meet there.
    /// </summary>
    /// <param name="m">The map.</param>
    /// <param name="a">The first cell.</param>
    /// <param name="b">The second cell.</param>
    public static List<(int Col, int Row)> WallsBetween(MapModel m, (int Col, int Row) a, (int Col, int Row) b)
    {
        // Whole-number centres: half a cell is one step across; on hexes, whose rows are closer together than their
        // columns, a step down is shorter than one across, which the 3 in Along makes up for.
        (long X, long Y) Centre((int Col, int Row) p) => m.Hex ? (2 * p.Col + (p.Row & 1), 3 * p.Row) : (2 * p.Col, 2 * p.Row);
        var from = Centre(a);
        var to = Centre(b);
        long dx = to.X - from.X, dy = to.Y - from.Y;
        long Along(long x, long y) => (m.Hex ? 3 : 1) * dx * x + dy * y;
        // How far off the line, on the scale of Off below, a cell's farthest corner reaches from its centre.
        long reach = Math.Abs(dx) + Math.Abs(dy);
        if (m.Hex)
            reach = Math.Max(reach, 2 * Math.Abs(dx));

        var near = new List<((int Col, int Row) Cell, long Off, long Along)>();
        for (int row = 0; row < m.Rows; row++)
        {
            for (int col = 0; col < m.Cols; col++)
            {
                if (!m.Legend.TryGetValue(m.Grid[row][col], out var entry) || entry.Terrain != "wall")
                    continue;
                var centre = Centre((col, row));
                long x = centre.X - from.X, y = centre.Y - from.Y;
                long off = dx * y - dy * x, along = Along(x, y);
                if (along > 0 && along < Along(dx, dy) && Math.Abs(off) <= reach)
                    near.Add(((col, row), off, along));
            }
        }

        bool Meet((int Col, int Row) p, (int Col, int Row) q) => (m.Hex ? HexGrid.Between([p], [q]) : SquaresBetween([p], [q])) == 1;
        return near.Where(w => Math.Abs(w.Off) < reach || near.Any(v => v.Off == -w.Off && Meet(v.Cell, w.Cell)))
            .OrderBy(w => w.Along).Select(w => w.Cell).ToList(); // the sort is stable: a tie stays in row, then column order
    }

    /// <summary>
    /// The line <c>--measure</c> prints for two cells: "3 squares, 15 ft", or "3 hexes, 15 ft" on a hex map, and the walls
    /// on the line between them (<see cref="WallsBetween"/>).
    /// </summary>
    /// <param name="m">The map.</param>
    /// <param name="a">The first cell.</param>
    /// <param name="b">The second cell.</param>
    public static string MeasureText(MapModel m, (int Col, int Row) a, (int Col, int Row) b)
    {
        var (cellFt, hex) = (m.CellFt, m.Hex);
        double squares = SquaresApart([a], [b], cellFt, hex);
        string span = $"{Cells.CellName(a.Col, a.Row)} to {Cells.CellName(b.Col, b.Row)}: ";
        string far = DistanceText(squares, cellFt, hex);
        if (MapRules.IsCoarse(cellFt) && squares == 0)
            return span + far;
        if (!MapRules.IsOverland(cellFt)) // a count of cells only means something on a grid
            far = hex ? $"{squares} hex{(squares == 1 ? "" : "es")}, {far}" : $"{squares} square{(squares == 1 ? "" : "s")}, {far}";
        var walls = WallsBetween(m, a, b).Select(w => Cells.CellName(w.Col, w.Row)).ToList();
        return $"{span}{far} (straight line, {(walls.Count == 0 ? "no wall on it" : "through walls: " + string.Join(", ", walls))})";
    }

    /// <summary>
    /// The heading and one line for each pair of creatures, nothing for fewer than two; then, when a creature has an aura
    /// (spec 016 FR-025), a heading and one line for each aura naming the creatures inside it (<see cref="AuraLines"/>).
    /// </summary>
    public static List<string> DistanceLines(MapModel m)
    {
        var lines = PairLines(m);
        lines.AddRange(AuraLines(m));
        return lines;
    }

    /// <summary>
    /// One line for each aura: the creatures with a cell inside it, the aura's own creature left out, or "nobody"; with a
    /// heading first. Nothing when no creature has an aura, so a map without one prints exactly what it did before.
    /// </summary>
    /// <param name="m">The map.</param>
    public static List<string> AuraLines(MapModel m)
    {
        var lines = new List<string>();
        foreach (var source in m.Tokens.Where(t => t.Aura is not null))
        {
            Func<(int Col, int Row), bool> within;
            if (m.Hex)
            {
                var hexes = source.AuraCells(m.Cols, m.Rows, m.CellFt).ToHashSet();
                within = hexes.Contains;
            }
            else
            {
                var (c0, r0, c1, r1) = source.AuraArea(m.Cols, m.Rows, m.CellFt)!.Value;
                within = p => p.Col >= c0 && p.Col <= c1 && p.Row >= r0 && p.Row <= r1;
            }
            var inside = m.Tokens.Where(t => t != source && t.Cells.Any(within)).Select(t => $"{t.Id} {t.Name}").ToList();
            if (lines.Count == 0)
                lines.Add("Inside auras (reach from the creature's edge):");
            lines.Add($"  {source.Id} {source.Name}'s {source.Aura!.Name} ({Py.G((long)source.Aura.Ft)} ft):  "
                      + (inside.Count > 0 ? string.Join(", ", inside) : "nobody"));
        }
        return lines;
    }

    /// <summary>The heading and one line for each pair of creatures; nothing for fewer than two.</summary>
    /// <param name="m">The map.</param>
    static List<string> PairLines(MapModel m)
    {
        var tokens = m.Tokens;
        var lines = new List<string>();
        if (tokens.Count < 2)
            return lines;
        string scale = FormatDistance(1, m.CellFt);
        if (MapRules.IsOverland(m.CellFt))
            lines.Add($"Distances (1 cell = {scale}, straight line, walls ignored):");
        else if (MapRules.IsCoarse(m.CellFt)) // a foot scale above 5 ft: 30 ft
            lines.Add($"Distances (1 cell = {scale}, so about ±{scale}; straight line, walls ignored):");
        else
            lines.Add($"Distances (1 cell = {scale}, straight line, walls ignored; {scale} is adjacent):");
        for (int i = 0; i < tokens.Count; i++)
        {
            for (int j = i + 1; j < tokens.Count; j++)
            {
                var a = tokens[i];
                var b = tokens[j];
                lines.Add($"  {a.Id} {a.Name} ({Cells.CellName(a.Col, a.Row)})  <->  {b.Id} {b.Name} ({Cells.CellName(b.Col, b.Row)})"
                          + $":  {Distance(a.Cells, b.Cells, m.CellFt, m.Hex)}");
            }
        }
        return lines;
    }
}
