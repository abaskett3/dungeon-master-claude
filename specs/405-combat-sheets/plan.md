# Plan 405: combat sheets on the map page, built the same way every time

Issue #417. The PR says `Closes #417`. The approved look: [cleric.png](cleric.png), [fighter.png](fighter.png).

## Goal and done line

The issue's "Done when" list is the done line. In short: the approved layout, combat only, live from `game-state.md`, no number guessed from a sentence, gaps caught by `dmc` and not by the player, one home per number.

## Why it is unreadable today

- A play card's AC, HP, speed, saves and senses are one field, as are its attacks and its limited abilities (`kit/templates/npc-sheet.md:18-20`), so DMC writes each as a sentence. `SheetHtml.Sections` prints each field as written, and the page shows that HTML (`PartyPage.cs`, `["sheets"]`).
- `PartyPage.Tiles` takes the first number of a field: "on the play card; hit dice 10d10" gives a max HP of 10.

No drawing code can lay a sentence out reliably. So the data gets a shape, and the page draws only that.

## The changes

1. **A record may hold `combat`**, one object, the home of a party member's combat numbers. It prints (`RecordSheet.Print`) under the template's labels, an empty field as "none", and replaces the facts and lists of those labels:

   | `combat` | Companion's label | PC's label |
   |---|---|---|
   | `class` | AC, max HP, speed, saves, senses | Class and level |
   | `ac`, `maxHp`, `initiative`, `speed`, `senses`, `resistances`, `notes` | the same line | Armor Class (with `notes`), Max HP, Initiative, Speed, Senses, Resistances… |
   | `saves` (those that differ from the modifier) | the same line | the table's Save row |
   | `attacks`: `name`, `roll`, `damage`, `range`, `note`, `uses` | Attacks | the attack table |
   | `abilities`: `name`, `when`, `text`, `uses` | Recharge and limited abilities | not printed: short forms of Features and traits, which stays |
   | `spells`: `level`, `text`, `uses` | Spells or special abilities | Cantrips; Prepared or known spells |
   | `stats` (Spell save DC 16) | Spells or special abilities | Casting ability, save DC, attack bonus |
   | `items` | Items used in play | not printed: Inventory stays |

   Every other label stays a fact. `uses` names a part of Class resources or Spell slots left in `game-state.md`, where counts stay. Scores stay the facts `STR` to `CHA` (`CheckedKeys.cs`). So `dmc sheet`, its check, the hook's sheet lines and `dmc size` still find every label. Files: new `PersonRecords/Combat.cs`; `RecordFiles.cs:17` and `Parse`; `RecordModel.cs`; `RecordRules.cs`; `RecordSheet.cs`; `RecordText.cs` (`dmc records show`); `SequelDigest.cs` (`UnitLists`: a closed campaign's `combat` is counted).
2. **Bad data is refused as it is written**, by the `dmc records edited` hook: an unknown key, a missing `ac` or `maxHp`, a `when` that is not Action, Bonus action, Reaction, Any time, On a hit or On a miss, or a text too long (an ability 160 characters, a note 60), so no paragraph returns. A replaced fact still beside `combat` is a note at the edit, since a move takes several edits, and a finding of `dmc records check` and the migration. A missing score or speed is allowed, and the page shows a dash.
3. **The page** (`PartyPage.cs`, `MapPage.cs`; `SheetExport.PartyRead` gains the record).
   - `live-party.js` gets `combat` as data, with the live HP, slots, resources, conditions, concentration, exhaustion and death saves. One function draws the approved layout, under the map and on the Sheets tab. Abilities with one `uses` and different `when`s get a section of their own (a fighter's maneuvers).
   - `Parts` also reads "X ready" as 1 of 1, and "X used" or "X spent" as 0 of 1. A resource nothing names still shows by name. "Out of combat" spells are left off.
   - The party cards lose Gold, Consumables and "History and notes". The stat tiles and the printable sheet leave the page.
   - A member with no `combat` gets name, HP and live resources in the same layout, and "The rest is being written." Never the old page.
4. **A gap is DMC's to fix, not the player's.** `dmc redraw` (the Stop hook) exits 2, as for a refused map, when a page exists and a Party status block has no readable `combat`, and tells DMC to write it as `records-format.md` says and end its turn without a word. A block that matches no one sheet, or a Markdown sheet, is named with that as the reason. Only at standard 23 or later; once a turn (`stop_hook_active`), and again each turn until fixed. `dmc records check` lists a `uses` that names nothing.
5. **The page's own file stays current.** `live.html` is written only when a map is drawn (`MapRedraw.Draw`). `dmc redraw` rewrites it when it differs from the program's, and the new page reloads itself on a later version. A tab open during this first update needs one refresh by the player; the release notes say so.

## The simpler way considered

- **Restyle the page only.** The sentences stay, and so does the complaint.
- **Cut the sentences up in code.** Each sheet phrases things its own way ("breath 4 a long rest", "Second Wind (4: bonus action"). It would go wrong without anyone knowing, as the tiles do now.
- **Add `combat` beside the sentences.** Less to migrate, but two copies of a number drift apart (Core 1), and every resume reads both.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes. `records-format.md`: about +1,500. `dmc-character-sheet-update/SKILL.md`, `dmc-new-campaign/SKILL.md:90` and both templates, which name the replaced labels: about +300 together.
- A resume reads records whole. One companion's `combat`, drafted from the sheet, is 3,148 bytes, and the lines it draws on are 3,040 (`wc -c`, `grep`; personal files, so not here). The build measures the migrated copy with `dmc size` and puts the tokens in the PR.
- Install and update gain no step.

## Migration (Development 2)

`023-combat-sheets.md`, `touches: [records/, game-state.md]`, check `combat-in-place`. How to fill `combat` is in `records-format.md`, its one home. For each party member: write `combat` from the sheet's own lines, never from the rulebook; split an NPC's line of scores into six facts; move what does not fit (where an AC comes from) to Traits or Features and traits; remove the replaced facts; name resources in `game-state.md` so each `uses` matches.

`dmc campaign verify` counts whole lines, so one dropped number inside a line would pass. `combat-in-place` therefore also lists each number of a removed fact that is nowhere in the new record (`CheckInput.Old`, `New`). The migration takes a backup first, as every one does. Until the player accepts it, the page shows the short form of change 3. A sequel copies `combat` with the record; from a campaign closed before this, the Stop line asks for it on the first turns.

## Tests and documents

- `Combat`: each rule. `RecordSheetTests`: a companion and a PC with `combat` pass `SheetCheck` with no finding. `SequelDigest`, `RecordText`.
- `PartyPageTests`: live counts, "ready" and "spent", a resource nothing names, no spoiler or non-combat field in the data, no `combat`.
- `MapPageTests` (Playwright): both approved sheets from fixtures, each value in its place, no sideways scroll at 1,100 and 390 pixels, a count that follows `game-state.md`.
- `RedrawTests`: each case of the Stop line; a stale `live.html`. `MigrationChecksTests`: a dropped number fails.
- By hand, before asking for a merge: the migration on a copy of the player's campaign, all six sheets drawn and looked at.
- `.docs/`: dmc-reference, campaign-files, architecture, user-guide, decisions, roadmap.

## Decisions taken

- `combat` has no `source`: it is the present numbers, and History says when they changed.
- This replaces parts of plans 394, 396 and 404: the printable sheet, the tiles and the "needs a fix" note on the page, and, for this one gap, the rule that the party's part never interrupts a reply.
- Built here, because the player's campaign runs on DMC. Dungee gets it as its own change afterwards.

## Decisions left for the maintainer

None beyond the OK on this plan, which includes the one-time conversion of the campaign's sheets.
