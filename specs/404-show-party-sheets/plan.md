# Plan 404: a layout problem never hides a party member's sheet

Issue #415. The PR says `Closes #415`.

## Goal and done line

The player sees every party member's sheet, whatever its layout (Core 2), and DMC learns of a layout problem from a check it already runs. Done when:

1. A record's fact and list under one label, in one section, print as one line with both texts, and `dmc sheet --check` has no finding for them.
2. A party member's sheet with findings shows on the map page, without the lines the layout has no place for, with a note under its name.
3. Nothing the layouts leave out today reaches the page.
4. `dmc records check` names each finding of the party's sheets.

## What the player's campaign shows

`dmc sheet --check NAME` of the released 0.15.0, on a copy of the campaign's party records and `game-state.md` (2026-12-28 and 29; personal files, so not in the repository): 21 findings on five sheets. 17 are "two X lines: merge them", each a fact and a list with one label. The other 4 are labels the template lacks: "Draconic he drops in", "With Tam", "Growth", "Earlier numbers". With the pairs joined by hand in the copy, only those 4 are left and three of the five sheets pass.

## The changes

1. **`src/Dmc.Cli/PersonRecords/RecordSheet.cs`, `Body`** prints a fact (`:199`) and a list (`:209`) as separate lines. A list whose name is a fact's in the same section is joined to the fact's line instead, the fact first, through `Joined`, which already joins a list's entries and places their source marks. Two lists stay as they are: the one named as its section, which prints bullets, and `Attacks` in `Combat`, which prints the table. A list joins only a fact that printed a line: with an ability table, a score has none (`:198`), so a list named `STR` still prints alone.
   - This is the one home of the print, so `dmc records show`, the resume's measure, recall, lookup and the hook's sheet lines get the joined line too. The hook's lines (`SheetReminder.FieldLines`: looks, traits, items and the like) and `CharacterSheet.Field` take the first line of a label, so today they miss the list's text; they stop missing it.
   - Added in the code review: an NPC's six scores, kept as a fact each in `Stat block` as `records-format.md:69` shows, print on the template's one line, so the check and the page take them; and `SheetReminder.HasValue` matches a label in any case, since a joined line keeps the fact's spelling.
2. **`src/Dmc.Cli/Maps/PartyPage.cs`, `Data`** (`:84`) keeps only sheets with no finding. It keeps every sheet that has a kind and at least one section of its template instead. A new list, `partial`, holds the index in `sheets` of each kept sheet that has findings. `failed` and `notShown` stay for the rest: a companion's sheet of no known kind, or a file that is no sheet at all (a `pc-*.md` always has a kind, `SheetExport.cs:295`).
   - The page is still safe by construction: `SheetHtml.Content` reads only the boxes of `SheetLayouts.Of(kind)`, so an unknown section or label is never read. A missing or blank field prints `none`, which the page already folds into "Not recorded" (`MapPage.cs:573`).
3. **`src/Dmc.Cli/Maps/MapPage.cs`**
   - A partial sheet, under its tiles and on the Sheets tab, says: "Something may be missing here, because this sheet's layout needs a fix. Nothing is lost from the files: ask DMC to fix it." It holds for a line left off and for a blank field. Data with no `partial` (written by 0.15.0) counts as none.
   - The two "needs fixing first" messages (`:558`, `:623`), now rare, say: "Not shown yet: <name>. Nothing is lost from the files: ask DMC to fix the sheet's layout."
4. **`src/Dmc.Cli/PersonRecords/RecordCheck.cs`, `Records`** adds a `sheet-layout: <finding>` line for each finding of `SheetCheck.Run` on `SheetExport.Party(...).Sheets`. Each finding already says what to do. At most 12 lines, the last saying how many more, as `dmc sheet` caps the same findings (`SheetExport.Capped`): one bare sheet can have over 30. Warnings are left out: they do not stop a sheet.

`dmc sheet` still refuses to write a printed page from a sheet with findings: DMC runs it, reads why, and can fix it there.

## The simpler way considered

- **Only join the lines (change 1).** Two of the five sheets would stay hidden, and the next unknown label would hide another.
- **Only show partial sheets (2 and 3).** The page would drop the second of two lines with one label, such as a companion's second attack line, and the hook's sheet lines would still miss it.
- **Let `SheetCheck` accept unknown labels.** Then nobody is told that a line never reaches the player.
- **A new step in the full save** that runs `dmc sheet --check --party`: more words in a skill, and one more command each save, for what change 4 gives.

## Cost (Development 1)

- `kit/dm-rules.md` and every skill: 0 bytes. No kit file changes.
- A resume reads a record's JSON, not its print, so its size does not change. The hook's sheet lines grow by the list text they missed. Their cap stays, but it leaves out a person whose lines do not all fit (`SheetReminder.cs:234`), so in a full scene someone may wait for a later message.
- `dmc records check` prints at most 12 more lines, at a full save, a rewind and migration 010, and each costs an edit once: 4 for the campaign above.
- Install and update gain no step (Development 3).

## Migration (Development 2)

None. No campaign file changes shape, and every record that reads today still reads. `live-party.js` is derived. After an update the new data comes with the next change to a party file (`PartyPage.Stale`), and the new page with the next map drawn (`MapRedraw.cs:129`) and a refresh of the open tab. Until then an old page shows the sheets without the note, and a new page still reads old data.

## Tests and documents

- `RecordSheetTests`: a fact and a list with one label, with and without sources, on the card and in a section; `Attacks` in `Combat` still a table; a list named as its section still bullets; a list named `STR` beside the ability table still prints.
- `RedrawTests.APartyProblemIsSilentAndAClosedCampaignGetsNoTabs` must still pass: its `pc-pip.md` is no sheet at all.
- `PartyPageTests`: `ASheetOffItsTemplateIsNamedNotShown` becomes a sheet that shows and is `partial`; one with an unknown label and an unknown section, each holding a spoiler word that must not reach the file; an `npc-` sheet of no known kind stays `failed`.
- `RecordCheckTests`: a `sheet-layout` line for a party member, none for someone outside the party, none for a clean party, and the cap.
- `MapPageTests` (Playwright): the note on a partial sheet, in both places; the new wording for a sheet not shown; data with no `partial`.
- `.docs/`: dmc-reference (`dmc redraw`, `dmc records check`), architecture if it names the rule, decisions, roadmap. In code, the comments that say a shown sheet has passed the check: `PartyPage.cs:75-78` and `:214`, `SheetHtml.cs:144`.

## Decisions taken

- **Unknown labels are left off, not printed**, though the feedback asked for them: a label the layout does not know may hold a spoiler (the same feedback had a "Secrets" section on the player character's sheet, moved by hand before the count above).
- **This replaces part of plan 394's decision** "a sheet off its template is left off and named" (`.docs/decisions.md`, § The map page gains Party and Sheets tabs). Its aim, that one bad sheet never blocks the rest, stays.
- **Reported at the full save, not at each edit**: the player no longer loses anything meanwhile, and an edit refused for a label would stop play.
- **`records-format.md:77` ("A key is any words") stays.** A record may hold any key; only the page needs the template's labels, and the check says where to move one. A sentence there would add words to a skill for what the check does.

## Decisions left for the maintainer

None beyond the OK on this plan.
