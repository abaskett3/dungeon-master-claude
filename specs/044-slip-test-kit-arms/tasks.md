---
description: "Task list for spec 044, fork mode takes a kit per arm"
---

# Tasks: Fork mode takes a kit per arm

**Input**: `specs/044-slip-test-kit-arms/spec.md`, `plan.md`

- [X] T001 [US1] Tests first, `tests/Dmc.Tests/SlipTest/KitArmTests.cs`:
  `AKitArmsRunsSeeItsKitInTheCopyAndTheOtherArmsSeeTheDmcFolders`, `AKitFolderNeedsItsRulesAndOnlyTheKitsParts`;
  then `src/Dmc.SlipTest/ArmKit.cs`, `Trial.cs`, `Runner.cs` (FR-001, FR-002).
- [X] T002 [US2] Tests first: `TheHistorysSkillLoadsGetTheKitsSkillWithTheirHeaderAndArgumentsKept`,
  `ASkillsBodyIsTheTextAfterItsFrontMatter`; then `LogRewriter.cs` and the run's line (FR-003).
- [X] T003 [US3] Tests first: `ThePilotsRulesCheckFailsWhenASkillLoadIsNotTheKits`; then `PilotCheck.cs` (FR-004).
- [X] T004 Documents (FR-005).
- [X] T005 `dotnet test` passes.
- [ ] T006 On the maintainer's computer: SC-001 (`/mnt/project-files/slips/kit-arms-local-prompt.md`).
- [X] T007 The code review's fixes: the kit's parts checked by kind, a skill that places its arguments refused, the
  kit table tested against `dmc install`'s, doc comments.
- [X] T009 [US4] Tests first, `tests/Dmc.Tests/SlipTest/DmcArmTests.cs`; then `src/Dmc.SlipTest/ArmDmc.cs`,
  `Trial.cs`, `ClaudeRunner.cs`, `Runner.cs`, `PilotCheck.cs`, `ContextHook.cs` (FR-006, FR-007), and the documents.
- [X] T010 On the maintainer's computer: SC-003 (the same prompt, part C). 2026-11-29, at c60a381: 2 points, 2 arms
  (0.4.3 and main's `dmc`), 4 runs; the `dmc` check passed 4 of 4, every trace's `at` was in the arm's folder, and a
  direct `claude -p` in the copy found the arm's `dmc` from both Bash and PowerShell. The pilot's notice check failed
  on notices play did not have, the pattern #311's pilot showed, which `allow.tsv` documents.
- [ ] T008 `/speckit-converge` (the maintainer starts it).
