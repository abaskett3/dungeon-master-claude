# Plan 406: the map page shows the grid and nothing beside it

Issue #418. The PR says `Closes #418`.

## Goal and done line

The player sees one legend, whatever the shape of the map or the window (Core 2). Done when a browser test finds the map's box has the grid's own shape on a wide, a square and a narrow window, for a tall, a wide and a square grid, and the same test fails on today's page.

## Cause

The page sets the picture's `viewBox` to `data-grid` and removes its width and height (`src/Dmc.Cli/Maps/MapPage.cs:310-314`). The CSS then gives it `width: 100%; max-height: 74vh` (`:161`). Once the height limit applies, the box is wider than the grid, and the browser centers the grid in it and paints the picture's list and key in the space left.

Measured in Chromium on a stand-in page with the same map CSS but without the page's side columns, so the real page's "Now" numbers are smaller (box shape over grid shape; 1.00 means nothing else can show):

| Window | Grid | Now | With the change |
|---|---|---|---|
| 1900 x 950 | 1000 x 1400 | 3.71 | 1.00 |
| 1900 x 950 | 880 x 560 | 1.69 | 1.00 |
| 1000 x 1100 | 1000 x 1400 | 1.66 | 1.00 |
| 420 x 800 | all three | 1.00 | 1.00 |

## The change

`MapPage.cs`, in the crop at `:310-314`: also set the picture's `max-width` to the smaller of 100% and 74vh times the grid's width over its height. The width then shrinks with the height limit, and the box always has the grid's shape. `#map` already centers it (`:159`). The 74vh is written once, as a CSS variable both places read.

## The simpler way considered

- **`overflow: hidden`.** It clips at the box, and the extra parts are inside the box.
- **Leave the list and key out of the picture.** The PNG a remote player gets is the same drawing and needs them (`.docs/decisions.md`, "The map page lists the key and creatures beside a cropped map"); two drawings would be more code.
- **Tell DMC to avoid tall maps.** It costs words in a skill and bends the map to the window.

## Cost, migration

0 bytes: no kit file changes. No migration: no campaign file changes. `live.html` is rewritten when the next map is drawn (`MapRedraw.cs`), so an open page needs that and a refresh. Install and update gain no step.

## Tests and documents

- `tests/Dmc.Tests/Playwright/MapPageTests.cs`: the three windows by three grids, on the real page. The box has the `viewBox`'s shape within 1%, and its width is the smaller of the column's and 74vh times the grid's shape, within a pixel, so a map drawn too small fails too.
- `.docs/`: roadmap; a line under the map page's entry in decisions.

## Decisions taken

- **Plan 405 (#417) changes the same file** in other functions. Whichever merges second merges `main` first.

## Decisions left for the maintainer

None beyond the OK on this plan.
