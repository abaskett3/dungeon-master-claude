# Plan 394: Party and Sheets tabs on the map page

Issue #395. Branch `394-companion-tabs`.

## Goal and done

Goal: the map page (`maps/live.html`) keeps the map as its default view and gains a **Party** tab and a **Sheets** tab, dark only, filled by `dmc` from the campaign files, never by the model.

Done when:
- `dmc redraw` (the Stop hook) writes `maps/live-party.js` when the page exists and the file is missing or older than `game-state.md`, a sheet or a record, and only when its content changed; nothing else writes it. No skill or `kit/dm-rules.md` change.
- The page opens on the Map tab. The tab bar appears only once `live-party.js` has loaded, so a page without it looks as today.
- The Party tab shows even when no block names a sheet. It shows, per `### ` block under `## Party status`, the template's fields only, with an HP bar when HP reads `N / M`. The Sheets tab shows each party sheet with the same boxes `dmc sheet --party` prints, restyled dark.
- A test shows Secrets, What they know, the Combat tracker and "With the party, not in it" never reach `live-party.js`.
- A sheet that fails the check is left off the Sheets tab with one line saying so; `dmc redraw` never exits 2 for anything about this file.
- The chosen tab and each tab's scroll survive a redraw, and a map redraw while another tab shows places the turn-order box right on return.

## Changes

1. **`src/Dmc.Cli/Sheets/SheetExport.cs`**: add `internal static PartyRead Party(string dmcFolder, string campaign)` from `Run`'s pieces (`SheetFiles` :134, `PartyBlocks` :143, `RecordIndex.Build` :58, `Read` :237). It returns the blocks, the members' `CharacterSheet`s and the names it skipped, and never throws for a block: where `Choose` (:187) throws for no sheet (:206) or two (`Match`, :166), it puts the name in `skipped`. `Run` is unchanged.
2. **`src/Dmc.Cli/Sheets/SheetHtml.cs`**: move the per-sheet loop of `Page` (:36-56) into `internal static string Sections(sheets, string asOfLine, bool history)`, which `Page` calls with its "As of … · exported …" line (:34-35) and the page calls with "As of …" alone. Same escaping (`SheetMarkdown`), same allow-list (`SheetLayouts`).
3. **New `src/Dmc.Cli/Maps/PartyPage.cs`** (about 100 lines): `Data(string campaign, DateTime now)` builds `dmcParty({stamp, asOf, party:[{name, fields:[[label, value]]}], sheets, skipped})`: `party` holds only `SheetLayouts.PartyLabels` (`SheetLayouts.cs:84`) per block, each value through `SheetMarkdown.Inline`; `PartyBlocks` already leaves out "With the party, not in it" (`SheetExport.cs:146`); `sheets` is `SheetHtml.Sections` of the members whose own `SheetCheck.Run([sheet])` (`SheetCheck.cs:18`) finds nothing; `skipped` names the rest. JSON through `PyJson.Dumps` as `MapPage.Data` does (`MapPage.cs:36`). `Stale(string campaign)`: true when `live-party.js` is missing, or `game-state.md`, any `character-sheets/*.md` or any `records/*.json` is newer, by modification time as `MapRedraw.Pending` does (`MapRedraw.cs:50-80`); an earlier campaign's records are not watched (accepted). `Write` compares the new text, less its stamp, with the file's and writes with `MapPage.WriteText` only when they differ.
4. **`src/Dmc.Cli/Commands/RedrawCommand.cs:85`**: after the map step, when `MapRedraw.CampaignFolder(Root)` (`MapRedraw.cs:86`) gives a campaign whose `maps/live.html` exists and `PartyPage.Stale` is true, write it; every failure is silent, never a line or exit 2, before the `if (active)` at :104. Update `Summary` (:60) and the remarks (:8-45).
5. **`src/Dmc.Cli/Maps/MapPage.cs`** (the `Shell` at :49): a slim tab bar (Map, Party, Sheets), hidden until `dmcParty` first runs; `#party` and `#sheets` panes; `poll()` (:139) also loads `live-party.js`; `dmcParty` redraws only on a new stamp and keeps each pane's scroll, as `dmcMap` keeps the panel's. Dark only, from `@BG@`, `@INK@`, `@MUTED@`, `@FONT@`; rounded cards, an HP bar, the sheet's boxes as a grid. `#panel` (the long turn order) shows only on the Map tab; `placePanel` reads the map's on-screen box (:127-136), which is empty while hidden, so returning to Map calls `placePanel()` and restores the saved scroll. `#map`'s `height:100%` (:58) and the panel's `innerHeight - top - 32` (:134) leave room for the bar.
6. **`src/Dmc.Cli/Campaign/CampaignFiles.cs:60`**: add `maps/live-party.js` to `DerivedFiles`, so the checks for play since a backup or close skip it (backups still carry it, :67-68); its doc (:56-58) says where this one comes from. **`kit/templates/adventures.gitignore`**: add `/*/maps/live-party.js` after line 22; `AdventuresGitRulesTests.TheIgnoredMapFilesAreTheDerivedFiles` (:95) keeps the two in step.

## The simpler way considered

- **The party in `live-data.js`.** One poll, but a party change would redraw the map, and its keys are pinned (decisions.md, "A long map panel scrolls", Rejected).
- **Link `dmc sheet --party`'s page.** A white print page outside `maps/`, only as fresh as DMC's last export.
- **Also write it from `dmc map`.** The hook follows every `dmc map` in play.
- **Party tab only.** The sheets tab is mostly steps 1-2, reusing what exists.

## Cost (Development 1)

`kit/dm-rules.md` and every skill: 0 bytes. `kit/templates/adventures.gitignore`: +25 bytes, never read in play. The model never reads `live-party.js`; `dmc size` unchanged. Time, not tokens: `game-state.md` changes in most replies, so most Stop hooks will read every sheet and record, check them and build the HTML (unverified how long; the build measures it on a copy of a real campaign and reports it in the PR, and caps nothing unless it is over 200 ms). No install step or dependency (Development 3).

## Migration (Development 2)

None: no campaign file changes shape, and `live-party.js` is derived. An older open tab never loads it. A player keeping `adventures/` in git has the old `.gitignore` (user-guide.md:364-375), so the file shows untracked until they add the line; the release notes say so.

## Tests

- `tests/Dmc.Tests/Map/PartyPageTests.cs` (new): fields and HP (`0 / 0 (temp 0)`, `game-state.md:24`, makes no bar); a block with no sheet, and a party with no sheets at all, still in `party`; an unchanged campaign leaves the file untouched; Secrets, What they know, the Combat tracker's rows and "With the party, not in it" absent; a sheet off its template in `skipped`, not `sheets`; `Stale` true after editing each source, false otherwise.
- `tests/Dmc.Tests/Map/RedrawTests.cs`: writes `live-party.js` when `game-state.md` changes and a page exists; not without a page; not in a closed campaign; a broken sheet exits 0 with no output.
- `tests/Dmc.Tests/Playwright/MapPageTests.cs`: no tab bar without `live-party.js`; Map is the default; Party and Sheets show their content; the tab and scroll survive a redraw; a map redraw while Party shows, then Map: the turn-order box in place. The tests write `live-party.js` themselves, since they draw in a folder with no campaign (`MapPageTests.cs:47-50`). Through `TestEnv.Need`, as now (Development 7).
- The `dmc sheet` tests, unchanged, still pass.

## Documents

`campaign-files.md` (layout :61, the map files :372), `dmc-reference.md` § map (:158), § redraw, and the derived-file lists (:544, :645), `user-guide.md` (the map section :160-166 and the git section :383), `architecture.md` (:50 diagram, :75 the redraw, :111 `DerivedFiles`), `decisions.md` (new entry), `roadmap.md`. XML doc comments on every new or changed member.

## Decisions taken

- A separate file, written only by the hook, only on a change.
- Only template fields on the Party tab, so a free note cannot carry a spoiler.
- The tab bar waits for the data, so existing map tests see no change.
- Party problems are silent: the page must not interrupt play.
- HP is the only bar; slots and resources print as written.

## For the maintainer

1. **"With the party, not in it."** Recommend leaving it off: free text no allow-list covers. The issue listed it.
2. **The page still opens only once a map is shown** (`MapRedraw.NeedsOpening`, `MapRedraw.cs:100`). Recommend a follow-up issue for opening it at resume, since that changes when a tab appears.
