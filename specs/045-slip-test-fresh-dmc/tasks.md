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
- [ ] T005 The code review's fixes; `/speckit-converge` (the maintainer starts it).
