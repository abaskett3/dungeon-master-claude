# Feature Specification: Each slip-test run keeps its file changes

**Feature Branch**: `claude/project-thread-67xc9o` (spec 047)

**Created**: 2026-11-30

**Status**: Implemented

**Input**: Issue #315. `slip-test run` keeps each run's log and output, but not what the run changed in the copy's
`adventures/`: the next run's restore replaces that folder. #262's trial scores what a run wrote to the campaign files,
and the maintainer had to start a file watcher outside the runner to rebuild each run's diff from its time window.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A run's file changes are kept (Priority: P1)

The maintainer runs a trial whose pass line scores what each run wrote. After the runs, each run's changes to the
campaign files are in the work folder beside its log, with no watcher started by hand.

**Why this priority**: without it, #262's trial cannot be scored from the runner's own output.

**Independent Test**: a trial with the stand-in for Claude Code, whose runs edit, add and delete a campaign file.

**Acceptance Scenarios**:

1. **Given** a fork-mode run that edits, adds and deletes a campaign file, **When** the runner runs it and then the
   next run, **Then** the run's `.diff` holds exactly those three changes, measured from its own point's files.
2. **Given** a fresh-mode run, **When** it changes the same files, **Then** its `.diff` holds them, measured from its
   base's files.
3. **Given** a run that changes nothing, **When** it ends, **Then** its `.diff` exists and is empty.
4. **Given** a call that fails after changing files, **When** the runner records it, **Then** its changes are kept as
   `.failed-<k>.diff` beside `.failed-<k>.json`, and the run has no `.diff`.

### User Story 2 - A blind scorer gets the diffs (Priority: P2)

**Acceptance Scenarios**:

1. **Given** finished runs with diffs, **When** the maintainer runs `export`, **Then** each diff that is not empty is
   `export/diffs/<id>.diff` under its reply's id, and the reply in `replies.md` names it, or says `none`.

## Requirements *(mandatory)*

- **FR-001**: After the restore and everything the runner lays over the copy, just before each run's call, the runner
  MUST read the copy's `adventures/`; after the call it MUST write the difference as `runs/<arm>/<point>-<n>.diff`
  before the next restore. A fresh base session keeps its files whole, as before, with no diff.
- **FR-002**: The diff MUST be a unified diff with three lines of context, paths relative to the copy
  (`a/adventures/...`, `b/adventures/...`, `/dev/null` for an added or deleted file), and one line for a file that is
  not UTF-8 text (`Binary files ... differ`) or an empty file added or deleted (`Empty file ... added`). It MUST be
  empty when nothing changed.
- **FR-003**: A failed run's changes so far MUST be kept as `<stem>.failed-<k>.diff`, `k` shared with its
  `.failed-<k>.json`. A file that cannot be read MUST NOT stop the failure's row: the diff is then left out.
- **FR-004**: `export` MUST copy each non-empty diff to `export/diffs/<id>.diff`, and each reply in `replies.md` MUST
  end `Files changed: diffs/<id>.diff` or `Files changed: none`; a run with no `.diff` (from before this spec) gets no
  line.
- **FR-005**: The documents: spec 024's contract, `.docs/development.md`, `.docs/decisions.md`, `.docs/roadmap.md`.

## Success Criteria *(mandatory)*

- **SC-001**: Every present test passes, and the new tests (`RunChangesTests`) pass.
- **SC-002**: On the maintainer's computer, a trial's runs keep their diffs with no file watcher (the next trial that
  scores file changes, such as #262's).

## Assumptions

- When the arms' campaign files differ (a fresh overlay with its own `adventures/`), the diffs can tell the arms apart;
  the contract says so, and the trial's scorer decides whether to use them.
- Only `adventures/` is compared: the files the arm lays over the copy are the runner's, and a pass line scores the
  campaign files.
- Cost (Development 1): none in play, `kit/` and `dmc` do not change. No migration (Development 2).
