---
description: "Task list for spec 052, Voice and what a person knows in the hook's sheet lines"
---

# Tasks: Voice and what a person knows in the hook's sheet lines

**Input**: `specs/052-sheet-lines-voice-and-knowledge/spec.md`, `plan.md`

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
- [X] T011 The code review's fixes (PR #328): no knowledge for a person whose field lines did not fit; a latest line
  too long is cut, not lost; a return to an earlier set of people is a new scene; the cap counts the prefix and
  reserves the count line only when needed; only a person with neither lines nor knowledge goes to canon.
- [X] T013 The quick check (comment of 2026-12-01 on #253): no go, F+V 0.87x, e 13 against 12, delivery 62%.
- [X] T014 The delivery fix: three passes in `Lines` (looks and voice, knowledge, the rest); tests
  `VoiceAndKnowledgeComeBeforeNumbersAndItems` and the cap test updated (FR-003).
- [ ] T015 The quick check again on the fix: now the #335 replay's moments 3 and 4 (the maintainer, 2026-12-10).
- [X] T016 Main merged in (spec 055's minor rows join the three passes, printed with the minor table's label).
- [X] T017 FR-007, the knows rule line after the header; test `TheKnowsRulePrintsOnceAndOnlyWithKnowledge` and the
  tests that print knowledge updated.
- [ ] T012 `/speckit-converge` (the maintainer starts it).
