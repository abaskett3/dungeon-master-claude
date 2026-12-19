# Plan 396: map page redesign

Issue #401. Branch `claude/project-thread-saydr2`. 396 follows `395-close-feedback`.

## Goal and done

Goal: the Map tab becomes the one screen watched in play, as the mockup shows: key left, map centre, creatures right, the party's cards in a sideways strip under them, the selected member's sheet under that. The Party tab goes; Sheets stays.

Done when:
- The page has two tabs, Map (default) and Sheets.
- The key, turn order and "On the map" list are page elements. `dmc map --png` draws the same pixels as today.
- A click on a token, a row or anywhere on a party card selects that creature everywhere. The strip scrolls just enough to show the selected card whole, and the page does not scroll.
- Each card shows every field the Party tab shows today, plus AC. The sheet under the strip uses `dmc sheet`'s allow-list, and a sheet that fails the check shows today's one-line note.
- A test shows Secrets, What they know and the Combat tracker reach neither data file. `dmc redraw` never exits 2 for the page.

## Changes

1. **`src/Dmc.Cli/Maps/SvgDrawing.cs`**
   - `ShownEdges` (now :451-458) and `Drawn` (now :581) become helpers that `Render` and `MapPage.Data` share (Development 6).
   - `Render` (:437): the root `<svg>` (:720-722) gains `data-grid="X Y W H"`: the grid with its coordinate labels, from `x0 - Gutter - 12` (room for 3-digit row numbers drawn at `x0 - 8`, :521; the margin is unverified) to the right labels, `y0 - Gutter` to `y0 + mapH + Gutter`. The page crops its `viewBox` to it. The `<g data-panel>` wrapper (:710-714) goes: nothing reads it.
   - The map token's `<g opacity>` (:405) gains `data-token="ID"` when `legendScale` is null. Tokens folded into a "+N" badge (:337) have none: they are selected from the list.
   - New `Swatch`: `Tile` (:166) at 18 px in its own `<svg>`, for the HTML key.
2. **`src/Dmc.Cli/Maps/MapPage.cs`**
   - `Data` (:24) takes the `MapModel` and adds one key, `map`. It holds `notes`, `edges` (`ShownEdges`), `scale`, `north`, `tokens` (`id, name, kind, color, cell, note, down, drawn`), `turn` (initiative ids), `current`, and `key` (name, swatch). Texts escaped with `Py.HtmlEscape`; the four keys stay (`MapCommandContract.cs:107`).
   - `Shell` (:50): the new layout. Top bar (Map, Sheets, as-of line); scene header (notes cut to two lines, More); three columns (key, map card, list); strip; sheet. The map card crops the SVG to `data-grid`, edge captions on its sides, scale and compass in a corner. Columns stack below ~1000 px. `#panel`, `splitPanel` and `placePanel` (:158-197) go.
   - HP bars: current HP coloured as today, then temp HP in blue, both over max + temp.
   - Selection lives in the page script. `select(id)` rings `g[data-token]`, highlights row and card, fills a detail card above the list, shows that member's sheet, and scrolls the strip with `scrollTo` by the gap between the card's and the strip's `getBoundingClientRect()`, only when the card sticks out (smooth unless reduced motion), never `scrollIntoView`, which scrolls the page. The selection survives a redraw by id. The first selection is the PC token.
   - Token to card: a token links to the one card whose block name, sheet title or sheet file name equals its `name`, or has its `name` as a word, quotes stripped, ignoring case. Two matches or none: no link (no HP bar, card or sheet). It follows `SheetExport.Names` (:224); tokens use short names.
3. **`src/Dmc.Cli/Sheets/SheetExport.cs`**: `PartyRead` (:17) gains the matched sheet per block (null when none), from the match `Party` already does (:101-106). No record read is added.
4. **`src/Dmc.Cli/Maps/PartyPage.cs`** `Data` (:47), per member:
   - `fields` and `hp` as today. `hp` already holds temp HP (`HpPattern`, :22); today's bar ignores it.
   - `parts`: Spell slots left and Class resources split on `;` and `,`. A part reading `LABEL N / M` (M at most 12) becomes pips. Any other part ("Cold Breath ready") becomes a chip.
   - `ac`: the first `\d+` of the sheet's Armor Class (PC, `SheetLayouts.cs:210`) or of its AC, max HP, speed, saves, senses (NPC, :288). Both are allow-listed play-card fields. None: no badge.
   - A field's sub-list (Gold's history, say) folds under the card's "History and notes" button.
   - `sheets` becomes one HTML per member (`SheetHtml.Sections` of that sheet alone), and `notShown` stays. The note shows in the sheet area when the selected member's sheet failed.
5. **`src/Dmc.Cli/Sheets/SheetHtml.cs`**: content unchanged. The page's CSS restyles it as dark cards. The page script folds boxes reading `none` or `not recorded` into one "Not recorded: ..." line.
6. **`src/Dmc.Cli/Maps/MapRedraw.cs:127`** passes `model`. **`Commands/RedrawCommand.cs:46, :122`**: the doc comments name the strip and sheet, not the Party tab.

## The simpler way considered

- **CSS only on today's page.** It cannot move the key or list out of the picture.
- **A second SVG without the panel.** Decision "A long map panel scrolls" rejected it (it doubles the file).
- **Stat tiles parsed from the sheet, as the mockup draws them.** Left to the maintainer (question 1).

## Cost (Development 1)

`kit/dm-rules.md` and every skill: 0 bytes, no kit file changes. The model never reads the page, so `dmc size` is unchanged. `live-data.js` grows by `map` and `live-party.js` by `parts` and `ac`. Measured on `FightFixtures` in the build (unverified now). No added read per redraw, and no install step or dependency (Development 3).

## Migration (Development 2)

None. No campaign file changes shape, and both data files are derived and git-ignored.

## Tests

- `Map/MapPngTests.cs`: the PNG is byte-identical with and without `data-grid` and `data-token`, as :50 does today for `data-panel`. That test and `MapLibraryTests.cs:584-594` change from `data-panel` to the new attributes.
- `Map/MapCommandContract.cs`: keys gain `map`. `Map/MapPageDataTests.cs` (new): tokens, turn, current, edges, key; `drawn: false` outside the view; escaping.
- `Map/PartyPageTests.cs`: `parts` gives pips for `Second Wind 3 / 3; Action Surge 1 / 1` and a chip for free text. `ac` comes from a PC and an NPC sheet. `NothingASheetLeavesOutReachesThePage` (:69) also covers `live-data.js` and the new fields.
- `Playwright/MapPageTests.cs`: `ALongPanelScrollsAndTheMapKeepsItsSize` (:128), `ThePanelKeepsItsScrollPositionAcrossARedraw` (:154) and `AMapRedrawnOffTheMapTabPutsThePanelBackOnReturn` (:281) are deleted. `TheTabsShowTheMapFirstThenThePartyAndTheSheets` (:225) and `ThePickedTabAndItsScrollSurviveARedraw` (:259) are rewritten for two tabs. New tests:
  - the key and the list are HTML;
  - a click on a token, a row and a card selects in all three;
  - with the strip scrolled right, selecting the first card shows it whole, and the reverse, with `window.scrollY` unchanged;
  - a redraw keeps the selection;
  - temp HP draws a blue segment;
  - the sheet and the failed-check note show;
  - with no `live-party.js` the page shows the map alone.
  Through `TestEnv.Need` (Development 7).

## Documents

- `campaign-files.md`, `dmc-reference.md` § map and § redraw, `user-guide.md`, `architecture.md`, `roadmap.md`.
- `decisions.md`: a new entry, and "A long map panel scrolls" marked superseded.
- XML doc comments on every new or changed member.

## Decisions taken

- The PNG keeps the panel; the page crops it out. One drawing.
- Tokens link to members by name; no new map field.
- Pips only where text reads `N / M`, chips for the rest, so nothing is lost.
- AC comes from the sheet's own allow-listed field. "Ready abilities" are the chips.
- No zoom buttons and no daylight bar (it would parse the Scene's free text).
- Temp HP is a blue bar segment (the maintainer, 2026-12-18).

## Questions for the maintainer

1. **Sheet layout.** Recommend today's boxes restyled as dark cards, empty ones folded. The mockup's tiles need parsing an NPC's free-text AC, max HP and speed box, which guesses; PC tiles could come later.
2. **Sheets tab.** Recommend keeping it, as in the mockup: it shows every sheet at once for reading between fights.
3. **First selection.** Recommend the PC, so the strip and the sheet are never empty on load.
