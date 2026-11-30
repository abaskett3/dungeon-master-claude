# Implementation Plan: A dmc per arm in fresh mode

**Branch**: `claude/project-thread-zk1rmu` (spec 045) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

`Trial.ReadDmc` stops refusing fresh mode. `Runner.Run` reads the arms' versions before the base sessions, and a new
`Runner.Trace` adds the trace hook for any call of an arm with its own `dmc`, saving the copy's local settings first
and putting them back after the call, so it serves fork runs, fresh runs and base sessions alike. `Base` passes the
folder in its `ClaudeCall` and traces to `ArmDmc.BaseTraceFile`. `PilotCheck` checks the `dmc` row outside the fork
block, and adds one `base` result per arm in fresh mode.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.SlipTest/`)

**Testing**: MSTest, `tests/Dmc.Tests/SlipTest/DmcArmTests.cs`
(`FreshModeGivesEachArmsBaseAndRunsItsDmcAndThePilotChecksThem`).

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. T029 measures the program and files it means to |
| Core 2 Fun, Core 3 Cost | Pass. No change to play; 0 bytes to the kit |
| Development 2 Migration | Pass. None needed |
| Development 4 Grounded | Pass. The trace is spec 044's, checked on the maintainer's computer (spec 044 SC-003) |
| Development 7 | Pass. Invented files only |
| Documentation 4 | Planned: spec 024's contract, development.md, decisions.md, roadmap.md |
