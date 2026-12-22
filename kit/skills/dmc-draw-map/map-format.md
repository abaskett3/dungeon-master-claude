# Map file format

DMC describes a place as a small JSON file (a grid of symbols, a legend and the creatures standing on it). The
renderer checks the file, draws it, and prints the distances between the creatures so they are read, not guessed.
`SKILL.md` says when and how to draw; this file says what the JSON may hold.

```
dmc map <map.json> [--png] [--open]
dmc map <map.json> --measure E4 H9
```

Written next to the map file: `live.html` (the page the player keeps open; it updates itself), `live-data.js` (the
current picture, rewritten on every run) and, with `--png`, `live.png` (the same picture at the same size in pixels,
for DMC to look at with Read). `--open` also opens `live.html` in the default browser. `--measure` prints the distance
between two cells and draws nothing. A mistake in the file is one line that says what is wrong; nothing is drawn.

## Place and scene files

A place file holds the layout and no creatures:

```json
{"title": "Goblin hall", "cell_ft": 5,
 "grid": ["##########", "#........#", "+...o...>#", "##########"],
 "legend": {"o": "pillar"},
 "labels": [{"at": "I3", "text": "to the cellar"}]}
```

A scene file puts creatures on a place. `"base"` is the place file's name, without `.json`, in the same folder. A
scene may hold its own `"grid"` instead, and any key it sets replaces the place's.

```json
{"base": "goblin-hall",
 "tokens": [{"id": "@", "name": "Thorin", "kind": "pc", "at": "E3"},
            {"id": "O", "name": "Ogre", "kind": "enemy", "at": "B2", "size": 2, "note": "prone", "down": false}]}
```

## Grid and tokens

One character per cell, every row the same length, no spaces between cells. A space is empty (nothing there). Columns
are lettered A, B, C from the left and rows numbered 1, 2, 3 from the top, so `E3` is the fifth cell of the third row.
A creature cannot stand in a wall or in empty space.

A token needs `id` (one or two characters, unique) and `at` (its top-left cell). Optional: `name`, `kind` (`pc`,
`party`, `enemy` or `neutral`, the default), `size`, `note` (a short status the player can see), `down` (greys the
creature out) and `aura` (see Auras and views). `size` is the width in cells (1 Medium or smaller, 2 Large, 3 Huge, 4 Gargantuan). Above 5 ft every
creature fits in one square, so `size` counts as 1 for footprint, blocking and distance, and the legend panel only
shows it (as 2×2).

## Symbols and the legend

```
#  wall        .  floor       +  door        =  window      ~  water
^  hazard      >  stairs down <  stairs up   T  tree        o  pillar
_  low cover   ,  difficult terrain          ?  not yet seen
```

`"legend"` renames a built-in symbol or defines a new one. A value is a name, or
`{"name": ..., "as": <terrain>, "color": "#rrggbb"}`. Terrain names: `wall`, `floor`, `door`, `window`, `water`,
`hazard`, `stairs_down`, `stairs_up`, `tree`, `pillar`, `cover`, `difficult`, `unknown`, `feature`. A new symbol with
only a name is drawn as floor with the symbol written on it.

## Scale

Every map is drawn to scale: one square is the same distance everywhere. `"cell_ft"` is the feet in one square. It
must be 5 (the default; combat or close quarters), 30 (a larger place: one turn of movement at speed 30), or for
overland maps 5280, 31680 or 316800 (1, 6 or 60 miles; shown as miles). Anything else, including `null`, is rejected.
If a place is too big for 5 ft, draw only the part in play and describe the rest in `"edges"`, or use a larger scale;
never squeeze or skip stretches.

Any kind of token may sit on any map. At 5 ft two tokens cannot share a cell. Above 5 ft several can (a melee), drawn
small inside the cell: up to four are all drawn; with more than four, the first three are drawn and the fourth place
is a "+N" badge, where N counts the fourth creature and every one after it and its tooltip names them. A scene with a
`"base"` cannot change its place's scale.

## Other keys, all optional

`"scale_note"` (a line after the scale), `"north"` (`"up"` by default; `"down"`, `"left"`, `"right"`, or `null` when
no direction is established), `"edges"` (`{"top"|"bottom"|"left"|"right": text}`, a caption on that side), `"notes"`
(a line under the title) and `"labels"` (`[{"at": "I3", "text": "..."}]`, text on a pale plate over a cell).

## Turn order in combat

Two optional keys, for a scene (a place file has no combat):

```json
"initiative": ["1", "@", "K"],
"current": "@"
```

`"initiative"` is the creatures in the order they act, each written as the `id` of a token on the map (preferred:
ids are unique), or as the `name` of a token when exactly one token has it. `"current"` is whose turn it is, written
the same way and in the list. The picture then has a **Turn order** list at the top of the panel beside the grid,
numbered, each creature with its token's colour and mark, and the current turn on a highlighted plate tagged `TURN`,
in `live.html` and in `live.png`. Without `"initiative"` there is no list, and without `"current"` the list has no
mark (between rounds); a map with neither is drawn exactly as before. When combat ends, delete both keys.

The keys belong to the scene that holds them: a scene does not inherit them from its `"base"` place file, so a
place file's own `"initiative"` and `"current"` are ignored when it is used as a base.

A mistake is one line, and nothing is drawn: `"initiative"` must be a list of ids or names, none twice, each matching
a token on the map (a creature that is not on the map is not in the order), and `"current"` must be in it. An entry
that is the name of several tokens (two goblins both called "Goblin") is refused, and the error lists their ids to
use instead. `--measure` does not check the turn order, so a stale one never blocks a distance.

## Auras and views

Two optional keys; a map with neither is drawn exactly as before.

```json
{"id": "3", "name": "Grey stone", "kind": "enemy", "at": "H7", "aura": {"ft": 10, "name": "rime"}}
"view": {"cols": "C-R", "rows": "3-17"}
```

A token's `"aura"` is an area that moves with it (cold, a stench, a silence): `ft` is its reach from the creature's
edge, a positive multiple of `"cell_ft"`, and `name` says what it is. It is shaded in the creature's colour over every
cell within reach, counted the 5e way, and named in the panel; terrain is not changed. Move the creature and the aura
moves with it. The distance list adds a line for each aura naming the creatures inside it.

A map's `"view"` draws only those columns and rows (each a first and last, joined by a dash), at the size they fit,
under the place's own cell names, so the tracker's cells still hold. A creature not wholly inside it is not drawn and
is named under the map; distances still cover every creature. An edge's caption shows only when the view reaches
that edge. A scene inherits its place's view and may set its own.

A mistake is one line, and nothing is drawn: an aura whose `ft` is not a positive multiple of `"cell_ft"` or that has
no `name`, and a view range that is off the grid, reversed, or not like `"C-R"` and `"3-17"`.

## Distances

Distances are between the nearest cells of two creatures, in a straight line, and do not count the way round a wall. At 5
and 30 ft they count squares the 5e way (a diagonal step costs the same as a straight one). Above 5 ft they are
approximate: "about 90 ft", and "same square (within 30 ft)" for one cell. On a mile-scale map they are the true
straight-line distance between cell centres, to the nearest mile ("about 25 miles"). A run prints one line for each
pair of creatures under a heading that gives the scale; `--measure` prints one line, for example
`B2 to E4: 3 squares, 15 ft (straight line, no wall on it)`, or `(straight line, through walls: C3)`. The line runs
between the two cells' centres; a wall it only touches is not on it, unless it passes between two walls that meet.

## Hex maps

`"hex": true` draws the map in pointy-top hexes instead of squares, at 5 or 30 ft (never at a mile scale). Absent or
`false` means squares. The grid is written the same way, one character per cell; rows 2, 4, 6... are drawn shifted
half a hex right, and cells keep their names (`E4`). A scene cannot change its place's `"hex"`.

- Every hex has six neighbours, each one hex (`"cell_ft"`) away. Distances count the fewest hexes between the nearest
  cells: `B2 to F4: 5 hexes, 25 ft`.
- At 5 ft, `size` 2, 3 and 4 cover 3, 7 and 12 hexes (DMG 2024, p. 44), with `"at"` the left hex of the creature's top
  row: 2 is a triangle (that hex, the one east of it, and the one below between them), 3 a hex and its ring (rows of
  2, 3 and 2), 4 three hexes in each of four rows. A ring's middle row reaches half a hex left of `"at"`.
- An aura covers every hex within its reach, counted in hexes.
- Areas and cover on hexes (DMG 2024, pp. 44-45): an area affects every hex it covers at least half of. For cover,
  trace lines from one corner of the attacker's hex to the six corners of one hex the target occupies: 1 to 3
  blocked is half cover, 4 or more three-quarters.
