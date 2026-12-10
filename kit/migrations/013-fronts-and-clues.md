---
standard: 13
title: Antagonists carry grim portents, and each needed secret three clues
shipped: plan 053
touches: [story/dm-notes.md]
drops: []
checks: [fronts-and-clues-guidance-current]
---

# Fronts and clues

## What changes

DMC's notes now ask for each antagonist's impulse, the grim portents after its next move and its impending doom, and for three clues for each secret the main plot needs, as `dmc-new-campaign` step 4a says. This updates the guidance in the notes only: nothing you or DMC wrote changes. DMC fills in the new parts at its next full save that plans or revises the arc.

## Steps

Read `story/dm-notes.md` and `templates/campaign/story/dm-notes.md` before you change anything. "The template's comment" below means that section's comment (`<!-- … -->`) in the template, copied exactly.

1. **Antagonists comment.** In the section headed `## Antagonists`, a comment that opens "For each: what they want" and does not name portents is the template's comment of an earlier version: replace it with the template's. If it already names portents, leave it. Leave any other comment as it is, since it may hold your own notes. If the section has no comment, add the template's right after the heading. If there is no `## Antagonists` section, add `## Antagonists`, a blank line and the template's comment right after the Arc plan section, before the heading that follows it; when there is no Arc plan section, after `## The central conflict`, before the section that follows it.
2. **Secrets comment.** The same for the section headed `## Secrets`: a comment that opens "Things the player has not discovered" and does not name three clues is the template's comment of an earlier version; replace it with the template's, leave any other comment, and add the template's right after the heading if the section has none. If there is no `## Secrets` section, add `## Secrets`, a blank line and the template's comment right after the `## Opposition` section, before the heading that follows it; when there is none, after the `## Antagonists` section.
3. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. These steps change comments and add at most two empty sections, so it should list no `unaccounted:` line; if it lists one, you changed a line you should not have: put it back as it was.

## Judgments

- **Which comment is the template's**: only one that opens with the words the steps give. Anything else in a comment is kept, word for word.
- **Never fill in portents or clues here**: no impulses, portents, dooms or clues, even where the files suggest them. The next full save writes them with the story in front of it.
- **A module campaign**: the same steps.
- **A `dm-notes.md` too unlike the template** to find the sections (no `## ` headings at all, say): leave it unchanged, name it to the player, and add a `skipped` line to the accounting file, as the skill says.

## Declared drops

None: only the template's own comments are replaced, and nothing else is removed.

## Done when

The check passes: `fronts-and-clues-guidance-current` (`story/dm-notes.md`'s Antagonists comment names portents, and its Secrets comment names three clues).
