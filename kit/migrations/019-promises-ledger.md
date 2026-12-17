---
standard: 19
title: Promises with no end move to a ledger the hook prints
shipped: plan 393
touches: [story/canon.md, story/promises.json]
drops: [settled]
checks: [promises-in-place]
---

# The promises ledger

## What changes

The campaign gains `story/promises.json`: each promise or debt with no end (a standing vow, "whenever you wish", a favour owed some day), once, with the people, places or things whose presence brings it up. The resume no longer reads these in canon; the hook prints each one once a session part when one of them is in the scene. Canon's Prices, debts and promises keeps prices and what is coming due.

## Steps

Read `templates/campaign/story/canon.md` and `.claude/skills/dmc-character-sheet-update/records-format.md` § Promises before you write anything.

1. **Skip if done.** If `story/promises.json` exists and reads, and canon's Prices, debts and promises comment is the template's, go to step 5.
2. **Sort** each line of canon's Prices, debts and promises, sub-lines with their line:
   - **a price**, or **a debt or promise coming due** (a date, a near trigger, a plan for the next sessions): stays. Cut a long one to a line: who owes what to whom, and when (account the rest as `reworded`, the kept line as the anchor).
   - **a promise or debt with no end**: an entry in the ledger, as § Promises says, with the line's source (a line carried from a closed campaign gets `<closed campaign's folder> sN.M`).
   - **an event or lore** (something that happened, a fact about someone): moves, unchanged, to Timeline or History and lore.
   - **paid, kept or settled** ("nothing else is owed"): deleted.
3. **Write** `story/promises.json` with Write (`{ "promises": [] }` when nothing has no end), then delete the moved and settled lines from canon, and replace the section's comment with the template's.
4. **Check** with the player only what the files leave unclear: whether a promise is still open.
5. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. Account each line moved to the ledger as `reworded`, its anchor a stretch of the entry's `"text"` with no quotation mark in it (the file escapes them); each paid, kept or settled line as `dropped:settled`. A line moved unchanged to another section needs no account.

## Judgments

- **No end or coming due.** "Whenever you wish", "if he ever sees", "every spring", a favour owed some day: no end. Midwinter at the Birches, a debt due on market day: coming due.
- **`about`** names the other side, never the PC: the person, place or thing whose presence should bring the promise up.
- **A module campaign**: the same steps.

## Declared drops

- `settled`: a debt paid, a promise kept or a matter settled, which the canon template already says to delete.

## Done when

The check passes: `promises-in-place` (`story/promises.json` exists and reads, and canon's Prices, debts and promises comment is the template's).
