# Implementation Plan: Fork mode takes a kit per arm

**Branch**: `claude/project-thread-zk1rmu` (spec 044) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

`Trial` accepts a folder as a fork-mode arm and checks it is a kit. A new `ArmKit` holds the kit's table (the one of
`Dmc.Kit.GeneratedFiles`), resets the copy's generated files and lays a kit over them, and reads a skill load.
`Runner.RestoreFork` resets and lays before each run. `LogRewriter` gives recorded skill loads the kit's body.
`PilotCheck`'s rules check adds the skills.

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.SlipTest/`)

**Testing**: MSTest, `tests/Dmc.Tests/SlipTest/KitArmTests.cs` (new). The stand-in reads the copy's files at each
call and can record a skill load from the copy.

## Design

- **The table** is `GeneratedFiles.Table`'s, without the `kit/` prefix. `slip-test` does not reference `dmc`, so the
  table is repeated, and `TheKitTableIsDmcInstallsTable` fails when the two differ.
- **Reset, then lay.** Every run first puts the copy's generated files back as the DMC folder has them, so a kit arm
  never leaves its files for the next arm's run. A kit skill replaces the copy's skill of the same name whole; a skill
  the kit leaves out stays.
- **Skill loads.** A load is a string that starts `Base directory for this skill: <copy>/.claude/skills/<name>`, then
  a blank line. The body after it, up to a last `\n\nARGUMENTS: ` line, is replaced by the kit's body (front matter
  removed, trimmed). Any string in a record counts, so a load in a tool result is found too.
- **Both arms of a kit trial** have their history's skill loads replaced when both are kits, so they differ only by
  their kits. A rules-file arm keeps play's.
- **A dmc per arm** (`ArmDmc`, FR-006, FR-007). `Trial` reads `dmc` into `Arm.Dmc`; `ClaudeCall.Dmc` puts the folder
  first on the child's `PATH`. Before a run, the runner starts `runs/<arm>/<point>-<n>.dmc.txt` with the arm's
  version and adds a `UserPromptSubmit` hook through `ContextHook.Add` that appends `at`/`ran` lines and prints
  nothing, so the model sees nothing new; the local settings are reset after the run as before. The pilot's `dmc`
  row reads the trace. A wrapper `dmc` that logged each call was rejected: on Windows it would need an `.exe` for
  PowerShell and a script for Bash, and could change how arguments reach the program.
- **The pilot.** The rules check gains a name per skill whose load in the fork log is not the kit's. A load in the
  replayed turn reads the copy, so the check also shows the kit reached the copy.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. A slip test of a skill change measures the change |
| Core 2 Fun, Core 3 Cost | Pass. No change to play; 0 bytes to the kit |
| Development 2 Migration | Pass. None needed |
| Development 4 Grounded | Pass. The table is `GeneratedFiles.Table`; the load's shape is read from Claude Code 2.1.332's code and checked by SC-001 |
| Development 6 One home | Note: the table is repeated from `dmc`, as the runner does not reference it; a test keeps the two the same |
| Development 7 | Pass. Invented files only |
| Documentation 4 | Planned: spec 024's contract, development.md, decisions.md, roadmap.md |
