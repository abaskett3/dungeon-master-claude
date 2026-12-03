# Tasks: The game state as facts with one home, open orders that close, and the PC's place

**Input**: `specs/050-game-state-model/` (spec.md, plan.md, data-model.md)

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: the user story of spec.md (US1 to US6)

---

## Phase 0: The cost gate (blocks everything after it)

- [X] T001 Measure the cost on the long campaign, read only, with a throwaway script outside the repository: convert
  `game-state.md` at several points of play to the shape of data-model.md; replay the logged Edits of `game-state.md`
  as JSON Edits; report the file's bytes and tokens, the resume's change (plan R1), the mean old and new text of a
  turn's edit, the tracker edit in fights (R5), and the share of a turn's tokens it adds. Counts only on #326. Over
  +8% a turn: stop, and the plan's R8 fallback replaces Phases 1 to 5. **Done 2026-11-30**: inside the bound; the
  numbers are in plan.md § T001's result and on #326.
- [X] T002 A toolkit test that fails on a literal `game-state.md` in `src/Dmc.Cli` outside `States/` and the
  allowed readers' one call each

## Phase 1: Foundational

- [X] T003 `src/Dmc.Cli/States/StateModel.cs`: fact, list entry, place, order, combat (data-model.md)
- [X] T004 `src/Dmc.Cli/States/StateFile.cs`: read `game-state.json` (problems for unknown keys and wrong types);
  `GameStateText.Lines(root)`: the print without sources, or `game-state.md`'s lines in a campaign before the new
  standard
- [X] T005 `src/Dmc.Cli/States/StateRules.cs`: one value a key, sources (reusing `RecordSource` and the scene book of
  `RecordRules`), full dates (`RecordDates`), one place a person and a known person, order ids and states
- [X] T006 [P] Tests `tests/Dmc.Tests/States/StateRulesTests.cs`

## Phase 2: US1 and US3 (the check after each edit) (P1)

- [X] T007 [US1] [US3] `src/Dmc.Cli/States/StateEdit.cs`: a changed fact carries the scene in play (R3); a change of
  the in-world day leaves no PC without a place (FR-003, R4); routed from `RecordEdit.Decide`
- [X] T008 [US1] [US3] Rows for `game-state.json` in `tests/Dmc.Tests/States/StateEditedContract.cs` (in-process and on the binary): each
  refusal one line, exit 2; the good edit passes

## Phase 3: US5 (the print and the readers) (P1)

- [X] T009 [US5] `src/Dmc.Cli/States/StatePrint.cs`: the template's shape, Present and party places from `places`
- [X] T010 [US5] `dmc state show <campaign>` in `src/Dmc.Cli/Commands/StateCommand.cs` and `CommandTable.cs`
- [X] T011 [US5] The readers through `GameStateText.Lines`: `Size/ReadSet.cs` (Read whole: the JSON is what the resume
  reads, R1), `Size/ArcFlags.cs`, `Retrieval/SceneRead.cs`, `Retrieval/RowsReminder.cs`, `Retrieval/SheetReminder.cs`,
  `Sheets/SheetExport.cs`, `Sheets/SheetCheck.cs`, the label check's watched files
- [X] T012 [P] [US5] Tests: a fixture `game-state.md` and its `game-state.json` give the same output from each reader

## Phase 4: US2 and US4 (the full save's check) (P1, P2)

- [X] T013 [US2] [US4] `src/Dmc.Cli/States/StateCheck.cs` and `dmc state check <campaign>` (FR-005, R6)
- [X] T014 [US4] `until` on a `Looks` entry in `src/Dmc.Cli/PersonRecords/RecordModel.cs`, `RecordFiles.cs`,
  `RecordRules.cs` (a date in it is a full date)
- [X] T015 [P] [US2] [US4] Tests and contract rows for `dmc state check`

## Phase 5: US6 (the migration) (P1)

- [X] T016 [US6] `dmc state draft <campaign>` in `src/Dmc.Cli/States/StateDraft.cs`: the labelled lines as facts,
  each with its scene mark as source or null; never writes in the campaign
- [X] T017 [US6] The shape check in `src/Dmc.Cli/Campaign/MigrationChecks.cs`, with tests
- [X] T018 [US6] `kit/migrations/012-game-state-json.md` (renumber if another migration merges first)
- [X] T019 [US6] Golden fixture `tests/Dmc.Tests/Fixtures/migrations/012/`

## Phase 6: The kit and the documents

- [X] T020 `kit/templates/campaign/game-state.json`; `kit/templates/session-log.md` (loose ends name an order's id)
- [X] T021 `kit/skills/dmc-update-game-state/` (SKILL.md and `state-format.md`), `dmc-campaign-full-save`,
  `dmc-resume-campaign`, `dmc-new-campaign`, and the other skills' mentions (R2); `kit/dm-rules.md` net 0 bytes
- [X] T022 `.docs/campaign-files.md`, `architecture.md`, `dmc-reference.md`, `user-guide.md`, `roadmap.md`,
  `decisions.md`

## Phase 7: The slip test runner (R7)

- [X] T023 `src/Dmc.SlipTest/`: an arm's `overlay` folder of `<point>/` trees laid over the copy after the restore,
  checked by the pilot; tests in `tests/Dmc.Tests/SlipTest/`

## Polish

- [X] T024 Run the migration live once in a scratch DMC folder on the golden fixture's `before/` (development.md
  § Changing a campaign-file standard, step 5)
- [X] T025 SC-005: the migration on a copy of the long campaign, outside play, passes `dmc campaign verify`
- [X] T026 SC-004: the resume's tokens and a turn's tokens after the migration against before
- [X] T027 Slip test (`.docs/development.md` § The slip test): the pass line on #326 before any run, the overlays
  hashed, the pilot, then the counted run only on the player's OK; the result on #326 and in the PR (2026-11-30: fail,
  plan.md § The result)
- [ ] T028 The code review once on the PR; `/speckit-converge` until it adds no tasks

## Phase 8: After the slip test (research R11, R12; the player's ruling of 2026-12-01: fix, then test again)

- [X] T029 `here` places: `StatePrint.IsHere`, `AtScene`, `Shown`; Present and the party blocks print them; the rules
  refuse a place in the Location's words; the move rule counts `here`; state-format.md, the update and resume skills,
  migration 012 step 4, the 012 fixture and the docs
- [X] T030 `dmc state check` lists each What is happening and Pending entry, and The player was about to, from an
  earlier session; the full save confirms or removes each; tests
- [ ] T031 The second slip test: the converter one place a person, `here` for the scene; the pass line on #326 before
  any run, the overlays hashed, the pilot, the counted run, the result on #326 and in the PR (2026-12-01: stopped at 44
  of 120 runs on the player's word, for the quick check first; to be run again after T033 says go)
- [X] T032 The move note (research R13): `StateEdit.Along` names who moved with the scene and who did not;
  state-format.md Places; the contract, the reference and a test
- [ ] T033 The quick check (`.docs/development.md` § The quick check) on T032: 6 points, 2 treatment runs each, the
  first trial's control runs mixed in blind; the full trial only on its go (2026-12-01: no go, research R14)
- [X] T034 The move note names spots and a fight's cells; a spot only inside the scene (state-format.md, migration
  012 step 4); the runner replaces the shell spellings of the DMC folder (`LogRewriter.ShellForms`); tests
- [X] T035 The quick check again on T034, with fresh control runs beside it (the old ones read the DMC folder)
  (2026-12-01: no go, 1.38 times the control; the paper check of research R15 followed)

## Phase 9: The quest log (research R15, FR-012 to FR-018; plan.md § The quest log; the player approved the spec and plan on 2026-12-01)

- [ ] T036 The test setup (plan.md § The quest log, item 1): migration 012 run once a point for the overlays, hashed;
  runs that never reached the full save run again; one plan line one item in the scorer's brief; reworded lines
  counted by script; (c) split into lines the session wrote and lines it started with
- [X] T037 [US7] A clock time in `InWorldDate`; FR-013's rule (a `due`, an `ask` and the scene's time need one);
  `Daylight` (sunrise and sunset a month, checked against the long campaign's own times, counts only) printed beside
  the scene's date; a scene time with two clock times is refused (one migrated point held 6:15 AM and 5:05 PM in one
  line, 2026-12-01); tests. Done 2026-12-01, but for the table's check against the campaign's times, which reads the
  player's machine and runs with T041's setup
- [X] T038 [US7] `Quest` in place of `Order`: FR-012's shape and rules, FR-015's frozen entries, the print's Active,
  Missed and Closed this session (FR-014), and FR-014's note when the time passes a `due` or `ask`; the contract and
  tests; the print keeps `## Quests` / `### Active` for the open quests, or `SceneRead.Text` changes with
  a test, because after PR 329 the scene read takes its search words from them (`Retrieval/SceneRead.cs`)
- [X] T039 [US7] `quest-history.json` and `dmc state archive` (FR-016); `dmc state check`'s quest lines (FR-018);
  the hook's rule for the history file; tests
- [X] T040 [US7] Migration 012 (DM conduct rules under Pending move to `story/dm-notes.md`, not the state: found
  at the six quick-check points, 2026-12-01), its fixture and shape check; state-format.md, the update and full-save skills, the
  templates; the docs (`campaign-files.md`, `dmc-reference.md`, `architecture.md`, `decisions.md`, `roadmap.md`)
- [X] T041 Stage A's quick check (2026-12-02: no-go, #326; Phase 10 follows): the pass line on #326 before any run; the cost of the resume and a turn against
  T026's
- [ ] T042 [US8] FR-017's note (a person's latest history when they come into the scene); tests; then stage B's
  quick check

## Phase 10: The Markdown file (FR-019, plan.md § The Markdown file; chosen by the player 2026-12-02)

- [X] T043 `StateMarkdown`: read `game-state.md`'s line shapes into `GameStateRecord`, write it back; a round-trip
  test on every fixture; a line it cannot read is refused naming the shape (as built: no writer, see plan.md § As built;
  a test reads each line shape into the model)
- [X] T044 `StateFile.Read` and the hook take `game-state.md` at the new standard; `dmc state show --missed`; the
  States tests on Markdown fixtures
- [X] T045 The kit: `state-format.md`, the update, resume and full-save skills, the template with `## Places`;
  the full save's check takes off an earlier "The player was about to" line (stage A's (b) rise)
- [X] T046 Migration 012 reshapes `game-state.md` in place; its fixture and accounting; the docs
- [X] T047 The quick check: the test setup closes done quests with their real scene; the pass line, with a turn
  within +8% of the control, on #326 before any run, on the player's go (2026-12-02/03: no go, #326; the cost was refused edits redone, 13.4 a run against 0.9)
- [X] T048 Cut the refusals (the T047 token breakdown): a quest's own line gives its state under any heading; a
  refusal names up to three breaks, each with the fix `dmc` can give (the latest scene, the scene's year, the full
  name); a Present line's refusal says to delete it; the update skill and state-format.md say so
- [ ] T049 The quick check again, on the player's go: the setup takes an errand's or a place's words out of the line
  they came from (migration 012 steps 4 and 5); the same pass line

