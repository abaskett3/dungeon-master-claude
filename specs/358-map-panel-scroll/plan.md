# Plan 358: the map page's side column scrolls on its own (issue #379)

## Goal and done line

On `maps/live.html`, the panel to the right of the grid (turn order, "On the map", key) scrolls in its own box when it is taller than the window, and no longer shrinks the map. Done when:

1. With 25 creatures in the turn order, the grid is drawn at full size (at the test's 1600x1200 window, `MapPageTests.cs:42`, the main SVG's on-screen width equals its `width` attribute), and the panel box scrolls (`scrollHeight > clientHeight`). Playwright test.
2. With a short panel the page is as today: the existing `ThePngIsTheSameSizeAsTheSvg` and `TheSvgAndTheTooltipsRender` pass. They do because the standard scene's panel is shorter than its map; a scene whose panel is taller would crop the main SVG and so needs its own test (line 1), not this one.
3. The panel's scroll position survives a redraw. Playwright test.
4. `live.png` is unchanged, pixel for pixel. Unit test.
5. An old `live-data.js` (no group) draws as today: the hand-written SVG of `MapPageTests.cs:103-108` already is one.

## Why it happens

The panel is in the one SVG, right of the map (`src/Dmc.Cli/Maps/SvgDrawing.cs:458-462`), from `top` (`:476`, `:634`); the SVG is as tall as the taller of the two (`:706`), and the page scales it to fit (`src/Dmc.Cli/Maps/MapPage.cs:59`).

## The changes, file by file

**`src/Dmc.Cli/Maps/SvgDrawing.cs`, `Render`.** Wrap the panel's elements (the headings and entries added from `:631` to `:702`; not the divider line at `:704-705`) in one `<g data-panel="X TOP BOTTOM MAPBOTTOM">`, where X is `leftW + 5` (just right of the divider; the TURN plate starts at `panelX - 6 = leftW + 12`, `:663`), TOP is `top`, BOTTOM is `py + Pad - 7` (the panel's own bottom, as in `:706`) and MAPBOTTOM is `mapBottom` (`:629`). The elements are collected in `@out` (`:463`), so the index of `@out` is saved before `:631`, and after `:702`, if anything was added since, the opening tag is inserted at that index and `"</g>"` appended. An empty panel adds no group and draws as before. A `<g>` with no transform or style should draw nothing of its own (unverified; test 4 checks), so the SVG renders the same and `live.png` (from the same string, `MapRedraw.cs:114`, `MapPng.cs:16-22`) is pixel-identical: test 4 checks it rather than assuming it.

**`src/Dmc.Cli/Maps/MapPage.cs`, `Shell`.** Add a `<div id="panel">` after `#map` (`:66`), styled `position: fixed; overflow-y: auto; overflow-x: hidden`. In `dmcMap` (`:72-84`), after `innerHTML` is set:

- Find `#map svg > g[data-panel]`. If there is none (an old data file, or no panel), hide `#panel` and stop: the page is as today (done line 5).
- If the panel already fits beside the map (`BOTTOM <= MAPBOTTOM`), leave the group where it is and hide `#panel`: the page is as today (done line 2).
- Otherwise move the group into a new `<svg viewBox="X TOP W H">` (made with `createElementNS`) in `#panel` (W = SVG width − X, H = BOTTOM − TOP), and set the main SVG's `viewBox` and `height` to end at MAPBOTTOM. The map now fits the window on its own.
- Place `#panel` from the main SVG's bounding box and its scale `s` (rendered width / viewBox width): left at `box.left + X·s`, top at `box.top + TOP·s`, width `W·s` with `scrollbar-gutter: stable` so the scrollbar sits inside the SVG's right `Pad` (`SvgDrawing.cs:462`) rather than past the window's edge, height down to the window's bottom less room for `#stamp` (fixed bottom-right, `MapPage.cs:60-62`), so the stamp never covers the last entry. The panel's SVG is `W·s` wide, so its text is the size the map's text is. Redo the placement on `resize`.
- Keep `#panel.scrollTop` across redraws: read it before `innerHTML` is replaced, write it back once the new panel is shown and sized (a hidden box loses it) (done line 3).

The tooltips (`<title>` in each panel token, `DrawToken`, `SvgDrawing.cs:405`) move with the group, so they keep working. `#stamp` stays fixed bottom-right (`MapPage.cs:60-62`), above the panel box.

**No change** to `MapPage.Data`'s payload (keys pinned, `MapCommandContract.cs:107`), `MapPng`, or `MapRedraw`, which rewrites the page on every draw (`MapRedraw.cs:120`).

## The simpler way considered (Development 8)

- **CSS only.** The panel is inside the one SVG, so CSS can only scroll the whole picture, map included.
- **Two SVGs from `Render` plus the full one for the PNG.** Doubles the data file, changes the payload keys and splits `Render`'s layout.
- **The SVG twice in the page, cropped by two `viewBox`es.** No `Render` change, but every tooltip would be doubled (`MapPageTests.cs:81` counts them).

## Cost count (Development 1)

0 bytes: no kit file changes (`kit/dm-rules.md`, skills, templates untouched). The model never reads `live.html` or `live-data.js` (it runs `dmc map` and tells the player the tab updates, `kit/skills/dmc-draw-map/SKILL.md:99`); `live-data.js` grows by the one `<g data-panel="…">…</g>` pair, about 40 bytes. `dmc size` is unaffected (no resume file changes).

## Migration (Development 2)

None. The page files are redrawn every time (`MapRedraw.cs:114-120`) and git-ignored (`kit/templates/adventures.gitignore`). An old page ignores the group; the new page given an old `live-data.js` finds none. Both draw as today.

## Tests

- `MapFixtures`: a new builder for a crowded scene, a larger room (the goblin hall has 24 floor cells, `MapFixtures.cs:35-39`, and a token on a wall is refused) with 25 tokens, all in `initiative`.
- `MapPageTests` (Playwright): new `ALongPanelScrollsAndTheMapKeepsItsSize` (the crowded scene; the main SVG at its full width, the panel box scrolls, and each creature's tooltip is in the page twice, not four times, across `#map svg` and `#panel svg`); new `ThePanelKeepsItsScrollPositionAcrossARedraw`; `ThePageUpdatesWhenTheDataFileIsRewritten` also checks `#panel` is hidden for its group-less SVG. `TheSvgAndTheTooltipsRender` is unchanged: in the standard scene the panel does not move.
- `MapPngTests`: new `ThePanelGroupDoesNotChangeThePng`: the PNG of a map with a turn order equals, byte for byte, the PNG of the same SVG with the `<g data-panel…>` and its `</g>` removed.
- `MapLibraryTests`: the group is present once, with four numbers, on a map with a panel, and absent on one with no initiative, tokens or key.

## Documents

- `.docs/user-guide.md` § the map (`:150`, the Turn order bullet): the panel scrolls on its own when it is longer than the window.
- `.docs/dmc-reference.md:137`: `live.html` shows the panel in its own scrolling box when it is taller than the map; `live.png` is unchanged.
- `.docs/decisions.md`: the layout (one group marked in the SVG, moved by the page) and why; the turn plate is not scrolled into view (below).
- `.docs/roadmap.md`: a row for #379, "Done, to be released" (it changes the binary: `live.html` is built into `dmc`).
- XML doc comments on `Render` and `Shell`; comments on the script's new steps.
- `kit/skills/dmc-draw-map/SKILL.md` describes how to draw, not the page's layout, and `map-format.md:92-94` says the turn order is "beside the grid" in `live.html` and `live.png`, which stays true: no kit change.

## Decisions taken

- **Scale:** the panel is shown at the map's scale, so a short panel looks as today and text sizes match (issue question 2, as recommended).
- **Only a panel taller than the map moves;** a shorter one draws as today.
- **A marked `<g>`, not `data-` attributes on the `<svg>` (the issue's example), and not new payload keys:** the group is what the page moves, so marking it carries both the numbers and the elements; the payload's key set stays pinned.
- **Principles.** Development 3: no install or update step (the page ships inside `dmc`). Core 1: no new state in campaign files. Development 7: the Playwright tests go through `TestEnv.Need` (`MapPageTests.cs:37`).

## Left for the maintainer

1. **Scroll to the TURN plate?** When the turn moves below the visible part of the panel, should the page scroll it into view? Recommendation: no; a page that scrolls itself on every redraw fights a player reading the list. One `scrollIntoView` call adds it later if play shows the need.
