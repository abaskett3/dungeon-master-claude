# Plan 182: place records, phase A

Issue #182, numbered by its issue as plan 356 was (#355, open, proposes it).

## Goal and done line

What play has said about a place stays true; what it has not said stays open. Phase A is the files, the print and
the rule. Direction checks and sequel carry-over are a later phase (the maintainer, 2026-12-11). Done when:
- a place that matters has `places/<name>.json`, and the edit hook refuses one that does not read;
- once per session part, fresh log included, the hook prints the record of a place the Scene's Location or the
  player's message names;
- `dmc recall` and the sequel digest find a place record's lines;
- `dmc-update-place` holds the format and the rule for adding to a place;
- migration 017 moves a campaign's place facts into records and puts every conflict to the player.

## Why now

Once canon reaches 4,800 tokens the resume reads § Places only through `dmc recall --scene` (`.docs/decisions.md`
§ The resume reads less, :1450). 2 of the 3 canon slips at #179's Phase D gate were place facts, a companion's house
and a lamp station (`decisions.md:732`). The maintainer reports Pinebrook and Riverhold swapped between The Silver
Egg and Rorn's Landing, and Rorn's cave misplaced (the thread, 2026-12-11; unverified in the files).

## The changes

1. **`Retrieval/Places.cs` (new)**, modelled on `Secrets.cs:28-80` (`PathIn`, `Read`, `Parse`), plus `Print`
   (text lines, each with its source). One record a file: `{"name", "aliases": [], "parent", "kind": {text, source},
   "neighbours": [{place, direction, travel, source}], "here": [{text, source}], "notHere": [{text, source}], "map"}`.
2. **`PersonRecords/RecordEdit.cs:73-78`**: after the secrets branch, a write of `places/*.json` that does not
   parse is refused as a bad secrets file is. Not `records/`: it reads every JSON file as a person (`decisions.md:1444`).
3. **`Retrieval/PlaceReminder.cs` (new).** Active campaign as `RowsReminder.For` (`RowsReminder.cs:44-66`). Names each
   record whose name or alias is a whole word (`ReadSet.WholeWordAt`, `Size/ReadSet.cs:451`) in the Scene's Location
   or the prompt, less those printed since the last compaction. The log scan is one `HookLog.LinesSinceCompaction`,
   which `RowsReminder.Shown` (`:281`) and `CanonReminder.Reminded` now use too. Prints the header `Place, <name> (what
   play fixed here; add to it only as dmc-update-place says):`, the record's lines and its parent's first line. `CapBytes = 1,200`; a place that does not fit waits.
4. **`Commands/ContextCheckCommand.cs:83-89`**: the place part is built after canon, before the sheet lines, and runs
   in a fresh log too: unlike rows (`:76`), no resume read covers it. The 9,500 total (`:39`) is unchanged.
5. **`Retrieval/RecallScope.cs:147`**: each record is a `ScopeFile` with `Text` from `Places.Print` at canon weight.
   Linked campaigns come through the loop at `:114` when their folder is present (`:101`).
6. **`Campaign/SequelDigest.cs:355-375`**: `places/*.json` joins the sources, its lines as units, so a closed
   campaign's places still reach the digest's `places.md` (`dmc-new-campaign/SKILL.md:47`).
7. **`Campaign/MigrationChecks.cs:54`**: `places-in-place`: every `places/*.json` reads (`CheckInput.New` holds files
   only; none passes, as an empty ledger does, `:661`), canon's § Places comment is the template's, and no line there
   opens with a recorded place's name. `dmc records check` (`PersonRecords/RecordCheck.cs:31`) adds the last as `place-in-canon`.
8. **`kit/templates/campaign/places/.gitkeep`**, as `maps/` has.
9. **`kit/skills/dmc-update-place/SKILL.md` (new, 3,919 bytes as built)**: the format; when a place earns a record; a
   direction or distance on one record only; `notHere` only for what play asked for there and was refused, or lore
   rules out, never listed ahead; #182's two hard limits, checked with `dmc recall` first, then its three
   questions and the local-sized version; the new thing written with its limits as it appears.
10. **`kit/dm-rules.md`**: line 71's "add one line to `story/canon.md` right away" gains ", or to its record in
    `places/` for a place that has one"; line 91 drops "in `canon.md`", which line 71 now says.
11. **`kit/skills/dmc-draw-map/SKILL.md:12,14`**: a map agrees with, and logs to, the place's record where it has one.
12. **Canon template § Places comment**: "A place with a record: see `places/`."
13. **`dmc-new-campaign`**: the starting place gets a record (one sentence).
    **`dmc-campaign-full-save`**, beside its minor-NPC step (`SKILL.md:20`) and records check (`:74`): a place this
    session that now earns a record gets one, a `here` line promoted as a bit part is; canon lines naming a recorded
    place move to it (the maintainer, 2026-12-11: "similar to when a new character is introduced").
14. **`kit/migrations/017-place-records.md`**: standard 17, touches `places/` and `story/canon.md`, check
    `places-in-place`. It gathers canon § Places, canon lines naming those places, map names, Location and a sequel
    digest's `places.md`. It writes a record for each place that earns one and moves its canon lines. It lists every
    conflict (two directions or distances for one pair, here or against the linked predecessor via `dmc recall`) and
    writes only the player's ruling. Moved lines are accounted `reworded` with an anchor in the record, as 011 does
    (`011-sheet-facts.md:69-70`); verify finds anchors in JSON (`CampaignVerifier.cs:306-311`).

## The simpler way considered

- **Rule only** (a skill and canon § Places): § Places is no longer read at resume, and a rule with no print is the
  habit #193 found does not fire mid-scene.
- **One `story/places.json`**: simpler, but every edit reads every place, rejected for rows (`decisions.md:1037`).
- **Markdown sheets** (#182 as written): no check reads them; people moved to JSON for that (#290).

## Cost (Development 1)

- **`kit/dm-rules.md`**: +56 −14 = **+42 bytes**, 31,925 to 31,967 (main moved since planning); the cap test (`Toolkit/ToolkitTests.cs:1435`)
  rises to that.
- **Skills** (as built): new skill 3,919, loaded when a place is written; description about 250 a session.
  `dmc-new-campaign` +84, full save +311, `dmc-draw-map` +63, canon template +38.
- **Hook**: at most 1,200 bytes, once per place per part, within the total. It comes before the sheet lines
  (`SheetReminder.CapBytes` 10,000 takes what is left), so a full scene can lose up to 1,200 bytes of sheet lines.
- **`dmc size`**: no new read. After 017, canon is smaller, and below 4,800 tokens is read whole again
  (`decisions.md:1453`); not measured.
- **Development 3**: install and `dmc update` gain nothing.

## Migration (Development 2)

017, above. Unmigrated, a campaign plays as now: no `places/`, no print, canon keeps its lines.

## Tests and documents

- `PlacesTests` (parse, refusals); `PlaceReminderContract` (Location and message, once per part, compaction, fresh
  log, cap, closed campaign); a `RecordEdit` refusal; recall here and in a linked campaign; a digest unit;
  `places-in-place`; the toolkit cap and kit listing.
- `.docs/` campaign-files, architecture, decisions, roadmap; the README if it lists campaign files.

## Decisions taken

- **JSON, one file a place, in `places/`**: as people's records, small edits.
- **Printed by Location and message**: "looked up, not loaded", no resume read.
- **No size cap on a record** (the maintainer, 2026-12-11: few places so far; slips matter more).
- **A new skill is the rule's home** (Development 6): `dmc-update-game-state` loads on every state change.

## Left for the maintainer

1. **When a place earns a record.** Recommend: a settlement or larger, or a site the party returns to, once it has a
   fact beyond its name; smaller places are `here` lines on their parent.
2. **No `places/` row in the `dm-rules.md` file table** (+150 bytes). Recommend leaving it out: the skill and the
   hook's header name the folder.
3. **Refusing a pair stated on both records.** Recommend phase B, with the direction checks, as you set.
4. **Plan number 182**, by issue, ahead of #355. Recommend keeping it, as 356 did.
