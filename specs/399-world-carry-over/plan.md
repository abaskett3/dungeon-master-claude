# Plan 399: the old world travels into each sequel, and a long campaign splits by its size

Issue #405. Lines are of `main` at 0a2d346.

## Goal

A world played for hundreds of sessions stays consistent (Core 1), its resume near one mark; a long module can go on (Core 2). Done: the issue's boxes.

## Measured (scripts, 2026-12-21, the maintainer's four linked campaigns, private)

- **Left behind:** 21 places in 3 or more sessions with no record; 80 of 90 minor rows whose `met` is only a scene; 54 pairs sharing 20 or more digest lines, linked in neither file. They hold 3 of 3 such slips in campaign 4, 4 of 5 in campaign 3.
- **Growth:** 1,800 to 3,750 tokens a session.
- **One mark of 300k at 3,400 a session.** If a split opens at 60k + 500 for each session of the world: parts of 71, 60, 51, 44, 37 and 32 sessions, under 15 near session 380. If nothing is ever left behind: 71, 25, 15.

## Part A: carry-over

1. **`src/Dmc.Cli/Campaign/CarryOver.cs` (new):** a pure function over the sequel's own files and all its digests. It lists, each with a few line addresses:
   - `no-place:` a `## ` heading of `places*.md` cited in 3 or more sessions across the digests, with no place record of that name or alias;
   - `thin-row:` a minor row whose `met` is only a campaign or a scene, for a person with a digest heading;
   - `no-link:` a person with a record and one with a row who share 20 or more digest lines, neither file naming the other. A family's shared surname names nobody.

   What the world no longer needs is settled in `digests/settled.tsv` (kind, names, reason).
2. **`dmc campaign sequel NAME --gaps [--all | --text]`** prints the lists; `--text`, the first items with their digest lines whole, a page at a time. `--check` (`SequelDigest.cs:561`) fails while any is left, and its pass line counts the settled.
3. **`SequelPlacement.cs:28`: three kinds for `--place`** that write to the sequel's live files:
   - `here`: a fact on that place's record, made if missing;
   - `met`: added to that person's row, whose `source` stays;
   - `knows`: a `Relationships` entry on a carried person's record. Both sheet templates have that section, and a player character's is printed, so no secret goes there.

   They take the closed campaign's lines, a record entry with its own `source`, or `digests/<campaign>/<file>.md:<n>`; with only digest lines no closing backup is needed. The text is copied word for word inside “ ”, which the full-date rule passes (`RecordDates.cs:45`), its scene linked by `LinkScenesIn` (`SequelDigest.cs:460`). A digest line with no scene takes that of the same text in the closed records; else `here` and `met` name the campaign and `knows` refuses. `text` is refused. A line over 400 characters needs a fourth column, words of it: the whole sentences around them are copied. Before the copy stands whom or what it is about, when that is not where it goes. The record and place checks run before anything is written.
4. **`dmc-new-campaign` § 1c:** parts place these as they go, 1 or 2 lines a person, at most 5 a place, only what is still true.
5. **Migration 020** (`records/`, `places/`, `digests/settled.tsv`; check `world-carried`, the function of 1): an open sequel fills its lists. Any other campaign passes.

## Part B: split

6. **`Size/Budgets.cs`, `Flags.cs:6`, `SizeReport.Measure` (`:81`).** One mark, 300,000 tokens of resume, printed first by `--check`: `split due: …`. It reads no level, chapter or part, so any campaign works. Under 15 sessions into a campaign it says a split will not help. Full-save step 7 calls it an offer, not text to trim.
7. **`dmc-close-campaign` § A split.** Offered at that save, or at the end of the chapter being played if the player prefers, and again at each save. Open secrets get the outcome `open`; § How it ended says where the story stopped. Then `/clear`, § 1c, `/clear`, resume.
8. **`SequelDigest.Start` (`:257`) copies more**, from the closing backup, scenes linked; a filled file is left as it is, an empty template replaced, and each copy is printed.
   - Every sequel: `--carry "A; B"` writes the Carried line and copies those records, retyped by a model today (`dmc-new-campaign/SKILL.md:54`). `History` entries older than the last 10 sessions go, unchanged, to the person's archive, `records/<name>-history.json`, with their count printed; an undated one among old ones goes with them. Also `story/secrets.json` and `settled.tsv`.
   - **The way back:** `dmc campaign sequel NAME --history all` returns every archived `History` entry to its record, one an earlier full save moved included, at any time in an open campaign, and `--history 10` moves them out again. `--start` takes it too, so the rule can be left off without a release.
   - With `--split`: (which needs `--carry`): `game-state.md`, `story/dm-notes.md`, `module-progress.md`, `calendar.json` and the current scene's map. `dmc` sets the session to 1 and prints a `restate:` line for each clock that names a session never played. This amends `.docs/decisions.md:595`. § 1a and session zero are skipped.
9. **`RecordUnits` (`:871`) reads the JSON, not its layout.** It skips an entry written over several lines: 34 of campaign 4's 90 rows are invisible to the next import. `SceneLinks` replaces `LinkScenes`: an entry's scenes are of the campaign its own source names.
10. **`Size/ReadSet.cs`:** `records/minor-npcs.json` near the Read cap counts as read in parts, like canon, and is not flagged: Part A makes it grow, and no save trims it.

Changed while building: `--text`, the fourth column, the words before a copy, item 10, the calendar, the `restate:` lines, undated and already archived history.

## Simpler ways considered (Development 8)

- **Copy the whole folder:** it keeps too much, reopens closed campaigns and breaks links.
- **DMC writes the carried facts itself:** it invents some (#262). **A shared world folder:** closing and backup work on one campaign.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes. As built: `dmc-close-campaign` +1,252, of which its description, read every session, +139; `dmc-campaign-full-save` +149; `dmc-new-campaign` +1,602; `dmc-resume-campaign` +119; migration 020 4.9 KB, read once.
- Part A: 18k to 39k tokens on campaign 4's resume was the estimate; the second run placed about 170 a filled item, so 10k to 30k. The migration reads about 250k there, once.
- An import per split takes hours: over three for 98 sessions (`.docs/decisions.md:1618`). Install, update: no step.

## Migration (Development 2)

020 for Part A. None for Part B.

## Tests

1. **Unit.** Lists: a shared surname, visits spread over campaigns, settled items. Kinds: a record's line, quotes, no backup. The mark. `--carry`, `--split`, a rerun. `--history 10`, then `all`, leaves every record's entries as they were. Entries over several lines. Migration 020.
2. **Scripts on copies of the real campaigns, no model.** The lists hold the three facts known to be missing, stay under 200, and false pairs are counted. After `--start --carry --split` on campaign 3, every JSON entry of a carried person is in the sequel. A miss stops the work.
3. **One Claude run** on a copy of campaign 4 fills the lists and passes as the issue says. A miss stops Part A. *It missed:* facts were cut mid-sentence and one read as another person's. Whole sentences, the words before a copy and `--text` answer that; a second run on 20 of the 143 items, the reported slips among them, passed.
4. **The first real split** prints its opening size.

No slip trial. Unverified: 1 or 2 slips fewer in 17 sessions.

## Documents

`.docs/`: `dmc-reference`, `campaign-files`, `architecture`, `user-guide`, `decisions`, `roadmap`; `--help`; `records-format.md`.

## The maintainer's rulings (2026-12-21, in the project thread)

1. **One mark, 300k.** "No cap on the total" (`.docs/decisions.md:1629`) stands: this is an offer.
2. **Older dated history goes to the archive at a sequel or split, as a trial that must be easy to undo:** `--history` above.
3. **Fuller rows for people who did not carry over,** about 250 tokens, not 100. Amends 2026-12-14 (`.docs/decisions.md:1684`). No pointer to a file is added: hints to look something up were followed 17 times in 716.
