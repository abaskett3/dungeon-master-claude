---
standard: 22
title: Each danger and each antagonist's next move has an in-world date
shipped: plan 403
touches: [story/dm-notes.md, player-options.md]
drops: []
checks: [dated-plan-guidance-current]
---

# Dates for dangers

## What changes

DMC's notes timed a villain's next move by a session. A session can be an hour or a week of the story, so dangers bunched up in a day or two, or never came. The notes now ask for an in-world date for each stage's danger and each next move, and the player options call a story timeline the end date, not the pace. This updates the guidance only: nothing you or DMC wrote changes. DMC dates the plan at its next full save.

## Steps

Read `story/dm-notes.md`, `player-options.md` and their templates under `templates/campaign/` before you change anything. "The template's comment" below means that section's comment (`<!-- … -->`) in the template, copied exactly.

1. **Arc plan comment.** In `story/dm-notes.md`, in the section headed `## Arc plan`, replace the comment that opens "The current arc of a homebrew campaign" with the template's, unless it already says "the in-world date its danger comes". Leave any other comment as it is. If the section has no comment that opens so, add the template's right after the heading.
2. **Antagonists comment.** The same in the section headed `## Antagonists`, for the comment that opens "For each: what they want", unless it already says `due:`. If there is no such section, add `## Antagonists`, a blank line and the template's comment right after the Arc plan section, before the heading that follows it.
3. **Story timeline comment.** In `player-options.md`, on the `**Story timeline**` line, replace the comment that says "Size quests and scenes to it" with the template's. Keep the line's value. If there is no such comment, leave the line.
4. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. These steps change comments and add at most one empty section, so it should list no `unaccounted:` line; if it lists one, you changed a line you should not have: put it back as it was.

## Judgments

- **Never date a stage or restate a `by s14` here.** The next full save does, with the story in front of it.
- **Which comment is the template's**: only one that opens with, or says, the words the steps give. Anything else in a comment is kept, word for word.
- **A module campaign**: the same steps.
- **A `dm-notes.md` too unlike the template** to find the sections (no `## ` headings at all, say): leave it unchanged, name it to the player, and add a `skipped` line to the accounting file, as the skill says.

## Declared drops

None: only the template's own comments are replaced, and nothing else is removed.

## Done when

The check passes: `dated-plan-guidance-current` (`story/dm-notes.md`'s Arc plan and Antagonists comments ask for in-world dates, and `player-options.md` no longer sizes quests to the timeline).
