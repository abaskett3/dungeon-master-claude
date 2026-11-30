# Implementation Plan: Each slip-test run keeps its file changes

**Branch**: `claude/project-thread-67xc9o` (spec 046) | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

A new `RunChanges` reads a folder's files and writes the unified diff between two readings (the common start and end
of a file kept, the middle compared by longest common subsequence, or removed and added whole past 4 million cells).
`Runner.Replay` reads the copy's `adventures/` just before the call and writes `<stem>.diff` after it; `Runner.Call`
takes the diff as a function, so a failure records the changes at the moment it is recorded; `Failures.Record` writes
`.failed-<k>.diff` with the same `k` as the output. `BlindExport` reads each run's `.diff` and writes it under the id.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.SlipTest/`)

**Testing**: MSTest, `tests/Dmc.Tests/SlipTest/RunChangesTests.cs`; the stand-in for Claude Code gets an `Edit` hook
that changes the copy's files as a run's tools would.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. The scorer sees what each run wrote, not a rebuilt guess |
| Core 2 Fun, Core 3 Cost | Pass. No change to play; 0 bytes to the kit |
| Development 2 Migration | Pass. None needed: no campaign file's shape changes |
| Development 4 Grounded | Pass. The restore points are `RestoreFork`, `RestoreFresh` and `Replay` in `Runner.cs`, as #315 cites them |
| Development 7 | Pass. Invented files only |
| Documentation 4 | Planned: spec 024's contract, development.md, decisions.md, roadmap.md |
