---
standard: 20
title: What a sequel left behind of the world comes into its own files
shipped: plan 399
touches: [records/, places/, digests/settled.tsv]
drops: []
checks: [world-carried]
---

# The world a sequel left behind

## What changes

A sequel's digest holds everything of the campaigns before it, but no resume reads a digest, so DMC could forget a bakery everyone lives by, or who knows whom. `dmc` now lists what the digests say much about and this campaign's own files say nothing of: a place seen in 3 or more sessions with no record, a person whose row gives only the scene they were met, and two people often seen together whose files never name each other. You bring the facts that are still true into the campaign's own files, word for word, each with its scene. On a long story it can take about an hour once, and each resume then reads some 10,000 to 30,000 tokens more. Nothing already written is removed. A campaign that is not a sequel changes nothing.

## Steps

1. **Skip if done.** Run `dmc campaign sequel <campaign> --gaps --all`. On `nothing left behind`, go to step 6.
2. **Know the present.** Read `game-state.md`, `story/canon.md`, `records/minor-npcs.json` and the names in `places/`, unless you have them. A fact this campaign has since changed is not carried: its files win.
3. **Read a page of the list.** Run `dmc campaign sequel <campaign> --gaps --text`. It prints the first items with the digest lines that say something of each, as many as one answer holds. Read them all, and never cut them with another command: a fact judged from half a line comes out wrong. Then write `import/carry-<N>.tsv`, one fact a line, tabs between the columns: the address of one line; `here`, `met` or `knows`; the place or person it goes to; and, for a line over 400 characters or one that holds more than the fact, 20 characters or more of the sentence to copy, exactly as they stand (`dmc` copies the whole sentence around them, names its scene and says whom it is about; of a very long sentence, the part between its semicolons).
   - `no-place`: 3 to 5 lines under `here`: what the place is, who runs it or lives in it (that person's "Role in the story" or "Usually found" line, or their row), what is there, its hours. A place with a door of its own that the party goes into (a shop, an inn, a house) gets its own record under the name the list gives, in a town with a record too. A part of a place with a record (a green, a room) goes on that record: its name in the third column, and settle the item (step 4).
   - `thin-row`: 1 or 2 lines under `met`, 3 to 5 for someone with a long part in the digests: who the person is to the party now, what happened between them, what was promised or owed. The lines of the latest campaign win where two disagree.
   - `no-link`: 1 line that names both and says what they are to each other, under `met` with the name of the one who has a row, or `knows` with the name of the one who has a record. One line may serve several pairs of the same person.
   - Choose what will matter when they come up again: a trade, a kinship, a promise, a debt, a quarrel, a home. Leave out one day's weather or meal.
   - Never a secret the party does not know: that stays in `story/dm-notes.md` or `story/secrets.json`.
4. **Place it, and settle the rest of the page.** Run `dmc campaign sequel <campaign> --place import/carry-<N>.tsv`. It writes nothing until every line is good: fix each `refused:` line and run it again. An item the world no longer needs (a room of a place with a record, someone long gone, two people who were only in the same crowd) gets a line in `digests/settled.tsv`, tabs between the columns: the kind, the name or names as the list gives them, and the reason in a few words.
5. **Go on with the next page.** Run step 3's command again: what you filled or settled has left the list. An item that is still there is not filled (a line for a pair that names only one of them): read it again. Go on until it prints `nothing left behind`.
6. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. It should list nothing: these steps only add.

## Judgments

- **What the digest says, not what you remember.** Every fact is copied. If the digests do not say what a pair are to each other, settle the pair: never write a guess.
- **Short.** A resume reads all of this every time. `--place` prints what each part adds; if the parts together pass 30,000 tokens, choose fewer lines for the rest.
- **When the digest and this campaign's files disagree** about something still open, ask the player.
- **A module campaign**: the same steps.

## Declared drops

None: facts are added, and nothing is removed.

## Done when

The check passes: `world-carried` (`dmc campaign sequel <campaign> --gaps` prints `nothing left behind`; a campaign with no digest passes).
