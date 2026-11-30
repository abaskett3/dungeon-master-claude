# Feature Specification: The label check counts what the player has seen, and runs in shadow mode

**Feature Branch**: `claude/project-thread-ukqgzj` (spec 046)

**Created**: 2026-11-30

**Status**: Draft

**Input**: Issue #318 (part of #258, Slips 2.7), after its offline trial failed on 2026-11-29: 4 of 26 held-out flags were real
(15.4%), with 0 misses in 100 sampled edits. The maintainer chose to fix the false flags and to try the fixed check
in shadow mode during live play, before any counted result (decision card, 2026-11-30). Spec 039 is merged and frozen,
so this change to its check has its own spec.

## Background

Spec 039 built `dmc labels check`, a `PreToolUse` check that refuses an edit of a file the player sees
(`game-state.md`, `story/canon.md`, `story/summary.md`, `story/sessions/*.md`) when it adds a name from the records
that the player has not met (`src/Dmc.Cli/Labels/LabelCheck.cs`). A name counts as met when it is in a row from the PC,
the PC's own record or sheet, a player message of this play session, or **quoted speech** in DMC's replies of this
play session or in the campaign's session logs (`src/Dmc.Cli/Labels/MetWords.cs`, `Build`).

The trial (`slip-test labels`, the result comment on #258 of 2026-11-29) found 22 false flags in 26. Read against the
labellers' verdicts (`D:\Claude\slip-test\258-labels\labelling\verdicts-flags.tsv`, outside the repository) and the
campaign's session logs, every one falls in one of three gaps:

| Gap | False flags | What the check missed |
| --- | --- | --- |
| A | 8 | The name was in DMC's narration earlier in the same play session, outside quotes |
| B | 11 | The name was in an earlier session log played before the edit, outside quotes |
| C | 3 | The label is a full name with a rank ("Watchman", "Recruit"); the player had seen the bare name |

The 110 unscored flags from sessions before 2026-11-18 show the same gaps and one more, D: 23 flags on labels that are
descriptions, not names (a minor-table name such as "the miller's widow", or "The Brackley twins").

Spec 039 left narration out on purpose: "naming someone in narration before the PC learns the name is the same slip".
That is a slip, but this check cannot prevent it: the narration is already on the player's screen when the later edit
runs. What the check can prevent is a diff showing the player a name they have not seen. So "met" becomes "seen by the
player": anything DMC or the player wrote on the screen, and the files the player has seen.

All 4 real flags were names that no reply, player message or session log held before the edit. In each, the player
asked a name and DMC wrote it to a file just before the reply said it. The changes here do not reach them.

**Why shadow mode.** With the gaps closed, the projected held-out flags fall from 26 to 4. The pass line of #258 needs
at least 20 checked flags, and the held-out sessions were used to design this fix, so they no longer test it. Fresh
play is the only fair test. In shadow mode the hook logs what it would refuse and refuses nothing, so the model sees no
change while the flags collect.

## Clarifications

### Session 2026-11-30

- Q: How is the fixed check tested for a counted result? → **Shadow mode in live play** (the maintainer's pick on the
  decision card): the hook logs flags and shows DMC nothing; fresh sessions are scored against a pass line fixed on
  #258 before scoring.
- Q: Does narration count as met? → Yes: every word of DMC's replies in this play session (gap A). A name in narration
  before the PC learns it is a slip for a reply check, not for this one.
- Q: Do session logs count in full? → Yes: every word of a session log the player has seen (gap B). In the live hook
  that is the file as it is on disk, for a log played before the day this play session started. A name that leaked into a session log before the hook existed then counts as
  seen; the player has seen it in that diff, so a refusal would protect nothing.
- Q: Read the campaign's earlier Claude Code logs instead of the session logs? → No. The hook would read every log of
  the project on each edit, and Claude Code deletes them after 30 days on a default install.
- Q: Where does shadow mode write? → `.dmc/labels-shadow.tsv` in the DMC folder, one row a flag. It quotes play, so it
  stays in the DMC folder, which is never a repository.
- Q: Which campaigns? → Unchanged: only an open campaign with `records/` is checked. Both campaigns in the maintainer's
  DMC folder are closed with no records, so flags collect only once a campaign with records is played.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A name the player has seen is not flagged (Priority: P1)

DMC's narration named Tamsin earlier in the session. DMC now writes "Tamsin held the line" to the session log. The edit
stands.

**Independent Test**: `dmc labels check` on a fixture campaign, as in spec 039's tests, with the log or session log
holding the name outside quotes.

**Acceptance Scenarios**:

1. **Given** a reply in this play session that names "Mossa Venn" in narration, **When** an edit adds "Mossa Venn",
   **Then** it stands.
2. **Given** a session log played before this session that names "Mossa" in narration, **When** an edit adds
   "Mossa", **Then** it stands.
3. **Given** no reply, player message, session log or row from the PC holds "Mossa", **When** an edit adds it,
   **Then** it is refused as before.
4. **Given** a reply that names "Mossa" only after the edit, **Then** the edit is refused: only text before the edit
   counts.

---

### User Story 2 - A rank does not hide a name the player knows (Priority: P1)

The records hold "Watchman Tull". The player has seen "Tull". An edit adds "Watchman Tull". It stands.

**Acceptance Scenarios**:

1. **Given** a label "Sergeant Mossa Venn" and the player has seen "Mossa Venn", **When** an edit adds
   "Sergeant Mossa Venn", **Then** it stands.
2. **Given** the player has seen neither, **When** the edit adds "Sergeant Mossa Venn", **Then** it is refused, naming
   "Sergeant Mossa Venn".
3. **Given** a label made only of titles and a name the player has seen ("Old Mossa"), the bare name decides, as in 1.

---

### User Story 3 - A description is not a label (Priority: P1)

A minor-table row is named "the miller's widow". An edit adds "the miller's widow". It stands: a description is what the
rule wants DMC to write.

**Acceptance Scenarios**:

1. **Given** a name that starts with "the", "a" or "an" and has a word after it that starts in lower case ("the miller's
   widow", "The Brackley twins"), **Then** it is not a label.
2. **Given** a name that starts with an article and is otherwise capitalised ("the Grey Widow"), **Then** it is still
   a label (an epithet only DMC knows).

---

### User Story 4 - Shadow mode logs and refuses nothing (Priority: P1)

The kit runs the check as `dmc labels check --shadow`. An edit that the check would refuse goes through with no output.
One row a flag is appended to `.dmc/labels-shadow.tsv` in the DMC folder.

**Acceptance Scenarios**:

1. **Given** an edit that adds an unmet name, **When** the check runs with `--shadow`, **Then** it exits 0 with no
   output, and the shadow file gains one row with the time, the play session, the tool call's id, the campaign, the
   file, the tool, the word, its persons and the line that holds it.
2. **Given** an edit that adds no unmet name, **Then** the shadow file is not created or changed.
3. **Given** the shadow file cannot be written, **Then** the edit still goes through with exit 0 and no output.
4. **Given** `dmc labels check` without `--shadow`, **Then** it refuses exactly as spec 039 says, with the new rules.

---

### User Story 5 - The maintainer scores the shadow flags (Priority: P1)

`slip-test labels --shadow --since <day>` reads the held-out flags from the DMC folder's shadow file, the record of what
the hook decided at the time, not from a replay. The replay still gives the sample of unflagged edits for the misses.
The sheets and `labels-score` are as before.

**Acceptance Scenarios**:

1. **Given** a shadow file and logs from the held-out day, **When** the maintainer runs `labels --shadow`, **Then**
   `flags.tsv` holds one row a shadow row of a held-out session, and no replayed flag.
2. **Given** a held-out edit that the shadow file flagged, **Then** it is never in the sample of unflagged edits.
3. **Given** the replay and the shadow file disagree about an edit, **Then** `summary.txt` counts the edits each one
   flagged that the other did not.
4. **Given** no shadow file, **Then** the command stops with one line and writes nothing.

---

### User Story 6 - The backtest uses the session logs as they were (Priority: P2)

The backtest reads today's session logs. A session log written in the same play session as the edit, today, holds
names written after the edit. A session log counts as seen only when it was played before the day the play session
started.

**Acceptance Scenarios**:

1. **Given** a session log whose "Played on" day is the play session's first day, **When** an edit later that night
   adds a name only that log holds, **Then** the backtest flags it.

### Edge Cases

- **A word two persons share**: unchanged; flagged once, naming each person.
- **A label that is a rank alone** ("Watchman"): never a label, as before (`ReadSet.CommonWords`).
- **A rank the title list lacks**: "recruit", "ironmaster", "mr", "mrs", "ms" and "lt" are added to the words the
  check strips (from the trial's labels), not to `ReadSet.CommonWords`, which the size count and the register share.
- **A reply with a name and an edit in the same turn**: the reply's text counts only when its record is before the
  edit's in the log, so a name said after the edit is still flagged (the 4 real flags of the trial).
- **The shadow file grows without end**: about 100 bytes a flag, and flags are rare (about 4 in 1,890 edits in the
  trial). No rotation.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (replies)**: A label is seen when any of DMC's replies of this play session, in full, holds it, before the
  edit.
- **FR-002 (session logs)**: A label is seen when any session log of the campaign, or of a campaign it continues,
  holds it, in full. The log is the file on disk, and only a log played before the play session's first day counts, or
  one with no "Played on" day (the session's own log holds names written after the edit), in the hook and the backtest.
- **FR-003 (ranks)**: A label that starts with title words is seen when the label without them is seen, unless what is
  left is one title, common word or word under three letters ("King" in "The Old King"). The title
  words are `ReadSet.CommonWords` and the check's own list (Edge Cases).
- **FR-004 (descriptions)**: A record's name, `name` row or minor-table name that starts with an article and has a
  later word that starts in lower case is not a label. A part of it that is a name ("Brackley" in "The Brackley twins")
  still is.
- **FR-005 (unchanged)**: Everything else in spec 039 stands: the watched files, only new labels, the PC's rows and
  sheet, the player's messages, the refusal line, and exit 0 with no output on any error.
- **FR-006 (shadow)**: `dmc labels check --shadow` decides as without it, but never refuses: it appends one row a flag
  to `.dmc/labels-shadow.tsv` (with a header row when it creates the file) and exits 0 with no output, an error
  included.
- **FR-007 (kit)**: `kit/settings.json` runs `dmc labels check --shadow` as a `PreToolUse` hook on Edit, Write and
  MultiEdit, with a timeout of 30 seconds.
- **FR-008 (shadow trial)**: `slip-test labels --shadow` takes the held-out flags from the shadow file and the
  unflagged sample from the replay without the edits the shadow file flagged, and counts the edits on which they
  disagree. Without `--shadow` it works as before, with FR-001 to FR-004 and the FR-002 day rule.
- **FR-009 (refusal text)**: The refusal line says "no player message, reply or session log does", not "no player
  message or quoted line does".
- **FR-010 (documentation)**: `.docs/dmc-reference.md`, `.docs/development.md` § The label check's trial,
  `.docs/architecture.md` if it lists the hooks, `.docs/roadmap.md` and `.docs/decisions.md`.

## Success Criteria *(mandatory)*

- **SC-001**: Every acceptance scenario of User Stories 1 to 6 is a test that passes.
- **SC-002**: On the trial's 26 held-out flags, a run of the changed backtest on the maintainer's computer (not counted)
  keeps the 4 real flags and drops at least 20 of the 22 false ones.
- **SC-003**: In shadow mode the model's input is the same as with no hook: exit 0 and no output on every edit.
- **SC-004 (the counted trial, after this PR; its pass line is posted on #258 before scoring)**: on sessions played
  after the hook is installed, 80% or more of the shadow flags are real on a hand check of at least the number of flags
  the pass line fixes.

## Assumptions

- The maintainer will play a campaign with `records/` while the hook is in shadow mode.
- One extra `dmc` start on each edit of a campaign file is acceptable: `dmc records edited` already runs on each.
