---
description: "Task list for spec 047, a pronoun is never a row, and an ordinal above 30 is never a day"
---

# Tasks: A pronoun is never a row, and an ordinal above 30 is never a day

**Input**: `specs/047-pronouns-and-high-ordinals/spec.md`, `plan.md`

- [X] T001 [US1, US2] Tests first, `tests/Dmc.Tests/PersonRecords/RecordCheckTests.cs`:
  `APronounRowIsAFindingAndNotAWordTheNamesLinesDifferOn`, `APronounInASampleIsNoOnesName`; then
  `src/Dmc.Cli/PersonRecords/Pronouns.cs`, `RecordCheck.cs` and `RecordIndex.cs` (FR-001 to FR-003).
- [X] T002 [US3] Tests first, `RecordDatesTests.AnOrdinalAbove30IsNoDayAndNoWarning`; then `RecordDates.cs` (FR-005).
- [X] T003 Kit: migration 010's Judgments and `records-format.md` § Rows (FR-004).
- [X] T004 Documents: `.docs/dmc-reference.md`, `.docs/decisions.md`, `.docs/roadmap.md` (FR-006).
- [X] T007 Fixes from the code review, tests first: a pronoun row is in no `ambiguous-no-speaker` or `rows-disagree`
  finding (`APronounRowGivesNoOtherDraftFinding`); `check` reports a written one and the reminder, `BySpeaker` and the
  labels leave it out (`APronounInASampleIsNoOnesName`); a note, not a "now means" note
  (`RecordRulesTests.APronounRowIsANoteAndNeverMeansTwoPersons`); the old second person; the warning skips a run only
  when no day in it is from 1 to 30, and a digit that is not ASCII never throws (`AnOrdinalAbove30IsNoDayAndNoWarning`).
- [ ] T005 `dotnet test` passes on CI (SC-001).
- [ ] T006 On the maintainer's computer: `dmc records check rorns-landing` on `D:\Claude\dm-036` (SC-002).
