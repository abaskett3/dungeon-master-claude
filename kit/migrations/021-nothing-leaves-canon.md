---
standard: 21
title: History and canon that a full save moved out come back
shipped: plan 402
touches: [story/canon.md, story/canon-archive.md, records/]
drops: []
checks: [canon-stays-whole]
---

# Nothing leaves the resume to save room

## What changes

Until now a full save could move old history off a character's sheet, and old facts out of canon, to files that no resume reads. Some of those facts were needed again and DMC had forgotten them. Now nothing leaves: what was moved out comes back where it is still true, and later saves leave it there. Each resume reads that much more, up to some 15,000 tokens in a long campaign. A campaign that never moved anything out changes one sentence.

## Steps

1. **Canon's opening paragraph.** In `story/canon.md`, above the first `## ` heading, replace the sentences from "The full save moves subjects" to "never moved there." with the last sentence of that paragraph in `templates/campaign/story/canon.md`, "Every line is read at every resume, …". If they are not there, leave the paragraph as it is.
2. **History.** Run `dmc campaign sequel <campaign> --history all`, whether or not the campaign is a sequel. It puts each entry of `records/<name>-history.json` back on that person's sheet. On a line that starts `left:`, or that names a file that does not read, mend that file (`.claude/skills/dmc-character-sheet-update/records-format.md` § A sheet's archive and the minor table), or correct its `person` to the sheet's, and run it again; someone with no sheet here keeps their archive.
3. **Canon's archive.** If there is no `story/canon-archive.md`, or it has no lines, go to step 4. Read `story/canon.md` whole, unless you have it, then the archive whole, in parts by line range. Put each archived line that is still true back into `story/canon.md`, word for word and with its sub-lines, at the end of the heading it has in the archive (add a heading canon lacks): add the lines of one heading with one Edit, then delete those lines from the archive.
4. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. Account the opening paragraph as `reworded`, its anchor the new sentence; and each `records/<name>-history.json` that is gone as `reworded`, its anchor a stretch of one of its entries, with no quotation mark in it. It should list nothing else: these steps only move lines.

## Judgments

- **Still true.** A line comes back unless a later line in canon, a record or a place says otherwise (a price that changed, a home someone left, a promise since kept), or canon already says the same. That one stays in the archive, which is still searched.
- **Age and use do not count.** A person who is dead, a place left behind or a fight long over is still a fact, and someone may speak of it.
- **When you cannot tell** whether a line still holds, ask the player if their character would know. Otherwise leave it in the archive.
- **A module campaign**: the same steps.

## Declared drops

None: lines move back, and nothing is removed.

## Done when

The check passes: `canon-stays-whole` (`story/canon.md`'s opening no longer says that a full save moves lines out).
