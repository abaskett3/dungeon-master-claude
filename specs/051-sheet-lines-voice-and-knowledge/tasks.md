---
description: "Task list for spec 051, Voice and what a person knows in the hook's sheet lines"
---

# Tasks: Voice and what a person knows in the hook's sheet lines

**Input**: `specs/051-sheet-lines-voice-and-knowledge/spec.md`, `plan.md`

- [X] T001 [US1] Tests in `SheetReminderKnowsTests.cs`: the section up to the next section, a deeper heading kept,
  comments left out, no section, the latest kept over the cap, field lines before knowledge, a person with only
  knowledge (FR-002, FR-003).
- [X] T002 [US1] `Fields` gains Voice; `KnowsLines`, `KnowsBlock` and the two passes of `Lines` (FR-001 to FR-003).
- [X] T003 [US2] Tests `ANewSceneShowsItsPeopleAgain` and `AReadOfASheetOrARecordDoesNotCount`; `Seen` by scene,
  the read parsing removed, `Found.Scene` used by `ContextCheckCommand` (FR-004).
- [X] T004 [US3] The header and every contract test that names it (FR-005).
- [X] T005 [US1] Test `ARecordsVoiceAndKnowledgePrint` (US1 scenario 3).
- [X] T006 Documents (FR-006).
- [X] T007 `dotnet test` passes (SC-001).
- [ ] T008 The pass line fixed on #253 (the maintainer).
- [ ] T009 SC-003 on the maintainer's computer: the hook over the archive's typed turns, 0.5.1 against this build.
- [ ] T010 SC-002, the slip test, on the maintainer's computer, one night after #264's.
- [ ] T011 The code review on the finished PR, and `/speckit-converge`.
