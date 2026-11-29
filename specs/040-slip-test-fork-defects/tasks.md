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
- [X] T011 On the maintainer's computer (PR comment of 2026-11-29): each treatment run now writes its own cache and
  its rendered text holds its own rules (4 of 4); c1's missing canon reminder is the play campaign's `.closed` mark,
  made after #252's play and copied as it is now. With it moved aside, the fork's hook gives play's 1,585 bytes.
- [X] T012 Tests first, `ACampaignClosedAfterTheForkIsOpenInTheCopy`; then `src/Dmc.SlipTest/ClosedMarks.cs` and
  `Runner.cs`: a closed mark made after the fork is deleted from the copy.
- [X] T013 On the maintainer's computer (PR comment of 2026-11-29, head 08f6d0b): #252's rebuilt pilot, with an
  `allow.tsv` for the resume's 5 notices, passes: hook 4 of 4, rules 4 of 4, notice 4 documented. SC-001 met: the
  control's hook output equals play's at both points (1,585 and 229 bytes). SC-002 not run: #270's pilot points
  could not be recovered.
- [ ] T009 `/speckit-converge` (the maintainer starts it).
