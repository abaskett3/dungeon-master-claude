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
- [X] T008 Fixes from the code review, tests first: the fork turn starts after the previous message on the fork's chain,
  not one a rewind abandoned (`AMessageOnARewoundBranchDoesNotStartTheForkTurn`); a message of several text blocks is
  found (`AMessageOfSeveralTextBlocksIsFoundInItsRequestRecord`); a second `prepare` makes the copy from nothing and
  deletes its logs, so the session opened to trust it leaves nothing (`PrepareAgainMakesTheCopyFromNothingAndClearsItsLogs`);
  a legacy `.config.json` is read first (`ALegacyConfigInTheClaudeFolderIsReadFirst`); a hook's error is not output
  (`AHooksErrorIsNotHookOutput`).
- [X] T010 Fixes from T007's pilot on the maintainer's computer (PR comment of 2026-11-29), tests first: the arm's
  rules replace play's in the `instructions` record's `rendered` text, which a resume sends as it is
  (`TheArmsRulesReplacePlaysInTheRenderedTextAResumeSends`, `ARenderedTextWithoutPlaysRulesWholeIsRemoved`); the
  pilot's rules check fails a fork whose rendered text still holds play's rules
  (`TheRulesCheckFailsWhenTheRenderedTextStillHoldsPlaysRules`).
- [ ] T011 On the maintainer's computer: the treatment's first request writes its own cache; c1's missing canon
  reminder diagnosed (`/mnt/project-files/slips/289-local-prompt-2.md`).
- [ ] T009 `/speckit-converge` (the maintainer starts it).
