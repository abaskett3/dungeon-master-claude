# Implementation Plan: A check for DM labels in changes the player can see (issue #258)

**Branch**: `claude/project-thread-1w0vs2` (spec 039) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/039-dm-labels/spec.md`

## Summary

`dmc labels check` reads a `PreToolUse` hook input and refuses, in one line with exit code 2, an Edit, Write or
MultiEdit of a watched file that adds a name from the records that the player has not met. `slip-test labels` runs the
same code on every past watched edit in the DMC folder's Claude Code logs and writes the sheets of the hand check;
`slip-test labels-score` scores them against #258's pass line. No kit file changes: the hook is wired only after the
trial passes.

## Technical Context

**Language/Version**: C# on .NET 10, Native AOT for `dmc`; `slip-test` is a developer tool, never released

**Primary Dependencies**: none new. `slip-test` gains a project reference to `dmc` (research R5)

**Storage**: reads `adventures/<campaign>/records/`, `character-sheets/pc-*.md`, `story/sessions/`, the hook's log;
`slip-test labels` reads `~/.claude/projects/<folder>/*.jsonl` and writes only its work folder, outside the DMC folder

**Testing**: MSTest contract tests in process and through the published binary; the backtest in process on invented
logs

**Constraints**: one line for a refusal; silent exit 0 for anything else; play's context unchanged

**Performance**: the check stops before reading any log when the new text holds no label. With 150 records, 100
session logs (4.6 MB) and a 15 MB play log it took 0.28 s with the single-file build (measured 2026-11-29 on the cloud
container, `time dmc labels check < in.json`)

## Constitution Check

- **Core 1, consistency**: no new state. The "met" fact for names is the PC's row (spec 032's model); nothing is stored
  twice. Pass.
- **Core 2, fun**: the player never reads a name the PC has not met in a diff. Pass, once wired.
- **Core 3 and Development 1, cost**: 0 bytes in `kit/dm-rules.md` and every skill; no hook added. After wiring: no
  output in a turn with no flag, one line in a turn it refuses (#258 § Token cost). Pass.
- **Development 2, no change breaks a campaign**: no change to what campaign files hold; no migration. A campaign with
  no `records/` is never checked. Pass.
- **Development 3, one step**: reaches players with `dmc update`; nothing to install. Pass.
- **Development 4, grounded in the code**: research R1 to R6 cite the files; the parts not verified are marked. Pass.
- **Development 6, one home per rule**: what a label is and what "met" is live in `src/Dmc.Cli/Labels/`; the backtest
  calls that code, not a copy. The kit rule stays in `kit/dm-rules.md:81`. Pass.
- **Development 7, tests skip locally and fail on CI**: the black-box tests use `DmcRunner.BlackBox`. Pass.
- **Slip test**: not needed in this PR. Play does not call `dmc labels` until the wiring PR, which states SC-004's fork
  test. Pass.
- **Documentation**: FR-010. Pass.

## Project Structure

```
src/Dmc.Cli/Labels/LabelSet.cs            (new) the labels, the PCs, the PCs' words
src/Dmc.Cli/Labels/MetWords.cs            (new) the four sources of "met"
src/Dmc.Cli/Labels/LabelCheck.cs          (new) watched files, changes, unmet labels, the refusal, the hook's decision
src/Dmc.Cli/Commands/LabelsCommand.cs     (new) dmc labels check
src/Dmc.Cli/CommandTable.cs               (the command)
src/Dmc.Cli/Dmc.Cli.csproj                (InternalsVisibleTo slip-test)
src/Dmc.SlipTest/LabelBacktest.cs         (new) slip-test labels, labels-score
src/Dmc.SlipTest/Program.cs               (dispatch, usage)
src/Dmc.SlipTest/Dmc.SlipTest.csproj      (the reference to dmc, the platform marks)
tests/Dmc.Tests/Labels/                   (new) fixtures, the contract, the backtest
```
