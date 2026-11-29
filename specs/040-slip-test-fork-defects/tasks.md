---
description: "Task list for spec 040, the slip test's forks see what play saw"
---

# Tasks: The slip test's forks see what play saw

**Input**: `specs/040-slip-test-fork-defects/spec.md`, `plan.md`

- [X] T001 [US1] Done in PR #296 (spec 032 T051): each run resumes its own base log in place.
- [X] T002 [US2] Tests first, `tests/Dmc.Tests/SlipTest/ForkDefectsTests.cs`:
  `TheBaseLogLeavesOutTheForkTurnsRequestRecordAndKeepsEveryOther`, `EveryRequestRecordOfTheForkTurnIsLeftOut`,
  `ARequestRecordOfAnEarlierTurnWithTheSameTextIsKept`, `TheRunSaysHowManyRequestRecordsItLeftOutAndTheRunsLogHoldsNone`;
  then `src/Dmc.SlipTest/LogRewriter.cs` and `Runner.cs` (FR-002).
- [X] T003 [US3] Tests first: `PrepareRefusesACopyFolderClaudeCodeDoesNotTrustInOneLine`,
  `RunRefusesACopyFolderClaudeCodeNoLongerTrustsBeforeAnyCall`, `AFolderIsTrustedWhenItOrAFolderAboveItIsAndNotAboveAGitRoot`,
  `TheTrustConfigIsBesideTheClaudeFolderUnlessClaudeConfigDirNamesIt`; then `src/Dmc.SlipTest/Trust.cs`, `Runner.cs`,
  `Program.cs` (FR-003). The fixtures trust the copy folder.
- [X] T004 [US1] Tests first: `AForkWithNoHookOutputWherePlayHadSomeFailsEvenIfDocumented`,
  `ThePilotNamesAForkThatGotNoHookOutputInOneLineWithNoTextOfPlay`; then `PilotCheck.cs` (FR-004).
- [X] T005 Documents: `specs/024-slip-test-runner/contracts/slip-test.md`, `.docs/development.md` § The slip test,
  `.docs/decisions.md`, `.docs/roadmap.md` (FR-005).
- [X] T006 `dotnet test` passes.
- [ ] T007 On the maintainer's computer: SC-001 and SC-002, the pilots of #252 and #270 without the interim wrapper;
  and a check that a real play log's fork turn has its `api-request-blob` before the fork message.
- [ ] T008 `/speckit-converge`, and the code review's fixes.
