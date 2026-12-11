# Plan 069: hex maps, opt-in beside squares

Issue #373. Branch `claude/project-thread-h178b4`, not `069-hex-maps`: a cloud session pushes only its assigned branch.
069 follows 068 (open on `claude/project-thread-3l0yh0`); `356-` is named for its issue.

The DMG is not in this repository: its page cites (checked for #373) are unverified here.

## Goal and done line

A campaign can fight on hexes. Square stays the default, and every existing map draws and measures as before. Done when:

1. A map without `"hex": true` gives the same SVG, PNG and distances as today.
2. A map with `"hex": true` at 5 or 30 ft is checked, drawn with hex tiles in offset rows, and keeps the same cell names (`E4`).
3. On a hex map, `dmc map` and `--measure` give hex distance: "3 hexes, 15 ft".
4. At 5 ft, sizes 2, 3 and 4 cover 3, 7 and 12 hexes (DMG p. 44). Walls, edges and overlaps are refused as on squares.
5. An aura on a hex map covers every hex within its reach.
6. `"hex"` with a mile scale, a non-boolean value, or a scene that changes its place's value is a one-line error.
7. With `Map grid: hex` in the player options, `dmc-draw-map` writes `"hex": true` in new places.

## Changes

1. **`src/Dmc.Cli/Maps/MapModel.cs`.** Add `bool Hex = false` as the last parameter of `MapModel` (`:82`). Keep
   `Token.AuraArea` (`:29`) for squares, so their one `<rect>` is unchanged, and add `AuraCells` for hexes: every hex
   within reach. Add a `Hex` static class with no pixels: offset to axial (`q = col - (row - (row & 1)) / 2`,
   `r = row`), `Distance` (cube distance), and `Footprint(col, row, size)`.
2. **`MapChecker.cs`.** `Check` (`:245`) reads `"hex"`: only `true` or `false`, and not with an overland scale
   (`MapRules.IsOverland`, `MapModel.cs:141`). The token loop (`:312-317`) takes its cells from `Hex.Footprint` on a hex
   map. The 5 ft footprints are 1, 3 (a triangle: the anchor, its east neighbour and the hex below between them),
   7 (a centre and its ring) and 12 hexes. `"at"` is the left hex of the footprint's top row. A lower row can reach
   one column further left, so the footprint is defined for each row parity, and the off-map check (`:320`) gains
   `c < 0`. The 12-hex shape comes from the DMG p. 44 diagram
   (the text gives only the count). Above 5 ft,
   `Span` 1 as today (`:310`). `LoadMap` (`:125-136`) refuses a scene whose `"hex"` differs from its place's, the same
   way as `cell_ft`.
3. **`Distances.cs`.** `SquaresApart` (`:48`), `Distance` (`:65`) and `MeasureText` (`:69`) take an optional `bool hex = false`,
   so the tests' calls (`MapLibraryTests.cs:378-522`) still compile.
   On hexes the nearest pair of cells is counted with `Hex.Distance` in place of the larger of the column and row
   differences (`:16`). Text says "hex" and "hexes" in place of "square" and "squares" on a hex map: `MeasureText`
   (`:77`) and `DistanceText`'s "same square" (`:57`). `AuraLines` (`:102`) uses `AuraCells` on hexes. `MapCommand.cs:78` passes the model.
4. **`SvgDrawing.cs`.** One helper (the only pixel code) gives a cell's top-left box, `(gx + c*Cell, gy + r*Cell)` on squares. On hexes,
   rows are `Cell*√3/2` apart and odd rows (0-based) shift `Cell/2` right. Every place that adds `c * Cell` or `r * Cell`
   uses it: tiles (`:438`), coordinates (`:442`), labels (`:471`), auras (`:482`), tokens (`:309`), badges (`:290`) and the
   view origin `gy` (`:427`). `mapH` (`:383`) becomes `(rows-1)·Cell·√3/2 + Cell·2/√3` on hexes, which moves the side and
   bottom captions and the scale bar with it. On a hex
   map, `Tile` (`:132`) draws its floor and wall rects as a hexagon polygon. Its glyphs (door, water and the rest) stay
   inside the hex. A token's circle is centred on its footprint's centre. An aura shades each of its hexes. A 30 ft map's shared-cell slots (`:255-267`) are checked to fit the hex at build. Text: the scale bar says "1 hex =" (`:522`), the panel
   "(3 hexes)" for "(2×2)" (`:598-599`), and two errors say "hexes" (`MapChecker.cs:308`, `:382`). The grid gets `Cell/2` more width when it has an odd row. Square output is unchanged.
5. **`kit/skills/dmc-draw-map/map-format.md`.** A new `## Hex maps` section, the one home of the format: the key, the
   layout, sizes in hexes, distances, and the errors. Two lines give the DMG's hex rulings, which no tool applies:
   an area covers each hex it at least half covers, and cover traces 6 corner lines (1-3 blocked is half, 4+ is
   three-quarters). Cite DMG ch. 2, p. 44-45.
6. **`kit/skills/dmc-draw-map/SKILL.md`.** One bullet after the scale bullet (`:62`): with `Map grid: hex` in the
   player options, a new place at 5 or 30 ft gets `"hex": true` (format and rules: `map-format.md`, their one home). In § When there is no picture (`:114`), on a hex map indent rows 2, 4, 6... by one character.
7. **`kit/templates/player-options.md:30`** § Style: `- **Map grid**: square <!-- or: hex -->`. A campaign's own file
   can override it, as it can any line (`kit/dm-rules.md:48`).

## Simpler ways considered

- **Only the setting, no `"hex"` key; `dmc` gets a `--hex` flag.** The Stop hook's `dmc redraw` reads only the map
  file (`MapRedraw.cs:113`), so it would draw squares. The file has to hold its shape (Core 1).
- **Hex drawing, square distances.** Less code, but every distance would be wrong.
- **A second renderer.** It would copy the tile, label and panel code.
- **Flat-top hexes in offset columns.** Rows would no longer be the file's strings.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes.
- `dmc-draw-map/SKILL.md`: about +330 bytes, paid when the skill loads (11,562 today).
- `map-format.md`: about +900 bytes, read only when DMC needs the full format.
- `kit/templates/player-options.md`: about +45 bytes. It is read at every resume (`src/Dmc.Cli/Size/ReadSet.cs:157`),
  but only where `adventures/player-options.md` is made from it (first campaign or resume, when missing). About 12
  tokens there; unverified, `dmc size` to be run at build. An existing file is not rewritten.
- Install and `dmc update`: no new step or dependency (Development 3); the PNG still uses Svg.Skia (`MapPng.cs`).

## Migration (Development 2)

None. `"hex"` is an optional key, and a map without it is square. The `Map grid` line is optional, and a player
options file without it means square. This is the "new optional field that an older file can simply lack" case of
`.docs/development.md` § Changing a campaign-file standard.

## Tests and documents

- `tests/Dmc.Tests/Map/MapLibraryTests.cs`: offset/axial round trip, hex distance (neighbours, rows of each parity),
  footprints of each size, a Huge token in column A on each row parity, hex refused with a mile scale or a non-boolean, a scene that changes `hex`, square
  distances unchanged (`:378`, `:438` stay).
- `AuraViewTests.cs`: a hex aura's cells, a view on a hex map, and a square aura's SVG unchanged.
- `MapCommandContract.cs`: `--measure` on a hex map prints "hexes".
- `MapPngTests.cs`: a hex map renders to a PNG. `MapFormatDocTests.cs:29` adds `"hex"` to the documented keys.
- Docs: `map-format.md`, `SKILL.md` and the template (above); `.docs/user-guide.md` § Maps (`:150`, how to ask for
  hexes); `.docs/dmc-reference.md` (`dmc map` output); `.docs/decisions.md` (square default, pointy-top offset rows,
  overland out); `.docs/roadmap.md`. XML comments throughout.

## Decisions taken

- **Pointy-top hexes, odd rows (0-based) shifted right**, to keep the grid strings and cell names.
- **The file holds the shape; the player options choose it for new places.** A place keeps its grid.
- **No overland hexes**: overland distance is a straight line (`Distances.cs:48`). Mile-scale hex maps are refused.
- **No area or cover code**, and no hex form of the DMG's optional 5/10 ft diagonals (p. 45).

## Left for the maintainer

1. **The 12-hex Gargantuan shape.** Recommendation: copy the DMG p. 44 diagram at build. Built: the diagram could not be
   read reliably, so it is three hexes in each of four rows (simpler than a ring plus five). Flagged in the PR.
2. **The setting's name.** Recommendation: `Map grid: square`, next to `Maps are shown as`.
