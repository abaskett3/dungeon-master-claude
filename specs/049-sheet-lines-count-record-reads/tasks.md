---
description: "Task list for spec 049, the hook's sheet lines count a sheet read from a record"
---

# Tasks: The hook's sheet lines count a sheet read from a record

**Input**: `specs/049-sheet-lines-count-record-reads/spec.md`, `plan.md`

- [X] T001 [US1] Tests, `tests/Dmc.Tests/Retrieval/SheetReminderShowsTests.cs`: quoted names, chained commands, a
  redirection, `--folder`, a path to `dmc`, PowerShell's `&`, and shows that print no sheet (FR-001).
- [X] T002 [US1] Tests `ARecordsShowThatPrintsTheSheetCountsAsARead` and `ARecordsShowThatDoesNotPrintTheSheetIsNotARead`
  in `SheetReminderContract.cs`; then `SheetReminder.Reads`, `ShowsIn`, `AddShows`, `Recent` and
  `RecordsCommand.Matches` made internal (FR-001, FR-002, FR-004).
- [X] T003 [US2] Test `AReadOfTheRecordFileCountsAsARead`; then the `records/` branch of `Reads` (FR-003).
- [X] T004 Documents (FR-005).
- [X] T005 `dotnet test` passes (SC-001).
- [X] T009 The code review's fixes: a show the command refuses does not count; a Read of another campaign's record does
  not count; a quoted path to `dmc` with spaces is found; the capped second pass reuses the people found; doc comments
  on the parser's tests (FR-001, FR-003, FR-006).
- [ ] T006 On the maintainer's computer: SC-002, a resume of Rorn's Landing's audited copy, then one message.
- [ ] T007 The slip test: not run (see the PR); the maintainer decides whether to run one.
- [ ] T008 `/speckit-converge` (the maintainer starts it).
