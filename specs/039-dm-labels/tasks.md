---
description: "Task list for spec 039, a check for DM labels in changes the player can see (issue #258)"
---

# Tasks: A check for DM labels in changes the player can see

**Input**: Design documents from `specs/039-dm-labels/`

**Prerequisites**: plan.md, spec.md, research.md, quickstart.md, contracts/dmc-labels.md, contracts/slip-test-labels.md

**Tests**: requested by the spec (SC-001, SC-002).

## Phase 1: The check (User Stories 1 to 3)

- [X] T001 [US1] `src/Dmc.Cli/Labels/LabelSet.cs`: labels from the records and the minor table, the PCs, the PCs'
  words; whole-word, longest-first matching, a name part with its capital (FR-002).
- [X] T002 [US2] `src/Dmc.Cli/Labels/MetWords.cs`: the four sources of "met"; quoted speech; "Played on" (FR-004).
- [X] T003 [US1] [US3] `src/Dmc.Cli/Labels/LabelCheck.cs`: watched files, the changes of Edit, MultiEdit and Write, the
  unmet labels, the refusal's line, the hook's decision (FR-001, FR-003, FR-005, FR-006).
- [X] T004 [US1] `src/Dmc.Cli/Commands/LabelsCommand.cs` and `CommandTable.cs`: `dmc labels check`, the help, every
  failure silent.

## Phase 2: Tests of the check

- [X] T005 `tests/Dmc.Tests/Labels/LabelFixtures.cs`: an invented campaign, hook inputs, a log.
- [X] T006 `tests/Dmc.Tests/Labels/LabelsCheckContract.cs`: every acceptance scenario and edge case, in process and
  through the published binary (SC-001).

## Phase 3: The backtest (User Story 4)

- [X] T007 `src/Dmc.SlipTest/Dmc.SlipTest.csproj`, `src/Dmc.Cli/Dmc.Cli.csproj`: the reference to `dmc`, its
  internals, the platform marks (research R5).
- [X] T008 `src/Dmc.SlipTest/LabelBacktest.cs` and `Program.cs`: `labels` and `labels-score` (FR-007, FR-008).
- [X] T009 `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`: three invented logs and labelled sheets against a key
  (SC-002).

## Phase 4: Documentation

- [X] T010 `.docs/dmc-reference.md` (§ labels), `.docs/architecture.md`, `.docs/development.md` § The slip test,
  `.docs/roadmap.md`, `.docs/decisions.md` (FR-010).

## Phase 5: Code review fixes (PR #309)

- [X] T012 `MetWords.Has` takes the label and matches a one-word label with its capital, so "the brook" does not meet
  "Brook"; a one-word name with a capital (a `name` row, a one-word full name) is case-sensitive like a part.
- [X] T013 The PC's record gives its names, facts and entries to "met", never a row's speaker; the PCs are the active
  campaign's only, so an earlier campaign's PC is a label and their sheet meets nothing.
- [X] T014 The backtest counts a session log with no "Played on" day as met, as the hook does, and the summary counts
  them and each campaign's edits; `MetWords.Replies` skips a subagent's records, as the backtest does; `slip-test labels
  --help`.
- [X] T015 A summary on every test method.

## Phase 6: Polish

- [ ] T011 The trial on the maintainer's computer against the pass line fixed on #258 (quickstart.md, SC-003). Its
  result decides the wiring PR, which states SC-004's fork test; this PR changes no play, so it has no slip test.
