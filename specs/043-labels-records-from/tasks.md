# Tasks: The label backtest reads the campaigns from an audited copy (issue #310)

**Input**: `specs/043-labels-records-from/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: requested. SC-001 makes every acceptance scenario a test, in `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`.

## Phase 1: Setup

None. No new project, package or fixture file.

## Phase 2: Foundational

- [X] T001 Parse `--records-from <folder>` in `LabelBacktest.Run` in `src/Dmc.SlipTest/LabelBacktest.cs`: accepted only
  with a value and only for `labels`; with `labels-score`, or with no value, throw `SlipTestException(Usage)`. Add
  `[--records-from <DMC folder>]` after `--folder <DMC folder>` in `Usage`. Update the XML comments of `Run` and of the
  class summary.
- [X] T002 In `Run`, resolve the campaigns' folder: `Folders.Full(recordsFrom)` when given, else the DMC folder. When
  given and `!DmcFolder.IsDmcFolder(...)`, throw `SlipTestException($"{recordsFrom} is not a DMC folder")` before
  anything is written.
- [X] T003 Add a `string campaigns` parameter to `Collect` (after `dmc`), with its `<param>` comment ("the DMC folder
  each campaign is read from: `--records-from`, else `dmc`"), and call `LabelSet.Build(campaigns, campaign)` there.
  Keep `Place(dmc, cwd, file)` and the log folder on `dmc` (research R1). Update `Collect`'s summary.

**Checkpoint**: the code builds; the existing `LabelBacktest` tests pass unchanged except where T006 changes them.

## Phase 3: User Story 1 - The trial runs on the live logs against audited records (P1)

**Goal**: an edit placed in `--folder` is checked against the campaign as it is in `--records-from`.

**Independent Test**: logs for a folder with no records and the records in a second folder give the same sheets as
the fixture with the records in the first.

- [X] T004 [US1] In `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`, add tests:
  1. `ACopysRecordsCheckTheLiveLogs`: `_folder = LabelFixtures.NewFolder(withRecords: false)` (made in the test, the
     one from `Start` deleted first), a copy `LabelFixtures.NewFolder()`, `ThreeLogs()`, run with `--records-from`
     the copy. `flags.tsv` and `sample.tsv` are byte for byte those of the same logs on a fixture with records.
  2. `WithoutTheOptionAFolderWithNoRecordsChecksNothing`: the same folders without the option: `flags.tsv` has only
     its header and the summary has `watched edits in a campaign with no records: 5`.
  3. `TheCopysSessionLogsMeetNames`: delete `story/sessions/session-001.md` from the live folder only; with
     `--records-from` the copy, the canon Write that adds Pella Drum is not flagged.
  4. `TheCopysEarlierCampaignIsReadToo`: the copy's campaign continues `salt-before` (as
     `LabelsCheckContract.AnEarlierCampaignsPcIsAPersonAndTheirWordsAreNotMet` builds it), whose record names a person
     the held-out log adds to the game state; the flag names that person.
  5. `ACampaignTheCopyLacksIsCountedWithNoRecords`: the copy has no `salt-hollow` campaign folder; the summary counts
     the edits under `watched edits in a campaign with no records`.

  Item 1 makes its baseline by running the fixture with records first, then making that fixture the copy (analyze
  A1). Item 3 keeps the DMC folder's session log and deletes the copy's, so only the copy's can meet the name. Item 4
  uses a record `ivo-marsh.json` in the copy's `salt-before` and a held-out edit that adds `- Ivo Marsh waits.`
  (analyze U1). `TheSameFolderAsTheCopyChangesNothing` covers the edge case of one folder for both (analyze C1).

**Checkpoint**: User Story 1's tests pass.

## Phase 4: User Story 2 - The summary says where the campaigns came from (P1)

- [X] T005 [US2] In `Write` in `src/Dmc.SlipTest/LabelBacktest.cs`, add a `string campaigns` parameter (its
  `<param>` comment) and write, after the `held out:` line and before the counts, exactly
  `campaigns read from: <campaigns>` and
  `records: today's, not as they were at each edit (spec 039 research R4)` (data-model.md). Pass it from `Run`.
- [X] T006 [US2] In `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`: in `TheSheetsHoldEveryFlagTheSampleAndTheCounts`,
  assert the summary's second and third lines name `Folders.Full(_folder)` and the records line; in
  `ACopysRecordsCheckTheLiveLogs`, that the second line names the copy. Add `TheScoreReadsASummaryWithTheNewLines`:
  write the summary of a real run, label the sheets with `Label`'s pattern, and check `labels-score` gives the same
  `misses:` line as with the old two-line summary.

## Phase 5: User Story 3 - The sheets never land in the copy (P1)

- [X] T007 [US3] In `Run`, call `Folders.GuardWrite(Path.Combine(work, "flags.tsv"), campaigns, claudeHome)` after
  the DMC folder's guard, when the campaigns' folder is not the DMC folder (research R2).
- [X] T008 [US3] Tests in `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`: a work folder inside the copy, and one inside
  the copy's project folder (`Path.Combine(_home, "projects", Folders.Slug(copy), "trial")`), each exit 1 with
  `slip-test: refused to write` and no `flags.tsv`; `--records-from` a folder that is not a DMC folder gives
  `slip-test: <folder> is not a DMC folder`; and in `AMalformedCommandLineGivesTheUsage`, `--records-from` with no
  value and with `labels-score` give the usage.

## Phase 6: Polish

- [X] T009 [P] `.docs/development.md` § The label check's trial: name `--records-from` (what comes from each folder,
  the guard), the two summary lines, and its run command; link `specs/043-labels-records-from/`.
- [X] T010 [P] `.docs/roadmap.md`: spec 039's row from "In review: built, the trial not run" to "Merged (PR #309); the
  trial not run"; add spec 043's row (issue #310) with its status.
- [X] T011 [P] `src/Dmc.SlipTest/Program.cs`'s class summary names spec 043's contract next to spec 039's.
- [X] T015 [P] `.docs/decisions.md`: "The label trial reads the campaigns from an audited copy", with the reasons of
  spec § Background (analyze D1).
- [X] T012 Run the full suite (`dotnet test`) and the build with warnings as errors; record the counts for the PR.
- [X] T013 On the maintainer's computer, the quickstart's step 2 checks only that `rorns-landing` has watched edits
  checked (SC-003): run with `--work` in the scratchpad, read the counts only, delete the scratch sheets. This is not
  the trial; #258's trial runs after the merge.
- [X] T014 If the change alters how DMC plays (CLAUDE.md § Git and GitHub, "Slip test", says what counts), run the
  slip test against the pass line in the issue and put the result in the PR. It does not: play never calls
  `slip-test`; the PR says so.

## Dependencies & Execution Order

- T001 → T002 → T003 (one method chain in one file).
- US1 (T004) needs T003. US2 (T005, T006) needs T002. US3 (T007, T008) needs T002.
- T005 and T007 touch the same file as T001 to T003, so they run in order, not in parallel.
- Polish T009 to T011 and T015 are different files and run in parallel after the code; T012 after all; T013 after T012.

## Parallel Opportunities

- T009, T010, T011 and T015.
- The test tasks T004, T006 and T008 are in one file and run in order.

## Implementation Strategy

All three stories are P1 and small; they ship together in one PR (`.docs/development.md` § Spec-driven changes). The
MVP is User Story 1, which alone lets #258's trial run.

## Phase 7: Code review of PR #313

The built-in code review found 7 problems; the maintainer approved all seven fixes.

- [X] T016 `.docs/development.md` § The label check's trial: for a campaign whose records are in a copy, point at
  spec 043's `quickstart.md` for the run command (spec 039's has no `--records-from`).
- [X] T017 `src/Dmc.SlipTest/LabelBacktest.cs`: `DmcFolderOf` refuses an empty or malformed `--folder` or
  `--records-from` in one line instead of an unhandled `ArgumentException` (FR-003).
- [X] T018 `Place` keeps an edit whose campaign is in either folder, so a campaign only the copy holds is checked.
- [X] T019 `src/Dmc.SlipTest/Folders.cs`: `GuardWrite`'s refusal names the folder the path is inside.
- [X] T020 `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`: the empty path for both options, the refusal's folder, and
  `ACampaignOnlyTheCopyHoldsIsChecked`.
- [X] T021 `.docs/roadmap.md`: spec 043's row links to `decisions.md`.
- [X] T022 `Run` guards the work folder in one loop over the distinct folders.
