# Plan 397: place records, phase B (direction checks, and places carried into a sequel)

Issue #182. Phase A is `specs/182-place-records/plan.md` (PR #374). This is the last phase: the PR says `Closes #182`.

## Goal and done line

Once play has said where a place lies, a later edit or a sequel can't quietly move it (Core 1); the player's towns stay put (Core 2). Done when:

1. The edit hook refuses an edit of a place record that newly (a) gives a direction or a travel the other place's record already gives, (b) makes the directions impossible together (A north of B, B north of C, C north of A), or (c) changes a recorded direction without noting the old one in its source.
2. `dmc records check` prints every (a) as `way-twice` and (b) as `way-conflict`.
3. `dmc campaign sequel NAME --start` copies the closed campaign's place records, unchanged but for scene names and `map`.

## What the player's campaigns show

Read on 2026-12-21, read-only. A throwaway script of the checks below ran on both:

- **Highharvestide:** 5 records, 7 ways, 6 of them a plain direction ("north", "up"). No finding.
- **Candles under Riverhold,** its sequel: 8 records, 11 ways, 6 plain. One pair is on both records, against `dmc-update-place/SKILL.md:31` (the undercroft and the crypts); no conflict. With a false "Rorn's Landing is north" added to Riverhold, it found the loop Landing, Pinebrook, Riverhold.
- **The 5 records were carried by hand.** `--start` copies none. DMC retyped them and their sources (`s1.3` to `highharvestide s1.3`). The maintainer reports a swapped pair between two earlier campaigns (`decisions.md:1570`).

## The changes

1. **`src/Dmc.Cli/Retrieval/PlaceWays.cs` (new).** `Findings(records)`:
   - **A plain direction** is the whole `direction`: a compass word (`north`, `north-east`, `northeast`, with or without `due`), `up` or `down`. Other text ("south (the fourth vault's door)", "up the ridge") may be an exit, and corridors can loop, so it is not compared.
   - **`way-twice`**: both records of a pair give a direction, or both give a travel.
   - **`way-conflict`**: on one axis (north-south, east-west, up-down) the plain ways form a loop. Two records that each say "south" of the other are the shortest. The line gives each way, its record and its source.
   - **Names** match whole, by name or alias, ignoring case and a leading "the". A name that fits two records, or none, is left out: "the mill" may be two mills.
2. **`PersonRecords/RecordEdit.cs:83-86`**, after the parse check. The file as it was is `OriginalFile` (`:247`), else the edit undone (`Undone`, `:269`), as the notes do (`:141`). That the hook is given `originalFile` is unverified (`:242-245`); with neither, (c) is skipped.
   - It refuses only a finding the edit brings, so an old one never blocks play.
   - (c): a plain direction whose word is gone from the way's new `direction`, unless the source changed too and holds `(was `, as `dmc-update-place/SKILL.md:33` asks.
   - The message names each way and says how to settle it. The edit stays on disk, so a fix that takes two edits ends clean.
   - Putting a refused direction back is not refused in turn (the session's log holds the refusal, a `hook_blocking_error`), nor is a rewind to the source a note names. A record that did not read before the edit has only its shape checked. Added while building and in review.
3. **`PlaceRecords.Findings`** (`PlaceRecords.cs:238`) adds both classes, for `dmc records check` (`RecordCheck.cs:48`).
4. **`Campaign/SequelDigest.cs`: `CopyPlaces`**, after `CopyPromises` (`:297`), from the closing backup.
   - It copies each record whose place the sequel lacks, by either record's name. One that does not read is not copied, and the line says why.
   - In every `source`, `text`, `direction` and `travel`, the first bare scene of each `;` part gains the closed campaign's name, unless a campaign (a folder of `adventures/`, or one in `Chain`, `:825`) is named before it in that part. Later scenes in the part follow it, as the player's files already read (`rorns-landing s79.6, s80.2`). A `setup` source gains it too. `LinkScenes` (`:397`) can't do this: it takes only a source that is one bare scene (`:386`).
   - A bare scene gains the name only when the closed campaign has that session; it may be an older campaign's. Added while building.
   - `map` is dropped: a sequel gets no maps (`dmc-new-campaign/SKILL.md:52`).
   - It prints `copied 5 of OTHER's place records to NAME`, with `(already there: <names>)` when some were.
   - Place records stay accounted sources (`:720`), so a half-done import still passes `--check`.
5. **Kit** (each rule stays in its home, Development 6):
   - `dmc-update-place:31`: a compass word means where the place lies; an exit goes in words; what the hook refuses.
   - `dmc-new-campaign:45`: `--start` prints the place records it copied; run `dmc records check`; change one only for what happened since. `:100`: not for a place carried over.
   - `dmc-campaign-full-save`: nothing. Each finding's own line says how to settle it (changed while building).

## The simpler way considered

- **Compare only a pair's two records.** A way is written once, so most contradictions run through a third place; one loop search covers both.
- **Fixed values for `direction`.** Needs a migration, and loses "up the ridge".
- **Leave carrying to the import's subagents.** It retypes every direction.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes. As built: `dmc-update-place` +167, `dmc-new-campaign` +227, full save 0.
- **A sequel's resume** reads the carried records (`dmc-resume-campaign/SKILL.md:32`). Highharvestide's 5 are 14.1 KB, and `dmc` writes a copy in the same one-fact-a-line layout: about 6.4k tokens by `Measurement.cs:152,161`. Candles, carried by hand, already pays this; other sequels start to.
- The hook prints only on a refusal. Install and update gain no step (Development 3).

## Migration (Development 2)

None: no file changes shape, every record that reads today still reads, and `places-in-place` is not tightened. Candles' pair is named at the next full save and fixed by deleting one line.

## Tests and documents

- `PlaceWaysTests`; `PlaceRecordsTests` (each refusal, an old finding left alone, both ways of knowing the old file); `SequelCommandContract` (compound, chained and `setup` sources, `map`, a second `--start`, a bad record, no `places/`); the toolkit's prompt tests.
- `dmc campaign --help`; `.docs/` dmc-reference, campaign-files, architecture, decisions, roadmap.

## Decisions taken

- **Refuse at the edit**, not only report at the save: the maintainer's phase B for a pair on both records (#182, question 3).
- **`dmc` never picks the true direction.**
- **Travel times are not compared**: they are free text.

## Limits

- A place first written the wrong way is caught only when another way contradicts it. Deleting a way and adding it back in a second edit is not caught.
- Narration is not checked: a route invented past a place not on it (feedback of 2026-12-11) can still happen.
- A campaign closed before standard 17 has no records to copy, and an import already past `--start` gets none unless it is run again; places then come through the digest, as now.

## Left for the maintainer

Only the OK on this plan.
