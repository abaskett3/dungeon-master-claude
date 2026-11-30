# Tasks: The label check counts what the player has seen, and runs in shadow mode

**Input**: `specs/046-labels-seen-and-shadow/` (spec.md, plan.md, research.md, contracts/)

**Tests**: requested. SC-001 makes every acceptance scenario a test, in `tests/Dmc.Tests/Labels/`.

## Phase 1: Foundational

- [X] T001 `src/Dmc.Cli/Labels/MetWords.cs`: replies and session logs count in full (drop `QuotedIn` and the quote
  pattern); `CampaignTexts.Logs` holds each log's text; `Has` also looks up `Label.Bare`.
- [X] T002 `src/Dmc.Cli/Labels/LabelSet.cs`: `Label.Bare`; `Bare` strips `ReadSet.CommonWords` and `MoreTitles` from the
  start; `IsDescription`; a description and its parts are never labels.
- [X] T003 `src/Dmc.Cli/Labels/LabelCheck.cs`: `LabelDecision`; `Decide` returns it; `Shadow` appends rows under
  `ShadowHeader`; `LineWith` and `Cell` move here from the backtest; the refusal says "no player message, reply or
  session log does".

## Phase 2: User Stories 1 to 3 (P1) - seen names, ranks, descriptions

- [X] T004 `tests/Dmc.Tests/Labels/LabelFixtures.cs`: session 1's narration no longer names Mossa Venn.
- [X] T005 `tests/Dmc.Tests/Labels/LabelsCheckContract.cs`: `NarrationInASessionLogMeetsTheName`,
  `QuotedSpeechAndNarrationInDmcsReplyMeetTheName`, `ARankDoesNotHideANameThePlayerHasSeen`,
  `ADescriptionIsNotALabelButAnEpithetIs`.

## Phase 3: User Story 4 (P1) - shadow mode

- [X] T006 `src/Dmc.Cli/Commands/LabelsCommand.cs`: `check --shadow`; any other argument is the usage error.
- [X] T007 `kit/settings.json`: the `PreToolUse` hook `dmc labels check --shadow >/dev/null 2>&1 || true`.
- [X] T008 Tests: `ShadowModeLogsEachFlagAndRefusesNothing`, `ShadowModeWritesNothingForACleanEdit`,
  `AShadowLogThatCannotBeWrittenStillLetsTheEditThrough`, `OnlyShadowMayFollowCheck`.

## Phase 4: User Stories 5 and 6 - the trial

- [X] T009 `src/Dmc.SlipTest/LabelBacktest.cs`: `--shadow`; `FromShadow`; `Checked.Call`; the summary line; the session
  logs dated by the play session's first day.
- [X] T010 `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`: `ShadowFlagsReplaceTheReplaysForHeldOutSessions`,
  `ShadowWithNoShadowLogStops`, `ASessionLogOfThePlaySessionsOwnDayDoesNotMeetAName`, the usage line.

## Phase 5: Polish

- [X] T011 Documentation: `.docs/dmc-reference.md` § labels, `.docs/architecture.md`, `.docs/development.md` § The
  label check's trial, `.docs/roadmap.md`, `.docs/decisions.md`.
- [ ] T012 SC-002, not counted: on the maintainer's computer, rerun `slip-test labels` with the trial's command into a
  new work folder and compare its held-out flags with the 26 labelled ones (the 4 real kept, 20 or more false gone).
- [X] T013 Slip test: none runs; the PR says why (the shadow hook prints nothing and exits 0).
- [ ] T014 The pass line for the counted shadow trial is posted on #258 before any scoring, on the maintainer's word.
