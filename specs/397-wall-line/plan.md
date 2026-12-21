# Plan 397: `dmc map --measure` names the walls on the line (#385)

## Goal and done line

`dmc map --measure A B` says when a wall stands on the straight line between the two cells, so nobody attacks through a wall. The player gains fights where walls protect both sides, with no hits taken back (Core 2). Done when:

1. `--measure A B` names every wall cell on the line, in order from A, or says there is none.
2. Tests cover a clear line, a blocked line, a line along a wall's edge, and a hex map.
3. The kit tells DMC to measure before a ranged attack (open question 1). `Closes #385`.

## What the recorded fight shows

Highharvestide session 13, from the maintainer's DMC folder (`adventures/highharvestide/story/sessions/session-013.md:42`, `maps/rorns-landing-barn.json`, `feedback/traces/2026-12-13-enemies-with-any-mind-flee-by-default/`):

- **DMC measured neither throw.** Turns 30 and 37 of the trace roll spear-carrier b's spears with no `--measure` from b's cell. New output alone would not have stopped the slip, so the prompt has to ask for the measurement.
- **The line fits the case, from the cell the log names.** On the saved barn map, E10 to I9 (Shale's cell in round 3) crosses the walls G9 and H9, and E10 to J9 (round 2) crosses H9: a prototype of the test below, run on that grid. But b is Large, on E10 to F11, and from E11 and F11 the line to J9 is clear (open question 3).
- **The output must stay one line.** 13 of the 31 distinct `--measure` turns in the feedback traces pipe it through `tail -1`.

## Changes

1. `src/Dmc.Cli/Maps/Distances.cs`
   - New `WallsBetween(MapModel m, a, b)`: the wall cells on the segment between the two cells' centres, ordered by `along` (below), then row, then column. It loops over the grid's wall cells (`Legend[symbol].Terrain == "wall"`, so a legend entry `"as": "wall"` counts, `MapModel.cs:7`), skips A and B, and tests each one in whole numbers:
     - Centres: `(2·col, 2·row)` on squares, `(2·col + (row & 1), 3·row)` on hexes (the odd-row shift of `HexGrid`, `MapModel.cs:178-180`).
     - With `d` from A to B and `v` from A to the cell: `off = d.x·v.y − d.y·v.x`; `reach = |d.x| + |d.y|`, on hexes `max(2·|d.x|, |d.x| + |d.y|)`. The line passes through the cell when `|off| < reach` and the cell lies between A and B (`0 < along < length`, by dot product, x weighted 3 on hexes). `|off| == reach` is a touch at a corner or along an edge.
     - A touched wall counts only when a touched wall on the line's other side is next to it (`HexGrid.Between` or `SquaresBetween` of the two is 1; not `SquaresApart`, which is a straight-line distance on mile maps, `:54-55`): two walls meeting at a corner, or a hex line running between two walls, leave no gap.
   - `MeasureText` (`:83`) takes the `MapModel` in place of `cellFt` and `hex`. Its ending (`:92`) becomes `(straight line, no wall on it)` or `(straight line, through walls: G9, H9)`. The "same square" line (`:88-89`) is unchanged.
   - The pair list's headings (`:146-150`) keep "walls ignored", which stays true of it.
2. `src/Dmc.Cli/Commands/MapCommand.cs:78` passes the map; the help line (`:37`) says it names walls.
3. `kit/dm-rules.md`: `:180` says `--measure` "prints one and names any wall on the line". `:181`, the order of a combat reply, begins "write a new fight's `live.json`; measure each ranged attack's line (a wall on it stops the attack, unless another cell of a bigger creature has a clear line); roll, or ask for the roll; update…". This is the rule's only home.
4. `kit/skills/dmc-draw-map/SKILL.md:97`, what the output means: "`--measure` also names each wall on the line between the two cells' centres, but no door, window, pillar or tree."
5. `kit/skills/dmc-draw-map/map-format.md`: `:129` says distances "do not count the way round a wall"; `:134` gives both endings, then "The line runs between the two cells' centres; a wall it only touches is not on it, unless it passes between two walls that meet."

The test in 1 was prototyped and compared with exact clipping of the segment against each cell's outline: squares and hexes, 6 start cells, every end cell and every other cell of a 13 × 13 grid, no difference.

## Simpler ways considered

- **Step along the line and round to a cell** (the usual line drawing). Shorter to explain, but it misses cells the line only clips, and needs a second version for hexes.
- **Leave out the touch rule.** A diagonal wall (`C2`, `B3`) would then let a shot from B2 to C3 through. It is a few lines, so it stays.
- **Output only, no prompt change.** The trace shows it would not have been run.
- **Walls in the pair list.** It adds text to every drawing, and DMC mostly cuts that list off (`| head -2` in the trace).

## Cost (Development 1)

- `kit/dm-rules.md` +193 bytes, each turn: 31,766 to 31,959. Its cap is 31,781 (`ToolkitTests.cs`, `DmRulesBytesAllowed`), so the cap is raised to 31,959.
- `dmc-draw-map/SKILL.md` +114 bytes when it loads; `map-format.md` +175 bytes when it is read.
- One `--measure` for each ranged attack not measured already, and up to one for each cell of a bigger creature while the line stays blocked (four for a Large attacker on a Medium target). They can share one Bash call, as turn 14 of the trace did. Each prints one line, about as long as today's plus the walls' names.
- No resume reads these, so `dmc size` does not change. Install and update gain no step (Development 3).

## Migration (Development 2)

None. No campaign file changes shape, and an existing map needs no edit. A map drawn without its walls reports none, as in session 13's first drawing.

## Tests and documents

- `MapLibraryTests`: a clear line; a blocked line, in order from A and reversed from B; the barn case; a wall touched at one corner (clear) and two walls meeting at it (blocked); a line beside and parallel to a wall (clear); a legend symbol `"as": "wall"`; a door, window and pillar (not named); a wall at A or B (not named); two walls meeting at a corner on a mile map (blocked).
- `HexMapLibraryTests`: a blocked line; a line along one wall's edge (clear) and between two (blocked); `:152-158` move to `MapModel`s built with the `Floor` helper (`:19`), with the new ending.
- `MapCommandContract:221-250,279`: the new ending, one line of output, at every scale.
- `ToolkitTests`: the byte cap, with its comment.
- Documents: `.docs/dmc-reference.md:156,171,183,185`; `.docs/architecture.md:75` (the order of a combat reply); `.docs/decisions.md`; `.docs/roadmap.md`. XML docs on every new and changed member.

## Decisions taken

- **Centre to centre.** One line, one answer, the same from either end.
- **Only walls are named.** Doors, windows, pillars and trees stay DMC's call: a map does not hold whether a door is open.
- **All scales behave the same.** No special case for 30 ft or mile maps.

## Decisions for the maintainer (all answered yes, 2026-12-21)

1. **Add the rule to `kit/dm-rules.md` (change 3)?** *Recommended: yes.* Neither throw in session 13 was measured, so the output alone would not have helped. It costs 193 bytes every turn, and as a prompt rule it can still be missed.
2. **Does a wall on the centre line stop the attack outright?** *Recommended: yes, as a house rule.* It gives one clear answer for both sides and matches the ruling in session 13. The book is looser: line of sight exists when a line from any one corner of a space to any part of the other neither crosses nor touches a wall (2024 DMG ch. 2, "Line of Sight", p. 45). By that rule b could see I9 and J9 on the saved barn map, even from E10 alone (from its lower corners, a scratch check), so both voided throws were legal, with cover. Following the book needs a corner test in place of the centre line, a revised plan, and would not stop those throws.
3. **May a creature over several cells attack from any cell with a clear line?** *Recommended: yes.* It really fills those cells, and one cell would make the answer depend on which cell DMC picks. The cost: b's round 3 throw is still stopped, but its round 2 throw at J9, which was voided at the table, would be allowed if b stood on E10 to F11 then.
