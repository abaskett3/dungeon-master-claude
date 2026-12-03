# Implementation Plan: The game state as facts with one home, open orders that close, and the PC's place

**Branch**: `claude/project-thread-yu5vno` | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/050-game-state-model/spec.md` (issue #326, the first sub-issue of #264)

## Summary

A campaign's `game-state.md` becomes `game-state.json`: facts and lists with sources, in the shapes of the person
records (spec 036), plus three structures that hold one fact once: `places` (where each person is), `orders` (each
order or errand, with its state) and the combat tracker's rows. The existing `PostToolUse` hook (`dmc records edited`)
checks it after each edit. `dmc state show` prints it in the template's shape, and every reader of `game-state.md` in
`dmc` reads that print through one new function. `dmc state check` is the full save's list of open orders, orders past
due, temporary worn items to review and loose ends that restate an order. A person record's Looks entry gains `until`.
A migration converts the file. Before any of that is built, task T001 measures the cost on the long campaign, and the
build goes ahead only if it is inside the bound (SC-004); otherwise the fallback of the ruling applies.

## Technical Context

**Language/Version**: C# on .NET 10, Native AOT (`src/Dmc.Cli/Dmc.Cli.csproj`)

**Primary Dependencies**: none new; `System.Text.Json`'s `JsonDocument`, as `RecordFiles.Parse` reads records
(`src/Dmc.Cli/PersonRecords/RecordFiles.cs`)

**Storage**: `adventures/<campaign>/game-state.json` in place of `game-state.md`; `until` on a list entry of
`records/<slug>.json`

**Testing**: MSTest in `tests/Dmc.Tests` (rule tests, the print against the Markdown it came from, each reader on a
migrated fixture, the hook's contract in-process and on the binary, the migration's golden fixture); invented fixtures
only

**Target Platform**: Windows and Linux (x64)

**Project Type**: CLI (`dmc`) and the prompt kit (`kit/`)

**Performance Goals**: the hook runs after every edit of a campaign file, about one a player message (#264's table:
2,733 changes in 114 logs). The state's rules are one pass over one file of about 20 KB.

**Constraints**: `kit/dm-rules.md` no net growth; one-line errors; the play turn's token cost within +8% (SC-004)

**Scale/Scope**: the long campaign's `game-state.md` at its closing backup of 2026-11-26 is 17,419 bytes in 138 lines:
Party status 8,427 bytes (52 lines), Quests 2,246, Scene 2,008, Plan and standing orders 1,714, Pending 1,644, the
rest under 500 each. 56 of its 138 lines carry a scene mark (counted from
`rorns-landing_closed_20261126120922.zip`; no play text leaves the project folder).

## Constitution Check

| Principle | How this plan meets it |
|---|---|
| Core 1. Consistency | The state is in one file, `game-state.json`; a place, an order and a worn item's end are each held once (data-model.md). A resume reads the same facts (SC-002). |
| Core 2. Fun | The player stops getting errands offered back that play settled, and a PC who wakes up somewhere they never went. Nothing new to do in play. |
| Core 3. Low cost | Measured first (T001) on the long campaign; the bound is +8% a turn, and the fallback applies over it. Cost count below. |
| Development 1. Count the cost | Below: bytes to `kit/dm-rules.md` and each skill, and the resume's tokens from `dmc size`. |
| Development 2. No change breaks a campaign | A migration (the next free number at merge; #302 may take 012), with its shape check and golden fixture. A campaign before it keeps `game-state.md`, and every reader still reads that. |
| Development 3. One step | No new install step or dependency. |
| Development 4. Grounded | Each reader is cited with its file and line under Readers; the sizes are counted. The JSON size and the per-turn cost are estimates until T001 (marked). |
| Development 6. One home | The rules for the state's shape go in the `dmc-update-game-state` skill's format file, the full save's step in its skill, the read in the resume skill. `kit/dm-rules.md` points to them. |
| Development 7. Tests skip locally, fail on CI | No new tool; the binary contract tests use `TestEnv.Need` as the record tests do. |
| Dungeon Master 1 to 4 | Unchanged: the state holds what play decided; nothing changes how a story is built or a fight is run. |
| Documentation 1 to 4 | `.docs/campaign-files.md`, `architecture.md`, `dmc-reference.md`, `roadmap.md`, `decisions.md`, `user-guide.md` (the state's print for the player) in the same PR. |

## Project Structure

### Documentation (this feature)

```text
specs/050-game-state-model/
├── spec.md
├── plan.md              # this file
├── research.md          # R1 to R15
├── data-model.md        # the state file, places, orders, the tracker, until
├── contracts/
│   └── dmc-state.md     # dmc state show, check, draft; the hook's new refusals
├── quickstart.md        # T001's measurement, the live migration run, the slip test
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
src/Dmc.Cli/States/
├── StateModel.cs        # the records of data-model.md
├── StateFile.cs         # read game-state.json; GameStateText.Lines(root): the print or game-state.md's lines
├── StateRules.cs        # FR-002 to FR-004 and the shapes; reuses RecordSource and RecordDates
├── StatePrint.cs        # the template's shape
├── StateEdit.cs         # the hook's branch for game-state.json (FR-003's day change needs the old file)
├── StateCheck.cs        # dmc state check (FR-005)
└── StateDraft.cs        # dmc state draft, for the migration
src/Dmc.Cli/Commands/StateCommand.cs
src/Dmc.Cli/PersonRecords/RecordRules.cs   # until on a Looks entry (FR-006)
src/Dmc.Cli/PersonRecords/RecordEdit.cs    # route game-state.json to StateEdit
src/Dmc.Cli/{Size/ReadSet.cs, Size/ArcFlags.cs, Retrieval/SceneRead.cs, Retrieval/RowsReminder.cs,
             Retrieval/SheetReminder.cs, Sheets/SheetExport.cs, Sheets/SheetCheck.cs, Labels/…}
                                           # read GameStateText.Lines in place of game-state.md
src/Dmc.Cli/Campaign/MigrationChecks.cs    # the shape check
src/Dmc.SlipTest/                          # an arm's per-point overlay (R7)
kit/templates/campaign/game-state.json     # replaces game-state.md for a new campaign
kit/templates/session-log.md               # loose ends name an order's id
kit/skills/dmc-update-game-state/          # SKILL.md and state-format.md (the one home of the shape)
kit/skills/dmc-campaign-full-save/SKILL.md # run dmc state check, close or keep each line
kit/skills/dmc-resume-campaign/SKILL.md    # Read game-state.json (R1)
kit/skills/dmc-new-campaign/SKILL.md       # copy the JSON template
kit/migrations/012-game-state-json.md
tests/Dmc.Tests/States/ and Fixtures/migrations/012/
```

**Structure Decision**: a `States` folder (namespace `Dmc.States`, since a `GameState` namespace clashed with test variables of that name) beside `PersonRecords`, sharing its source and date rules rather than
copying them (Development 6). One hook command, as now: `dmc records edited` routes the new file, so
`kit/settings.json` does not change.

## Readers of `game-state.md` (all to read `GameStateText.Lines`)

From `grep -rn "game-state.md" src/Dmc.Cli`: `Size/ReadSet.cs:130` (the resume's read set and budget),
`Size/ArcFlags.cs:189` (the current session), `Retrieval/SceneRead.cs:50` (`dmc recall --scene`),
`Retrieval/RowsReminder.cs:59` and `Retrieval/SheetReminder.cs:101` (the Present line for the prompt hook),
`Sheets/SheetExport.cs:53` and `Sheets/SheetCheck.cs:311` (`dmc sheet`'s Now panel), and the label check's watched
files (`Commands/LabelsCommand.cs:32`). T002 confirms the list is complete with a test that fails on a new literal
`game-state.md` outside `States/`.

## Research decisions (research.md has the reasons)

- **R1. The resume Reads `game-state.json` itself, not the print.** Claude Code's Edit needs the file Read in the
  session first. Reading the print and then the JSON before the first edit would pay for the state twice (about
  7,000 tokens for the print plus 9,000 for the JSON, estimated). Reading the JSON once costs about +2,400 tokens a
  resume over today's Markdown (estimate: 17.4 KB to about 23 KB, 2 tokens for 5 characters). The print is for `dmc`'s
  readers and the player. **Estimate until T001.**
- **R2. The file is named `game-state.json`, not `state.json`.** The ruling named `state.json`; keeping the old stem
  makes each of the 8 mentions in `kit/dm-rules.md` and 35 in the skills (`grep -o`) one word changed in place (+2 bytes each),
  where a new name reads as a second file. The player confirms this with the plan.
- **R3. A changed fact carries the scene in play.** A fact whose value an edit changes must, in the same edit, have
  a source that is the scene in play (the rule of `RecordRules.cs:288`), the player's words or `inference`. So a fact's
  source always says when its value was last set, and a reader can tell a fresh value from an old one. The stale
  second line itself is answered by one home (FR-002, FR-008), not by this rule. Cost: about 8 bytes an edit
  (`"s97.3"`).
- **R4. The time jump is a change of the in-world day** in `Scene`'s date fact, compared with the file before the
  edit (the hook has the old and new strings of an Edit; whether a Write's hook input carries the file as it was is
  unverified; if not, a Write that changes the day is checked against the PC's place in the new file alone).
- **R5. The combat tracker is a list of rows** (`init`, `name`, `ac`, `hp`, `conditions`, `cell`, `acted`,
  `readied`) and facts (`Round`, `Current turn`), rewritten in one edit a reply as now. Its JSON is about 1.5 times its
  Markdown table; T001 measures it from the fights in the logs.
- **R6. Orders close with a source.** `done` and `dropped` need `closed`; `dmc state check` lists every open order at
  each full save, and DMC keeps one only by adding a `kept` entry with its reason and the scene. An order kept at three
  saves in a row with no new scene is listed as stale.
- **R7. The slip test lays a migrated state over each restored copy.** Fork mode restores `adventures/` from file
  history (spec 026), so the treatment would get the Markdown file. The runner gains an arm option, `overlay`, a
  folder of `<point>/` trees laid over the copy after the restore, as spec 029 adds `<point>.md` context. Each point's
  state is migrated once, before the runs, by the migration on a copy at that point; the conflicts are ruled by an
  agent and spot-checked by the player, and the overlays are hashed in the pass-line comment before the first run.
- **R8. The fallback.** If T001 finds a turn over +8%, `game-state.md` stays Markdown, its labelled lines get a
  `(sN.M)` source each, `places` and `orders` become fixed-format lines in their sections, and the same hook checks
  them. The rules of FR-002 to FR-006 are unchanged; only the file's shape differs.

## Cost count (Development 1)

| What | Change | Paid |
|---|---|---|
| `kit/dm-rules.md` | about +16 bytes from the file name (R2), offset by shortening line 42's table cell; net 0 | every turn |
| `dmc-update-game-state` | about +1,500 bytes: the format file's worked example moves to `state-format.md` (loaded only when needed); the skill gains the places, orders and changed-fact rules | when it loads |
| `dmc-campaign-full-save` | about +500 bytes: run `dmc state check`, close or keep each line | at a full save |
| `dmc-resume-campaign` | about +100 bytes (the file name and that it is Read whole) | at a resume |
| `dmc-new-campaign` | about +50 bytes | at setup |
| The resume | about +2,400 tokens (R1, estimate) on the long campaign's 77.5k (spec 036 SC-004): +3% | each resume |
| A play turn | the Edit's old and new text about 1.3 times today's 239 characters (estimate), plus the larger file in the cached context | each turn |

T001 replaces each estimate with a count before T003 starts.

## T001's result (2026-11-30): inside the bound; JSON goes ahead

Measured read only on the maintainer's computer, over the long campaign's 103 story sessions (3,932 typed player messages, 4,144 Edits of `game-state.md`; 0 Writes, 0 MultiEdits; 5 Edits could not be replayed). Tokens at 2 for 5 characters; `claude -p` on two files came within 3% of that. Counts only.

- **Converter, live file:** 138 lines, 78 with content: 46 facts, 19 lists, 10 places, 9 orders, no fight. 1 line unplaced (the template's intro line). 3 of 50 Pending bullets over six dates were orders.
- **Size (R1):** live file 17,281 to 23,566 bytes (×1.36), +2,514 tokens, 3.2% of the 77.6k resume (`dmc size`). Over all 103 resume reads: ×1.51, mean +3,431 tokens (median +3,052, p90 +6,006), 4.4% at the mean.
- **Edits (R5):** with `source` last and the changed-fact rule (R3), a JSON edit is ×2.78 its Markdown (×1.84 without R3); in fights ×1.67 (×1.31 without). R3's cost is the tail of a long value between a change and a `source` at the end, so data-model.md now puts `source` before the value.
- **Share of a player turn (SC-004, bound +8%):** turns average 473k tokens (median 332k), 2.4 requests a turn. All 3,884 turns: mean 1.99%, median 1.58%, p90 3.74%, max 8.96% (2 turns over 8%). Fights (899): mean 1.77%, p90 3.28%. Nearly all of it is the larger file in context (1.94%).
- **Carried count,** each edit's extra text kept in every later request of the session, as Claude Code keeps tool calls in the conversation: mean 4.76%, p90 8.1%, 400 turns over 8%; fights mean 4.33%, p90 6.03%; without R3, mean 3.11%, p90 5.21%. This is the closer model of a real session. With `source` before the value, the R3 cost falls toward the without-R3 numbers; T026 measures it after the build.

**Decision:** the mean is inside +8% on both counts, so `game-state.json` goes ahead (no R8 fallback). `source` moves before the value; T026 re-measures the carried count's p90 against the bound.

## T026's result (2026-11-30): inside the bound after the build

Repeated read only on the same 103 sessions, with the layout as built (a4eaadb) and the second live run's migrated file
in place of the converter's estimate. Counts only; the table is on #326.

- **Size:** the live file ×1.40 (17,281 to 24,116 bytes), +2,734 tokens, 3.5% of the 77.6k resume; over all 103 resume
  reads ×1.51, mean +3,434 tokens (p90 +6,000).
- **Edits:** ×2.18 their Markdown (×1.89 without R3; T001 ×2.78); in fights ×1.47 (T001 ×1.67).
- **Share of a turn:** per turn mean 1.97%, p90 3.66%, no turn over 8%; carried mean 3.67%, p90 6.15% (T001 8.1%),
  129 turns over 8%; fights carried mean 3.63%, p90 5.23%. The mean and the p90 are inside +8% on both counts.

## The slip test (SC-003)

Spec 041's 20 full-save fork points (t02 to t21, listed on #262) in fork mode, 3 runs a point an arm, the control the
released kit and `dmc` 0.5.1, the treatment this build with each point's overlay (R7). Scored blind from each run's
diff (spec 048) for (c) stale orders and (d) pairs of game-state lines that contradict each other; (a) and (b) as
spec 041 scored them, so a rise in either shows. The pass line, the overlays' hashes and the cost estimate go on #326
before any run. No counted run starts without the player's OK.

### The result (2026-11-30): fail

All 20 points, 120 runs, scored blind with seed 326 (#326). (c)+(d) per run: control 2.217, treatment 3.350 (ratio
1.511 against the pass line's 0.667; permutation p 0.9994). (a) fell from 7.433 to 4.367; (b) rose from 0.117 to 0.183.
The overlays' converter left some places held twice, so part of the treatment's (d) may come from the state the runs
started with; the split by the scorers' notes goes on #326 and does not change the verdict. The player rules on the
PR next.

## The quest log (2026-12-01; research R15, spec FR-012 to FR-018; accepted by the player)

After the second quick check's no-go (1.38 times the control on a4107c8), a brainstorm with the player in #326's
thread, outside research and a paper check of every scored stale-order item (R15). The design replaces `orders` and
the Plan and Quests sections with one quest log whose deadlines `dmc` reads off the clock.

**Order of work** (the player approved it on 2026-12-01; each stage's quick check is fixed on #326 before it runs):

1. **The test setup first** (T036), because two runs of the same points differ by about 10 items, as large as the
   effect sought: each point's state migrated by migration 012 itself, not the converter; a run that never reached
   the full save run again; one plan line one item; reworded lines counted by script; (c) counted for lines the
   session wrote, beside the total, so the backlog the migration clears does not flatter the treatment.
2. **Stage A** (T037 to T041): the quest log, clock times and the sunrise reference, missed by the clock, frozen closed quests, `dmc
   state archive` and the history file, the full save's quest list; migration 012 and the kit; then a quick check.
3. **Stage B** (T042): the note of FR-017, a person's history when they come into the scene; then a quick check.
4. **The full trial** (T031) only after both quick checks say go.

**Source changes:**

```text
src/Dmc.Cli/States/StateModel.cs     # Quest in place of Order; the history file's record
src/Dmc.Cli/States/Daylight.cs       # new: sunrise and sunset a month, printed as a reference
src/Dmc.Cli/States/InWorldDate.cs    # a date with a clock time (minutes after midnight), compared as one
src/Dmc.Cli/States/StateRules.cs     # FR-012's shape, FR-013's clock time, FR-015's frozen entries
src/Dmc.Cli/States/StateEdit.cs      # FR-014's note when the time passes a due or ask; FR-017's note
src/Dmc.Cli/States/StatePrint.cs     # Active, Missed (by the clock) and Closed this session
src/Dmc.Cli/States/StateCheck.cs     # FR-018 in place of the open-order lines
src/Dmc.Cli/States/QuestHistory.cs   # new: read, append and the only-added rule for quest-history.json
src/Dmc.Cli/Commands/StateCommand.cs # dmc state archive
src/Dmc.Cli/PersonRecords/RecordEdit.cs  # route quest-history.json to its rule
kit/skills/dmc-update-game-state/state-format.md, SKILL.md   # Quests in place of Orders
kit/skills/dmc-campaign-full-save/SKILL.md                    # the quest list, then dmc state archive
kit/migrations/012-game-state-json.md   # orders, plans and the Quests lists become quests; Completed and Failed
                                        # go to the history; rotas and house rules to Standing rules
kit/templates/game-state.md, templates/campaign/game-state.json
src/Dmc.SlipTest/                       # T036
```

**Migration:** 012 has not been released, so it changes in place and no new migration is needed; its golden fixture
and shape check change with it.

**Constitution:**
- **Core 1:** a commitment has one home, and its end is decided once by the clock or by DMC, never restated.
- **Core 3:** the history leaves the resume's read; the cost table below is an estimate until T041 measures it.
- **Development 4:** the paper check's counts and the sources are in R15; the sunrise table's values are checked
  against the long campaign's own times (T037).
- **Dungeon Master:** a missed quest is the story's to react to; `dmc` only says that its time passed.

The sunrise table is keyed on the Harptos months `InWorldDate` already reads; the calendar's own spec (#302, PR 330)
reviews what this means for it once the player approves this plan.

| What | Change (estimate) | Paid |
|---|---|---|
| `game-state.json` | smaller: the Completed and Failed lists and closed orders leave it | each resume, each turn |
| `state-format.md` | about +600 bytes: Quests in place of Orders, writing a clock time with the words | when it loads |
| `dmc-campaign-full-save` | about +200 bytes: the quest list, then `dmc state archive` | at a full save |
| `kit/dm-rules.md` | none: "standing orders" becomes "quests" in place | every turn |
| A hook note | about 40 tokens a quest whose time passed, 60 a person who comes in with history | when it fires |

## The Markdown file (2026-12-02; FR-019, proposed for the player's review)

Stage A's quick check (#326) passed its main measure and failed on cost: a turn +18% against SC-004's +8%. The
player chose the middle way, which SC-004 names as the fallback.

**What changes:** only how the state is stored. A new reader, `StateMarkdown`, reads `game-state.md` into
`GameStateRecord`: `## ` a section, `### ` a person under Party status or a list elsewhere, `- **Key**: value (source)`
a fact, `- text (source)` an entry, `- qN: by → to: text[; with …][; due …|; ask …][; done|dropped|missed sM.N] (source)`
a quest under Quests, `- Person: place (source)` under Places, and the combat table. The source is the last bracket
when it has a source's shape. A writer prints a record back in the same shape, for `dmc state archive` and the
migration; a test holds that reading then writing a fixture gives it back byte for byte. `StateFile.Read` takes the
Markdown when the campaign is at the new standard, so every caller is unchanged.

**What stays:** `StateRules`, `StatePrint`, `StateCheck`, `StateEdit` (the frozen quests and the time note),
`QuestClock`, `Daylight`, `QuestHistory` and the hook's routing, with `game-state.md` in place of `game-state.json`.

**Kit:** `state-format.md` describes the line shapes instead of the JSON; the update skill edits Markdown lines;
the resume reads the file and `dmc state show --missed`; migration 012 reshapes the file in place. The full save's
check no longer asks for an earlier "The player was about to" line to be written again; it asks to take it off.

**Cost:** the file is the old one plus a source mark on each line and the Places section, in place of the Present
line and the block place lines. The quick check measures a turn against the +8% bound.

**As built (2026-12-02):** no writer. The file is only ever edited by DMC with Edit, so `dmc` writes it in one place,
`dmc state archive`, which takes the archived quest lines out (`QuestHistory.Without`) and leaves every other line as it
was; a writer and its round-trip test would guard a path nothing takes. Each model entry carries its line number, so a
refusal names it (`game-state.md line 35: …`). A Present line, a place inside a party block and a Plan and standing
orders entry are refused. The template is `templates/campaign/game-state.md` again, in the checked shape, and
`templates/campaign/game-state.json` is gone. Migration 012 is `012-game-state-lines.md`, its check `state-checked`.

**Order:** the reader and writer with their round-trip test; the rules' tests moved to Markdown fixtures; the kit and
migration 012; the docs; then a quick check with the same pass line plus the cost bound, on the player's go.

## Complexity Tracking

| Choice | Why | Simpler option rejected because |
|---|---|---|
| A runner overlay (R7) | fork points need the treatment's migrated state | fresh mode loses the play that a full save saves |
| A changed fact must carry the scene in play (R3) | makes a stale second line a refusal | a source that is never updated says nothing |
