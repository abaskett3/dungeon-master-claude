---
standard: 14
title: The party's words, one meaning each, in the game state, the maps and the Arc plan's guidance
shipped: plan 055
touches: [game-state.md, maps/, story/dm-notes.md]
drops: []
checks: [party-words-in-place]
---

# The party's words

## What changes

The play rules now use one word for one thing (`CLAUDE.md` § Campaign files): the **party** is the PC, their companions and their allies, and someone travelling with it who is not in it is a guest. Three places in a campaign used the older words, and this migration renames them. Nothing you or DMC wrote about anyone changes.

- `game-state.md`: the Party status block "With the party, not companions" becomes "With the party, not in it", and the combat tracker's placeholder "No fight in progress." becomes "No combat in progress.".
- Maps: a token's kind `ally` becomes `party`.
- `story/dm-notes.md`: the Arc plan's template comment now says when an ally gets a character arc.

## Steps

Read `templates/campaign/game-state.md` and `templates/campaign/story/dm-notes.md` before you change anything. Every step first checks whether it is needed.

1. **The block's heading.** In `game-state.md`, a heading `### With the party, not companions` becomes `### With the party, not in it`, with one Edit. Leave every line under it as it is. If there is no such heading, leave the file.
2. **The tracker's placeholder.** In `game-state.md`, the line `No fight in progress.` becomes `No combat in progress.`, with one Edit. A combat tracker in its place (a combat is running) is left as it is.
3. **The maps.** For each `.json` file in `maps/`, find with Grep every `"kind": "ally"` (any spacing around the colon) and change each to `"kind": "party"`, one Edit per file, changing nothing else on the line. A file with none is left alone. Do not touch `live.html`, `live-data.js`, `live.png` or `live-source.txt`: `dmc redraw` writes them again.
4. **The Arc plan's comment.** In `story/dm-notes.md`, in the section headed `## Arc plan`, a comment that opens "The current arc of a homebrew campaign" and has the line `- Character arcs: for the PC and each companion, what they want or must face in this arc, how the main plot meets it, and a moment that tests it.` with nothing after it on that line is the template's comment of an earlier version: replace that one line with the template's Character arcs line, copied exactly. Leave any other comment, and the section's own lines, as they are.
5. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. The heading, the placeholder and each changed map line are reworded: give each the new text as its anchor. The comment's line is not a content line. It should then list no `unaccounted:` line; if it lists another, you changed a line you should not have: put it back as it was.

## Judgments

- **Who is in the party** does not change here. Leave every Party status block and every line under the renamed block where it is; the next full save moves anyone the player directed in combat into Party status, as it already does.
- **A map's token names** stay as they are, whatever they are.
- **A comment of your own** in the Arc plan, or one that does not open with the template's words, is kept word for word.
- **A module campaign**: the same steps.

## Declared drops

None: three kinds of line are renamed, and nothing is removed.

## Done when

The check passes: `party-words-in-place` (no "With the party, not companions" block and no "No fight in progress." in `game-state.md`, no `ally` token kind in `maps/`, and no comment in the Arc plan still has the earlier template's Character arcs line, which step 4 replaces).
