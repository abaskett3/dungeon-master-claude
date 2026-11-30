# Implementation Plan: A pronoun is never a row, and an ordinal above 30 is never a day

**Branch**: `claude/project-thread-se92c5` (spec 047) | **Date**: 2026-11-30 | **Spec**: [spec.md](spec.md)

## Summary

A new `Pronouns` class holds the English personal pronouns. `RecordCheck.Draft` reports a pronoun row and leaves it out
of the Names-line comparison; `RecordIndex` does not index one; `RecordDates.Warning` skips a run with an ordinal
outside 1 to 30. Migration 010 gets one Judgments bullet and `records-format.md` one sentence.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.Cli/PersonRecords/`)

**Testing**: MSTest, `tests/Dmc.Tests/PersonRecords/RecordCheckTests.cs` and `RecordDatesTests.cs`, on the invented fixture.

## Design

- **Where the pronoun rule lives.** `Pronouns.Is` (`src/Dmc.Cli/PersonRecords/Pronouns.cs`), used by `RecordCheck.Draft`
  and `RecordIndex`'s constructor. The index is the one place every reader of row words goes through (`WordsIn`,
  `Named`, `ByWord`), so the sample check (`RecordCheck.Samples`, `RecordCheck.cs:151`) and the reminder
  (`Retrieval/RowsReminder.cs`) both stop reading "she" as a name.
- **No refusal in `RecordRules`.** A written record with a pronoun row is not refused (spec Assumptions): the draft
  finding stops new ones, `check` reports old ones (`RecordCheck.Records`), `RecordRules.Notes` gives the edit hook a
  note for a new one (the hook shows only notes the edit brings), and the index, `RowsReminder.Block`'s "called" line
  and `LabelSet` leave them out.
- **The day range.** `IsDay` parses the ordinal's ASCII digits with `TryParse` (the `\d` of `Ordinal()` also matches
  other scripts' digits); the run of joined days from `RangeJoint` is skipped when none of its days is from 1 to 30.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. A false finding no longer asks the player to rule on a break that is not one |
| Core 2 Fun | Pass. No change to how DMC narrates |
| Core 3, Development 1 Cost | Pass. 0 bytes to `kit/dm-rules.md`; `records-format.md` +40 bytes (about 16 tokens, when a record is written); migration 010 +150 bytes (once per migration); the reminder can only get shorter |
| Development 2 Migration | Pass. Migration 010 changes its judgments only: a campaign already at standard 10 keeps its records, and its pronoun rows are ignored, so no new migration is needed |
| Development 3 One step | Pass. Ships with `dmc` |
| Development 4 Grounded | Pass. The cause is read from `RecordIndex.cs` and `RecordCheck.cs:151`, Callan's sheet in the closed Rorn's Landing export ("Kole is 'she'", `character-sheets/npc-callan-ashgrove.md:13`), and #303 |
| Development 6 One home | Pass. The pronoun list's home is `Pronouns` |
| Development 7 | Pass. The tests use the invented fixture in a temporary folder |
| Documentation 4 | Planned: dmc-reference.md, decisions.md, roadmap.md, migration 010, records-format.md |
