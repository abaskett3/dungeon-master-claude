# Implementation Plan: The hook's sheet lines count a sheet read from a record

**Branch**: `claude/project-thread-cneotx` (spec 049) | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

`SheetReminder.Seen` already scans the log's assistant records from the end. Its Read-only parser becomes `Reads`,
which also returns the `records/*.json` files a Read opens and the `dmc records show` calls (`ShowsIn`) a Bash or
PowerShell call runs. `SeenInLog` gains `Records` (record file name to context) and `Shows`. In `For`, when the log
holds a show and someone due has a record, `AddShows` builds the `RecordIndex` the command uses and matches each
show's names with `RecordsCommand.Matches` (now internal), adding the records it picks to `Records`. `Person` gains
the `PersonRecord` its print comes from, and `Recent` checks it against `Records`.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.Cli/Retrieval/SheetReminder.cs`, `Commands/RecordsCommand.cs`)

**Testing**: MSTest, `tests/Dmc.Tests/Retrieval/SheetReminderShowsTests.cs` (the command parser) and
`tests/Dmc.Tests/ContextCheck/SheetReminderContract.cs` (the hook, in process and through the binary), with
`PersonRecords.SheetFixtures.Hessa` as a record that prints a sheet.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. The lines the resume just printed are not printed twice |
| Core 3 Cost | Pass. Fewer hook lines after a resume on a migrated campaign; 0 bytes to the kit |
| Development 1 Count the cost | Pass. A few hundred tokens saved per person present per resume (#323) |
| Development 2 Migration | Pass. None needed: no campaign file's shape changes |
| Development 4 Grounded | Pass. `Seen`, `SheetsRead` and `Recent` in `SheetReminder.cs`; resume step 5 in `kit/skills/dmc-resume-campaign/SKILL.md`; `RecordsCommand.Matches` |
| Development 7 | Pass. Invented names only |
| Documentation 4 | Planned: dmc-reference.md, architecture.md, decisions.md, roadmap.md |
