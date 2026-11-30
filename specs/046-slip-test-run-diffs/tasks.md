---
description: "Task list for spec 046, each slip-test run keeps its file changes"
---

# Tasks: Each slip-test run keeps its file changes

**Input**: `specs/046-slip-test-run-diffs/spec.md`, `plan.md`

- [X] T001 [US1] Tests, `tests/Dmc.Tests/SlipTest/RunChangesTests.cs`: a fork run and a fresh run that edit, add and
  delete a campaign file; a run that changes nothing; a failed call; the diff's format; then
  `src/Dmc.SlipTest/RunChanges.cs`, `Runner.cs`, `Failures.cs` (FR-001 to FR-003).
- [X] T002 [US2] Test `ExportCarriesEachDiffUnderItsId`; then `src/Dmc.SlipTest/BlindExport.cs` (FR-004).
- [X] T003 Documents (FR-005).
- [X] T004 `dotnet test` passes (SC-001).
- [X] T005 The code review's fixes: a failure's row is written even when a file cannot be read; a successful run's
  diff is written inside the cleanup's try; an empty file added or deleted gets its own line; the contract says a
  failure's diff may stand alone and that diffs can tell arms apart when their campaign files differ.
- [ ] T006 On the maintainer's computer: SC-002, with the next trial that scores file changes.
- [ ] T007 `/speckit-converge` (the maintainer starts it).
