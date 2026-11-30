# Feature Specification: The hook's sheet lines count a sheet read from a record

**Feature Branch**: `claude/project-thread-cneotx` (spec 049)

**Created**: 2026-11-30

**Status**: Implemented

**Input**: Issue #323, part of #263. The hook's sheet lines (spec 016 FR-008) skip a person whose sheet was read
within 100,000 tokens, but count only a Read tool call of a file in `character-sheets/`. Since spec 036 (#291) a person
whose sheet is held in their record has no such file: the resume reads it with `dmc records show <campaign> <name>
--card` or `--sheet` (a Bash call), and the sheet-update skill reads `records/<name>.json`. Neither counted, so right
after a resume on a migrated campaign the hook printed each present person's sheet lines again.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A resume's record reads count (Priority: P1)

The player resumes a campaign whose sheets are records. The resume prints each present person's sheet with
`dmc records show`. On the player's next message the hook does not print those people's sheet lines again.

**Why this priority**: it is the whole of the issue: a few hundred tokens per person present, after every resume and
every compaction.

**Independent Test**: a session log with a Bash call of `dmc records show <campaign> <name> --card`, then the hook.

**Acceptance Scenarios**:

1. **Given** a present person whose sheet is in their record, **When** the log holds, within 100,000 tokens, a Bash or
   PowerShell call of `dmc records show <campaign> <name>` with `--card`, `--sheet` or `--all` that picks their record,
   **Then** the hook skips their sheet lines; 100,000 tokens later it prints them again.
2. **Given** the same person, **When** the show names no one (every record of the campaign), **Then** it counts too.
3. **Given** the same person, **When** the show prints no sheet (the text view, `--history`), names someone else, or
   names another campaign, **Then** it does not count.

### User Story 2 - A Read of the record file counts (Priority: P2)

**Acceptance Scenarios**:

1. **Given** a present person whose sheet is in their record, **When** the log holds a Read of their
   `records/<name>.json` within 100,000 tokens, **Then** the hook skips their sheet lines; a Read of another record
   does not.

## Requirements *(mandatory)*

- **FR-001**: `SheetReminder.Seen` MUST record each Bash or PowerShell call of `dmc records show` (bare, quoted, with a
  path, or after PowerShell's `&`; at the start of the command or after `;`, `&`, `|`, `(` or a line end) that has
  exactly one option, `--card`, `--sheet` or `--all`, after its campaign (a show the command refuses is left out), with
  its campaign and names: the words up to
  the end of its command, split as a shell splits them, quotes removed, `--folder` and its path left out.
- **FR-002**: The hook MUST match a show's names to records as `dmc records show` does (`RecordsCommand.Matches`, over
  the same record index), and every record of the campaign when it names no one. Only a show of the active campaign
  counts.
- **FR-003**: `Seen` MUST record each Read call of a `.json` file in a `records/` folder by its campaign folder and
  file name, so another campaign's record of the same name does not count.
- **FR-006**: When the hook's other parts leave less room, the sheet lines MUST be cut again from the people already
  found, without reading the log and records a second time.
- **FR-004**: A present person whose sheet is printed from their record MUST be skipped while one of these reads of
  their record is less than `Refresh` (100,000) tokens old, as a Read of a Markdown sheet is. A person with a Markdown
  sheet is unchanged.
- **FR-005**: The documents: `.docs/dmc-reference.md` § context-check, `.docs/architecture.md`, `.docs/decisions.md`,
  `.docs/roadmap.md`.

## Success Criteria *(mandatory)*

- **SC-001**: Every present test passes, and the new tests (`SheetReminderShowsTests`, and three in
  `SheetReminderContract`) pass in process and through the published binary.
- **SC-002**: On the maintainer's computer, the first message after a resume of a migrated campaign (Rorn's Landing's
  audited copy) gets no sheet lines for the people the resume showed.

## Assumptions

- A Bash call's output is not read: a show that failed (a name that fits no record) prints nothing for that name,
  and `Matches` finds no record for it either, so it counts for no one. A show that errored on its campaign counts as
  if it had printed; the next 100,000 tokens then go without that person's lines, as a failed Read of a Markdown
  sheet does today.
- `--card` prints the play card, which holds every field the hook prints when the card is filled in, so all three
  options count alike. A card that lacks a field whose older label (`Speed`, `Traits`) sits later in the sheet is not
  told apart: the hook then skips that line for 100,000 tokens too (the code review of PR #324; not seen in play).
- Cost (Development 1): the hook prints fewer lines, never more; nothing in `kit/`. The log scan parses a call only
  when it names `records` or `character-sheets` and a Read, Bash or PowerShell tool, and builds the record index only
  when the log holds a show and someone due has a record. No migration (Development 2): no campaign file changes shape.
