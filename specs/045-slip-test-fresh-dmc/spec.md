# Feature Specification: A dmc per arm in fresh mode

**Feature Branch**: `claude/project-thread-zk1rmu` (spec 045)

**Created**: 2026-11-29

**Status**: Implemented

**Input**: T029 of spec 036 (#291's slip test) is approved as fresh mode: the control is the standard-8 backup of the
campaign with the 0.4.3 kit and `dmc`, the treatment is the campaign now (standard 11, with records) with main's kit
and `dmc`. Spec 044 gave fork-mode arms their own `dmc`, and `Trial` refused the map in fresh mode. Fork mode cannot
give the treatment the migrated records, since it restores play's files at each fork.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A fresh arm runs with its own dmc (Priority: P1)

The maintainer names a `dmc` folder for each arm of a fresh-mode trial. That arm's base session and every run that
resumes it have the folder first on their `PATH`, and the pilot confirms the hooks found it.

**Why this priority**: without it, T029 cannot run as approved.

**Independent Test**: a fresh trial with the stand-in for Claude Code: every call has its arm's folder, each base and
run is traced, an overlay's local settings survive, and the pilot's `dmc` row passes for bases and runs.

**Acceptance Scenarios**:

1. **Given** a fresh trial whose arms have their own `dmc`, **When** the runner runs, **Then** each base session and
   run starts with its arm's folder first on its `PATH`, and the base's line names that `dmc`'s version.
2. **Given** an overlay with its own `.claude/settings.local.json`, **When** a call adds the trace hook, **Then** the
   overlay's settings stay beside the hook and are put back after the call.
3. **Given** a base session whose hook found another `dmc`, **When** the maintainer runs `pilot`, **Then** the `dmc`
   row fails it.

## Requirements *(mandatory)*

- **FR-001**: `trial.json`'s `dmc` MUST be accepted in fresh mode, with the same checks as in fork mode.
- **FR-002**: In fresh mode, an arm's base session and runs MUST start with its folder first on their `PATH` and carry
  the trace hook (spec 044 FR-007); the base's trace is `base/<arm>.dmc.txt`. Before each call the copy's local
  settings MUST be the DMC folder's with the arm's overlay laid over them, so a hook a stopped call left is gone, and
  they MUST be put back as they were after it. `prepare` MUST refuse such an overlay's local settings that are not a
  JSON object.
- **FR-003**: The pilot's `dmc` row MUST check the runs in either mode, and in fresh mode each such arm's base session
  that `runs.tsv` records.
- **FR-004**: The documents: spec 024's contract, `.docs/development.md`, `.docs/decisions.md`, `.docs/roadmap.md`.

## Success Criteria *(mandatory)*

- **SC-001**: T029's pilot on the maintainer's computer passes the `dmc` row for both base sessions and every run.
- **SC-002**: Every present test passes, and the new test passes.

## Assumptions

- Fresh mode has no hook check, so the trace hook's blank record needs no handling there.
- Cost (Development 1): none in play. No migration (Development 2).
