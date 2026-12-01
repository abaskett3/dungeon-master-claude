# Implementation Plan: Voice and what a person knows in the hook's sheet lines

**Branch**: `claude/project-thread-v8la4f` (spec 051) | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

## Summary

`SheetReminder.Fields` gains `["Voice"]` after Looks. `Person` loses its `Record` and gains `Knows` and `KnowsLeft`,
filled by `KnowsLines` (the section's lines, latest kept within `KnowsCapBytes`). `Lines` takes the scene's key and
places the field lines in a first pass and the knowledge blocks in a second. `Seen` keeps only the headers, as
`scene|title` to context; the read parsing of spec 049 (`Reads`, `ShowsIn`, `Words`, `AddShows`, `RecordKey`) goes.
`Found` carries the key, so `ContextCheckCommand`'s second, smaller print uses the same header.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.Cli/Retrieval/SheetReminder.cs`, `Commands/ContextCheckCommand.cs`)

**Testing**: MSTest. `tests/Dmc.Tests/Retrieval/SheetReminderKnowsTests.cs` (the section and the two passes, in
process) and `tests/Dmc.Tests/ContextCheck/SheetReminderContract.cs` (the hook, in process and through the binary).
`SheetReminderShowsTests.cs` goes with the code it tested.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | The aim: fewer fact and voice slips about a person (#270's oracle) |
| Core 3 Cost | The hook prints more; limited by SC-003 (1,000 tokens a turn), 0 bytes to the kit |
| Development 1 Count the cost | SC-003 measures it before merge; the per-person cap and two passes bound it |
| Development 2 Migration | None needed: no campaign file changes shape |
| Development 4 Grounded | `SheetReminder.cs` (`Fields`, `Lines`, `Seen`), `RowsReminder.SceneKey`, `templates/npc-sheet.md` (Voice, `## What they know`), `RecordSheet` (a record's print), #237, #270 |
| Development 7 | Invented names only in tests |
| Documentation 4 | dmc-reference.md, architecture.md, decisions.md, roadmap.md |

## Slip test

Changes how DMC plays (a `dmc` output play calls), so the PR states the slip test. It runs on the maintainer's
computer; the draft pass line and the design are in the PR and go on #253 before the run.
