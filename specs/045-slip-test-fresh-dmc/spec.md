# Feature Specification: A dmc per arm in fresh mode, and failed calls on record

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

### User Story 2 - A failed run is recorded, never scored (Priority: P1)

In the #307 kit pilot on the maintainer's computer, a run failed with a Claude Code error that looked like a usage
limit, the runner kept no record of it, and a rerun went through. A failed call should leave a record, and a run whose
output reports an error should never be scored.

**Acceptance Scenarios**:

1. **Given** a call that Claude Code reports as an error, **When** the runner runs it, **Then** `failures.tsv` gets a
   row and the output is kept; `runs.tsv` gets none; the next `run` repeats it.
2. **Given** a result that says a usage limit was reached or an API error occurred, though not marked as an error,
   **When** the runner reads it, **Then** it is a failure.
3. **Given** a `runs.tsv` row whose saved output reports an error, **When** the maintainer runs `export`, **Then** it is
   refused; `score` reports the failed calls and their cost.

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
- **FR-005**: A failed call (Claude Code does not start, exits with an error and no output, prints no result, or
  reports an error result: `is_error`, a `subtype` other than `success`, or, with no output tokens, a result starting
  `API Error` or `Claude AI usage limit reached`) MUST be a row of `failures.tsv` with its output kept, and MUST NOT be a row of
  `runs.tsv`.
- **FR-006**: `export` MUST refuse a row whose saved output reports an error, or a fresh base's that does; `score` MUST report the failed calls and
  their cost.

## Success Criteria *(mandatory)*

- **SC-001**: T029's pilot on the maintainer's computer passes the `dmc` row for both base sessions and every run.
- **SC-002**: Every present test passes, and the new test passes.

## Assumptions

- Fresh mode has no hook check, so the trace hook's blank record needs no handling there.
- Cost (Development 1): none in play. No migration (Development 2).
