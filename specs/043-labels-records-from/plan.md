# Implementation Plan: The label backtest reads the campaigns from an audited copy (issue #310)

**Branch**: `claude/043-labels-records-from` (spec 043) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/043-labels-records-from/spec.md`

## Summary

`slip-test labels` gains `--records-from <DMC folder>`. The backtest still reads the Claude Code logs of `--folder` and
places each edit in a campaign of `--folder`. It builds each campaign's labels and met texts with
`LabelSet.Build(<campaigns' folder>, campaign)`, where the campaigns' folder is `--records-from` when given. The work
folder is guarded against both folders. The summary gains two lines: where the campaigns came from, and that the records
are today's. Only `src/Dmc.SlipTest/LabelBacktest.cs` changes in code; `dmc` does not change.

## Technical Context

**Language/Version**: C# on .NET 10. `slip-test` is a developer tool, never released (`.docs/development.md`
§ Repository layout)

**Primary Dependencies**: none new. `slip-test` already references `dmc` for `LabelSet`, `MetWords` and `LabelCheck`
(spec 039 research R5)

**Storage**: reads `~/.claude/projects/<slug of --folder>/*.jsonl` and, from the campaigns' folder,
`adventures/<campaign>/records/`, the PCs' sheets and `story/sessions/`; writes only the work folder

**Testing**: MSTest, in process, in `tests/Dmc.Tests/Labels/LabelBacktestTests.cs` on the existing invented logs
(`LabelFixtures.cs`)

**Constraints**: a run without the option gives the same sheets as before (SC-002); a failure is one line

**Performance**: unchanged; the same records are read once a campaign, from another folder

## Constitution Check

- **Core 1, consistency**: no new state; the copy's records are read, never written. Pass.
- **Core 2, fun**: no play change. Pass.
- **Core 3 and Development 1, cost**: 0 bytes in `kit/dm-rules.md` and every skill; no hook; `dmc size` unchanged,
  because play never runs `slip-test`. Pass.
- **Development 2, no change breaks a campaign**: no change to campaign files; no migration. Neither folder is
  written. Pass.
- **Development 3, one step**: `slip-test` is never installed by players. Pass.
- **Development 4, grounded in the code**: research R1 to R3 cite the lines. Pass.
- **Development 6, one home per rule**: spec 039 is frozen (`.docs/development.md` § Spec-driven changes), so the
  option's contract is `contracts/slip-test-labels.md` here, which names the two places it changes spec 039's. The
  current behaviour lives in `.docs/development.md` § The label check's trial and the usage line. What a label is and
  what "met" is stay in `src/Dmc.Cli/Labels/`. Pass.
- **Development 7, tests skip locally and fail on CI**: the tests need no tool. Pass.
- **Slip test**: none. Play does not call `slip-test` (`CLAUDE.md` § Slip test: a `dmc` command that play does not call
  needs none). Pass.
- **Documentation**: FR-007; `.docs/development.md` § The label check's trial, `.docs/roadmap.md` and
  `.docs/decisions.md`. Pass.

## Project Structure

```
src/Dmc.SlipTest/LabelBacktest.cs                     --records-from; the guard; the summary lines
src/Dmc.SlipTest/Program.cs                           its class summary names spec 043's contract
tests/Dmc.Tests/Labels/LabelBacktestTests.cs          the scenarios of User Stories 1 to 3
.docs/development.md                                  § The label check's trial
.docs/roadmap.md                                      spec 039's row: merged; spec 043's row
.docs/decisions.md                                    the label trial reads the campaigns from an audited copy
specs/043-labels-records-from/                        this spec
```

**Structure Decision**: one file of code. No new project, no change to `dmc`.

## Post-design Constitution Check

The design adds one parameter to `Collect` and `Write` and one guard call. Every gate above still passes.
