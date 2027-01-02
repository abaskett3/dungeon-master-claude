# dmc reference

This reference is for anyone who runs `dmc` by hand, writes prompts that call it, or changes it. It covers every subcommand and option, what each prints, and its exit codes. `dmc --help` and each subcommand's `--help` are the authority; the examples below are from real runs of a developer build, with long folder paths shortened to `<folder>`.

## Running it

| Who | Path |
|---|---|
| A player | `dmc`, found on the `PATH`: `dmc install` copies the program to `%LOCALAPPDATA%\Programs\dmc` (Windows, on the user's `Path`) or `~/.local/share/dmc` (Linux, linked as `~/.local/bin/dmc`). `dmc play` also puts the program's folder first on the `PATH` of the Claude Code session it starts. The first install is the install line of the README (`tools/install.ps1`, `tools/install.sh`), which downloads a release, checks it and runs `dmc install`; later, `dmc update` replaces the program. |
| A developer's build | `artifacts/bin/dmc` (see [development.md](development.md)). `artifacts/bin/dmc install --force` installs it as the player's `dmc`. |

The prompts write `dmc <command> ...`. `Bash(dmc *)` and `PowerShell(dmc *)` are on the allow list in the DMC folder's `.claude/settings.json` (from `kit/settings.json`), so DMC never meets a permission prompt for it. The same file denies `dmc install`, `dmc refresh` and `dmc update` to DMC.

```
$ dmc --help
usage: dmc <command> [args]
  roll          roll dice: dmc roll 1d20+5 4d6kh3, or with a label and target "Pip, shot:2d20kl1+5@AC14"; a roll of the player's dice is refused unless --asked
  context-check read the hook's JSON on stdin; print a line when the context is large (never fails)
  map           draw a map for the player's browser: dmc map <map.json> [--png] [--open] [--measure A B]
  redraw        Stop hook: redraw the player's map if its file changed, check it against the Combat tracker, and check the reply's names and pronouns (exit 2 with a line for each problem)
  pdf           text and page pictures of a PDF: dmc pdf info|text|render|all <pdf> [--pages 1-20,35] [--dpi 110] [--out DIR]
  digest        condense Claude Code session logs for review: dmc digest list|show [SESSION ...] [--campaign NAME] [--after YYYY-MM-DD] [--folder DIR] [--logs DIR] [--out DIR]
  campaign      export or import a whole campaign as one file, bring its files up to date, close it for good, check it against any export, list its links, or import a closed one into its sequel: dmc campaign export|import|show|standard|backups|backup|verify|compare|restore|close|links|sequel NAME-or-FILE
  play          start a play session in your DMC folder: claude --model sonnet --effort high [args]
  install       install dmc and write a DMC folder to play in: dmc install [--path FOLDER] [--force]
  folder        print the DMC folder this command would use
  refresh       bring a DMC folder's rules, skills, settings and templates up to date: dmc refresh [FOLDER | --all]
  update        replace dmc with the latest release and refresh your DMC folders: dmc update
  --version     print the version

$ dmc --version
dmc 0.0.0-dev
```

A release prints its own version (`dmc 0.1.2`); every other build prints `dmc 0.0.0-dev`. `-h` and `help` work like `--help`.

## Rules that apply to every command

**One-line errors.** Everything `dmc` prints lands in DMC's context, so a failure is always one line on stderr, `dmc <command>: <message>`, never a stack trace and never the usage text. A message that would contain a line break is folded onto one line. An unexpected failure is still one line, with the exception's type in brackets at the end.

```
$ dmc
dmc: no command given (try roll, context-check, map, redraw, pdf, digest, campaign, size, sheet, lookup, recall, play, install, folder, refresh, update, --version)
$ dmc foo
dmc: unknown command "foo" (try roll, context-check, map, redraw, pdf, digest, campaign, size, sheet, lookup, recall, play, install, folder, refresh, update, --version)
```

**Arguments.** `map`, `pdf`, `digest` and `campaign` read their arguments as Python's `argparse` would: an option may be shortened to a unique prefix (`--pa` for `--pages`), `--option=value` works, a negative number is a plain argument, and `--` ends the options. A mistake is one line and exit code 2.

**Exit codes.**

| Code | Meaning |
|---|---|
| 0 | Success. `context-check` always exits 0. |
| 1 | A failure the user can fix: a bad dice expression, a map with a mistake in it, a missing or unreadable file, no command or an unknown command. |
| 2 | A mistake in the arguments (missing, unknown or malformed), and `roll` when the operating system's random source cannot be read. |
| 127 | `play`: Claude Code is not on the PATH. |
| other | `play` passes on Claude Code's own exit code. |

**Output.** UTF-8 with no byte-order mark, and LF line ends on every system. A character that cannot be encoded prints as `?`.

**The DMC folder.** `dmc` finds `adventures/` and the Claude Code logs in the DMC folder, never relative to its own location: `CLAUDE_PROJECT_DIR` if that is a DMC folder (Claude Code sets it for hooks), else the current folder if it is one, else the first folder recorded in `dmc.json` beside the program that is still a DMC folder. A folder is a DMC folder when it has `.dmc/manifest.json`. A command that needs a folder and finds none fails with `dmc <command>: no DMC folder: run dmc install`. `dmc folder` prints the folder it finds.

## roll

```
dmc roll [--asked] [label:]<dice>[@AC<n>|@DC<n>] [...]
dmc roll --help
```

Rolls each argument and prints one line per argument on stdout, errors included. An argument may carry a label and a target (see below); with neither it is a bare dice expression.

| Form | Meaning |
|---|---|
| `NdS` | N dice of S sides. N may be left out (`d6` is `1d6`). 1 to 100 dice, 2 to 1000 sides. |
| `NdSkhK` | Keep the highest K. Advantage is `2d20kh1+5`; ability scores are `4d6kh3`. |
| `NdSklK` | Keep the lowest K. Disadvantage is `2d20kl1+5`. |
| `+M`, `-M` | A modifier, up to 9223372036854775807. |

Upper case works too (`1D20`). Dice come from the operating system's random source (`/dev/urandom` on Linux).

```
$ dmc roll 1d20+5 2d20kh1+5 4d6kh3 3d6-2 d6
1d20+5: [3] +5 = 8
2d20kh1+5: [7, 7] keep [7] +5 = 12
4d6kh3: [2, 1, 1, 3] keep [3, 2, 1] = 6
3d6-2: [3, 1, 3] -2 = 5
d6: [6] = 6
```

Errors are printed in place of the expression's line; the good expressions are still rolled, and the exit code is 1:

```
$ dmc roll 1d20+5 xyz 0d6 2d6kh3
1d20+5: [8] +5 = 13
xyz: not a dice expression (try 1d20+5, 2d20kh1, 4d6kh3)
0d6: out of range (1-100 dice, 2-1000 sides)
2d6kh3: cannot keep 3 of 2 dice
```

With no argument, or `--asked` alone, it prints `usage: dmc roll [--asked] [label:]<dice>[@AC<n>|@DC<n>] ...   e.g. 1d20+5 2d20kh1+5 "Pip, shot:1d20+5@AC14"` on stdout and exits 1. `--help` (or `-h`) prints the longer help and exits 0. If the random source cannot be read, it prints `dmc roll: cannot read /dev/urandom, no dice rolled` and exits 2.

### Label and target

An argument may be `label:dice@target` (added in release 0.1.2). Label and target are each optional. The label is everything before the first colon, so it may hold spaces and commas but no colon; quote the whole argument so the shell passes it as one. The target is `@AC` or `@DC` (any case) and a whole number, after the last `@`. The line is the plain line with the label before it and the verdict after:

```
$ dmc roll "Pip, shot:2d20kl1+5@AC14" "Kole, Dex save:1d20+3@DC13" "Krag, damage:2d6+4" 1d20+5
Pip, shot: 2d20kl1+5: [17, 9] keep [9] +5 = 14 vs AC 14, hit
Kole, Dex save: 1d20+3: [9] +3 = 12 vs DC 13, fail
Krag, damage: 2d6+4: [3, 5] +4 = 12
1d20+5: [12] +5 = 17
```

- An AC target says `hit` or `miss`; a DC target says `success` or `fail`. A total that meets the target succeeds, as in 5e.
- **Natural 20 and 1.** Against an AC only, a natural 20 hits and a natural 1 misses whatever the total, and the line says so: `1d20-5: [20] -5 = 15 vs AC 30, hit (natural 20)`, `1d20+30: [1] +30 = 31 vs AC 5, miss (natural 1)`. This applies only when exactly one d20 counts: a single d20, or the kept die under advantage or disadvantage (`2d20kh1`, `2d20kl1`). Two d20s added up have no natural roll. A DC has no such rule: checks and saves have no automatic success or failure in 5e, so there is no note and no override. The line does not compute critical damage.
- **Errors** are one line, start with the label, draw no dice and exit 1; the other arguments are still rolled. A bad target gives `Pip: 1d20: target "@14" is not @AC<n> or @DC<n> (try @AC14, @DC13)`. An empty label (`: 1d20`) or a line break in a label is refused.
- The bare syntax is untouched: an argument with no colon and no `@` prints exactly the line it always did.

CLAUDE.md § Dice has DMC call `dmc roll` with a label and target on every roll it makes and paste the line unchanged. If a campaign's house rule changes a verdict, DMC pastes the line unchanged and states the ruling after it, because `dmc` follows strict 5e.

### The player's dice

`dmc roll` refuses a roll of the player's dice (plan 382, issue #265). In a DMC folder (found as other commands find it), with an active campaign that is not closed and has records, it guards:

- **The PC**: the record of the campaign's own `records/` whose `sheet` is `pc-*`, unless the player options' `Player's character and party checks` value starts `DMC rolls`. In a campaign whose records hold rows only (standard 10), the record whose person a `character-sheets/pc-*.md` title names.
- **Each person on the player options' `The player also rolls for` line** (names separated by commas or `and`; `none` by default), found among the same records as a label is, ignoring case.

The options are read from the campaign's `player-options.md`, then `adventures/player-options.md`, a `- **Label**: value` line outside comments, ignoring case (`PlayerOptions`, the shared reader of a player option). If a free-text line of the campaign's `## Overrides for this campaign` gives DMC every roll ("DMC rolls everything", "DMC rolls all"), nothing is guarded; an override of one option, or of one person's rolls, leaves the guard on. The records of a campaign it continues do not count.

**Whose roll it is**: the label's text before its first comma, matched against everyone in the records. Of the full names and `name` rows it starts with, as whole words and case kept, the longest decides, so another person whose name starts like the PC's name row is not refused. Usage and relationship rows ("Sir", "Private", "son") never count. A name followed by `'s` is the person's only in a label with no comma (`Shale's Dex save`); with a comma the possessive is the effect, and the roll is someone else's (`Kibil's breath, fire snake Con save`). So `Shale, Dex save` is the PC's roll, and `Ogre, rock at Shale`, `Kibil Rornson's breath, fire snake Con save` and `Shalebreaker, attack` are not. A creature with no record whose name starts with a guarded name row (`Shale golem, slam`) is refused: give it a label that does not start that way.

A refused roll draws no dice. Its line takes the roll's place, the other arguments still roll, and the exit code is 1:

```
$ dmc roll "Ogre, rock:1d20+6@AC17" "Shale, Dex save:1d20+4@DC13"
Ogre, rock: 1d20+6: [11] +6 = 17 vs AC 17, hit
Shale, Dex save: not rolled: Shalefire Stoutheart's dice are the player's. Ask them; if they asked you, roll that one alone with --asked. A roll of someone else's that names Shalefire Stoutheart starts its label with its roller.
```

`--asked`, anywhere among the arguments, turns the guard off for the one roll it comes with: DMC uses it for a roll the player asked it to make ("roll it for me"). With more than one roll it rolls nothing and prints `dmc roll: --asked takes one roll, the one the player asked for: roll it alone, and the others without --asked` (exit 1), so a refused batch rerun with it cannot roll DMC's own rolls a second time. Anything the guard cannot tell rolls as before: no DMC folder, no active campaign, a closed one, no records, a file that cannot be read, a label over more than one line, or a bare expression (which reads no file).

## map

```
dmc map <map.json> [--png] [--open]
dmc map <map.json> --measure FROM TO
```

Checks a place or scene file, draws it, and prints the distance between every pair of creatures. The file format is in [`.claude/skills/draw-map/map-format.md`](../.claude/skills/draw-map/map-format.md), summarised in [campaign-files.md](campaign-files.md#the-map-files).

| Option | Effect |
|---|---|
| `--png` | Also write `live.png`, the same picture at the same pixel size as the SVG, for DMC to look at. |
| `--open` | Also open `live.html` in the default browser. Used once per session; afterwards the open page updates itself. |
| `--measure FROM TO` | Print only the distance between two cells, such as `B2 H4`, and the walls on the line between them, and draw nothing. The map is still loaded and checked, except for its turn order, which a stale `initiative` therefore cannot block. |

It writes next to the map file: `live.html` (the page the player keeps open), `live-data.js` (the current picture, rewritten on every run; the page polls it every two seconds), `live-source.txt` (the name of the map file just drawn and of its base place, which `dmc redraw` reads; from release 0.1.3) and, with `--png`, `live.png`. `live-data.js` also holds a `map` entry (plan 396, issue #401): the notes, the edge captions drawn, the scale, the compass, each creature (id, name, kind, colour, cell, the panel's text for it, down, and whether it is drawn), the turn order and current turn, and the key with a swatch per symbol, all escaped. `live.html` crops the picture to its grid (the root `<svg>`'s `data-grid`) and shows those lists around it: the key on the left, the creatures on the right in turn order during a fight, with a detail card, and the edge captions, scale and compass around the map. Each creature on the grid carries `data-token`, its id; a click on it, on its row or on a party card selects it in all three. Neither attribute changes `live.png`, which is still the whole picture, panel included. The page also polls `live-party.js`, which only `dmc redraw` writes; once it loads, the party's cards appear in a strip under the map, the selected member's sheet under them, and a tab bar adds the Sheets tab, the map staying the first (see [redraw](#redraw)). Until the player picks someone, the top row of the creature list is selected. A `live-data.js` without a `map` entry, from an older `dmc`, shows the whole picture alone. Both data files name the version of the page they are for (`page`, a hash of `live.html`, plan 405): a page of another version reloads itself once, so an open tab takes an updated `dmc`'s page by itself. A page from before plan 405 cannot, and needs one refresh.

```
$ dmc map maps/live.json --png
Drew "Cellar": 10 x 5 cells, 3 creatures.
Player's page: <folder>/maps/live.html
Picture to check: <folder>/maps/live.png
Distances (1 cell = 5 ft, straight line, walls ignored; 5 ft is adjacent):
  @ Hero (B2)  <->  1 Goblin (G4):  25 ft
  @ Hero (B2)  <->  2 Goblin archer (H2):  30 ft
  1 Goblin (G4)  <->  2 Goblin archer (H2):  10 ft

$ dmc map maps/live.json --measure B2 H4
B2 to H4: 6 squares, 30 ft (straight line, no wall on it)
$ dmc map maps/barn.json --measure E10 I9
E10 to I9: 4 squares, 20 ft (straight line, through walls: G9, H9)
```

**Walls on the line** (plan 398, issue #385). `--measure` names every wall cell, a legend symbol `"as": "wall"` included, that the straight line between the two cells' centres passes through, in order from the first cell, the two cells themselves left out; "no wall on it" when there is none. A wall the line only touches, at a corner or along the edge of a hex, is not named, unless the line passes between two walls that meet there. Doors, windows, pillars, trees and empty space are not named. It is the same at every scale. In play a wall on the line stops a ranged attack (`kit/dm-rules.md` § Maps), a house rule stricter than the 2024 DMG's line of sight (p. 45).

**Turn order** (added in release 0.1.2). A scene may hold `"initiative"`, the creatures in the order they act, and `"current"`, whose turn it is. Each is a token's `id` (preferred) or the name of exactly one token. The picture, in `live.html` and `live.png`, then has a numbered "Turn order" list at the top of the panel beside the grid, each creature with its token's colour and mark and the current turn on a highlighted plate tagged `TURN`. Without `"initiative"` the picture is exactly as before. A scene does not inherit these keys from its base place. Mistakes are one line and nothing is drawn:

```
dmc map: "initiative" names "Goblin", the name of 2 tokens: use their ids (1, 2).
dmc map: "current" is "Pip", who is not in "initiative".
```

**Auras and views** (spec 016 FR-025). A token's optional `"aura": {"ft": 10, "name": "rime"}` is shaded in its colour over every cell within `ft` of its own cells (the 5e count; `ft` a positive multiple of `cell_ft`), moves with it, is named in the panel, and adds a heading `Inside auras (reach from the creature's edge):` and a line per aura to the distances, `  3 Grey stone's rime (10 ft):  1 Kibil` or `nobody`. A map's optional `"view": {"cols": "C-R", "rows": "3-17"}` draws only those columns and rows, under the place's own cell names, and names the creatures not wholly inside it under the map (`Not drawn, outside the view: …`); the distances still cover everyone, and a scene inherits its base place's view. A map with neither draws exactly as before. Refused in one line: `token 3 (Grey stone): aura "ft" must be a positive multiple of the map's 5 ft squares.`, `token 3 (Grey stone): the aura needs a "name".`, `view "cols" C-Z is off the grid, which has columns A to P.`, `view "cols" F-C is reversed: give the first column first.`

**Hex maps** (plan 070, issue #373). A map's optional `"hex": true` draws it in pointy-top hexes, rows 2, 4, 6... shifted half a hex right, under the same cell names; absent or `false` is squares, exactly as before. Distances count the fewest hexes (`B2 to F4: 5 hexes, 25 ft (straight line, no wall on it)`, `same hex (within 30 ft)`), sizes 2, 3 and 4 cover 3, 7 and 12 hexes at 5 ft, an aura covers every hex within reach, and the scale reads `1 hex = 5 ft`. Refused in one line: `"hex" must be true or false, not "yes".`, `"hex": true is for maps at 5 or 30 ft; an overland map is drawn in squares.`, and a scene whose `hex` differs from its base place's, `... is drawn on squares: a scene cannot change its place's grid.`

Distances are measured between the nearest cells of two creatures, in a straight line, never the way round a wall. At 5 ft and 30 ft they count squares the 5e way, a diagonal step costing the same as a straight one; at 30 ft they read "about N ft", and two creatures in one cell read "same square (within 30 ft)". On a mile-scale map they are the true straight-line distance between cell centres, "about N miles".

A map with a mistake in it is refused with one line and exit code 1, and nothing is drawn:

```
$ dmc map maps/bad.json
dmc map: <folder>/maps/bad.json: "cell_ft" must be a standard map scale in feet (5, 30, 5280 (1 mile), 31680 (6 miles), 316800 (60 miles)), not 10: every map is drawn to scale.
$ dmc map maps/live.json --measure B2 Z9
dmc map: --measure: Z9 is off the map (the map is A1 to J5).
$ dmc map maps/missing.json
dmc map: no such file: <folder>/maps/missing.json
```

Argument mistakes exit 2: `dmc map: the following arguments are required: map`, `dmc map: argument --measure: expected 2 arguments`, `dmc map: unrecognized arguments: --bogus`.

A map file inside a closed campaign (spec 010) is not drawn: `dmc map: NAME is closed: start a sequel to continue its story`, exit 1. `--measure`, which writes nothing, still works.

## redraw

```
dmc redraw < hook-input.json
```

Added in release 0.1.3. The play settings' `Stop` hook runs this when DMC has finished a reply. Claude Code passes a JSON object on stdin; `dmc` reads `stop_hook_active` and `last_assistant_message` from it (see [Claude Code's hooks reference](https://code.claude.com/docs/en/hooks), "Stop"). Run by hand at a terminal it does not wait for input, and acts as if `stop_hook_active` were false. It then:

1. finds the active campaign (`adventures/.active-campaign`) and its `maps/` folder, in the DMC folder;
2. does nothing, silently, if there is no active campaign, if it is closed (spec 010: nothing is drawn into a closed campaign, whatever changed), or no `live-data.js` yet and no `live.json` (DMC has not shown a map). With no page yet but a `live.json`, it draws that;
3. picks what to draw. A fight always uses `maps/live.json`, so if that is newer than `live-data.js` it is drawn, whatever the page showed before. Otherwise, if the record `maps/live-source.txt` (written by `dmc map`) names another file, such as a place DMC drew by hand for the player, that file is drawn again if it, or the base place the record gives, is newer than `live-data.js`. With no record (a page drawn by an older `dmc`) only `live.json` is checked, and a change to its base place alone is not noticed;
4. draws it exactly as `dmc map` does, which also rewrites the record, and refreshes `live.png` too if one already sits beside `live.html`. When it draws `live.json` and the page did not show it (no page yet, or the record names another file, as after a place map), it also opens `live.html` in the browser, as `dmc map --open` does (from release 0.1.4). It opens the page on that switch only, not on every redraw, so a page already showing the scene gets no second tab. It prints nothing even when it draws. If nothing is newer it does nothing, silently.

5. replaces `live.html` when an older or newer `dmc` wrote it (plan 405), and builds the page's party cards, the combat sheet under them and the Sheets tab (plans 394, 396 and 405), `stop_hook_active` or not, when the page exists and `maps/live-party.js` is missing, for another version of the page, or older than `game-state.md`, a file in `character-sheets/` or one in `records/`. The file is one `dmcParty({...})` call, with an entry per `### ` block under Party status that has HP ("With the party, not in it" and the Combat tracker are never read). A card holds the HP (a bar when it reads `N / M`, temporary HP as a blue segment), AC, spell slots and class resources, hit dice, conditions, concentration, exhaustion, death saves and inspiration. The sheet is the record's `combat` laid out by `Maps/CombatSheet`, the same way for everyone: tiles of HP, AC, initiative, speed and the first two `stats`; the six abilities with their saves, those better than the modifier marked; resistances, senses and notes in a line; the attacks; the spells a level a row, cantrips first; then the abilities by when they are used, those that spend one resource together; and the items. The counts are `game-state.md`'s own: a resource is cut at `;` and `,`, `N / M` with M at most 12 shows as squares, `ready`, `not used` or `not spent` is one full square and `spent`, `used` or `not ready` one hollow one, and a resource nothing on the sheet names shows under "Other resources". Gold, story and everything else that is not combat is not in the file. A member whose `combat` is missing or does not read still shows their HP, state and counts, with "The rest is being written." The file is rewritten only when its content changes; otherwise only its date is, so the next reply does not build it again.
6. from standard 23, when `stop_hook_active` is false, says which members' combat sheets the page cannot draw, in one line on stderr with exit 2, so DMC writes them without the player asking (plan 405):

```
dmc redraw: the map page cannot show the combat sheet of Bram: records/bram.json has no combat. Write each record's combat now, from the sheet's own lines, as the records-format.md of dmc-character-sheet-update says; then end your turn without a word.
```

"Newer" is a strictly later modification time. A file edited in the same clock tick as the last drawing is missed until its next edit. With nothing changed the cost is the reads of two tiny files (`.active-campaign` and the record) and a few `stat` calls; no map file is parsed.

If `dmc map` would refuse the file, nothing is drawn and `dmc redraw` prints one line to stderr and exits 2, which for a Stop hook makes Claude Code give the line to DMC as feedback so that it corrects the file:

```
dmc redraw: live.json was not drawn, so the player's map is out of date: token @ (Thorin) is on A1, which is a wall. Fix it now; if it is still refused it will be reported again when your next reply ends.
```

Then, drawn or not, it checks the fight map against the Combat tracker (plan 383, issue #381): while `game-state.md`'s tracker shows a fight (a `**Round**` line outside comments) and `maps/live.json` reads, a disagreement is one line on stderr and exit 2 the same way, after any drawing:

```
dmc redraw: the map and the Combat tracker disagree: the map has no turn order ("initiative") while the tracker's 7 combatants on it have one. Fix whichever is wrong now; if that moves someone you narrated, say so in a line.
```

It names at most three things, joined by "; ". It checks only the tracker rows that name exactly one token, by its id, its name, its name and id (`Spear-carrier a`) or the start of its name before a space (`Shale` for `Shale 69/103`), ignoring case and bold marks, and that no other row names; a group row (`Spearmen ×3`, `3 cultists`, `Wolf (x2)`) and a row that says hidden, unseen, invisible, out of sight, concealed, obscured or last seen are left alone, and only the tracker's first table is read. The things: no `initiative` while two or more of those rows are on the map; their order on the map other than the tracker's (its Init numbers, highest first, when every one of those rows has one, otherwise the table's order; the same order started at another creature agrees); one of them on the map, not `down`, left out of `initiative`; a `current` other than the creature the Current turn line names, when that creature's own row is one of them; a Combatant cell with a `(Large)`, `(Huge)` or `(Gargantuan)` bracket on a token smaller than 2, 3 or 4 (not on a coarse map, where every creature fills one cell); and a Position cell none of whose cells outside brackets (`K11` in `K11 (behind Hala, J11)`, `D6` and `E7` in `D6 → E7`) is in the token's footprint, its hexes on a hex map. It runs here, when the reply is finished, because only then are both files done: in Highharvestide's logs DMC edited the map before the tracker in 111 of 233 turns that edited both, and edited the map again later in the turn after 110 of 218 map edits that followed the tracker's. On every one of that campaign's 289 recorded end-of-reply states with a fight running, it names only the one fight whose map had no `initiative`.

Then, after any drawing, it checks the reply itself (plan 384, issue #382): `last_assistant_message`, the reply's text as the hook gives it, against the active, open campaign's own records and `records/minor-npcs.json`. It reports only what the files show to be wrong, at most three findings, on one line, and exits 2:

```
dmc redraw: check your last reply: "Nytha Tam" in Kibil Rornson's line: Kibil Rornson's "Nytha" is Shalefire Stoutheart, not Tam Birch; "he" for Watchman Hess, who is she/her: "…there with me learning the place for tomorrow, and he says he saw something go *into* the breath-hole.". If a line is wrong, give the player the corrected line now; if it is right, end your turn without a word.
```

- **A name in a quote.** The speaker is the person a speech verb names just after the quote ("…," Kibil says), else the one whose name starts the last sentence of the narration before it, else, when that narration names no one and has no he or she of another set, the speaker of the quote before it. A name in the possessive ("Kibil's sister") is no one's line, and the last two give way when the narration just after the quote starts with someone else's name or a he or she of another set ("…?" she asks). The PC's lines and a quote with no plain speaker are not checked. A word is reported when a `never` row says the speaker never uses it for that person, written as the row writes it and not after an article or a possessive ("the captain of the barge"), and the speaker has no usage row of it; or when it stands just before a name, is not a title or kin word such as Auntie or Captain, and the speaker's own usage rows give it for someone else and not for that person.
- **A pronoun.** In a sentence that names exactly one person with pronouns (a name spoken to, in a quote, does not count), the first `he` or `she` after the name, as a subject, of the other set. It is not reported when a pronoun of that set comes before the name or one of the person's own set is in the sentence; when what comes before it names a person of that set or one whose pronouns the files do not give (in narration, the paragraph so far and the one before it; in a quote, the quote's earlier sentences in the same paragraph, the quotes of the paragraph before, and the narration that leads into the quote, less its speaker); or when the sentence, or the one just before it, holds a capitalised word that names no one the check knows, or a word such as man, woman, father, lord, guard or dog that the pronoun may stand for. `him`, `his` and `her` are not checked: in the replay they gave about 250 false reports.

A person is named by their full name, a `name` row, or the first or last word of either (three letters or more, capitalised, not a common word), but not a word followed at once by a subject pronoun ("Will she hold?" names no Will Tanner). Pronouns are read by their first word: `her/hers` is she/her. A word two people share goes to the one the game state's Present line names by a word of their own, else to no one. A reply with no `last_assistant_message`, no active open campaign or no `records/` is not checked, and a failure of the check prints nothing. The words came from a replay of 1,263 of DMC's replies and session logs (Highharvestide's play logs, Rorn's Landing, the Silver Egg and the feedback traces): 4 reports, all real slips, and none false, before and after the code review's fixes.

When the input has `"stop_hook_active": true` (Claude Code is already continuing because a Stop hook asked it to), the file is still drawn if it is now fine, but neither a refusal, a disagreement nor the reply's check is reported a second time: it exits 0 with nothing printed, so a file DMC cannot fix, or a line it rightly keeps, cannot make it loop. Nothing is lost by that silence: a file that is still refused stays newer than the picture, and a disagreement is checked at every reply, so the Stop hook of the next reply, a new turn, finds it again and exits 2 again. The message says this. A refused map (or a disagreement, which is checked only when the map was not refused) and a slip in the same reply are two lines. On any other failure `dmc redraw` prints nothing and exits 0, like `context-check`.

The hook command in `kit/settings.json` (a DMC folder's `.claude/settings.json`) is `out=$(dmc redraw 2>&1); s=$?; if [ "$s" = 2 ]; then printf '%s\n' "$out" >&2; exit 2; fi; exit 0`. Only exit 2 gets through, so a `dmc` that does not know `redraw` (0.1.2 prints `dmc: unknown command "redraw"` and exits 1), a missing `dmc` (exit 127) and a file that is not a program (exit 126) all end in a silent exit 0. A command-line option such as `dmc map --pending` would not have been safe: 0.1.2 treats it as a usage mistake, exit code 2, which would have blocked every reply.

## pdf

```
dmc pdf info   <pdf> [--pages 1-20,35]
dmc pdf text   <pdf> [--pages 1-20,35] [--out DIR]
dmc pdf render <pdf> [--pages 1-20,35] [--dpi 110] [--out DIR]
dmc pdf all    <pdf> [--pages 1-20,35] [--dpi 110] [--out DIR]
```

Writes the text and a picture of each page to disk, so DMC can read a book of any size with its Read tool.

| Subcommand | Does |
|---|---|
| `info` | Lists every page with its number of characters, number of images and size, then the pages with little or no text (under 200 characters: scans, maps, full-page art). Writes nothing. |
| `text` | Writes the text of each page. |
| `render` | Writes a JPEG picture of each page (quality 85). |
| `all` | Both. |

| Option | Effect |
|---|---|
| `--pages` | PDF page numbers, starting at 1, such as `1-20,35`. Default: every page. |
| `--dpi` | Resolution of the pictures, 1 to 1200. Default 110. |
| `--out` | Output folder. Default: `extracted/` next to the PDF. |

Output layout:

```
DIR/all-text.txt         every page's text, split by "===== PDF PAGE N =====" lines (only when every page is done)
DIR/text/page-NNN.txt    one file per page
DIR/pages/page-NNN.jpg   one picture per page
```

```
$ dmc pdf info sample.pdf
pages: 4
p1: 17 chars, 0 images, 8.5 x 11.0 in
p2: 490 chars, 0 images, 8.5 x 11.0 in
p3: 17 chars, 0 images, 8.5 x 11.0 in
p4: 17 chars, 0 images, 8.5 x 11.0 in
little or no text (scan, map or art; look at the page image): 1, 3, 4

$ dmc pdf text sample.pdf
text: 4 pages -> <folder>/extracted/text and <folder>/extracted/all-text.txt

$ dmc pdf all sample.pdf --pages 1
text: 1 pages -> <folder>/extracted/text
render: 1 pages at 110 dpi -> <folder>/extracted/pages
```

A PDF with only an owner password (print or copy restrictions) is read. A page that cannot be read gets a placeholder line and the others carry on.

**All or nothing.** `text`, `render` and `all` either finish or leave the output folder as it was. The run first makes the output folder, which fails at once if the path is a file or cannot be written to, and writes into a temporary folder inside it, `<out>/.dmc-partial-<random>`. Only when every page is done does it move the files into place, replacing files of the same name and leaving the others, and print its report lines. A page whose picture would be more than 65,500 pixels on a side at the `--dpi` asked for (the most a JPEG can hold) is refused before anything is drawn or made. If a run fails after that (a full disk, a page that will not encode, or something found at the end: a file where a folder must go, or a folder where a file must go, such as `out/text` being a file), it deletes the temporary folder and any folder it made, and prints only the error: no new files, and nothing already in the output folder replaced or deleted. The move into place is a series of renames, not one step, so a failure part way through it (a full disk, a read-only file in the way) can leave some files moved; the obstacles that can be seen coming are checked before the first rename. A `.dmc-partial-<random>` folder stays in the output folder, safe to delete, only if the process is killed (Ctrl+C, a power cut) or another program holds a file in it open so that it cannot be deleted; when cleaning up fails, one line on stderr (`dmc pdf: could not delete <folder>; it is safe to delete.`, before the error if the run failed, or `dmc pdf: done, but could not delete <folder>; ...` after the report if it succeeded) says where. The cost of all this is disk space: a run keeps its new files in the temporary folder while old ones are still in place, so a re-run needs room for both sets for a moment. `info` writes nothing. Errors, each one line:

| Message | Exit |
|---|---|
| `dmc pdf: This PDF is password-protected. Ask the player for an unlocked copy.` | 1 |
| `dmc pdf: This PDF is encrypted, and reading it needs OpenSSL (libssl), which is not installed.` (Linux only) | 1 |
| `dmc pdf: No such file: <path>` | 1 |
| `dmc pdf: Page range '9-12' is outside 1-4.` | 1 |
| `dmc pdf: --dpi must be a whole number from 1 to 1200.` | 1 |
| `dmc pdf: Page 2 could not be saved as a JPEG at 1200 dpi; try a lower --dpi.` (the page's picture would be over 65,500 pixels on a side, or would not encode; the output folder is untouched) | 1 |
| `dmc pdf: <out>/text is a file, so page-001.txt cannot be written into it. Move it away, then run this again. Nothing was written.` (or `... is a folder, so the file of that name cannot be written there ...`) | 1 |
| `dmc pdf: argument command: invalid choice: 'bogus' (choose from info, text, render, all)` | 2 |
| `dmc pdf: the following arguments are required: pdf` | 2 |
| `dmc pdf: NAME is closed: start a sequel to continue its story` (`text`, `render` or `all` with an output folder inside a closed campaign, spec 010; nothing is read or written) | 1 |

## digest

```
dmc digest list [--campaign NAME] [--after YYYY-MM-DD] [--folder DIR] [--logs DIR]
dmc digest show [SESSION ...] [--campaign NAME] [--after YYYY-MM-DD] [--folder DIR] [--logs DIR] [--out DIR]
```

Condenses Claude Code's session logs, which are far too big to read, for the `review-transcript` skill. Claude Code keeps them under `~/.claude/projects/<project>/` (or `$CLAUDE_CONFIG_DIR/projects/<project>/`), where `<project>` is the toolkit's path with every character outside `A-Z`, `a-z` and `0-9` replaced by `-`.

| Argument | Meaning |
|---|---|
| `SESSION` | The start of a session id, as `list` shows it. With none, `show` takes every session that touched the campaign (or every session). |
| `--campaign` | Only sessions that touched `adventures/<NAME>/`. |
| `--after` | Only sessions that ended on or after this date (UTC). |
| `--folder` | The DMC folder whose Claude Code logs are read and whose `adventures/` holds the default output folder. Default: the folder `dmc folder` prints. An error (`dmc digest: <folder> is not a folder`) when it does not exist. |
| `--logs` | Folder of session `.jsonl` files. Default: the Claude Code logs of the DMC folder. |
| `--out` | Output folder of `show`. Default `adventures/.transcript-review` in the DMC folder, one folder whatever the campaign, not in git. Each run rewrites `stats.md` and the files of the sessions it digests; files left by earlier runs for other sessions are not deleted. |

`list` prints a table, one session per row: id, start and end (UTC), size in KB, number of player messages, peak context, campaign and the first message.

```
$ dmc digest list --logs <empty folder>
id        start (UTC)       end (UTC)             KB  msgs peak ctx  campaign             first message
```

`show` writes these files, prints the statistics, and ends with the line `Wrote stats.md and, for each session, <id>-turns.txt and <id>-transcript.md to <folder>`:

| File | Holds |
|---|---|
| `DIR/stats.md` | The numbers for each session: context, tokens, tool calls, reads and writes, errors, compactions, and a **Play turns** line for a slip count's denominator (issue #251): the typed player messages (no slash command, shell command, task notice or interruption) that are not a resume or a full save, the context before the first of them, the effort each API call records, and the session kind the log names, each "not recorded" when the log has none. |
| `DIR/<id>-turns.txt` | One line per player message: time, context size, the message, then the size and tool calls of the reply. Lines marked `!` may show friction. |
| `DIR/<id>-transcript.md` | The whole session in order, with tool calls and results cut to a line each. |

Times are UTC; "ctx" is the number of tokens sent to the model on that call. Errors include `dmc digest: No session logs found at <folder>. Pass --logs DIR.` `dmc digest: No matching sessions with player messages.` and, for `show --out` into a closed campaign (spec 010), `dmc digest: NAME is closed: start a sequel to continue its story`, checked before any log is read (exit 1), and `dmc digest: argument command: invalid choice: 'digest' (choose from list, show)` (exit 2). A log `dmc` cannot read is reported with its file name, exit 1: `dmc digest: <file>.jsonl: not valid UTF-8`, or `dmc digest: <file>.jsonl line N: <what is wrong>` for the first record of the wrong shape. That includes an assistant record with a token count (`input_tokens`, `cache_read_input_tokens`, `cache_creation_input_tokens` or `output_tokens`) of `NaN` or `Infinity` (`a token count that is not a finite number`), an `output_tokens` that is not a number (`"output_tokens" is not a number`), or input and cache counts whose sum overflows. Every log the request loads is read before anything is printed or written, so one bad log stops `list` and `show` alike, with no heading, rows or files from the sessions before it. The session ids rule logs out by file name before they are read, but `--campaign` and `--after` are applied only after a log has been read, so a bad log is refused even if those would have left it out. (Before 0.1.3 a non-finite count ended in `(LogShapeException)`, after `show` had written the earlier sessions' files.) The subcommand `show` was called `digest` in 0.1.0.

## campaign

Added in release 0.1.4.

```
dmc campaign export NAME [--out PATH] [--force]
dmc campaign import FILE [--as NAME]
dmc campaign show FILE
dmc campaign standard [NAME] [--init]
dmc campaign backups NAME
dmc campaign backup NAME [--prune oldest|old] [--play-logs]
dmc campaign verify NAME [--backup FILE] [--accounting FILE] [--list] [--all]
dmc campaign compare NAME [--with FILE] [--all]
dmc campaign restore NAME [--from FILE] [--yes]
dmc campaign close NAME [--yes]
dmc campaign links [NAME]
dmc campaign check [NAME]
dmc campaign sequel NAME --start [--backup FILE] [--carry NAMES] [--history all|N]
dmc campaign sequel NAME --list [--all]
dmc campaign sequel NAME --check
dmc campaign sequel NAME --sample [--round N]
dmc campaign sequel NAME --place FILE
dmc campaign sequel NAME --gaps [--all | --text]
dmc campaign sequel NAME --history all|N
```

Moves a whole campaign in and out of one file: a backup, a copy under another name, or a move to another computer. `export`, `import` and `show` work on one campaign and never delete or overwrite anything that was already there, except a file named by `--out` with `--force`. `standard`, `backups`, `backup`, `verify` and `restore` are the exact steps of bringing a campaign's files up to the kit's standard; see [Migrations](#migrations) below. `compare` checks a campaign against any export of it and writes nothing; see [Comparing a campaign with an export](#comparing-a-campaign-with-an-export). `close` closes a finished campaign for good; see [Closing a campaign](#closing-a-campaign). `links` lists the campaigns linked to one; see [Linked campaigns](#linked-campaigns). `check` measures whether the story has stalled; see [Checking a campaign's story](#checking-a-campaigns-story). `sequel` is the exact parts of a sequel's import of the closed campaign it continues; see [A sequel's import](#a-sequels-import).

| Argument | Meaning |
|---|---|
| `NAME` | `export`: a folder under `adventures/`. |
| `FILE` | `import`, `show`: an export file. Its name does not matter: the campaign name is read from the manifest inside it, so a renamed export imports the same. |
| `--out` | `export`: an existing folder (the default file name is used inside it) or a file path ending in `.zip`. Default: `exports/` in the DMC folder, made when needed. Never inside `adventures/`. |
| `--force` | `export`: replace an existing file named by `--out`. It has no effect on the default name, which is never replaced (the next free `-2`, `-3`, ... is used). |
| `--as` | `import`: the folder name to import under; lowercase letters, digits and hyphens, starting with a letter or digit. Default: the campaign name inside the file. |

**export** writes one ZIP: `manifest.json` first, then the campaign under `campaign/`, and the general `adventures/player-options.md` as `player-options.md` when there is one. Every file is stored byte for byte (no line-ending or encoding change), empty folders are kept, and the manifest lists each file's size and SHA-256 with the module the campaign runs (read from the `**Module folder**:` line of `module-progress.md`). The default file name is `<NAME>-<YYYYMMDDHHmm>.zip` in local time to the minute, for example `the-silver-egg-202610220605.zip`; a second export in the same minute is `...-2.zip`. The file is written under a `.partial-` name and renamed when complete, so a file with its final name is always whole. Nothing under `adventures/` changes. The campaign's backups are not in it (they are in `exports/backups/NAME/`, and a `backups/` folder of before spec 062 is left out too), so an export is the same size however many backups the campaign keeps; nor are its play logs, which only a backup holds. The export holds the whole campaign, spoilers included (`story/dm-notes.md`). A published module is not exported: `modules/` is copyrighted and stays on its machine.

**import** checks the whole file before it writes anything: it is a ZIP with a manifest that has every field, its format is not newer than this `dmc`'s, every path is safe on every operating system (relative, `/` separators, no `..`, no `<>:"|?*`, no trailing dot or space, no `CON`, `NUL` and the other reserved names, no two paths that differ only by case), and the entries match the manifest exactly. Files under a top-level `backups/` are left out: an export never holds one, but an export made by an older `dmc` holds whatever `backups/` folder the campaign had, and the import says `left out backups/ (<n> files): an export made by an older dmc held it, and backups stay with their campaign` after its `imported` line (which counts the files written). It then extracts into `adventures/.dmc-import-<random>/`, checking each file's size and SHA-256 as it is written, and commits with renames on one volume: the general player options first, only when `adventures/player-options.md` does not exist, then the campaign folder. A campaign therefore appears whole or not at all. Every extracted file gets the export's time as its modification time, and a manifest that declares more than 100,000 files or 1 GB in all is refused. A backup's play logs (spec 062, format 2) are checked as well: each path safe and under `projects/` or `file-history/`, at most 100,000 of them and 16 GB in all, apart from the campaign's 1 GB; import never writes them. An older `dmc` refuses a format 2 file as made by a newer `dmc`. It never changes an existing campaign or an existing `adventures/player-options.md`, never replaces a folder of the same name, and never writes `adventures/.active-campaign`: to play the copy, start a session and ask DMC to resume it.

**show** prints what a file holds, from its manifest alone, and writes nothing.

```
$ dmc campaign export the-silver-egg
exported the-silver-egg: 78 files and the general player options to <root>/exports/the-silver-egg-202610220712.zip
$ dmc campaign show exports/the-silver-egg-202610220712.zip
the-silver-egg: exported 2026-10-22 14:12 UTC by dmc 0.0.0-dev, format 1
78 files, 1.3 MB, plus the general player options
module: peril-in-pinebrook (in modules/)
$ dmc campaign import exports/the-silver-egg-202610220712.zip --as silver-egg-copy
imported silver-egg-copy: 78 files to <root>/adventures/silver-egg-copy
general player options: kept your existing adventures/player-options.md
to play it, start a session and ask DMC to resume silver-egg-copy
```

`export` prints one line (`and the general player options` is left out when there is no general file). `import` prints up to four lines: the result; one for the general player options (`written to adventures/player-options.md` or `kept your existing adventures/player-options.md`, absent when the export holds none); one when the module is not in `modules/` (`module <folder> is not in modules/: ingest it from your own copy before play`, or `this is a module campaign, but its module-progress.md names no module folder`); how to play it; and, when the campaign is not on the kit's standard, `<name> is behind (standard C, kit K): ask DMC to bring it up to date` or `<name> is ahead (standard C, kit K): update dmc`, or, for a closed campaign's export, `<name> is closed: start a sequel to continue its story`. The imported files are unchanged either way. `show` prints two or three: name, time (UTC), `dmc` version and format; file count, size and whether the general player options are included; and, for a module campaign, `module: <folder> (in modules/)`, `(not in modules/)` or `module: unknown (module-progress.md names no module folder)`; and, for an export that holds a closed mark, `closed: <time>` (or `closed: (mark unreadable)`). The size is in bytes below 1 KB, KB (1024 bytes) below 1 MB, else MB, with one decimal and a point.

| Message (after `dmc campaign: `) | Exit |
|---|---|
| `give export, import, show, standard, backups, backup, verify, compare, restore, close, links or sequel (try dmc campaign --help)` (no verb, or an unknown one) | 2 |
| `the following arguments are required: name` (or `file`), `unrecognized arguments: ...`, `argument --out: expected one argument` | 2 |
| `--as must be lowercase letters, digits and hyphens, starting with a letter or digit` | 2 |
| `no campaign "<name>" in adventures/ (there are: a, b)` (`(there are none)` when empty; folders starting with `.` are not campaigns) | 1 |
| `will not write an export inside adventures/: choose another --out` | 1 |
| `<path> is not an existing folder or a file name ending in .zip: choose another --out` (and `--out is empty: ...`) | 1 |
| `<path> exists: add --force to replace it, or choose another --out` | 1 |
| `<relative path> is a link: exports hold only the campaign's own files` (a symbolic link or a junction) | 1 |
| `<relative path> cannot be exported: <reason>` (a path an import would refuse) | 1 |
| `could not export: <reason>` (nothing is left under the final name) | 1 |
| `cannot read <path>: <reason>` (`no such file`, or the system's reason) | 1 |
| `<path> is not a dmc campaign export` (not a ZIP, no valid manifest, a field missing or of the wrong type) | 1 |
| `<path> was made by a newer dmc (format <n>): update dmc and try again` | 1 |
| `adventures/<name> already exists: import under another name with --as NAME` | 1 |
| `<path> holds an entry that cannot be imported: <entry> (<reason>)` (an unsafe or unportable path, a campaign name that is not one plain folder name, a duplicate when case is ignored) | 1 |
| `<path> is damaged: <entry> is not in the manifest`, `... is missing`, `... appears twice`, `... is larger than the size in the manifest`, `... is smaller than ...`, `... does not match its checksum in the manifest` | 1 |
| `could not import: <reason>` (a write failed; the staging folder is deleted and nothing is left under the target name) | 1 |

If cleaning up after a failure fails, one more line on stderr names the leftover staging folder (`dmc campaign: could not delete <folder>; it is safe to delete.`), as `dmc pdf` does; a successful import whose staging folder cannot be deleted says `dmc campaign: done, but could not delete <folder>; it is safe to delete.`

### Migrations

Added in release 0.3.1 (spec 005, issue #172). A **standard** is a whole number. The kit's standard is the highest
migration in `migrations/` of the DMC folder (`NNN-<slug>.md`, installed from `kit/migrations/`; 1 when there is none).
A campaign's is the number in `adventures/<NAME>/.standard`, or 1 when there is no such file. A migration takes a
campaign from `NNN-1` to `NNN`; DMC follows it (the `dmc-migrate-campaign` skill), and these verbs do the parts that
must be exact. The format of a migration file is `specs/005-campaign-migrations/contracts/migration-file.md`.

**Campaign files** are every file under `adventures/<NAME>/` except `.standard` (and a top-level `backups/` folder of
before spec 062): `verify` and `restore` compare only these.

**Where backups are.** Since spec 062 (issue #353) a campaign's backups and their companion files are in
`exports/backups/NAME/` of the DMC folder, outside `adventures/`, so a campaign kept in git holds none. Every
`dmc campaign` command, and `dmc calendar` and `dmc records`, first moves each campaign's `adventures/NAME/backups/`
there, open or closed, file by file and never over a file already there, prints `moved NAME's backups to
exports/backups/NAME/` on standard error (so each verb's own output is unchanged), names any file left behind, and removes the old
folder once empty; a file that cannot be moved stops the command.

**standard** prints one line and changes nothing, except with `--init`. Without `NAME`, the active campaign.

| Output | Meaning |
|---|---|
| `closed: <time>` | the campaign is closed (it holds `.closed`; `closed: (mark unreadable)` when the mark cannot be read): checked first, before anything else is read (spec 010) |
| `current` | the campaign's standard equals the kit's |
| `behind: standard C, kit K: 002-slug.md, 003-slug.md` | the pending migrations, oldest first |
| `ahead: standard C, kit K: update dmc` | the campaign was written by a newer `dmc` |
| `unfinished: <backup file>` | a backup has a `.migrating` mark: a migration was started and not verified or restored (takes precedence) |
| `initialised NAME at standard K` | `--init` on a campaign with no `.standard` (`dmc-new-campaign` runs it) |

**backups** lists the counted backups, oldest first (by the UTC time in each one's manifest, so a clock going back
an hour does not misorder them; by the local time in the name when the manifest cannot be read), after a line
`N backups`. Counted means named
`<NAME>_backup_<yyyyMMddHHmmss>.zip` or `...-<n>.zip`; any other file in the backups folder is never counted or removed. When the
removal question is due, a last line holds it with the flag a yes allows: at exactly three,
`ask: may the oldest backup, <file>, be removed? yes: --prune oldest`; above three,
`ask: may the <n-2> oldest backups be removed, keeping the latest two? yes: --prune old`; below three, or while a
migration is unfinished, none. DMC relays the question and holds none of these numbers.

**backup** refuses while a migration is unfinished (`NAME has an unfinished migration from <file>: finish it or restore
it`). Otherwise it writes an export of the campaign to `exports/backups/NAME/NAME_backup_<yyyyMMddHHmmss>.zip` (local
time; `-2`, `-3` on a clash; never replacing a file), with `--play-logs` the campaign's play logs under `play-logs/` too
([campaign-files.md](campaign-files.md#play-logs-in-a-backup)), checks it whole (manifest, sizes and the SHA-256 of every
file, play logs included),
writes `<file>.migrating` beside it when a migration is pending (a backup of a current campaign gets no mark, since
`verify` would have nothing to clear it with), and only then, with `--prune`, removes the oldest counted backup (`oldest`) or every
counted one before it but the latest two (`old`), each with its companions `<file>.accounting.tsv`, `<file>.verified.tsv`
and `<file>.migrating`. It prints `backed up NAME: <n> files to exports/backups/NAME/<file>` (`<n> files and <p> play logs` with `--play-logs`, a
play log being one session), with `; removed <k> older` after a
prune and `; could not remove <files>` if a removal failed (the backup still stands). A failure before the mark removes
the new file and removes nothing.

**verify** compares the campaign with a backup: `--backup` (a file in the backups folder or a path; default the marked backup,
else the latest) and its accounting file (`--accounting`; default `exports/backups/NAME/<file>.accounting.tsv`; a missing file is
empty). The pending migrations are those above the backup's `.standard`, up to the kit's. It passes only when:

1. the backup is whole and is a backup of NAME;
2. every **content unit** of the backup's campaign files is matched in the campaign or accounted for. A unit is a
   non-blank line of a `.md` or `.txt` file, trimmed, with runs of whitespace collapsed, a leading `- `, `* `, `+ `,
   `N. ` or `> ` and a heading's `#`s removed; table separator rows, horizontal rules and HTML comments are skipped. Any
   other file is one unit, `file <path>`. A unit is matched when the same text is a unit of the campaign, or, for one of
   20 characters or more, is contained in a longer one. Its id is the first 12 hex digits of the SHA-256 of its text;
3. each unmatched unit has a line `<id>\treworded\t<anchor>` (an anchor of at least 8 characters that occurs in the
   campaign) or `<id>\tdropped:<class>\t<reason>` (a class one of the pending migrations declares in `drops`);
4. the accounting file has no `skipped\t<file>\t<reason>` line (a file DMC left unmigrated);
5. every check the pending migrations name passes.

On a pass it writes `.standard` (the kit's standard) and `<file>.verified.tsv` (the path and SHA-256 of each campaign
file), removes every `.migrating` mark of the campaign (so `--backup` naming another backup leaves none), and prints `verified NAME: <u> units, <m> matched, <a> accounted, <n> dropped;
standard K` (`<a>` reworded, `<n>` dropped; `u = m + a + n`). On a failure it prints, then exits 1 with
`verification failed: <what>; <file> is untouched`:

```
unaccounted: <id> <file> <first 60 characters> [(anchor not found: ...) | (drop class X is not declared by the pending migrations)]
<n> more
skipped: <file> <reason>
check <name>: <what is wrong>
```

The first 40 unaccounted lines are printed, then `<n> more`; `--all` prints them all. `--list` prints the same lines
(`skipped: <file>` without the reason) and `<k> to account in exports/backups/NAME/<file>.accounting.tsv`, writes nothing and exits 0:
this is how DMC gets the ids. A run that cannot verify is one line, exit 1: the campaign is ahead of the kit
(`NAME is ahead (standard C, kit K): update dmc`), `NAME has no backup: dmc campaign backup NAME takes one`,
`no backup <FILE>: ...`, a damaged backup, `<file> is a backup of <other>, not NAME`,
`no migration is pending: <file> is at standard B and the kit at K`, a bad accounting line
(`<file> line <n>: <what is wrong>`), or `cannot verify: two different units share the id <id> (...)`.

The checks (`MigrationChecks`): `sheets-end-with-history` (on each `character-sheets/pc-*.md` and `npc-*.md`, not the
`-history.md` files, a `## History`, `## Notes` or `## History with the PC` section is last, with only history-like
sections after it); `npc-sheets-have-names-line` (each `npc-*.md` has a "Names they use" line);
`no-dead-opposition-rows` (`story/dm-notes.md` has an Opposition table and no row whose second cell starts `0 /` or
`0/`); `fights-have-timeline` (each row that was finished in the backup is a row of `story/dm-notes-archive.md`, and a
line under `## Timeline` in `story/canon.md` has a session reference such as `s3.2` and the row's Who text, ignoring
case); `one-last-played-line` (`story/dm-notes.md` has at most one line starting Last played and no Mix tracker
section); `continuity-section` (the campaign's `player-options.md`, when it has one, has no Predecessor line left and
a `## Continuity` section holding its three lines); `companions-have-play-card` (each companion's sheet, found from
`game-state.md`'s Party status as `dmc size` finds it, has `## Play card` as its first `## ` section; a PC's sheet is
not checked); `people-entries-named` (each list item under `## People` in `story/canon.md` starts with a bold name);
`dm-notes-have-arc-plan` (`story/dm-notes.md` has a section headed exactly `## Arc plan`, with a line or subheading in
it, outside comments, that starts with Character arcs); `arc-plan-guidance-current` (`story/dm-notes.md`'s Arc plan,
when it has one, holds a comment naming the Five Commandments, and it has an `## Antagonists` section whose comment asks
for the next move; text outside comments does not count, and a template comment without those words (one opening "The
current arc of a homebrew campaign" or "For each: what they want") left beside the current one fails it);
`fronts-and-clues-guidance-current` (`story/dm-notes.md`'s `## Antagonists` comment names portents and its `## Secrets`
comment names three clues; both sections must exist, and an older template comment left beside the current one fails it);
`combat-in-place` (migration 023, plan 405: each member under Party status has one record that prints their sheet, its
`combat` reads with no problem, no fact or list it replaces is beside it, each `uses` names a part of their Class
resources or Spell slots left, and each number of a fact or entry the migration changed or removed is still in the record
or the member's block; `verify` itself sees a JSON file as one unit, so this is what keeps a number from being lost);
`dated-plan-guidance-current` (migration 022: `story/dm-notes.md`'s Arc plan comment, when it has that section, asks for
"the in-world date its danger comes", its `## Antagonists` section exists and its comment asks for a `due:` date, and no
comment in `player-options.md` says "Size quests and scenes to it"; an older template comment beside the current one fails it);
`wardrobe-sections-in-place` (each PC's sheet and each companion's, found as `companions-have-play-card` finds it,
has one `## Wardrobe and keepsakes` section, spelled exactly, and no sheet has another `## ` or `### ` heading that
starts with Wardrobe, in any case).

**restore** puts the campaign back as a backup holds it (`--from`: default the marked backup, else the latest). Without
`--yes` it prints the plan and changes nothing:

```
restore NAME from <file>: <r> files replaced, <d> removed, <a> added
warning: NAME has changed since the migration was verified (<c> files): those changes will be lost
confirm with --yes
```

The warning compares the campaign with `<file>.verified.tsv`, so it names play after the migration, not the
migration's own changes; with no such record it compares with the backup and says `has changed since the backup`.
Neither counts a text file whose only change is its line endings (CRLF or LF, as after a git checkout), nor the map
page files `maps/live.html`, `live-data.js`, `live.png`, `live-source.txt` and `live-party.js`, which `dmc redraw` draws again; the
plan line counts every file the restore rewrites. With
`--yes` it checks the backup whole, extracts it into `adventures/.restore-NAME-<id>/`, renames the campaign to
`adventures/.replaced-NAME-<id>`, renames the staging into place, deletes the old campaign and removes every
`.migrating` mark; the backups, outside the campaign, are not touched. Then it puts back the play logs the backup holds
that Claude Code's folder lacks: a session log missing or shorter there, any other file missing; it removes none. It
prints `restored NAME from <file>: <n> files`, with `; put back <p> play log files` when it wrote any, or `; could not
put back its play logs: <reason>` (the campaign is restored all the same). A failure before the
rename into place puts the campaign back (`could not restore NAME: <reason>; the campaign is as it was`). A run that
finds the campaign renamed aside by an interrupted restore puts it back first and says
`recovered NAME from an interrupted restore`. With `--yes` the backup is read once, checked as it is extracted.
A closed campaign is refused, with or without `--yes` (below), and so is a campaign whose old `backups/` still holds a
file that could not move, which the restore would delete with the old folder (`NAME cannot be restored:
adventures/NAME/backups/ still holds files that could not move to exports/backups/NAME/: move them by hand first`).

**Recovery.** `standard`, `backups`, `backup`, `verify`, `compare` and `restore` each first put back what an interrupted restore
left, and print `recovered NAME from an interrupted restore` before their own output, followed by `; <folder> ...` for
anything kept. A restore's staging and aside folders share an id, so they show how far it got. An aside with no
campaign folder goes back as the campaign. An aside beside a campaign folder, with its staging gone, means the restore
was done: its marks are removed and the aside deleted. An aside, a campaign folder and its staging together mean
something made a new campaign folder meanwhile: nothing is touched, and the command fails with `an interrupted restore
left NAME as adventures/<aside>, and adventures/NAME exists too: keep the one to play, delete the other, and run the
command again`. A staging's `backups/`, which a restore before spec 062 moved there, goes to `exports/backups/NAME/`
(entry by entry when that folder exists, never replacing a file), and the staging is deleted only when it holds none of
them. `close` runs the
same recovery first.

### Comparing a campaign with an export

Added by spec 033 (issue #189). `compare NAME [--with FILE] [--all]` checks every file of the campaign
(`.standard` and `.closed` included) against an export of it, by path and content, and writes nothing, pass or fail
(an interrupted restore is put back first, as for `verify`). It never checks or records a migration: that is `verify`.
The file is `--with` (a file in `exports/backups/NAME/` or a path: a backup, an export in `exports/`, a copy anywhere;
for a closed campaign a bare file name is also looked for where its closing backup is), else, for a closed campaign, its
closing backup (in `exports/backups/NAME/`, else any other campaign's folder under `exports/backups/`, as for an import
made `--as` another name, else `exports/`, where a close before spec 062 put a copy), else the latest backup. The export is checked
whole first, and need not be of the same name: an import made `--as` another name is compared with the file it came
from. A text file whose only change is its line endings matches, and the map page files are neither compared nor
counted, as for a closed campaign's `verify`; the comparison is the same one.

| Output | Exit |
|---|---|
| `NAME matches <file>: <n> files` | 0 |
| up to 40 of `changed: <path>`, `added: <path>` and `missing: <path>` (then `<n> more`; every one with `--all`), and the error `<n> files differ from <file>` | 1 |
| first, when the export is another campaign's: `note: <file> is an export of <campaign>` | |

| Message (after `dmc campaign: `) | Exit |
|---|---|
| `NAME has no backup: name an export with --with FILE` | 1 |
| `no backup <given>: dmc campaign backups NAME lists them` (`--with` names no file) | 1 |
| `adventures/NAME/.closed is unreadable: name the closing backup with --with` | 1 |
| `no backup <file> in exports/backups/ or exports/: name it with --with` (a closed campaign's closing backup is in none of those places) | 1 |
| the export check's line for a damaged or unreadable file, as for `show` | 1 |

### Closing a campaign

Added in release 0.4.0 (spec 010, issue #180). A finished campaign is closed for good: nothing changes it again and nothing reopens
it; a sequel (`dmc-new-campaign`, with a Continues line) continues its story. DMC runs `close` under the
`dmc-close-campaign` skill, after the closing save and only on the player's yes.

**The mark** is `adventures/NAME/.closed`: one line, `<yyyy-MM-ddTHH:mm:ssZ> <closing backup file name>` (UTC), then a
newline. Only `close --yes` writes it, and its presence is the state: a campaign with the file is closed whatever it
holds. It travels with every export and backup. The kit's settings deny DMC's edits to it
(`Edit(/adventures/*/.closed)`), and every shell delete is already denied.

**close** without `--yes` checks everything and prints `would close NAME: <n> files and <p> play logs to
exports/backups/NAME/<file> (<r> play logs to remove)`, writing nothing. With `--yes` it writes the one **closing backup**
`exports/backups/NAME/NAME_closed_<yyyyMMddHHmmss>.zip` (local time, an ordinary export holding the mark and the
campaign's play logs, checked whole, play logs included), then the mark `adventures/NAME/.closed` last, so a close that
fails or is stopped part-way leaves the campaign open. Then it removes the play logs the closing backup holds from
Claude Code's folder, each session's own log last, except a session written in the last 10 minutes, one whose files
changed after they were found (it is looked at again just before), and one that belongs to another open campaign too
([campaign-files.md](campaign-files.md#play-logs-in-a-backup)), and prints `closed NAME: <n> files and <p> play logs to
exports/backups/NAME/<file>; removed <r> play logs`, or `...; could not remove <k> play logs: what is left of them stays in
Claude Code's folder` (the campaign is closed all the same). Before spec 062 a close wrote the closing backup in the campaign's
`backups/` and a byte copy in `exports/`. The three share one moment: the mark's time,
the manifest's `exportedAt` and the name. The name is fixed once and never suffixed. The closing backup's name does not
match the counted backups' pattern, so `backups`, `--prune`, `verify` and `restore` never count, offer, prune or pick it.

| Message (after `dmc campaign: `) | Exit |
|---|---|
| `NAME is already closed: start a sequel to continue its story` | 1 |
| `NAME has an unfinished migration from <file>: finish it or restore it before closing` | 1 |
| `NAME is behind (standard C, kit K): bring it up to date before closing` | 1 |
| `NAME is ahead (standard C, kit K): update dmc` | 1 |
| `NAME cannot be closed: exports/backups/NAME/<file> already exists` (a file already by the closing backup's name, which is left as it is) | 1 |
| `could not close NAME: <step>: <reason>; it is still open` (`<step>` is `backup`, `check backup` or `mark`; what the run wrote is removed, the mark, then the backup) | 1 |
| `could not close NAME: <step>: <reason>; could not remove <files>: delete them by hand` (a removal failed too) | 1 |

**A closed campaign.** Every command that would write under its folder refuses with one line,
`dmc <command>: NAME is closed: start a sequel to continue its story`, and changes nothing: `backup` (with or without
`--prune`), `restore` (plan or `--yes`), `standard --init`, `map` on a file in it, `pdf` with an output folder in it
(`--out`, or the default `extracted/` beside a PDF in it), and `digest show --out` into it. `redraw` with it active
does nothing and prints nothing. `standard` prints `closed: <time>`; `backups` lists the counted backups as usual and
ends with `closed: exports/backups/NAME/<file>` (or `closed: no closing backup in exports/backups/NAME/` when the folder
holds none, as in an import of a closing backup), never an `ask:` line; `dmc update` and `dmc refresh` never count it as behind.
`export`, `show`, `lookup`, `recall`, `size` and `map --measure` work as for any campaign and write nothing in it.

**verify** on a closed campaign does not check a migration. It compares every file of the campaign
(`.closed` and `.standard` included) with the closing backup the mark names, or `--backup FILE`, by path and content,
and writes nothing, pass or fail. A text file whose only change is its line endings matches, and the map page files
(`maps/live.html`, `live-data.js`, `live.png`, `live-source.txt`, `live-party.js`) are neither compared nor counted, so a closed
campaign cloned from git still verifies. It prints `verified NAME: closed, <n> files match <file>`, or up to 40 of
`changed: <path>`, `added: <path>` and `missing: <path>` (then `<n> more`; every one with `--all`) and fails with
`verification failed: <n> files differ from <file>`. `--list` and `--accounting` are refused
(`NAME is closed: --list and --accounting are for migrations`); a mark that cannot be read needs `--backup`
(`adventures/NAME/.closed is unreadable: name the closing backup with --backup`); a mark naming a file not in
`exports/backups/NAME/` (an import under another name) is looked for in every other campaign's folder under
`exports/backups/`, then in `exports/`, where a close before spec 062 wrote its copy; in none,
`no backup <file> in exports/backups/ or exports/: name it with --backup`. The backup is not required to be of the same name, so
an import made `--as` another name checks against the file it came from. To check against any other export, use
[`compare`](#comparing-a-campaign-with-an-export).

**import** of a closing backup works as for any export: the new campaign holds the mark, so it is closed too, and the
last line says so.

### Linked campaigns

Added in release 0.4.0 (spec 011, issue #179, Phase B). A campaign's links are the three lines of the `## Continuity` section of its
`player-options.md` (Continues, Side campaign of, Shares a world with), or, in a file with no such section, its old
`- **Predecessor**:` line read as Continues; [campaign-files.md](campaign-files.md#linked-campaigns) has the shape.
The lines are read outside fenced code blocks and HTML comments, a comment over several lines included (migration
005's check reads them the same way). Values are read as folder names: backticks, a leading `adventures/` and slashes
are removed, `none` names nothing, and names compare ignoring case.

**links** prints the campaign's linked set and writes nothing. It follows links both ways (a campaign is linked to the
campaigns it names and to every campaign whose file names it), breadth first, each campaign once, and prints one line
per campaign, nearest first, then by name; then one per module the set reaches whose folder exists; then the notices:

```
$ dmc campaign links rorns-landing
the-silver-egg continues 1 closed digest
side-quest side 1 open
modules/the-crooked-moon module 1
notice: rorns-landing: Shares a world with old-west is not in adventures/
```

A campaign line is `<name> <link> <steps> <open|closed|missing>[ digest]`. The link is `continues` (every step back
along Continues lines: an earlier campaign of the chain), `sequel` (every step forward), `side` (one Side campaign of
step, either way) or `world` (anything else). `missing` is a named folder that is not in `adventures/`; `digest` says a
campaign nearer the start holds its digest, a `digests/<name>/` folder with a `.md` file in it other than `index.md` and `spine.md`. A module is `modules/<name> module <steps>`, at the
distance of the nearest campaign that names it. A campaign with no links prints `no links` first. NAME defaults to the
active campaign; a closed campaign can be listed.

The notices, at most three and then `(+N more)`: `notice: <campaign>: <line> <name> is not in adventures/` (not when a
campaign of the set holds that campaign's digest), `notice: <campaign>: <line> <value> is not a campaign folder name`,
`notice: <campaign>: <line> names the campaign itself` and `notice: <campaign>: <line> has more than one name; only
<first> is followed` (a second name for Continues or Side campaign of, on the line or on a second line of that name),
where `<line>` is `Continues`, `Side campaign of`, `Shares a world with` or `Predecessor`. A Continues link to an open
campaign is never a notice: `dmc-new-campaign` and migration 005 check it with `dmc campaign standard`. In play the
notices come from `dmc size --check` (below), which the resume already runs; it names only those about the lines of
campaigns that are not closed, since a closed campaign's file can no longer be changed.

A failure is one line and exit 1 (`no active campaign: name one (dmc campaign links NAME)`, `no campaign "NAME" in
adventures/ (there are: …)`); a usage mistake exits 2.

### A sequel's import

Added in release 0.4.0 (spec 011, issue #179, Phase B, PR 2). `sequel` works on a digest of the closed campaign that NAME's Continues
line names, in `adventures/NAME/digests/<closed>/` ([campaign-files.md](campaign-files.md#a-digest) has its shape).
`dmc-new-campaign` § 1c runs it; the judgments (which subject a line goes under, what is merged or dropped) are DMC's.
Only `--start`, `--place` and `--history` write, and only in `adventures/NAME/`; nothing is ever written to the closed campaign. Every
form takes exactly one of `--start`, `--list`, `--check`, `--sample`, `--place FILE`, `--gaps` and `--history all|N`; `--all` goes only with `--list` and `--gaps`, `--text` only
with `--gaps`, `--round N` (1 or more, default 1) only with `--sample`, and `--backup` and `--carry` only with `--start`, which takes `--history` too.

`--gaps`, `--history` and a `--place` whose lines all come from a digest into NAME's own files read and write NAME alone, so they work with no closing backup.
Every other run first checks, and refuses with one line and exit 1, in this order:

| Message | When |
|---|---|
| `NAME is closed: start a sequel to continue its story` | NAME is closed |
| `NAME continues nothing: its Continues line is none` | NAME's Continues line names nothing (or, in a file with no Continuity section, its Predecessor line) |
| `NAME continues OTHER, which is not closed: close it first with dmc-close-campaign` | The campaign it names is open |
| `OTHER's closing backup is missing: exports/backups/OTHER/<file> (it cannot be digested without it)` | The closing backup the mark names is nowhere `verify` looks. `--start` instead ends with `ask: <that message>. Where is <file>? yes: --backup <its path>`, exit 0, and writes nothing; `--start --backup FILE` checks the file (named as the mark names it, a usable export), copies it into `exports/backups/OTHER/`, never over a file, and goes on (spec 062) |
| `OTHER's closing backup fails its check: <reason>` | The backup fails the checks an import makes, or is another campaign's |
| `OTHER has changed since it closed: run dmc campaign verify OTHER` | A file of OTHER differs from its closing backup (`verify`'s check; line endings and the map page aside) |

**`--start`** creates `digests/<OTHER>/` with `index.md` and `spine.md`, copies each `digests/<X>/` the closing backup
holds into NAME's `digests/<X>/` byte for byte, and prints the parts to give DMC's subagents. Part 1 is always
`player-options.md` and `story/dm-notes.md`, whole: the files only the brief needs. The other parts hold the
accounted files and then the session logs, filled to about 100 KB each; a file is split only at its `## ` headings
(printed `path a-b` with its line range) and a session log never. A file OTHER does not have is left out. Run again,
it rewrites the index (keeping its Carried line), the spine and the copies, and never touches DMC's own files; it
refuses when the index names another campaign (`digests/<OTHER>/ holds a digest of X: it cannot be started over for OTHER`).
When the closing backup holds `records/minor-npcs.json`, `--start` copies it into NAME's `records/`, so the prompt hook can
print a returning minor NPC from the first session (spec 055). Each row keeps its `met` and `source`, a scene of OTHER's
gaining OTHER's name (`s4.2` becomes `OTHER s4.2`) so NAME's record check finds it through the Continues link. It prints
`copied OTHER's records/minor-npcs.json to NAME` after the parts. It replaces a NAME table with no rows (the template
`dmc-new-campaign` copies first); a table with rows, or one that does not read, is kept
(`records/minor-npcs.json exists in NAME: left as it is`). In the same way it copies the closing backup's
`story/promises.json` into NAME's `story/`, each `source` that is a scene of OTHER's gaining OTHER's name, and prints
`copied OTHER's story/promises.json to NAME` (plan 393). A NAME ledger with entries keeps them and gains each of
OTHER's whose text it lacks (`added N of OTHER's promises to story/promises.json in NAME`, or
`story/promises.json in NAME holds OTHER's promises: left as it is` when none is missing); one that does not read is
kept (`story/promises.json exists in NAME and does not read: left as it is`). OTHER's ledger that does not read is not
copied (`OTHER's story/promises.json does not read, not copied: <why>`). Last, it copies each of the closing backup's
`places/*.json` that NAME lacks (plan 397), so a place keeps the directions play gave it. NAME has one when the main name of
either record is a name or an alias of the other's; a file name another place has gains a number (`mill-2.json`). In each
`;` part of a source, a text, a direction or a travel, the first scene of a session OTHER has gains OTHER's name, unless a
campaign is named before it (`s1.3; rorns-landing s43.1` becomes `OTHER s1.3; rorns-landing s43.1`); a source's `setup`
gains it too. `map` is left out, since a sequel gets no maps. It prints `copied N of OTHER's place records to NAME`, with
`(already there: <names>)` when NAME had some, or `NAME has OTHER's place records: left as they are`; one that does not read is
not copied (`OTHER's places/<file> does not read, not copied: <why>`). The records stay accounted lines of the digest.

Since plan 399 `--start` also copies OTHER's `story/secrets.json` and `digests/settled.tsv`, each scene of OTHER's gaining its name, and
**`--carry "Name; Name"`**, the characters who carry over as OTHER's sheets title them (a wrong name is refused with the names there are), writes the index's
Carried line and copies each one's record and archive whole, `of` naming OTHER. The scenes an entry names are linked to the campaign of its own `source`, which may be an earlier one. A character whose
sheet is still Markdown is named to carry by hand (`carry by hand: <title> …`). A file NAME already has is left as it is. Their dated history older than
the last 10 sessions goes to their archive as `--history 10` below moves it; `--history all` or another number changes that.

```
$ dmc campaign sequel rorns-landing --start
started digests/the-silver-egg/ (spine: 46 sessions, 169 scenes; chain: none)
part 1: player-options.md, story/dm-notes.md (the brief)
part 2: story/canon.md, story/canon-archive.md 1-310
part 3: story/canon-archive.md 311-702, character-sheets/ (19 files)
part 4: story/sessions/session-001.md to session-009.md
```

**`--place FILE`** (plan 357, issue #198) copies the lines a part of the import names into the digest, word for word
from the closing backup, so the part writes one short line per source line or range instead of retyping it. It refuses,
as every form does, and also when the digest has no `index.md` (`digests/<OTHER>/index.md is missing (dmc campaign
sequel NAME --start writes it)`) or FILE is missing (`no placement file FILE in adventures/NAME/`). FILE is relative to
NAME's folder; § 1c writes `import/part-<N>.tsv`. This is the format's one home; `dmc campaign --help` names its columns.
One placement a line, its columns separated by tabs (empty columns at the end are ignored); a blank line and a line starting with `#` are skipped:

| Columns | What is written |
|---|---|
| `<path>:<n>` or `<path>:<n>-<m>`, kind, heading | Each line of the range, worded as its unit (as `--list` prints it), written `- <unit>`; a heading in a range written `### <unit>`. `<path>` is an accounted file of OTHER, `<n>` and `<m>` its line numbers in the closing backup (as `--list` and Read show them); a record's line is its fact or entry, worded as its print words it |
| `text`, kind, heading, line | The line as given, written `- <line>`: a fact that lives only in a session log, or a merged or cut line, which the accounting then names |
| either, then the outcome, for kind `secrets` | The line, then ` Outcome: <outcome>` (`revealed sN`, `never revealed`, `abandoned`) |
| an address, `here`, `met` or `knows`, the place or person, and optionally words of the line | A fact in NAME's own files, which every resume reads (plan 399): below |

The kind is one of `people`, `places`, `factions`, `items`, `world` and `secrets`, or one of the three below; the heading is the subject's, without
`## `. Every line is checked before anything is written. Each bad one prints `refused: line N: <reason>` (at most 40,
then `(+N more)`) and the command exits 1 with `place refused: N lines`, writing nothing. A line is refused when it has
fewer than three columns or too many; its address is not `path:N`, `path:N-M` or `text`, names a file that is not
accounted, starts before line 1, runs backwards or past the file's end, or holds no unit; a single line is a heading (copy it in a range with
its lines, or account it); the kind is unknown; the heading is empty or starts with `#`; a `text` line has no text; a
secret has no outcome, or a line that is not a secret has one; or a secret is under 20 characters, since with its
outcome after it its line no longer holds it as a copy (place it as `text` and account it `merged`).

Each unit goes at the end of its subject's `## ` section, the heading found in the kind's files ignoring case and keeping
its first spelling, or in a new section at the end of the kind's last file by number (`people.md`, `people-2.md`, ...
`people-10.md`); a kind with no file gets `<kind>.md`, opening `# <Kind> of OTHER`. A unit the subject's own section
already holds (the same line, or inside a longer one at 20 characters or more) is skipped, so a rerun changes nothing
and a fact two sheets share goes under both; a range's heading is skipped only when its lines are too. When a line takes a file past the Read cap mark (18,000 tokens, as `--check`
measures it), its section moves, whole, to the end of the kind's last file if it fits there, else to a new
`<kind>-N.md`, so every file keeps whole subjects. A section over the mark alone keeps a file to itself, and `--check`'s
`too large:` line sends it back to DMC. `--place` only adds and moves sections; a misplaced line is DMC's to move by hand.
It prints one line, then each new subject and each subject it moved (at most 40, then `(+N more)`):

```
$ dmc campaign sequel ember-gate --place import/part-3.tsv
placed digests/grey-tarn/: 214 lines (201 copied, 9 written, 4 already there)
new: people.md: Marta Greel
moved: people.md to people-2.md: Brannoc Ashby
```

**The kinds of NAME's own files** (plan 399). A digest is searched and never read at a resume, so what must be known when a place or person comes up goes into
the files a resume reads: `here` adds a fact to that place's record, making the record when none has the name; `met` adds to the `met` of that person's row in
`records/minor-npcs.json`, whose `source` stays; `knows` adds a `Relationships` entry to that carried person's record. The address is a line or range of OTHER as above, or of a digest NAME holds
(`digests/<campaign>/<file>.md:<n>`), never `text`: DMC chooses the line, and `dmc` copies it.
The copy stands inside “ ” with its scenes linked, and gives its scene as the entry's source: the record's own for a line that came from one, else the scene in the
copied words, else the nearest one before them. Before it stands what it is about, when that is not the place or person it goes to: the digest heading or the sheet it is under and the
name the line opens with (`Marta Greel, At the well: “kept watch; broke the rope with one pull.” (grey-tarn s1.1)`).
A line over 400 characters needs a fourth column: 20 characters or more of its words, exactly. `dmc` then copies the whole sentences around them; of sentences that are together over 400
characters, the clauses between their semicolons; and of clauses still too long, the words alone with `…` where they are cut.
A line is refused when it is not of a subject's file (a `secrets` file never), does not hold the words, names a person with no row or no record, or would break a rule of the record or place check; `knows` also needs a scene.
A fact already there is skipped. It prints:

```
placed in ember-gate's own files: 11 facts (8 here, 2 met, 1 knows, 0 already there), 1.2k tokens more at each resume
new: places/the-heron-inn.json
```

**`--gaps`** (plan 399) lists what NAME's own files leave out of the campaigns before it, read from its digests, `places/` and `records/`; at most 40 lines without `--all`, or `nothing left behind`:

| Line | What is missing |
|---|---|
| `no-place: <place> (N sessions, no place record): <addresses>` | A heading of the digests' `places*.md` whose lines cite 3 or more sessions, with no place record of that name or alias |
| `thin-row: <person> (met: <met>): <addresses>` | A row whose `met` gives a campaign or a scene and at most 3 words more, for a person with a digest heading |
| `no-link: <person> + <person> (N lines name both, neither file does): <addresses>` | A person with a record and one with a row whom 20 or more digest lines name together, neither one's file naming the other |

An item leaves the list when a `--place` fills it, or when `digests/settled.tsv` holds its line: the kind, the name or names as listed and the reason, separated by tabs.
**`--gaps --text`** prints the first items with every digest line they name, whole and with its address, as many as fit in 25,000 characters (a longer answer reaches DMC cut), then `(N more: place or settle these, then run it again)`.
Only an item longer than that by itself is cut, between two lines, and it names the rest to read.

**`--history all|N`** (plan 399) moves the dated history on the sheets of NAME's records, word for word, to each person's archive (`records/<name>-history.json`), which recall searches and no resume reads,
except what the last N sessions of the whole story wrote; an undated entry among old ones goes with them. `--history all` puts every archived entry back
before the sheet's history, under its own section, and deletes the archive; at any time in an open campaign, also one a full save archived. An archive goes to the record of the person it names (the one
its file is named for, when there are two), else to the record its file is named for; a person's every archive goes back. It prints who had how many entries moved, the tokens each resume saves or gains, and, when it moved them out, the command that undoes it. An archive it left as it was is printed as
`left: records/<name>-history.json, <n> entries: <why>`: its shape is wrong (as `dmc records check` says), or, with `all`, no sheet is that person's. `--history N` moves nothing into one whose shape is wrong. The other people's history moves all the same.

**The accounted lines** are read from the closing backup, never the live folder: every line of `story/canon.md`,
`story/canon-archive.md`, `module-progress.md` and every file in `character-sheets/`, the lines under § Secrets of
`story/dm-notes.md` and § How it ended of `story/summary.md`, and each line of the print of a place record in
`places/` (plan 182). A line is normalised and given an id as
[Migrations](#migrations) do. It is copied when its text is a line of a digest file (not the index or the spine), or
is inside a longer one at 20 characters or more; else it needs a line in `digests/<OTHER>/accounting.tsv`:
`<id>\tmerged\t<anchor>` (the anchor, 8 characters or more, must be in the digest) or
`<id>\tdropped:<class>\t<reason>`, the class one of `superseded`, `not-canon`, `structure`, `bookkeeping` and
`stat-block`.

**`--list`** prints each line still unaccounted, at most 40 without `--all`, then `(+N more: --all)`; or
`nothing unaccounted`:

```
unaccounted: 7c1e09a2b4f6 story/canon-archive.md:212 | Kibil fell through the ice at Grey Tarn and nearly drowned (s9.3).
```

**`--check`** passes with one line, exit 0, or prints one line per problem (at most 40, then `(+N more)`) and exits 1
with `check failed: N problems`:

```
checked digests/the-silver-egg/: 2,841 units (2,610 copied, 148 merged, 83 dropped), 9 files, largest 18.2k tokens; nothing left behind (12 settled)
```

| Line | Problem |
|---|---|
| `unaccounted: N units (dmc campaign sequel NAME --list)` | Lines neither copied nor accounted |
| `accounting: <id>: <reason>` | An id that is no accounted line's, a class that is not one of the five, an anchor not in the digest |
| `copy differs: digests/<X>/<file>` | A copied digest missing a file, or with a file changed or added |
| `index: <what>` | The index missing, a required line missing, another campaign named, a Chain line that is not the chain copied, or a checksum that is not the closing backup's |
| `too large: digests/<OTHER>/<file> <N>k tokens (split it by subject)` | A file whose Read costs over 18,000 tokens (its text and the call, as `dmc size` counts) |
| `heading twice: digests/<OTHER>/<kind>: <heading>` | A subject heading twice across `people*`, `places*`, `factions*`, `items*` or `world*` |
| `no-row: <title> (give them a record, or a row of records/minor-npcs.json in NAME, with their pronouns)` | A person who had a sheet in OTHER (a `character-sheets/` person sheet's `# ` title, or a record that holds a sheet), is not on the index's Carried line, and has no record or minor-table row in NAME, compared without a quoted nickname or a bracket (plan 384). People with no sheet are the import's to give a row: `dmc` cannot tell a person's heading from a group's |
| `no-pronouns: <record>` or `no-pronouns: records/minor-npcs.json: <name>` | A record or minor-table row of NAME that gives no `pronouns` (plan 384) |
| `left behind: N places, people and links (dmc campaign sequel NAME --gaps)` | The `--gaps` list holds something (plan 399) |

**`--sample`** draws the sample test: 20 fact lines of the digest's subject files (`people*`, `places*`, `factions*`,
`items*`, `world*`; not headings or comments), split between copied lines and session-only lines in proportion,
rounded, at least one of each when both exist; and 5 people from the closing backup (each sheet's `# ` title but
`*-history.md`, and each row of `minor-npcs.md`'s table), at least one of them on the index's Carried line when it
names anyone. The seed is the first 8 bytes of the closing backup's SHA-256 plus the round, and the draw uses
SplitMix64, so the same backup and round always draw the same items; a new round is a new draw. It exits 1 with
`the digest has no fact lines` or `the closing backup has no characters`.

```
sample round 1 of digests/the-silver-egg/ (seed 3f5a09c2d1e4b7a8+1): 17 copied facts, 3 session-only facts, 5 people
fact 1: places.md:44 | The tollhouse at Mardle Ford charges a copper per wheel (s4).
person 1: character-sheets/npc-kibil-rornson.md | Kibil Rornson (carried)
person 2: character-sheets/minor-npcs.md:9 | Old Hesketh
```

### Checking a campaign's story

Added by plan 063 (issue #358). `dmc campaign check [NAME]` reads the session logs of a campaign (the active one when NAME is left out) and prints at most 10 lines, each starting `check: `, and writes nothing. It is the measuring half of the `/dmc-check-campaign` skill, and the full save runs it after `dmc size --arc`.

```
check: my-campaign, sessions 34 to 39
s34: 5 scenes, 0 beats, 0 encounters, 1 slips
...
since the last beat: 3 sessions; since the last encounter: 5 sessions
slips: 1.7 a session in the last 3, 0.4 before
check: drifting (no beat moved in 3 sessions; slips up)
```

It shows the last 6 logs. Per log it counts the `### Scene N:` headings and the `Beat:`, `Encounter:` and `Slip:` lines, outside HTML comments, so the template's sample lines do not count. A label counts in any case, in backticks, bold or italics, with or without a list mark or a citation in brackets (`- **Beat:**`, `Beat (s12.3):`). Only finished sittings that played a scene are judged: a log with no scene, or the current one while its Session end's "Where we stopped" is blank (a save mid-sitting), is listed, the latter marked "(in progress)", and left out of the verdict. Logs from before the template's Slip line are left out of the earlier slip average. A log with no `Beat:` line at all was written before the template had one and shows "(no Beat lines yet)"; it is never judged on beats, and the "since the last" line, counted over every log with Beat lines, is left out until one has them. The last line is `check: steady` or `check: drifting (...)` with its reasons:

- **No beat moved**: the last 3 logs all have Beat lines in use and none has a `Beat:` line.
- **Slips up**: there are earlier logs, the last 3 average at least one slip a session, and at least twice the earlier average.

A missing encounter alone never makes a campaign drift: the story leads, and an encounter comes when it fits. A campaign with no logs prints one line saying so and `check: steady`. An unknown campaign is the usual one-line error.

## size

Added in release 0.3.1.

```
dmc size [NAME] [--check | --arc] [--folder PATH]
```

Measures what a resume of a campaign reads, in tokens (estimated at 2 for 5 characters, which matches what Claude Code counts within a few percent; a CR and a byte-order mark are not counted): each file `dmc-resume-campaign` step 2 reads, chosen by that step's rules, and the part of it the resume reads. It never writes, moves or deletes anything.

| Argument | Meaning |
|---|---|
| `NAME` | A campaign folder under `adventures/`. Default: the active campaign (`adventures/.active-campaign`). A name starting with a dot is a staging folder and is refused. |
| `--check` | The form DMC runs in play: print only what to act on, one line each, at most 12 (the twelfth then says how many more), and nothing when all is well. After the flags comes, for a module campaign that is not finished, one line when its module fails [`dmc module check`](#module): `module: modules/<name> has N problems: run dmc module check <name> (not the full save's to trim)`; none for a sound module, a finished one or one not ingested. Then come the notices of the campaign's linked set ([Linked campaigns](#linked-campaigns)) about the lines of campaigns that are not closed, at most three then `(+N more)`, each ending `(not the full save's to trim)`, the `(+N more)` line too, so play hears of a broken link with no command of its own. Then the legacy lines ([Legacy files](campaign-files.md#legacy-files)), not capped, each ending the same way: `legacy: read adventures/<campaign>/legacy.md (written session N; record <campaign> sN)` for each linked campaign, open or closed, whose `legacy.md` was written in a later session than this campaign's `game-state.md` Legacies folded line records for it, or none is recorded (`written unknown` when its Written line cannot be read), except one whose digest a campaign nearer this one holds, which the digest carries, and never a campaign that comes after this one's story (a campaign whose chain of Continues lines (or old Predecessor lines) leads back to this one or a campaign played alongside it, however else it is linked, and any campaign reached only through such a campaign: its sequel and beyond, and for a side campaign the sequel of the campaign it is played alongside), since this one's canon is what that sequel's digest copies; and, while its set holds an open campaign whose story this one does not come after, `legacy due: at the full save, update this campaign's legacy.md for open linked campaigns <names>: add this save's changes and drop the lines from session N and earlier`, where N is the lowest session the open linked campaigns record for this one, or `keep every line the budget allows` when any records none. A campaign alone, or a closed one, gets neither. |
| `--arc` | The form the full save runs in step 5 (spec 016 FR-026), never shown to the player: print only the Arc plan's flags, one `arc:` line each, and nothing when all is well; see [The arc check](#the-arc-check). Not with `--check`. |
| `--folder` | The DMC folder. Default: the one `dmc folder` prints. `review-transcript` passes it, since it runs in this repository. |

**What it reads.** Both player-options files, `game-state.md`, `story/summary.md`, `story/dm-notes.md` from its top to the line before its first heading that starts `## Secrets`, then its sections that start `## Foreshadowing` and `## About this player`, a Read each (whole when it has no such Secrets heading, or when `## Arc plan`, `## Antagonists` or `## Opposition` comes after it; spec 051; its budget and long lines are measured over the whole file, which the full save trims); every file of `character-sheets/` and `records/` whole, the PC's first, except the `-history` archives (plan 381): a sheet's cost is the whole file, or for a sheet its record prints the record's JSON, one Read and one more for each 18,000 tokens it holds, while its budget and long lines count the span the budget names, down to its history when that is its last section, and for a companion's sheet with a `## Play card` section from its top to the next `## ` heading after the card, against its own 1,600 budget (spec 013); a companion is a `###` block under Party status other than "With the party, not in it", or "With the party, not companions" before standard 14, matched to the sheet by its title, or by a first or last word of the title that is the block name's first or last word, so `The Kelderak treasure` names no Kelderak; the minor table, a record of rows alone (a campaign whose Markdown sheets remain) and a record that does not read have no budget; the latest `story/sessions/session-NNN.md` from its third-last scene, or whole when it has fewer than three or the last full save does not cover it; `story/canon.md`, whole at any size, one Read and one more for each 18,000 tokens it holds (shown `read whole, in N parts`; plan 381); each `places/*.json`, whole with no budget; and for a module campaign `module-progress.md`, the module's `index.md` and each digest section its "Digest to read before continuing" line names. That line names a chapter file and then one or more headings, each after `§` and separated by `;` (`chapters/05-hub.md § 12. The Well; § The Bell Tolls`), or, in the older forms, one section (`chapters/05-hub.md, section The Well`), a file alone (read whole) or `none` (any line that starts with the word `none`, in any case, prose after it included, names no digest even when the prose names a file; `nonesuch.md` is a file). When several headings are named and any of them misses, the chapter is measured whole once and one flag names every miss. Each heading is found by `dmc lookup`'s own matcher on that file (an exact heading, then one holding every word), so the part measured is the section the resume's lookup prints; several headings are one part each, `<file> § <heading>`, and a section named twice counts once. A heading that matches none or several measures the chapter whole and adds a flag that holds the save: `module-progress.md: no heading "<heading>" in <file> (nearest: …): name one`, or `… matches N headings in <file>: name one`. A missing file is listed and counts nothing. A toolkit test keeps these rules in step with the skill.

**What it flags.** First, a resume of 500,000 tokens or more as a whole (plan 402): `resume large: a resume reads 501.2k tokens, at or over the 500k mark, so tell the player this story should reach its end before the campaign no longer fits one conversation, and that a sequel starts small (not the full save's to trim)`. Then a part read of 18,000 tokens of Read cost or 1,600 lines (near the Read tool's cap; Read cost is the text's tokens and 160 for the call; canon and the files of `records/` and `character-sheets/` are left out, since the resume reads them in parts at any size and nothing leaves them to save room, plan 402); a file over its budget, or a section of `dm-notes.md` over its own; a companion whose sheet has no play card (`character-sheets/<file>: a companion with no play card: the full save writes one`); more than one Last played line or a Mix tracker; Opposition rows with none left alive; DONE or RESOLVED lines outside the Arc plan; a Prices, debts and promises section over 4,800; and lines over 400 characters in a trimmed file's content (for canon, anywhere in the file, since the resume reads it whole). The campaign's own `legacy.md`, when it exists, is measured and flagged against its 4,800 budget but listed outside the total, since its own resume never reads it. The budgets are in [campaign-files.md](campaign-files.md#how-big-the-files-may-be).

```
$ dmc size --check
story/dm-notes.md 18.4k is near the Read cap (25k): it may be cut short at resume
story/dm-notes.md 18.2k is over its 16k budget
story/dm-notes.md Opposition: 4 rows with none left alive
```

The full report has a header line, one line per file (path, tokens, budget, what is read), a `total` line, `largest sections:` (at most four per file read whole, `(+N more)`), and `flags:` with the same lines as `--check` or `nothing to flag`; about 40 lines for a long campaign. Tokens are shown below 1,000 as a whole number and above as thousands with one decimal, rounded up. A line about a file the full save never trims (a session log near the cap) ends `(not the full save's to trim)`, and the full save leaves it. The largest sections of canon are those of the whole file. A sheet's name is matched on its whole title, or on its first or last word unless that is an article, a preposition or a title such as Captain or Sister. The name and the `--check` lines are relied on by issue #172's migration, which runs `dmc size NAME --check` after migrating: a change to them is a change to that contract too. A measured campaign exits 0 whatever it flags; a failure is one line and exit 1 (`no active campaign: name one (dmc size NAME)`, `no campaign <NAME> in adventures/`, `<path> is not a DMC folder`, `cannot read <path>: <reason>`), a usage mistake exit 2 (`argument --arc: not allowed with argument --check`).

### The arc check

`dmc size NAME --arc` (spec 016) reads `story/dm-notes.md`, the sheets and `game-state.md`'s Current session, and prints, in this order:

- `arc: the plan still names <title>, whose sheet says dead: revise the stages ahead (step 5, Revise)`: a sheet whose `- **Status**:` starts with `dead` (any case), and a line of the Arc plan or Antagonists, outside comments, without DONE or RESOLVED and without the word `dead`, that names them (whole title, or its first or last word). A ghost who still acts is kept by writing `dead` and why on that line.
- `arc: no current stage (current since sN): add it (step 5, Arc plan)`.
- `arc: the current stage has no budget in sessions: add one (step 5, Arc plan)`: the line with `current since sN` has no `about N sessions`.
- `arc: the current stage began at sN with a budget of B and this is sC: move it on and give it a new budget (step 5, Pace)`: C is past N + B.
- `arc: <name>'s next move has no in-world date (due: ...): add one (step 5, Clocks)`: an Antagonists entry (a `###` block, or a top-level list item where there are none) with no `due:` followed by a date in any words (`due: the 14th of Nightal`), unless the entry names someone dead. A move timed only by a session (`by s14`), as plans were before plan 403, has none.
- `arc: stage N plans an encounter and has no in-world date (due: ...): add the date its danger comes (step 5, Arc plan)`: a stage ahead has an encounter as `dmc-plan-encounter` writes it (`` `crisis: elite team, hold the fort` ``), and no `due:` on any of its lines. A plan that numbers no stage gets `arc: the plan holds an encounter and no in-world date (due: ...): ...`, and only when it has no `due:` at all.
- `arc: the plan's dates cannot be checked, calendar.json: <why>: mend that file (step 5, Arc plan)`: the campaign's `calendar.json` cannot be read. The lines below are then not looked for.
- `arc: the calendar cannot read the date "<date>": start it with its day and month, like "the 1st of Nightal" (step 5, Arc plan)`: a stage's `due:` date does not start with a day and month, or a named day, of the campaign's calendar (`the 18th, midnight`, `ten days after Highharvestide`). An antagonist's date may be in any words.
- `arc: the calendar has no such date as "<date>": correct it (step 5, Arc plan)`: a day its month does not have, or a leap day in a year without one.
- `arc: two dangers are a day or less apart (<date>; <date>): put ordinary life between them, or write close: and why on one (step 5, Revise)`: two stages' `due:` dates, or two different days in one stage, one line a pair, unless a line of either stage says `close:` and why (`close: Shale struck first`). A date with no year is read in the year of one that has it, else in the game state's (a leap day also in the next), and may lie across the turn of the year from another.

The last five (plan 403) are read a stage at a time: a line that starts with the stage's number (`Stage 3`, `3.`, `Mix, stage 3`), and the lines indented under it. They leave out a stage whose first line says it is done, one whose every encounter is marked played (`` `crisis: chase, capture`, played s2 ``), and the plan's other items (Character arcs, Side quests, gaps, Progression, Money, Wonder). In a plan that numbers no stage, each line is read alone.

It prints nothing when the Arc plan holds only Character arcs and a Last played line, as a module campaign's does until its module is finished, or when `dm-notes.md` is missing. The full save fixes each line in `dm-notes.md` and runs it again; it never names them to the player, so they are not part of `--check`, whose leftover lines the resume and the save's report do name.

## sheet

Added in release 0.5.0 (spec 031, issue #191 phase 1).

```
dmc sheet [NAME ...] [--campaign NAME] [--party] [--history] [--open] [--folder PATH]
dmc sheet --check [NAME ...] [--campaign NAME] [--party] [--folder PATH]
```

Writes a printable character sheet from the campaign files: one self-contained HTML file, a sheet per printed page, in `exports/sheets/<campaign>/` of the DMC folder. DMC runs it when the player asks to see a sheet (`dmc-character-sheet-update` § Showing a sheet to the player), so a sheet is never retyped from memory. It reads the sheets in `character-sheets/` and `game-state.md`, and never writes under `adventures/`.

| Argument | Meaning |
|---|---|
| `NAME` | A sheet's `# ` title or its file name (with or without `.md`), matched exactly, ignoring case: `Ana Reed`, `pc-ana`. It must be a player character's (`pc-*.md`) or named by a block under Party status. Several names make one page. Default: every player character. |
| `--campaign` | A campaign folder under `adventures/`. Default: the active campaign. |
| `--party` | Every character with a `### ` block under `## Party status` (not "With the party, not in it", or "With the party, not companions" before standard 14), each block matched to a sheet the same exact way. A block that names no sheet (shared supplies, a mount) is skipped and named. Not with a name. |
| `--history` | Add a player character's History: the sheet's `## History` and `character-sheets/<sheet>-history.md`, or the archive in `records/` that prints it (spec 036 T041). A companion's history is never printed. |
| `--open` | Open the page in the default browser. Not with `--check`. |
| `--check` | Only check the files: print what to fix, one line each, and nothing when all is well; exit 0; write nothing. |
| `--folder` | The DMC folder. Default: the one `dmc folder` prints. |

**The page.** `<sheet>.html` for one character (`pc-ana.html`), `party.html` for `--party`, `sheets.html` for several names (one character whose sheet is `party.md` or `sheets.md` gets `party-sheet.html` or `sheets-sheet.html`). A new export replaces the file of the same name. A skill's bonus may be written `+5`, `(+5)` or `: +5`, with any note after it; a field's value may wrap onto the next line with no blank line between. Each sheet has a fixed list of panels and boxes in a fixed order, and each box is filled from one labelled field; an empty box prints `none`, never goes missing. Three layouts:

- **A player character** (`pc-*.md`, `templates/pc-sheet.md`): the opening fields; the ability table, proficiency bonus, saves, passive Perception and expertise; all eighteen skills, each with its ability, its bonus as written, proficiency and the note beside it (from `Skills` and `Other skills`); combat and the attack table; Now; languages and other proficiencies; features and traits, and the limits on their record; spellcasting; equipment and the wardrobe; the story fields and relationships; with `--history`, the history.
- **A companion on the NPC template**: species, occupation and age, and status; the play card's looks, voice, defences line, attacks, limited abilities, standing traits and items; the stat block; Now; appearance, personality, the wardrobe and the limits on their record.
- **A companion on the PC template** (`- **Companion**`): the PC's panels after the play card's, its story cut to appearance and personality.

Now is the character's block under Party status: HP, hit dice left, slots left, class resources, conditions, concentration, exhaustion, death saves, inspiration, gold and consumables; a line missing prints `not recorded`. The heading says `As of <the Scene's In-world date and time> in the story · exported <date>`. A companion's number that migration 006 moved to the play card prints `on the play card` in the box that would hold it. The limits box holds each limit of the person's record (`records/<name>.json`, the sheet's title without a bracket at its end), in the record's order, without its source; a character with no record, or none there, prints `none`.

**What is never printed.** The allow-list in `src/Dmc.Cli/Sheets/SheetLayouts.cs`: Secrets, What they know, Role in the story, Usually found, First appeared, the names DMC uses for voicing someone, the rows of a record (who calls them what, which may hold a name the PC has not heard), and a companion's Who, motives (what they want and fear, their attitude, Toward the PC), relationships, ideals, backstory, aims and history. From `game-state.md`, only the character's own Party status fields and the Scene's date. Known limit: a program cannot recognise a secret written as prose inside a printed field.

**The check.** The templates are the schema. A refused export, and `--check`, print one line for each of: a sheet that follows neither template; a companion with no `## Play card`; a section the template does not have (the older history headings `## Notes` and `## History with the PC` are allowed); in a structured section (every section but Features and traits, Relationships, Wardrobe and keepsakes, History, What they know and Secrets), a `- **Label**` the template does not have, a line that is not a labelled field, a field twice, or a `### ` subsection other than Combat's Attacks; a printed field missing or blank (`write its value, or none`); the ability table without a Score, Modifier or Save for an ability; no attack table; and the skills: `Skills` and `Other skills` must name all eighteen, each once, each with its bonus. A companion's fields that its play card holds instead may be missing.

**The arithmetic.** For a sheet on the PC template, each modifier (from the score), save (modifier and proficiency bonus when proficient), skill (modifier, plus the proficiency bonus when in `Skills`, doubled when in `Expertise`) and passive Perception (10 and Perception) is worked out and compared with what is written. A difference is a warning, and the written value is what prints, because a feature or an item can rightly change it. A line of the character's Party status block that is not a field of the template is a warning too, and is not printed. A missing block is a warning.

**Output.** A written export prints its warnings, then one line; `--check` prints its findings and warnings and exits 0; a refused export prints them on standard output, then one line on standard error, and exits 1. The lines are capped at 12, the twelfth saying how many more.

```
$ dmc sheet --party
wrote exports/sheets/test-vale/party.html: 3 sheets (Ana Reed, Bram, Cora); skipped Shared supplies (no sheet)
$ dmc sheet
pc-ana.md: ## Combat: "- **Swim speed**: 15 ft" has no label of templates/pc-sheet.md: move it to the field it belongs to
pc-ana.md: Speed is blank: write its value, or none
dmc sheet: refused: 2 problems in the files: fix each one and run it again
```

| Failure | Exit |
|---|---|
| `refused: N problems in the files: fix each one and run it again` (after the lines) | 1 |
| `<NAME> is not a player character or in the party: an NPC's sheet holds spoilers, so it is not exported` | 1 |
| `no sheet named <NAME> in <campaign>/character-sheets/ (give its title or its file name)` | 1 |
| `<NAME> names N sheets (<files>): give the file name` | 1 |
| `no player character's sheet (character-sheets/pc-*.md) in <campaign>` | 1 |
| `no block under Party status in <campaign>/game-state.md names a sheet in character-sheets/` | 1 |
| `no active campaign: name one (dmc sheet --campaign NAME)`, `no campaign <NAME> in adventures/`, `cannot read <path>: <reason>`, `cannot write <path>: <reason>` | 1 |
| `argument --party: not allowed with a character's name`, `argument --open: not allowed with argument --check`, and the usual argument mistakes | 2 |

## feedback

Added by issue #357 (plan 356).

```
dmc feedback trace ENTRY [--session ID] [--folder DIR] [--logs DIR]
```

Writes the trace of a feedback entry to `feedback/traces/<slug>/<session-id>.md`, overwriting one that exists, and prints its path. `ENTRY` is a path, or a file name in `feedback/`. The log is the session whose id starts with `--session`, or, without it, the oldest log (by last write) of the DMC folder that holds a quote of the entry. A log is parsed only when a line of it, as stored, holds a quote, so a quote the log stores as `\u` escapes is missed: give `--session`. `--folder` and `--logs` are as for `digest`.

The `records edited` hook writes the same file in play, on DMC's first Write or Edit of `feedback/<slug>.md` in a session; a later write in that session leaves it. The hook prints nothing and never refuses the write, and a failure costs only the trace. A trace holds:

- the session id, the log's path, and the Claude Code version, model and effort the log records;
- the **slip turn**: the first place in the log holding a quote of the entry (text in double quotes under What the player said or Occurrences, compared without case, spacing or punctuation). A quote in a block of DMC's reply marks that block; a quote in the player's message marks the last block of the reply before it, and in the log's first message says the slip is before this log (and the trace ends there). With no quote, the turn of the write, without that turn's own loads, since DMC reads files there to write the entry. Its context size and the compactions before the slip;
- **Right fact**: the file the entry's Right fact section names, `loaded: yes (turn N, <lines>)` for each Read of it before the slip in the same part of the session, or `loaded: no`. A path matches at a folder boundary (`canon.md` is not `side-canon.md`). Only Read calls count, and the trace says that a `dmc` command or the hook's output may hold the fact too. Checked by file, not by section;
- every Read and every Bash or PowerShell call of `dmc` before the slip, since the last compaction before it, with its lines (`whole file`, `lines a to b`) or `a dmc command`;
- the reminder hook's (`UserPromptSubmit`) output for the slip turn and the two before it;
- an excerpt from 10 turns before the slip turn to 5 after it: player messages, DMC's text and one line per tool call, each text cut to 800 characters, the whole cut from the front to 12,000 bytes.

Every line copied from the log is indented four spaces, so no line of a trace starts `# ` or `status:` and the duplicate searches of `dmc-record-feedback` and `review-transcript` never match it. Errors (exit 1): `dmc feedback: no feedback entry <ENTRY>`, `no log folder <folder>`, `no session log in <folder>`, `no session log starts with <ID>`, `<ID> is the start of N session ids; give more of it`, `no session log holds a quote of the entry; give --session`.

## records

Added in release 0.5.0 (spec 032, issue #290).

```
dmc records show <campaign> [PERSON ...] [--card | --sheet | --all] [--folder PATH]
dmc records check <campaign> [--draft] [--folder PATH]
dmc records draft <campaign> [--sheets] [--folder PATH]
dmc records edited < hook-input.json
```

Who calls whom what, the relationships between persons, and each person's limits, from the campaign's `records/<name>.json` ([campaign-files.md](campaign-files.md)). `show` prints records as text: what each person is called and by whom, their relationships from both sides, their words for others, their limits, each with its source; with names, only those: a full name, a record's or a sheet's file name (`kibil-rornson`, `npc-kibil-rornson.md`, or the name a record's file had before letters outside ASCII were kept, when no record's file has it now), or words of a name in any order and case, quotes and punctuation ignored (`Shale` for `Shalefire "Shale" Stoutheart`); a name several records fit prints them all, and a name that fits none is named on a last line after the others (an error, exit 1, only when nothing fits). `check` prints one line per finding of the full save, `<class>: <where>: <what>`, then the count, and exits 0: a rule a record breaks (`invalid`, `rows-disagree`), a sheet's sample line that uses a word its speaker never says, or, in a sample marked `(to X)` that has no word the speaker may use for X (their own usage row, or a name row whose `never` leaves them out), a word that means someone else to them (`sample-breaks-rows`: a sample that calls its listener rightly may speak of others, issue #371), or a word a limit is about (`sample-stale`); and, from plan 182, a place record in `places/` that does not read (`invalid`) or a line of canon's § Places that opens with the name or an alias of a place with a record (`place-in-canon`: move it into the record), and, from plan 397, ways between places that disagree: `way-conflict`, plain directions (`north`, `north-east`, `up`) that cannot all be true together, through any number of records, each way named with its record and source; and `way-twice`, a direction, or a travel, written on both records of a pair; and, from plan 404, `sheet-layout`, each finding `dmc sheet --check --party` has for a party member's sheet, at most 12 lines. A neighbour counts when its whole name is the name or an alias of exactly one record, ignoring case and a leading "the"; any other direction text ("by the south door") is not compared, since exits can loop where bearings cannot. `dmc` never says which way is true. With `--draft` it checks migration 010's draft, the companion `backups/<backup>.records-draft.json` that `draft` starts from canon's `(also: …)` items, and adds the draft's classes: a row with no speaker or no source, a row whose word is a pronoun (`pronoun-row`, spec 047: remove it), a word for two persons with a speaker missing, and two Names lines that give one speaker different words for one person (a pronoun row is not counted there). A pronoun ("she", "thee") is no one's name in any check, reminder or label: "she" in a sample line or a message names no one, even where a record holds it as a row; `check` reports such a row as `pronoun-row`, and the edit hook gives a note when one is added (never a refusal). `edited` is the play settings' `PostToolUse` hook after Edit, MultiEdit and Write: a record that breaks a rule, a quotation of the player that the edit adds and that is not in their typed messages, or an edit of a campaign Markdown file that changes the text and credits the player is refused with one line on stderr and exit 2. A quotation counts as added when its words were not a quotation of the file as it was, when the hook is given that (`tool_response.originalFile`) and it was a record; otherwise when the edit's new text holds its words more often than its old text (every quotation, for a Write). So a row that moves keeps a quotation from an earlier session, a record the edit before left broken can be fixed, and, given the file as it was, a quotation whose words the edit changes is new. A word that now means two people to one speaker prints a note as `additionalContext`, and so does a row of the record edited whose speaker or never-person has a sheet (not `minor-npcs.md` or a history file) and no record yet, so two records that name each other can be written one at a time (`check` refuses that row until the record exists). In every check, a speaker may be a person of a campaign this one continues, and a scene source is a real `### Scene N:` heading of a session log or the scene in play, the one after the last heading of this campaign's latest session (every check takes it: the rewind runs the full save's `check` mid-session); a record's file name may also be the one it had before letters outside ASCII were kept; migration 010's `records-in-place` checks shape alone, so in a campaign whose Continues line names another (not `none`, and not a side or world link) it takes any speaker a row names; anything else, bad input included, prints nothing and exits 0. A write of a place record, `places/<name>.json` (plan 182), that does not read is refused the same way; so is one that brings a `way-conflict` or `way-twice` finding (one that was there before the edit is left to `check`), or that replaces a plain direction while its source gains no note of the old one (`s15 (was s3)`). A finer word (`north-east` for `north`) or more after the same word is no change, and two edits may put a direction back: one that undoes an edit the hook refused earlier in the session's log (each refusal names every direction its edit changed), and one that returns to the source the note names, as a rewind does. A record that did not read before the edit has only its shape checked (plan 397). A Write or Edit of a feedback entry, `feedback/<slug>.md`, writes the entry's trace instead and always stands ([feedback](#feedback)). The full contract: `specs/032-who-calls-whom/contracts/dmc-records.md`.

Spec 036 (issue #291) adds the rest of a sheet. `records/<name>-history.json` holds a sheet's archive and `records/minor-npcs.json` the minor table (T041, T042): `show <campaign> PERSON --history` and `show <campaign> --minor` print them with sources as the Markdown files they replace, `check` and the edit hook check their sources (a new quotation of the player against the session's messages too), dates and shape (one entry a name; no minor entry for a person whose record holds their sheet), recall and `dmc lookup` search their prints, and `campaign sequel` and the closing sample read them. A record may name its `sheet` (and its `title`, when the sheet's title adds a bracket to the person's name, which the print keeps) and hold `facts` (a key, one value, a source) and `lists` (a list's name, one fact's text, a source), each with an optional `section` and `card`. The checks refuse a second fact with a key the record has (ignoring case), a fact or entry with no source or a scene the logs lack, a score (`STR` to `CHA`) outside 1 to 30, a save, `Proficiency bonus` or `Passive Perception` that is not its number, a date with no year (a date is an ordinal next to a Harptos month name, `the 14th of Eleasis` or `Eleasis 14th`; any other ordinal is not one, and `the` and an ordinal from 1st to 30th with no month next to it, `on the 14th`, stands with a note asking for its month and year; a run with no ordinal from 1 to 30, `the 58th informant`, is no day and gets none, spec 047) in a fact, an entry, and, on a record that holds a sheet, a limit or a `when`, and a record with facts and no `sheet`. A new key or list name stands, with a note that lists the record's keys and lists and names any that shares a word with it. `show` adds a `Facts:` line and a line per list (in the sheet print, a list that has a fact's label in the same section is on the fact's line, and the six scores of a `Stat block` are on one line, plan 404); `--card`, `--sheet` and `--all` print the record as its sheet, with sources, to the end of the play card, to History, or whole (a record with no sheet prints its text view). Where a sheet's Markdown file is gone, `dmc size`, the prompt hook's sheet lines, `dmc sheet` and `check`'s sample lines read the print without sources; `check` adds `sheet-and-record`, a Markdown sheet left beside the record that prints it. `dmc recall` and `dmc lookup` search the print with sources as a sheet: a hit names the sheet's path in `character-sheets/` and the print's line (`show --all`). `dmc size` measures the print with its source marks, as the resume reads it, and compares a budget without them (#262). `dmc campaign sequel` takes a closed campaign's records that hold sheets as sources, one unit for each fact and entry, worded as the print words it. `draft --sheets` writes migration 011's draft, `backups/<backup>.sheets-draft.json`: one entry per line of each person sheet, with its section, label, text, line, and a source where the line names one scene. The full contract: `specs/036-sheet-facts/contracts/dmc-records.md`.

Plan 405 (issue #417) adds `combat`, a top-level object of a party member's record: `class`, `ac` and `maxHp` (whole numbers, required), `initiative` (signed), `speed`, `senses`, `resistances`, `notes` (a list), `saves` (an object of `STR` to `CHA`, signed), `stats` (pairs of a label and a value), `attacks` (`name`, `roll`, `damage`, `range`, `note`, `uses`), `abilities` (`name`, `when`, `text`, `uses`; `when` is Action, Bonus action, Reaction, Any time, On a hit or On a miss), `spells` (`level`, `text`, `uses`; the levels `Cantrips` and `Out of combat` are special) and `items` (a list). An ability's text is at most 160 characters, a row of spells' 300, any other text 60. An unknown key, a wrong shape or a text too long is refused at the edit, as any break of a record is, and a note names each fact or list `combat` replaces that is still there. It prints on the sheet under the template's labels (`show --all`, `dmc sheet`, recall, lookup, `dmc size`, a sequel's digest), so nothing that reads a sheet reads less. `check` adds `combat-twice` (a replaced label still there), `no-combat` (a party member whose sheet the map page cannot draw, from standard 23) and `uses-nothing` (a `uses` that names no resource in `game-state.md`).

Plan 384 (issue #382) adds `pronouns`: a top-level key on a person record (`"pronouns": "she/her"`, after `person`) and a key on each row of `records/minor-npcs.json`, the person's own words (`she/her`, `he/him`, `they/them`, or what they use). It is not a fact, so a record with rows alone does not become a sheet. `show --minor` prints it in a Pronouns column and the prompt hook's minor-NPC lines after the name (`Watchman Hess (she/her)`); the edit hook gives a note, never a refusal, when an edit leaves a record without it (`check` prints no notes); `dmc redraw` checks DMC's he and she against it ([redraw](#redraw)); migration 018 fills it in (`pronouns-filled`).

## calendar

Added by spec 037 (issue #302); any calendar since spec 056 (issue #337).

```
dmc calendar today <campaign> [--folder PATH]
dmc calendar day <campaign> DATE [--folder PATH]
dmc calendar draft <campaign> [--calendar FILE] [--folder PATH]
dmc calendar apply <campaign> --yes [--folder PATH]
```

The campaign's calendar, as its `calendar.json` names it (`templates/calendar.md`): `harptos` (the default, no
weekdays), `greyhawk` (seven-day weeks that start again each month), or a calendar of its own, with any `week` of its
own. `Calendar/CalendarSystem` builds a calendar from its definition: the shipped ones are `kit/templates/calendars/*.json`,
embedded in `dmc`. `dmc` holds the arithmetic and returns dates; it decides nothing (the player's ruling, 2026-12-01).

- `today` prints the game state's in-world date, with its weekday when the calendar has one (`Sunday the 30th of
  Eleint, 1493 DR` in Harptos with seven-day weeks; `the 30th of Eleint, 1493 DR` in Harptos as written).
- `day` prints any date the same way, and refuses a date with no year or a day the calendar does not have (`"the 31st
  of Eleint, 1493 DR" is not a day of the Harptos calendar (a month has thirty days; Shieldmeet comes only in a year
  divisible by four)`). A week that runs through the year is counted from the weekday reference in `calendar.json`;
  without one, the date prints with a note and no weekday. A monthly week needs none; a festival has no weekday in it.
- Both refuse, in one line, a `calendar.json` that does not read: not JSON, a calendar the kit does not ship, a
  definition that is no calendar (no era, a name twice, a week of fewer than two days), or a weekday reference that
  does not fit the calendar's week (one from before spec 056, with no `calendar`, names migration 015).
- `draft` writes the change list of the campaign's old-calendar dates to `exports/backups/<campaign>/<campaign>.calendar-draft.md` and
  changes nothing else, closed campaign or not. It reads every `.md` and `.json` file but `import/`, `backups/`,
  `exports/`, `maps/` and `calendar.json`; places each old date with no year after it by the spans of `calendar.json`
  (or of `--calendar FILE`, kept as `exports/backups/<campaign>/<campaign>.calendar.json` for the run to install; the file must name its
  `calendar`, and give the weekday reference its week needs); lists each line with a
  holiday word as `keep`; and marks `?` a date no span holds. Each line is `` `file:line:column`: old → new ``; DMC
  writes the player's rulings into it, and `approved:` takes the date of the player's approval.
- `apply --yes` rewrites the lines of the approved list. It refuses a list not approved, one with a `?` left, and one
  whose old words are not at their line and column (then nothing is written). A change that covers another (a holiday
  line rewritten, holding a date) wins. In a closed campaign, the one writer allowed there, on the player's word: the
  campaign must match its closing backup (`calendar.json` aside), then a backup, the changes, `calendar.json`, and a
  new closing backup pair with the mark naming it; the old closing backups stay. In an open campaign it accounts for
  each changed line as `reworded` in the latest backup's accounting file. It prints the counts.

**Full dates on the way out (FR-010).** `dmc records show`, `dmc recall` and `dmc
lookup` on a campaign give each date that has its year its weekday, when the campaign's calendar has a week. A date
that already has a weekday, or no year, or no weekday of its own, is printed as written, and so is every date of a
campaign whose `calendar.json` does not read. Files are never changed by a read.

**The date rule.** The check after each edit (spec 036's full-date rule) also refuses a day
the campaign's calendar does not have: a day past the last of the month next to it (`every month has thirty days` in
Harptos, `Needfest has six days` in Greyhawk), or a day number on a named day (`the 2nd of Midsummer`). A named day's
name alone is the holiday, not a date. A year is three or four digits, or up to four with the calendar's era (`12 AT`,
`412 A.R.`). `dmc calendar day` names the month's own length the same way.

## module

```
dmc module check NAME [--folder PATH]
```

Added in release 0.4.0 (spec 012, issue #179, Phase C). Checks an ingested module in `modules/NAME/` for what keeps [`dmc lookup`](#lookup) from printing one area or one entry, and prints one line per problem, at most 12 (the twelfth then says how many more), and nothing when the module is sound. It reads the files lookup searches (`index.md`, the other top-level markdown and `chapters/`, never `source/`), in memory, and never writes, moves or deletes anything. `dmc-ingest-module` runs it before it reports chapters ready, and `dmc size --check` names a failing module in one `module:` line.

| Problem | Line |
|---|---|
| A file whose Read costs 18,000 tokens or more (its text and the call, as `dmc size` counts), or of 1,600 lines, near what the Read tool returns in one call | `modules/<m>/<file> <t> tokens, <n> lines: at the Read cap mark (18k): split it by heading into smaller files beside it` |
| A heading whose own text (to the next heading of any level) is over 4,800 tokens | `modules/<m>/<file>:<line> "<heading>" <t> tokens, over the 4.8k section limit: give each area or entry its own heading` |
| A heading whose own text holds two or more stat blocks (an `AC` or `Armor Class` line followed within eight lines by an `HP` or `Hit Points` line, each with a number) | `modules/<m>/<file>:<line> "<heading>" holds <k> stat blocks: give each its own heading` |
| The same heading (as lookup compares headings) at the same level under the same parent, in one file | `modules/<m>/<file>:<line> "<heading>" repeats line <first>: make each heading unique` |

Lines come by file, in lookup's order, then by line; a heading with several stat blocks is not also reported for its size. A heading two files share, or one each entry repeats under its own parent (a `### Spoilers` under every NPC), is not a problem, nor is a chapter the index lists but the ingest has not written. Fenced code and HTML comments hold no headings. The limit is `Budgets.ModuleSection` and the mark `Budgets.NearCapTokens`; see [decisions.md](decisions.md), "A module check, and a pointer that names the area". `NAME` may be written `modules/NAME`. A checked module exits 0 whatever it found; a failure is one line and exit 1 (`no module <NAME> (modules: …)`, `<NAME> is not a module (a folder starting with a dot is a staging folder)`, `cannot read <path>: <reason>`), a usage mistake exit 2.

```
$ dmc module check the-sunken-keep
modules/the-sunken-keep/monsters.md 60k tokens, 1,351 lines: at the Read cap mark (18k): split it by heading into smaller files beside it
modules/the-sunken-keep/chapters/05-the-hub.md:40 "NPCs in this chapter" holds 4 stat blocks: give each its own heading
```

## lookup

Added in release 0.4.0 (spec 009, issue #179).

```
dmc lookup SOURCE HEADING... [--folder PATH]
```

Prints one section of a markdown file as written (in a campaign, each date with its year gains its weekday, spec 037 FR-010), found by its heading: from the heading down to the line before the next heading of the same or a higher level, sub-sections included. It never writes, moves or deletes anything. DMC runs it in play for a module's area, NPC or stat block and for a rules entry (`kit/dm-rules.md`); the resume and the full save do not use it.

| Argument | Meaning |
|---|---|
| `SOURCE` | A campaign folder in `adventures/`, a module folder in `modules/`, or `rules`. `/<path>` after it searches one file (`new-road/story/canon.md`); a leading `adventures/` or `modules/` says which, when a campaign and a module share a name. A name starting with a dot is refused. |
| `HEADING...` | The heading's words, as one argument or several. |
| `--folder` | The DMC folder. Default: the one `dmc folder` prints. |

**What it searches.** A campaign: its `*.md` outside `import/`, `exports/`, `backups/` and dot folders, its digests
included (`digests/<name>/`, spec 011), so a digest's subject is found by its heading like any other, and listed beside
a sheet of the same heading; `<campaign>/digests/<name>/people.md` searches one digest file. A module: `index.md`, `chapters/` and its other top-level `*.md` (`monsters.md`, `npcs.md`, `items.md`), never `source/`. `rules`: its markdown other than `index.md`, outside `extracted/`; when a `*.pdf` is anywhere under `rules/`, a request no markdown heading matches exactly goes to the PDF (below) first, and the markdown's looser matches follow only if the PDF holds nothing; a reference with no markdown at all goes to its index and pages too. An `extracted/` folder without its PDF does not count.

**Matching.** Headings are ATX headings (`#` to `######`) outside fenced code blocks. A heading matches when its text equals the request ignoring case, `*`, `_`, `` ` ``, punctuation, links' brackets and a trailing page reference in parentheses (`(PDF 212)`, `(p. 34)`); when none does, a heading holding every word of the request (by the stems `dmc recall` uses) matches. There is no fuzzy matching, so a near miss never prints the wrong stat block.

**Output.** One match: a header line, `<file>:<first>-<last>` (relative to the DMC folder), then the section's lines with LF line ends and nothing else changed. Several: one line each, `<file>:<line>: <heading>`, at most 8, then `(+N more)`; ask again with more words or the `/<path>` form. A section whose Read costs 18,000 tokens or more, or of 1,600 lines (the mark `dmc size` uses for the Read tool's cap), prints one line instead: `<file>:<first>-<last>: section <heading> is <tokens> tokens, <lines> lines: read it in parts`.

**A rules reference kept as a PDF**: the lines of `rules/index.md` that hold every word of the request, at most 8, as `rules/index.md:<n>: <line>`; when none does and the PDF's text was extracted, one line naming the pages whose text holds the request as a phrase, at most 10: `rules: "fireball" is on PDF pages 131, 132 (read them in rules/<file>.pdf)`. It never prints text from the extracted pages, whose entry ends are guesses and whose digits can drop.

All of these exit 0. A failure is one line and exit 1: `no heading "<heading>" in <source> (nearest: <a>; <b>; …)`, `<name> is both a campaign and a module: say adventures/<name> or modules/<name>`, `no source <name>: not a campaign, a module or rules (campaigns: …; modules: …)`, `<name> is not a source (a folder starting with a dot is a staging folder)`, `no <path> in <source>`, `rules: no rules reference in rules/ (set one up with /dmc-setup-rules)`, `rules: no "<words>" in rules/index.md or its pages`, `cannot read <path>: <reason>`, and the DMC folder failures every command has. A usage mistake exits 2.

## recall

Added in release 0.4.0 (spec 009, issue #179).

```
dmc recall [NAME] WORDS... [--folder PATH]
```

Prints the lines that best match some words across a campaign, the digests it holds, the campaigns linked to it and their modules, best first, in at most 6,000 bytes (about 2,400 tokens). It builds its index in memory on every call and stores nothing, so it cannot go stale; it never writes, moves or deletes anything. DMC runs it in play when a subject returns or a fact from an earlier session or campaign is needed (`kit/dm-rules.md`); neither the resume nor the full save uses it.

**`--scene`** (spec 013) went with plan 381 (issue #383): the resume reads canon whole, so no scene read picks its lines, and `--scene` is now an unknown option (exit 2).

| Argument | Meaning |
|---|---|
| `NAME` | A campaign folder in `adventures/`. It is the campaign only when it names one and at least one more argument follows; otherwise every argument is a word and the campaign is the active one. A misspelled name is therefore searched as a word. |
| `WORDS...` | What to search for, as one argument or several. |
| `--folder` | The DMC folder. Default: the one `dmc folder` prints. |

**What it searches.** The campaign's `*.md` outside `import/`, `exports/`, `backups/` and dot folders, the print of each place record in `places/` at canon's weight (plan 182), the print of the campaign's own `story/promises.json`, one entry a line, at canon's weight (plan 393; a linked campaign's is not searched, since `--start` copied it into its sequel), its digests (`digests/<name>/`) included except each digest's `index.md`, which holds no facts; every campaign of its linked set whose folder is there, the same way ([Linked campaigns](#linked-campaigns): the links of the Continuity sections, followed both ways, each campaign once; a file with no Continuity section is read through its Predecessor line); and each of those campaigns' modules, named by `- **Module folder**:` in `module-progress.md`, searched once at the distance of the nearest campaign naming it, never their `source/`. HTML comments are removed first, on one line or across several (the templates' guidance and examples live in them); a `<!--` inside an inline code span, or one that never closes, is text. Lookup ignores headings inside comments too, and still prints a section as written, comments included. A UTF-16 or UTF-32 file is read as text. A line is then a unit unless it is under 25 characters, a heading, a table separator or inside a fenced code block.

**Ranking.** Okapi BM25 over line units (k1 1.4, b 0.6) on words lower-cased, apostrophes at their ends dropped, about 100 common English words dropped and a small suffix stripper (`'s`, then `ation`, `ion`, `ing`, `ed`, `es` or `s` when four letters stay), times the file's weight: `story/canon.md` 1.30; a digest's files 1.20; the archives and `-history.md` files 1.20; the sheets 1.15; the other campaign files 1.05; session logs 1.00; a digest's `spine.md` 1.00 × 0.85, the weight of the logs it copies as a last resort's (scene headings are never units, so the spine is where recall finds a scene's title); a module 0.80; each step away in the linked set × 0.95 (for a digest, the steps to the campaign it digests, or one more than its holder's when that campaign is not in the set); and every file of a campaign whose digest a campaign nearer the start holds × 0.85, the last resort. So for a sequel holding its predecessor's digest, the sequel's canon is 1.30, the digest's copy of a line 1.14, the same line in the predecessor's own canon 1.05. These are the settings of the issue's recall prototype, to be tuned if the recall test (below) shows a fall. A line matching about as well in canon comes before one in a session log, but a strong session-log match can beat a weak canon one. Ties break by tier (a digest between canon and the archives), distance, campaign, file and line. Lines whose text, normalised as migrations compare lines, is the same are one line, merged before ranking: the copy with the highest weight (then the tie order) is ranked and printed, marked `DM` when any copy is DM-only, and the others are neither printed nor counted among the lines matched. So a digest's copy is printed and its source is not, and copies in several digests do not lower the weight of their own words.

**Output.** First, at most three notices, then `(+N more skipped)`: the linked set's notices without their `notice: ` prefix, with `, not searched` after a missing folder or a value that is not a folder name (`<campaign>: Continues <name> is not in adventures/, not searched`), `<campaign>: module folder modules/<name>/ not found, not searched`, `<path>: cannot be read (<reason>), skipped`. Then one line per hit:

```
<campaign or modules/<name>>[ (<link>)] <file>:<line>[ (<digest link>)] [<sN.M>] [DM] | <text>
```

A campaign other than the one recalled in carries its link after its name (`continues`, `sequel`, `side` or `world`); a digest's line carries the link of the campaign it digests after its file, so it is not read as the holder's: `rorns-landing digests/the-silver-egg/people.md:88 (continues) s31.2 | …`. A module's line has none. The session is the scene's `sN.M` for a session-log line, or the first `sN` or `sN.M` the line cites. `DM` marks a line only the DM may see: `dm-notes.md`, `dm-notes-archive.md`, `module-progress.md`, a module, an NPC sheet's Secrets section, a digest's secrets (`digests/<name>/secrets*.md`), or a digest's `## Module` section (a copy of `module-progress.md`). A line over 700 characters shows the 700-character window around its matching words, with `…` where it was cut. When more lines match than fit, the last line is `(N more lines matched)`; when none does, the only line is `nothing matched: <words>`. Both exit 0.

A failure is one line and exit 1: `nothing to search for in "<words>": every word is a common one`, `<name> is not a campaign (a folder starting with a dot is a staging folder)`, `no active campaign: name one (dmc recall NAME WORDS)`, `no campaign <name> in adventures/` (the active campaign's folder is missing), and the DMC folder failures. A usage mistake exits 2.

**The recall test.** `tools/recall-test.ps1` runs recall for each question of a questions file and counts the answers found; see [development.md](development.md#the-recall-test).

## context-check

```
dmc context-check < hook-input.json
```

The play settings' `UserPromptSubmit` hook runs this before each player message. Claude Code passes a JSON object on stdin whose `transcript_path` names the session's log. `dmc` reads the log from the end and finds the context size of the latest call. A break is due when play has grown the context by the player's **growth** past the **baseline**, what the session loaded: the first band starts at the baseline plus the growth, with no floor, and a band follows every 50,000 tokens after that (40,000 before spec 016). Below the first band it prints nothing. From it on it prints one line, which Claude Code adds to DMC's context; the band it names rises every 50,000 tokens, so a declined break is offered again at the next band. Before plan 380 (issue #384) the first band was the larger of 150,000 tokens and the baseline plus 40,000.

**The growth** is set by the player options' `Break offer` line (plan 380), in § Talking with DMC: the active campaign's `player-options.md` first, then `adventures/player-options.md` (the general file alone when no campaign is active). `dmc` reads the hook's `cwd` (the DMC folder; `CLAUDE_PROJECT_DIR` when `cwd` is not one) and takes the first line outside comments whose trimmed text starts `- **Break offer**:`, ignoring case. Of its value, with comments left out:

- Its first `<n>k` (`100k`, `300K`), with n from 1 to 10,000, is a growth of n × 1,000 tokens. A size comes first, so `never before 300k` is 300k.
- With no such size, `off`, `never` or `none` as its first word turns the offer off: no break line prints, and the hook's other parts print as before.
- A campaign's line that says neither leaves the general file's.
- Anything else, `0k` and sizes over 10,000k included, and a missing folder, file or line, give the default, **150,000**, so a mistyped value never silences the offer. A file that cannot be read also gives the default.

The later bands stay 50,000 apart whatever the growth. There is no floor and no ceiling, so on a model with a smaller context window, such as 200k, the default can lie past where Claude Code compacts: set a smaller size there, such as 50k. The template's line, `- **Break offer**: once the conversation has grown 150k past where the resume left it`, reads as the default. This list is the one home of the values; the template's comment and the break line only show examples.

**The baseline** is where the context settled after the session loaded its files. `dmc` finds it from the log alone, in the part after the latest compaction boundary (`/clear` starts a new log, so it needs no rule). It is the context of the last assistant call before the first player message in that part: after `/clear` and `/resume-campaign`, the end of the recap; after a compaction, the end of the reload that follows it, if that comes before the player's next message. If no call comes before that message, it is the context of the first reply to it. If no player message has come yet, it is the latest context. One case comes before all of these: when the player types the resume instead of running the slash command, DMC calls the resume skill in the turn of a player message. So when the part's first resume is a main `Skill` call of `dmc-resume-campaign` (or `resume-campaign`) in the turn of one of the first three player messages, the baseline is the last call of that turn (spec 019). A later resume never moves it, so a second resume early in play cannot hide the growth either. A resume before the first player message, or a slash resume in the first three turns, is the first resume and leaves the rules above.

A player message is a user record with a text block that is typed text: not a tool result, a meta record, a compaction summary, a sub-agent's message, a slash-command echo, a shell-command record (`<bash-input>`), a task notice, an interruption marker (`[Request interrupted`) or another injection. Any text block of the message may be the typed text. `dmc digest` shares the injection test.

Outside those first three turns this needs no marker for the resume, so it holds however the files were loaded: the slash command, DMC's `Skill` call or reads one by one. A resume the player runs later in the session comes after the third player message, so it cannot move the baseline up and hide that the context has grown. A slash resume sent after a typed message is not a `Skill` call, so it does not set the baseline, and no resume after it does. Limit: after an automatic compaction, DMC reloads after the player's next message, so the baseline is the small first reply and the first band is about the growth alone, unless the reload is a `Skill` call of the resume in one of the next three turns. No log shows a reload after a compaction, so that case is unverified.

A resume that settles at 142,000 tokens therefore puts the first band at 292,000 at the default growth, and one that settles at 31,000 at 181,000: only what play added counts. The size is found by reading the log from the end and stopping at the first call. The baseline is found by reading from the start and parsing only the records up to the first resume (to the end of its turn) or else the fourth player message (and, past that, only lines that could be a compaction boundary), so the cost is mostly one pass of reading: on the largest local log, 18.3 MB, the command took about 72 ms against 51 ms for a run with no log, and on a 1.3 MB log about 60 ms.

```
$ echo '{"transcript_path":"<folder>/session.jsonl","cwd":"<folder>"}' | dmc context-check
Context 293k is large, break due since 281k: at the next break point, offer a full save (`/dmc-campaign-full-save`) and a fresh session, unless the player has declined since 281k. If the player asks to change these offers, set the player options' Break offer line: a size such as 150k, or off.
```

Here the resume settled at 131,000 tokens and the growth is the default. The line's last sentence names the setting as a step for when the player asks, so DMC can write it then and is not told to change it unasked. The bands are counted from the first band, so a break the player declined is offered again after another 50,000 tokens. A compaction, which restarts the search for the baseline, starts the count again.

**One offer per band** (spec 016, after its headless run, where DMC offered twice in one band). Once the text of a reply at or above the band's start names `dmc-campaign-full-save` (the break line asks for the offer by that name), the line is not printed again until the next band, whether the player declined or played on. Only a reply's text counts, not its thinking or a tool call. The log is read back from the end to the first call below the band, or to a compaction boundary. If that read fails, the line prints as before.

The relative first band came in release 0.1.3; release 0.1.2 and earlier use a flat 150,000 and word the line `Context 197k, break due since 190k: ...`. The growth and the `Break offer` line came with plan 380.

**The canon reminder** (spec 013, issue #179 step 9). After the break line, when there is one, it prints canon lines for the people the player's message names, so DMC has them before it answers. It reads the hook's `prompt` and `cwd` (the DMC folder; `CLAUDE_PROJECT_DIR` when `cwd` is not one), the active campaign from `adventures/.active-campaign`, and the **names-and-roles register**: each entry (a list item that is not indented) under canon's `## People`, whose names are its bold names before the first colon and the items of an `(also: …)` bracket right after the first bold name (`- **Captain Emmajeen Kole** (also: Kole, Em, the captain): …`), and whose words alone are those of its bold names of three letters or more that start with a capital and are not a title or a small word. A name matches whole, ignoring case; a lone word names only the first entry it fits, so `Kole` names the captain's entry and not `**Kole's rule**`. For each person named and not reminded since the log's latest compaction boundary (it reads the `Canon on …` headers the hook printed, from the log's `UserPromptSubmit` attachments), it prints their best three lines, ranked as recall ranks with the person's names less titles, from canon outside the always-read sections, at any size (plan 381: the resume reads canon whole, but a line read long ago is the one a slip forgets; until then canon small enough to read whole was left out), and then `story/canon-archive.md`, in recall's hit format, under one header, the people in the order the message names them:

```
Canon on Captain Emmajeen Kole; Bruni Coalhand (a reminder of some lines, not all canon says; recall for more):
rorns-landing story/canon.md:73 | - **Captain Emmajeen Kole**: captain of the Pinebrook guard, Shale's friend…
```

At most 4,000 bytes in all. Nothing for a message that names no one new, starts with `/`, has no active campaign or a closed one, or no canon. On Rorn's Landing it took about 250 ms with the default build.

**Who calls whom what** (spec 032, issue #290). In a campaign with `records/`, after the canon reminder and before the sheet lines: for each word of a record's row that the player's message holds (whole, ignoring case, the longest first, so "Auntie Em" wins over "Auntie"), one line with every row of that word, so a word that means two people to two speakers prints both and is never resolved by guessing; a relationship's word ("mother") is not one. A word line prints once per log part: one whose exact text the hook already printed since the latest compaction boundary is skipped, so a word whose rows changed prints again (issue #344, plan 065). Then, once per scene, a header `Called, scene <key> (…): <names>` and, for each person present (named on the Present line or the Combat tracker in full, or by a word whose rows all mean them, outside any text in round brackets, where play notes who is away) or named by the message (the same way), what they say for the others there, what they are called and by whom, their relationships, their limits, and what they do not know (plan 058, issue #253): `- <person>, does not know: <secret> (<source>); …`, each secret of `story/secrets.json` whose `about` names someone in the scene, or a place or thing (a name that means no person with a record) named as a whole word in the game state's Scene section, the Present text or the message, outside bracketed notes, and whose `knownBy` does not name the person, the PC included; a secret about nothing never prints, and a bad ledger prints none. The line prints with the person's block, so a place named later in the same scene, or an entry added mid-scene, waits for the next scene. The key is the first 8 hex digits of the SHA-256 of who is present, in name order, so a change of who is present is a new scene and an HP change in the Combat tracker is not; the log's headers and word lines since the latest compaction say who and what was shown in it, and a person is named in the header when any line of theirs printed. The part's own cap is 2,400 bytes, word lines first; every person's "says" line and limits line come next, before the rest of any block, and may take the part past its cap up to what the whole output has left; the rest of each block prints whole while the part stays within its cap, then each "does not know" line in a pass of its own. Last, outside the header and needing no person due, a line `- Promise: <text> (<source>)` for each entry of `story/promises.json` (plan 393, issue #387) whose `about` names someone in the scene who is not a PC (a record whose sheet is `pc-*`), by their full name or one of their name or usage words, whole, or names a place or thing found as a whole word in the same text (so "Rorn's lair" is a place); an entry's text and source are each one line, or the edit hook refuses the ledger; each prints once per log part (the log's promise lines since the latest compaction say which), within the part's cap, so one the cap held back prints on a later message. `dmc records edited` refuses an edit of `story/secrets.json` that does not read, or that takes a name out of a secret's `knownBy`, and one of `story/promises.json` that does not read. Nothing in a fresh log, whose resume prints the records next. The canon reminder also counts the people the records name in the message.

**The places** (plan 182, issue #182). After the canon reminder and the rows, and in a fresh log too (made so when the resume read no place record; it reads each since plan 381): for each place with a record in `places/` whose name or an alias is a whole word in the Scene's Location line (outside comments) or in the message, Location first, and whose header is not in the log since the latest compaction, a header `Place, <name> (what play fixed here; add to it only as dmc-update-place says):`; a first line with its name, aliases, parent and kind; its ways, `- to <place>: <direction>, <travel>`, and the ways other records give to it, `- <other>'s record: <name> is <direction>, <travel> from <other>` (a way is written on one record only; names match ignoring case and a leading "the"); `- not here: …`; `- map: …`; when its parent has a record, `- inside: ` and the parent's first line; then as many `- here: …` lines as fit, and `- N more here: dmc recall <name>` for the rest. Each fact has its source. At most 1,200 bytes; a place whose lines before its `here` lines do not fit is due again on the next message. Nothing for a command, a closed campaign or a campaign with no place record.

**The sheet lines** (spec 016 FR-008). After the canon reminder, for everyone named on `game-state.md`'s Present line or in its Combat tracker who has a sheet in `character-sheets/` (not `minor-npcs.md`, a `-history.md` file or a PC's), matched as `dmc size` matches a companion's sheet (whole title, or its first or last word unless that is a title or small word), it prints what their sheet says of them now: the first of `- **Looks**:` or `- **Appearance**:`, `- **Usually found**:`, the first of `- **AC, max HP, speed, saves, senses**:` or `- **Speed**:`, the first of `- **Standing traits that change play**` or `- **Traits**:`, and `- **Items used in play**:`, each whole, outside comments, and only with text after the label. The people come in the order the Present text names them, within 10,000 bytes; one whose lines do not all fit is left out of the header, so a later message tries again. A person is skipped while their lines were printed, or their sheet read, less than 100,000 tokens of context ago in the part of the log after the latest compaction boundary (read from the `Sheets of …` headers and the assistant calls' usage). A read is a Read tool call of their file in `character-sheets/`; for a sheet held in their record (spec 036), also a Read of their `records/<name>.json` in the active campaign, or a Bash or PowerShell call of `dmc records show <campaign> [PERSON ...]` for the active campaign with one of `--card`, `--sheet` or `--all` that picks their record as the command does (every record when it names no one; a call the command refuses is not counted) (spec 049): the resume reads such a sheet that way, so the first message after it does not get the lines again. A person whose sheet has none of these lines is handed to the canon reminder as if the message named them. A minor NPC (spec 055), a row of `records/minor-npcs.json` that the Present text names and who has no sheet, named by their whole name (in any case; a first or last word alone does not count), prints their row as one line, `records/minor-npcs.json | - **Name**: role; trait; attitude: X`, under the same order, cap and skip rules. In a fresh log, with no reply and no compaction boundary (the first message after a `/clear` or of a session, which the resume answers by reading the sheets), it prints no sheet lines and hands on no one (spec 019). Right after a compaction it prints them as before.

```
Sheets of Captain Emmajeen Kole; Pip Vance (what their sheets say now; read the sheet for more):
character-sheets/npc-captain-kole.md | - **Looks**: tired but sharp; dark hair tied back…
character-sheets/npc-captain-kole.md | - **Usually found**: the wall, the gate, the barracks…
```

On Rorn's Landing with four companions present it printed 5,490 bytes (about 1,370 tokens).

**The out-of-character line** (spec 016 FR-011). After the sheet lines, when the message starts (after spaces) with `ooc` in any case followed by a space, a colon or the end, or holds `((` anywhere (an aside in double brackets, as the player options allow), one line: `Out of character: if this says a fact is wrong or asks how someone knew, read the files, open your reply by quoting what they say, for and against, say what you think, propose one fix, and change no file until the player agrees.` Nothing for any other message.

**The sheet-request line** (spec 031 FR-019). Last, when the message holds `sheet` or `sheets` as a whole word in any case and does not start with `/`, one line, about 190 bytes: `Sheets: if the player wants to see one, run `dmc sheet` (the player characters), `dmc sheet --party` (the whole party) or `dmc sheet NAME` and give the path it prints; never type a sheet out.` Nothing for any other message, `bedsheet` included. The phase 1 slip test of #191 found that a plain request for the party's sheets never reached `dmc-character-sheet-update` § Showing a sheet to the player, so the line puts that rule next to the request.

**The cap** (spec 032). The whole output stays within 9,500 bytes: Claude Code (2.1.317) gives the model a longer hook output only as a 2 KB preview and a file path, so the lines after the preview would never be read. The context line, the out-of-character line, the sheet-request line and the rows always print; canon gets what they leave, up to its own 4,000 bytes; the places get what canon leaves, up to their own 1,200 (plan 182); the sheet lines get what is left after that, up to their own 10,000. A part that runs short leaves a whole person or place out, who is due again on the next message.

It never fails: on any error (input that is not JSON, a missing or unreadable log, a canon or sheet that cannot be read) it prints nothing and exits 0; a failure of one part alone still prints the others.

## play

```
dmc play [args...]
```

Starts a play session in the DMC folder (contract `dmc-play.md` of the spec in `specs/003-separate-player-install/`). It does these in order:

1. removes what an earlier update left in the program's folder (`*.old`, `.update-*`), quietly;
2. finds the DMC folder: the current folder if it is one, else the first folder in `dmc.json` that still is. `CLAUDE_PROJECT_DIR` does not choose it (that variable is for hooks);
3. refreshes the folder first if its manifest's version is not this `dmc`'s, or a generated file is missing or differs from the program's copy, printing the refresh's own lines (see [refresh](#refresh)). A hand-edited generated file is put back, and the edited copy is kept in `.dmc/replaced/<stamp>/`;
4. finds Claude Code;
5. starts it in the DMC folder, with this program's folder first on the child's `PATH`, as

```
claude --model sonnet --effort high [args...]
```

with every argument passed on unchanged and last (`dmc play --continue` works, and `dmc play --help` is Claude Code's help). The rules, skills and settings load because the folder is a Claude Code project, so no `--settings` is passed. It waits for Claude Code, ignores Ctrl+C while it runs (Claude Code handles it), and exits with Claude Code's exit code.

On Windows it starts `claude.exe` from the PATH, or failing that npm's `claude.ps1` through PowerShell. It never starts npm's `claude.cmd` through `cmd.exe`, which would re-parse the arguments.

| Message | Exit |
|---|---|
| `dmc play: no DMC folder: run dmc install` | 1 |
| `dmc play: Claude Code (claude) is not on the PATH: install it, then run this again` | 127 |
| `dmc play: only <path>\claude.cmd was found, and dmc does not start Claude Code through cmd.exe: install Claude Code's claude.exe` | 1 |
| the refresh's message, such as `dmc play: cannot write <path>: <reason>` | 1 |

`dmc play` is not refused inside a Claude Code session: it refreshes before Claude Code starts, so there is no session yet.

## install

```
dmc install [--path FOLDER] [--force]
```

Installs `dmc` for the current user and writes a DMC folder (contract `dmc-install.md`). In order:

1. **Refuses first** inside a Claude Code session (`CLAUDECODE` set): `dmc install: cannot run inside a Claude Code session: run it in a terminal`. Nothing is read or written.
2. Removes leftovers of an earlier update from the program folder, quietly.
3. **The folder.** `--path FOLDER` if given; otherwise it asks `DMC folder [<home>/dmc]: ` and Enter takes the default. A leading `~` means the home folder, and a relative answer is relative to the current folder. When standard input is not a terminal (Linux, `curl ... | sh`) the answer is read from `/dev/tty`; with no terminal at all the default is used without asking. On Windows the console is standard input.
4. Refuses a folder that is a file, or inside a checkout of the source repository (a `kit/dm-rules.md` in it or above it), and, before writing anything, a first install over a folder where a file it would write already exists and was not written by `dmc` (it names the first).
5. **The program.** A release build that is not already running from the program folder copies itself and its native libraries (every `*.dll` or `*.so` beside it) there: `%LOCALAPPDATA%\Programs\dmc` on Windows, which is added to the user's `Path` (registry value `Path` under `HKEY_CURRENT_USER\Environment`, kept as an expandable string, followed by a `WM_SETTINGCHANGE` broadcast); `~/.local/share/dmc` on Linux, with the link `~/.local/bin/dmc`. A development build (`0.0.0-dev`) copies itself only with `--force`.
6. **The folder's files.** Writes the generated files and `.dmc/manifest.json` with the same rules as [refresh](#refresh); over a folder that already has a manifest it behaves as `dmc refresh`. Makes `adventures/`, `feedback/`, `modules/` and `rules/` if missing, and writes nothing in them.
7. **Records** the folder in `dmc.json` beside the program (once; order kept): in the program folder when the program was installed or already runs from there, otherwise beside the running build.

```
dmc install: installed dmc 0.2.0 in <program folder>          (only when the program was copied)
dmc install: DMC folder ready at <folder>
dmc install: open a new terminal, then run dmc play            (when the program was copied; on Linux, when ~/.local/bin is not on the PATH:)
dmc install: add ~/.local/bin to your PATH (for example in ~/.profile), then run dmc play
```

At most three lines, and, over a folder that already had a manifest, the refresh's lines (at most two, prefixed `dmc install:`) before the second one. Errors, each one line on stderr, exit 1 unless said:

| Message | When |
|---|---|
| `dmc install: cannot run inside a Claude Code session: run it in a terminal` | `CLAUDECODE` is set |
| `dmc install: <folder> is inside the DMC source repository: choose another folder` | a `kit/dm-rules.md` in or above the folder |
| `dmc install: <file> already exists and was not written by dmc: move it, or choose another folder` | a first install over a foreign file |
| `dmc install: <folder> is a file, not a folder` | the folder is a file |
| `dmc install: cannot write <path>: <reason>` | a folder, the link or a file cannot be written |
| `dmc install: could not add <program folder> to your PATH: <reason>` | Windows, after the folder is written |
| `dmc install: unrecognized arguments: <argument>`, `argument --path: expected one argument` | usage mistakes, exit 2 |

## refresh

```
dmc refresh [FOLDER | --all]
```

Rewrites the generated files of a DMC folder from the copy inside this `dmc`, and nothing else (contract `dmc-refresh.md`). The folder is the one given, or with `--all` every folder in `dmc.json` that is still a DMC folder, or else the folder `dmc folder` finds. For each file of the program's table (`kit/dm-rules.md` is `CLAUDE.md`, `kit/settings.json` is `.claude/settings.json`, `kit/skills/**` is `.claude/skills/**`, `kit/templates/**` is `templates/**`, `kit/migrations/**` is `migrations/**`):

| State of the file | What happens |
|---|---|
| missing | written |
| same as the program's copy | left |
| same as the manifest's hash (an older generated version) | replaced |
| different from both (edited by hand) | copied to `.dmc/replaced/<yyyyMMdd-HHmmss>/<path>`, then replaced |
| in the old manifest, not in the program, unchanged | removed (and the folder it leaves empty under `.claude/skills/`) |
| in the old manifest, not in the program, edited | moved to `.dmc/replaced/` |
| exists, no manifest at all (a first install) | refused, naming it; nothing is written |

The manifest is written last, so an interrupted refresh leaves the old one and the next refresh repairs the folder. Nothing under `adventures/`, `feedback/`, `modules/`, `rules/` or `exports/` is ever written, replaced or removed, whatever the table or a manifest says. Like `install`, it refuses first inside a Claude Code session.

| Output (stdout, at most three lines per folder) | When |
|---|---|
| nothing | nothing to do |
| `dmc refresh: <folder>: <n> files updated for dmc X.Y.Z` | files written, replaced or removed |
| `dmc refresh: <folder>: <n> edited files kept in .dmc/replaced/<stamp>/` | hand edits were kept |
| `dmc refresh: <folder>: <n> campaigns are behind the new rules: ask DMC to bring them up to date` (`1 campaign is behind ... bring it up to date`) | files were updated, and campaigns of the folder are behind the new `migrations/` or have an unfinished migration |

| Message (stderr, exit 1 unless said) | When |
|---|---|
| `dmc refresh: cannot run inside a Claude Code session: run it in a terminal` | `CLAUDECODE` is set |
| `dmc refresh: <folder> is not a DMC folder: run dmc install` | the folder given has no manifest |
| `dmc refresh: no DMC folder: run dmc install` | no folder given and none found |
| `dmc refresh: cannot write <path>: <reason>` | the old manifest stays, so the next refresh repairs the folder |
| `dmc refresh: unrecognized arguments: <argument>`, `a folder and --all cannot be used together` | usage mistakes, exit 2 |

## folder

```
dmc folder
```

Prints the DMC folder `dmc` would use (see [The DMC folder](#rules-that-apply-to-every-command)), one line, exit 0; or `dmc folder: no DMC folder: run dmc install` on stderr, exit 1. The developer skills `close-feedback` and `review-transcript` use it, and `dmc digest` when it is given no `--folder`.

## update

```
dmc update
```

Replaces the installed program in place with the latest release, then rewrites the generated files of every DMC folder (contract `dmc-update.md`; the trust model is in [releases.md](releases.md#how-a-release-is-trusted) and [decisions.md](decisions.md)). In order:

1. **Refuses first** inside a Claude Code session (`CLAUDECODE` set), then a development build (`0.0.0-dev`), before anything is read. Leftovers of an earlier update (`*.old`, `.update-*`) are removed if possible.
2. Reads the latest release of `abaskett3/dungeon-master-claude` from the GitHub API (HTTPS). Its tag is `dmc-vX.Y.Z`. If that is not newer than this `dmc` (compared as numbers), it says so and stops, after refreshing any recorded DMC folder that is not what this program would write.
3. Downloads `SHA256SUMS.txt` and `SHA256SUMS.txt.sig` and verifies the signature (ECDSA P-256 over SHA-256, DER) with the two public keys built into `dmc`; either key is enough. Then downloads the archive for this machine (`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`): 15 seconds to connect, no data for 30 seconds ends it, 10 minutes at most. Its SHA-256 must match both the signed list and the `digest` the API reports for the asset, before anything is unpacked. No setting and no environment variable skips a check or changes the keys.
4. Unpacks into `<program folder>/.update-<random>/`, runs the new `dmc --version` (it must say `dmc X.Y.Z`), swaps the files (each old file is renamed to `*.old`, the new ones are moved in, the program last; a failure moves back what was moved), then runs the new `dmc refresh --all` and passes its lines through. Before the swap nothing has changed. Player files are never touched.

For the tests, `DMC_UPDATE_TEST_ASSETS=<folder>` takes the release from a local folder instead of GitHub: `latest.json` (the shape of the API's answer: `tag_name` and `assets` with `name` and `digest`), the archives, `SHA256SUMS.txt` and its `.sig`. The signature and hash checks still apply.

| Output (stdout) | Exit |
|---|---|
| `dmc update: installed dmc X.Y.Z (was A.B.C)`, then the refresh's lines | 0 |
| `dmc update: dmc X.Y.Z is already the latest` (X.Y.Z is this program's version), then the lines of refreshing any stale folder | 0 |

| Message (stderr) | When |
|---|---|
| `dmc update: cannot run inside a Claude Code session: run it in a terminal` | `CLAUDECODE` is set |
| `dmc update: this is a development build (0.0.0-dev): install a release to update` | a build that is not a release |
| `dmc update: could not reach GitHub: <reason>` | no network, the API or a download fails, stalls or answers with an error (including its limit for requests without sign-in), the answer is not a release, or the latest tag is not `dmc-vX.Y.Z` |
| `dmc update: the latest release has no archive for <rid>` | the release has no archive for this machine |
| `dmc update: release X.Y.Z has no signature: nothing was installed` | the release has no `SHA256SUMS.txt.sig` (or no `SHA256SUMS.txt`) |
| `dmc update: release X.Y.Z is not signed by the DMC release key: nothing was installed` | the signature is invalid or made by an unknown key |
| `dmc update: the download does not match the signed checksums (or GitHub's digest): nothing was installed` | the archive's hash differs from the signed list or the digest, or either does not name it |
| `dmc update: could not unpack <archive>: <reason>` | the archive (whose hash matched) cannot be unpacked |
| `dmc update: the new dmc does not run: nothing was installed` | the new program is missing, fails, or says another version |
| `dmc update: cannot write <folder>: <reason>` | the program folder is not writable, or the swap failed (and was undone) |
| `dmc update: installed dmc X.Y.Z, but the DMC folder was not refreshed: <reason>; dmc play will refresh it` | the new program's refresh failed; the program stays installed |
| `dmc update: unrecognized arguments: <argument>` | usage mistake, exit 2 |

All of them exit 1 unless said.
