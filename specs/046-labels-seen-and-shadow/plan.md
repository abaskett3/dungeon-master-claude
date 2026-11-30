# Implementation Plan: The label check counts what the player has seen, and runs in shadow mode

**Branch**: `claude/project-thread-ukqgzj` (spec 046) | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/046-labels-seen-and-shadow/spec.md`

## Summary

`MetWords` stops cutting replies and session logs down to their quoted speech, and looks a label up by its bare name
too. `LabelSet` gives each label its name without leading titles and drops descriptions. `LabelCheck.Decide` returns
what it found instead of the refusal's text, so `dmc labels check` can refuse it or, with `--shadow`, log it. The kit
runs the shadow form. `slip-test labels` takes `--shadow`, and dates the session logs by the play session's first day.

## Technical Context

**Language/Version**: C# on .NET 10, Native AOT for `dmc`; `slip-test` is never released

**Primary Dependencies**: none new

**Storage**: the hook appends to `<DMC folder>/.dmc/labels-shadow.tsv`; the trial reads it; nothing else is written

**Testing**: MSTest, `tests/Dmc.Tests/Labels/` (the contract runs in process and against the published binary)

**Constraints**: the hook must never get in the way: exit 0 and no output on every path in shadow mode (spec 039
FR-006)

**Performance**: one `dmc` start before each Edit, Write and MultiEdit, as `dmc records edited` already does after
each; the session logs and the play session's log are read as before, in full instead of quoted parts

## Constitution Check

- **Core 1, consistency**: no campaign file changes; the shadow log is outside the campaign. Pass.
- **Core 2, fun**: no change the model or the player sees. Pass.
- **Core 3 and Development 1, cost**: `kit/dm-rules.md` 0 bytes, no skill; the hook prints nothing, so 0 tokens a
  turn. Pass.
- **Development 2, no change breaks a campaign**: no migration; the hook reads only. Pass.
- **Development 3, one step**: the hook arrives with `dmc update`. Pass.
- **Development 4, grounded**: research R1 to R4 cite the lines and the trial's files. Pass.
- **Development 6, one home per rule**: spec 039 is frozen; this spec's contracts name the changes to its contracts.
  The current behaviour lives in `.docs/dmc-reference.md` § labels and `.docs/development.md`. Pass.
- **Development 7, tests skip locally and fail on CI**: the black-box tests need the published binary, as before.
  Pass.
- **Slip test** (`CLAUDE.md` § Slip test): the PR changes `kit/settings.json`, so it states why none runs: in shadow
  mode the hook prints nothing and exits 0, so the model's input is the same as with no hook. Pass.
- **Documentation**: FR-010. Pass.

## Project Structure

```
src/Dmc.Cli/Labels/MetWords.cs          replies and session logs in full; Has looks up the bare name too
src/Dmc.Cli/Labels/LabelSet.cs          Label.Bare; IsDescription; the extra titles
src/Dmc.Cli/Labels/LabelCheck.cs        Decide returns a LabelDecision; Shadow; LineWith and Cell shared; refusal text
src/Dmc.Cli/Commands/LabelsCommand.cs   --shadow
src/Dmc.SlipTest/LabelBacktest.cs       --shadow; FromShadow; the play session's first day for the session logs
kit/settings.json                       the PreToolUse hook in shadow form
tests/Dmc.Tests/Labels/                 the scenarios of User Stories 1 to 6; the fixture no longer names Mossa in narration
.docs/                                  dmc-reference, architecture, development, roadmap, decisions
```
