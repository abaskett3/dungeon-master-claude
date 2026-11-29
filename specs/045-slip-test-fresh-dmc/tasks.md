---
description: "Task list for spec 045, a dmc per arm in fresh mode"
---

# Tasks: A dmc per arm in fresh mode

**Input**: `specs/045-slip-test-fresh-dmc/spec.md`, `plan.md`

- [X] T001 [US1] Test first, `tests/Dmc.Tests/SlipTest/DmcArmTests.cs`:
  `FreshModeGivesEachArmsBaseAndRunsItsDmcAndThePilotChecksThem`; the refusal test no longer expects fork mode; then
  `src/Dmc.SlipTest/Trial.cs`, `Runner.cs`, `PilotCheck.cs`, `ArmDmc.cs` (FR-001 to FR-003).
- [X] T002 Documents (FR-004).
- [X] T003 `dotnet test` passes.
- [ ] T004 On the maintainer's computer: SC-001, T029's pilot (`/mnt/project-files/slips/fresh-dmc-local-prompt.md`).
- [X] T005 The code review's fixes: fresh calls start from the DMC folder's local settings, an overlay's bad local
  settings are refused at `prepare`, the trace is set up inside the call's cleanup, the pilot checks only recorded
  bases, doc comments, an exact test of the settings after the last call (`AFreshOverlaysBadLocalSettingsAreRefusedBeforeAnyCall`).
- [X] T007 [US2] Tests first, `tests/Dmc.Tests/SlipTest/FailedCallTests.cs`; then `src/Dmc.SlipTest/Failures.cs`,
  `ClaudeRunner.cs`, `Runner.cs`, `BlindExport.cs`, `Scoring.cs` (FR-005, FR-006), and the documents.
- [ ] T006 `/speckit-converge` (the maintainer starts it).
