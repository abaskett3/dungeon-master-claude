# Research: the game state as facts with one home (spec 050)

Each decision cites the code it rests on, or says unverified. The rulings the player made on 2026-11-30 are in
spec.md § Clarifications; the numbers of T001 are in plan.md § T001's result.

## R1. The resume Reads `game-state.json` itself

- **Decision**: the resume skill reads the JSON whole (`kit/skills/dmc-resume-campaign/SKILL.md`, item 2), not the
  print; `dmc size` counts the JSON's characters as the read, and measures the budget on the print's text
  (`src/Dmc.Cli/Size/ReadSet.cs:134-142`, `MarkCharacters`).
- **Rationale**: Claude Code's Edit needs the file Read in the session first, so reading the print and then the JSON
  would pay for the state twice. T001: the live file is ×1.36 the Markdown, +2,514 tokens, 3.2% of the long
  campaign's 77.6k resume.
- **Alternatives**: the resume reads the print (rejected: a second read before the first edit).

## R2. The name is `game-state.json`

- **Decision**: `adventures/<campaign>/game-state.json` (`src/Dmc.Cli/States/StateFile.cs`, `Name`).
- **Rationale**: the old stem keeps each mention in `kit/dm-rules.md` one word changed in place; a new name would read
  as a second file. Confirmed by the player with the plan.

## R3. A changed fact or place carries the scene in play

- **Decision**: when an edit changes a fact's value or a place, its source must be a scene of the session in play
  (`s<latest session>.N`), `player: "…"` or `inference` (`src/Dmc.Cli/States/StateEdit.cs:55`, `Stale`; the session
  from `SceneBook.LatestSession`, `src/Dmc.Cli/PersonRecords/RecordRules.cs:395`).
- **Rationale**: a source that is never updated says nothing about when a value was set. The stale second line is
  answered by one home (places, orders), not by this rule.
- **Cost**: T001 found it made a JSON edit ×2.78 its Markdown with `source` last; data-model.md puts `source` right
  after the naming field, so the changed value and its source sit together.

## R4. The time jump is a change of the in-world day

- **Decision**: the hook compares the `In-world date and time` fact's day (`src/Dmc.Cli/States/InWorldDate.cs`) in the
  file before and after the edit; when it changes, every player character (a `pc-` sheet or record) must have a place
  (`StateEdit.cs:89`, `Unplaced`). The file before comes from the hook's `originalFile`, or from undoing the Edit
  (`RecordEdit.OriginalFile`, `RecordEdit.Undone`).
- **Unverified**: whether a Write's hook input carries the file as it was. Without it, a Write is checked as a whole
  new file and the day rule does not fire.

## R5. The combat tracker is rows and blocks

- **Decision**: `combat` is `null` or `{ round, turn, rows[], blocks[] }`, a row's keys the template's columns
  (`src/Dmc.Cli/States/StatePrint.cs`, `Columns`); rewritten in one edit a reply as now.
- **Rationale**: T001: in fights a JSON edit is ×1.67 its Markdown (×1.31 without R3); fight turns' share of a turn
  was below the mean (1.77%).

## R6. Orders close with a source, and the full save asks about each open one

- **Decision**: `done` and `dropped` need `closed`; `dmc state check` lists every open order, an order past its due
  date, and an order kept open at more than two full saves (`src/Dmc.Cli/States/StateCheck.cs:23`); DMC keeps one open
  only by adding a `kept` entry with its reason and the scene.
- **Rationale**: spec 041's slip test found about one order a run left open after play settled it, in both arms;
  neither kit asked about them at a full save.

## R7. The slip test lays a migrated state over each restored copy

- **Decision**: the runner's `overlay` (`src/Dmc.SlipTest/PointOverlay.cs`; laid at `src/Dmc.SlipTest/Runner.cs:314`
  after the fork restore): a `<point>/` tree an arm, files under `adventures/` only, with a `.remove` list; every file
  is locked at `prepare` (`Trial.Hashes`).
- **Rationale**: fork mode restores `adventures/` from file history (spec 026), so the treatment would otherwise play
  from the Markdown file. Fresh mode would lose the play a full save saves.

## R8. The fallback (not taken)

- **Decision**: had T001 found a turn over +8%, `game-state.md` would have stayed Markdown with a `(sN.M)` source a
  line. T001's mean was +1.99% (+4.76% with each edit's text carried), so the JSON went ahead.

## R9. Every reader reads one function

- **Decision**: `GameStateText.Lines(root)` (`src/Dmc.Cli/States/StateFile.cs:231`) returns the print without
  sources, or `game-state.md`'s lines before the migration; `StateReadersTests` fails on a literal `"game-state.md"`
  in `src/Dmc.Cli` outside `States/` and the three files that must name the old file (the label check's watched
  files, the migration check, the digest's counts).
- **Rationale**: the readers parse Markdown labels (spec.md § Background lists them); a print in the same shape keeps
  their parsing, as spec 036's R2 did for sheets.

## R10. The Markdown template becomes the print's layout

- **Decision**: `kit/templates/game-state.md` (moved out of `templates/campaign/`, so a new campaign does not get it)
  is the layout `StatePrint` follows and `SheetLayouts.PartyLabels` is checked against; a new campaign gets
  `templates/campaign/game-state.json`.
- **Rationale**: `dmc-new-campaign` copies everything in `templates/campaign/`, and a refresh removes a file the kit
  no longer has (`src/Dmc.Cli/Kit/Refresher.cs`), so the old template cannot reach a new campaign.

## R11. A person in the scene has the place `here`

- **Decision**: a place `here` (or `here, <spot>`) means the scene, wherever its Location is: Present prints it, a
  party block prints it as the Location, and it moves when the Location changes (`StatePrint.IsHere`, `AtScene`).
  The rules refuse a place in the Location's own words (`StateRules`), so no place is left behind by a move.
- **Rationale**: the first slip test (#326, 2026-11-30) split by the scorers' notes: 20 of the 37 contradictions the
  treatment's runs wrote were places that kept the old Location's words when the scene moved (Present printed none,
  a place not moved, a place worded differently), against none in the control.
- **Alternatives**: a stored Present list (rejected: a second home for where a person is, the slip #286 traced); a
  hook that refuses a Location change unless every place there moves (rejected: an edit per person per move).

## R12. The full save asks about present-moment lines from an earlier session

- **Decision**: `dmc state check` lists each What is happening and Pending entry, and The player was about to, whose
  source is a scene of an earlier session; the full save writes it again with this session's scene or takes it off
  (`StateCheck.Earlier`).
- **Rationale**: the same split: 58 of the control's and 78 of the treatment's stale orders were lines the run
  started with and left; neither kit asked about them. A source on every line makes an old one findable.
- **Not listed**: quests, clocks and standing orders, which hold across sessions by design.

## R13. A move of the scene names who went with it

- **Decision**: an edit that passes and changes the Location prints a note (the hook's `additionalContext`): who moved
  with the scene (`here`), who has a place of their own, with the place, and to check that against the story now
  (`StateEdit.Along`). A note, not a refusal.
- **Rationale**: a read-only look at the second slip test's first 21 treatment runs (2026-12-01, one reader): in the 16
  that moved the Location, nobody was left at the old words or reworded (R11 held), but 2 runs carried 4 people each
  along who the session left behind, 1 kept two people `here` whom the new Location's text put elsewhere, and 1 left 4
  people out under another wording of the new place. `here` makes moving along the default, so a person who stays
  must be moved out, and nothing said so.
- **Alternatives**: a refusal unless every place is touched in the edit (rejected in R11: an edit per person per move);
  no change, leaving it to the skill's words (the runs had those words and still carried people along).

## R14. The move note names a fight's cells and each spot

- **Decision**: the move note (R13) also names each `here` person's spot and, during a fight, each combat row's cell;
  a spot is only inside the scene (state-format.md, migration 012 step 4). The slip-test runner replaces the DMC
  folder's shell spellings (`/d/…`, `/mnt/d/…`, `/cygdrive/d/…`) as well as the Windows ones.
- **Rationale**: the quick check of R13 (2026-12-01, 12 treatment runs against 12 control runs of the first trial,
  blind): no go, (c)+(d) 1.40 times the control. Of the treatment's 24 (d), 9 were `here` places: 4 a scene moved while
  the tracker kept the fight's cells, 3 people carried along, 2 a `here` spot in another room (`here, upstairs asleep`
  in the kitchen). The same check found replays reading the DMC folder through Git Bash's `/d/…` spelling, which the
  runner did not replace, in both arms of every set so far; nothing was written there.

## R15. Errands, plans and quests become one quest log, and `dmc` tells when a deadline has passed (accepted by the player, 2026-12-01)

- **Decision** (spec.md FR-012 to FR-018): one `quests` list in place of `orders` and the
  Plan and Quests sections; a quest may carry a `due` (a deadline), an `ask` (a check-by time for one tied to an
  event) or neither (a goal). `dmc` computes missed from the clock at print time; closed quests are frozen and moved
  by `dmc state archive` to `quest-history.json`, which the resume does not read; `dmc` prints a person's latest
  history when they come into the scene; the full save lists open goals.
- **Rationale, from the runs**: the paper check (2026-12-01, on the player's machine, read only; counts and verdicts
  only, `paper-check-items.tsv`): 226 stale-order items across the first trial, the stopped trial and both quick
  checks, both arms, matching the score files' counts. 155 (69%) had a time that had passed, which the print would
  show as missed with no action by DMC; 36 were goals already reached and 33 plans tied to an event, which only the
  full save's list would catch; 1 was not a commitment. With the quest log in place, (c)+(d) on the latest build
  (a4107c8) projects to 0.62 to 0.85 times the control, against the 0.8 bar, depending on whether DMC closes 90% or
  40% of what the save lists. The only evidence on that rate: of 110 lines `dmc` listed in earlier runs, DMC answered
  all and changed 48 (44%). 78 of the 155 timed items are one line repeated across runs, so the projection leans on a
  few lines and real play will gain less.
- **Rationale, from outside** (web sources of 2026-12-01; read, not reproduced):
  - Models catch an old fact gone stale poorly even with the new fact in context: best 55% overall, most memory
    systems under 10%; recognizing is not acting (76% against 39% for one model), and a request that assumes the old
    state is the weakest case (STALE, arXiv 2605.06527). Deciding at write time whether an old entry still holds took
    a small model from 9% to 68% there; marking superseded entries, kept but inactive, was the largest single gain in
    StateMemBench (arXiv 2608.19652), where links between entries gave no clear gain.
  - A second search (games, tabletop and AI game masters; its sources not rechecked): models notice changes caused by
    actions far more often than changes caused by time passing (about 75% against 22 to 50%); an AI game master
    pulling an NPC's recent memories when the player talks to them; game quest logs keep active, completed and failed
    entries, with tiers for display only.
  - Quest logs record how a quest ended (Forien's Quest Log: In Progress, Completed, Failed); their known fault is
    turning every remark into a to-do (Lobanov), so only a commitment someone in the story made is a quest.
  - None of three published AI game masters read (ChatRPG v2, Labyrinth, SENNA) tracks quests or NPC promises.
- **Why a check-by and not a guessed deadline for "when the snow comes"**: a guessed deadline would print a quest as
  missed when the event came late, a new slip; a check-by asks instead.
- **Who interprets a time**: DMC, not `dmc` (the player, 2026-12-01). A word list in `dmc` (first light, noon, dusk)
  could never cover "lunch", "supper" or "after the market closes"; the model reads meaning well and notices time
  passing badly (above), so it interprets once, when it writes the quest, and `dmc` compares every time. `dmc` refuses
  a `due`, an `ask` or a scene time without a clock time, so the interpreting cannot be skipped.
- **The sunrise and sunset reference**: one row a Harptos month, printed beside the scene's date, so DMC does not call
  first light 5:15 one session and 6:00 the next. Its values are checked against the long campaign's own times, so it
  does not contradict what play already set.
- **Alternatives**: a refusal until DMC closes a quest past its due (the stashed draft of 2026-12-01; rejected: it
  stops the scene, and the clock can decide alone); an errands file read at the resume (rejected: no fewer tokens, and
  a read DMC can skip); a place on each errand (rejected by the player: errands need no place); a link from a late
  follow-up to the missed quest (rejected: StateMemBench found no gain, and the follow-up's text says it); tiers (main,
  side, errand) for what prints (open; for the player).

