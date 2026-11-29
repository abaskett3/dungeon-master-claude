# Feature Specification: The label backtest reads the campaigns from an audited copy

**Feature Branch**: `claude/043-labels-records-from` (spec 043)

**Created**: 2026-11-29

**Status**: Draft

**Input**: Issue #310 (part of #258): "slip-test labels --records-from <DMC folder> reads the campaigns (records,
sheets, session logs) from an audited copy of the DMC folder; the Claude Code logs and the edits' paths still come from
--folder. The work folder must be outside it too. summary.txt names the folder and says the records are today's, not
each day's (spec 039 R4)."

## Background

Spec 039 (PR #309) built `dmc labels check` and its offline trial, `slip-test labels`. The trial reads the Claude Code
logs of a DMC folder and checks each past edit of a watched file against the campaign's records in that same folder
(`src/Dmc.SlipTest/LabelBacktest.cs:104`, `LabelSet.Build(dmc, campaign)` in `Collect`). A campaign with no `records/`
has no labels, so it gives no flags.

The maintainer's DMC folder, `D:\Claude\dmc`, has no records. Both its campaigns are closed below standard 10:
`rorns-landing` is at standard 8 and `the-silver-egg` at standard 5. Nearly all the held-out play (from 2026-11-18) is
in `rorns-landing`. The copy `D:\Claude\dm-036` holds `rorns-landing` at standard 11, with 50 record files. The
maintainer audited those records line by line in the #291 sittings (groups 1 to 9, migration 011 verified on
2026-11-29). Its session logs are the same as the live ones, and only `canon.md` and `dm-notes.md` differ.

The copy has its own path, so its Claude Code project folder is another one. The logged edits name paths in
`D:\Claude\dmc`. Pointing `--folder` at the copy would read the wrong logs and place no edit. The trial needs the logs
from one folder and the campaigns from another.

The pass line, with this option in its run command, was posted on #258 before any run (2026-11-29).

## Clarifications

### Session 2026-11-29

- Q: Which records? → The copy `D:\Claude\dm-036`, audited by the maintainer (their words: "the dm-036 records are the
  ones I audited line by line in the #291 sittings ... so they're good enough").
- Q: Is the copy's data the data at each edit? → No. The trial uses today's records, not each day's, and says so (the
  maintainer: "Note in the trial that it uses today's records, not each day's").
- Q: What comes from the copy? → The whole campaign as the check reads it: the records, the PCs' sheets and the session
  logs, for the campaign and those it continues. Only the logs and the placing of an edit stay on `--folder`.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - The maintainer runs the trial on the live logs against audited records (Priority: P1)

The maintainer runs `slip-test labels --folder D:\Claude\dmc --records-from D:\Claude\dm-036 --work <folder>`. The
backtest reads the live folder's Claude Code logs and places each edit in a campaign of the live folder, as before. It
then checks the edit against that campaign as it is in the copy.

**Why this priority**: without it, #258's trial gives no flags and cannot be decided.

**Independent Test**: a fixture with logs for one DMC folder and records only in a second folder gives the same flags
as the same fixture with the records in the first folder.

**Acceptance Scenarios**:

1. **Given** a DMC folder whose campaign has no records and a copy whose same campaign has them, **When** the
   maintainer runs `labels` with `--records-from` set to the copy, **Then** the edits of that campaign are checked
   against the copy's records and flagged as they would be if the records were in the DMC folder.
2. **Given** the same folders, **When** the maintainer runs `labels` without `--records-from`, **Then** nothing is
   checked, and the summary counts those edits as in a campaign with no records, as today.
3. **Given** a copy whose campaign continues an earlier one, **When** `labels` runs with `--records-from`, **Then** the
   earlier campaign's records and session logs come from the copy too.
4. **Given** quoted speech that exists only in the copy's session logs, **When** `labels` runs with `--records-from`,
   **Then** that speech meets its name.

---

### User Story 2 - The summary says where the campaigns came from (Priority: P1)

**Why this priority**: the result posted on #258 must say which records it used and that they are today's.

**Independent Test**: read `summary.txt` after a run with and without the option.

**Acceptance Scenarios**:

1. **Given** a run with `--records-from`, **When** the summary is written, **Then** it names the copy's full path as
   the folder the campaigns were read from.
2. **Given** a run without the option, **When** the summary is written, **Then** it names the DMC folder as that folder.
3. **Given** any run, **When** the summary is written, **Then** it says that the records are today's, not as they were
   at each edit.
4. **Given** a summary with these lines, **When** `labels-score` reads it, **Then** the score is the same as before.

---

### User Story 3 - The sheets never land in the copy (Priority: P1)

**Why this priority**: the sheets quote play. Spec 039 keeps them out of the DMC folder and its logs, and the copy is a
DMC folder too.

**Independent Test**: run with a work folder inside the copy.

**Acceptance Scenarios**:

1. **Given** a work folder inside the `--records-from` folder, **When** `labels` runs, **Then** it refuses in one
   line and writes nothing.
2. **Given** a work folder inside the copy's Claude Code project folder, **When** `labels` runs, **Then** it refuses in
   the same way.

---

### Edge Cases

- `--records-from` is not a DMC folder, or is empty or malformed: a one-line error, and nothing is written.
- `--records-from` is the same folder as `--folder`: the run is the same as without it.
- A campaign the live folder has but the copy lacks, or has without records: its edits are counted as in a campaign
  with no records.
- A campaign the copy has and the live folder no longer has: its logged edits are still checked, against the copy.
- `--records-from` with `labels-score`, or with no value: the usage line.
- The copy's Claude Code project folder does not exist: not an error. Only `--folder`'s logs are read.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `slip-test labels` takes an optional `--records-from <DMC folder>`. With it, the check reads each
  campaign's records, its PCs' sheets and its session logs, and those of the campaigns it continues, from that folder.
  Without it, it reads them from `--folder`, as before.
- **FR-002**: The Claude Code logs, the session kinds, the held-out days and the placing of each edit in a campaign
  (its campaign and file) still come from `--folder`.
- **FR-003**: `--records-from` must name a DMC folder, or the command fails with one line and writes nothing.
- **FR-004**: The work folder must be outside the `--records-from` folder and its Claude Code project folder, as well
  as outside `--folder` and its project folder. Otherwise the command refuses in one line and writes nothing.
- **FR-005**: `summary.txt` and the printed summary carry two more lines, after the held-out line: the full path of the
  folder the campaigns were read from, and that the records are today's, not as they were at each edit (spec 039
  research R4).
- **FR-006**: `labels-score` reads a summary with these lines exactly as before. `labels-score` does not take
  `--records-from`.
- **FR-007**: The usage line, `--help` and `.docs/development.md` § The label check's trial name the option. Spec 039
  is frozen, so this spec's `contracts/slip-test-labels.md` records how it changes spec 039's contract.

### Key Entities

- **The log folder**: the DMC folder given as `--folder`, whose Claude Code logs are read and in which each edit is
  placed.
- **The campaigns' folder**: the DMC folder whose campaigns the check reads. It is `--records-from` when given, else the
  log folder.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every acceptance scenario of User Stories 1 to 3 is a test that passes.
- **SC-002**: On the existing backtest fixtures, a run without the option gives the same `flags.tsv`, `sample.tsv` and
  score as before, and its summary differs only in the two new lines.
- **SC-003**: On the maintainer's computer, `labels --folder D:\Claude\dmc --records-from D:\Claude\dm-036` checks
  `rorns-landing`'s held-out edits (more than 0 watched edits checked for it), so #258's trial can run.

## Assumptions

- The copy's records are right for the trial: the maintainer audited them. The trial does not check them again.
- The copy's session logs are the live ones (checked 2026-11-29: `story/sessions/` is the same in both). A difference
  would change only what quoted speech meets, and the copy's logs are the ones read.
- No kit file, campaign file or play path changes. Play never calls `slip-test`, so no slip test and no migration are
  needed.
