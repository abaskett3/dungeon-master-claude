# Feature Specification: A check for DM labels in changes the player can see

**Feature Branch**: `claude/project-thread-1w0vs2` (spec 039)

**Created**: 2026-11-29

**Status**: Draft

**Input**: Issue #258 (Slips 2.7, part of #241, plan #238), the second half of H6 of #237 as amended there. The trial is
offline, with no model run. Written unattended; every choice the player had not ruled is marked **ASSUMED** and listed
under Clarifications.

## Background

`kit/dm-rules.md:81` ("Say only what the listener could know") says a line the player can see uses only names the
character has met in play, and that canon and session log lines count because the player sees their edits. Claude Code
shows the player the diff of every Edit and Write. DMC writes its own labels, the names of people the character has not
met, into those diffs (#258 § The problem).

- #237 backtested a check for DM labels in bookkeeping edits on 89 play sessions and found 22 real cases, most of them
  not caught by the player at the time (#237 § What was measured; the 2026-11-17 review comment, H6). Its two named
  cases: "Elowen wakes" and Sabbe Ruul, both in `game-state.md` edits.
- That check's script was in that session's scratchpad and is lost (#258 § For the spec). This spec builds a new one.
- A check in a `PreToolUse` hook runs before the edit, and exit code 2 stops it, so it can prevent the slip; a check at
  the end of a reply cannot take the reply back (#238, "What the two analyses found").
- The records of spec 032 (part A of #263, merged) already hold the words each person uses for others, with a source:
  a `usage` row whose `from` is the PC says the PC calls that person by that word (`src/Dmc.Cli/PersonRecords/RecordModel.cs:5-18`).
  That is the "PC has met them by this name" fact for names. #263 has no fact yet for "met, but not by name".

**What this PR does and does not do.** It builds the check (`dmc labels check`) and the backtest that tries it on past
play (`slip-test labels`). It does **not** add the hook to `kit/settings.json`: plan #238 builds a fix only when its trial
passes, and the trial needs the maintainer's Claude Code logs. The PR that wires the hook after a pass closes #258.

## Clarifications

### Session 2026-11-29 (unattended: ASSUMED answers, each for the player to confirm or change)

- Q: Which edits does the check look at? → **ASSUMED**: Edit, Write and MultiEdit of a campaign's `game-state.md`,
  `story/canon.md`, `story/summary.md` and `story/sessions/*.md`. These are #237's bookkeeping files (game-state and
  canon) and the files `kit/dm-rules.md:81` calls visible (canon and session logs); the summary is the recap the player
  reads. `dm-notes.md`, the records and the sheets are left out: they are where DMC's labels live by design.
- Q: `kit/dm-rules.md:81` calls the names in `game-state.md` "your labels". Does the check still watch it? → **ASSUMED**:
  yes, as #258's own example does. The wiring PR then changes that sentence, so the rule and the hook agree.
- Q: What is a label? → **ASSUMED**: a person's name from the campaign's records and the records of the campaigns it
  continues: the record's full name, each `name` row's word, and each part of the full name that starts with a capital
  and is not a title or a common word (`src/Dmc.Cli/Size/ReadSet.cs:101`); and the same for each row of the minor table.
  A part of a full name and a one-word name that starts with a capital match only with their capital, in the edit and
  in the texts that meet them ("the brook" is neither "Brook" nor meets it)
  (`records/minor-npcs.json`). A `usage` row's word ("Mama", "Auntie") is a word someone uses, not a name, and is not
  a label. A campaign with no `records/` has no labels, so the check does nothing there.
- Q: How does the check know the PC has met a name, before #263 has a fact for it? → **ASSUMED**: a label word is met
  when it is in any of these, as a whole word, ignoring case:
  1. a row whose speaker is the PC (the PC's words for anyone), and the PC's own record (its names, facts and list
     entries, never a row's speaker: an NPC who calls the PC something has not given their name by that), archive or
     sheet. The PCs are the active campaign's; an earlier campaign's PC is an ordinary person to a new one;
  2. the player's typed messages in this play session's log;
  3. quoted speech (text in double quotes) in DMC's replies in this play session's log, which is how an NPC tells the
     PC a name;
  4. quoted speech in the campaign's session logs and those of the campaigns it continues.
  Narration outside quotes does not count: naming someone in narration before the PC learns the name is the same slip.
- Q: What does a refusal say, and how does DMC get past one that is wrong? → **ASSUMED**: one line that names the file,
  the word and the person, and gives both ways on: describe the person, or, when the PC has met them by that name, add
  the row from the PC with its source first. The row is the data fix, so the next edit passes for a good reason.
- Q: Only new names? → Yes: a label already in the text the edit replaces (Edit's `old_string`, the file for a Write)
  is not new to the player and is not flagged.
- Q: Which play sessions does the trial count? → **ASSUMED**: ordinary play sessions (no background sessions) that
  started on or after 2026-11-18, after #237's backtest, so neither check was built from them (#258 § The trial). The
  sessions before are reported apart and not counted.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A label in a visible edit is refused (Priority: P1)

DMC saves the scene. Its Edit to `game-state.md` adds "Sabbe Ruul is at the foot of the hill". The PC has not met him
by name. Claude Code refuses the edit with one line; DMC describes him ("the tiefling curio-seller") and the edit goes
through (#258 § Example).

**Independent Test**: a `PreToolUse` hook input for that Edit, in a fixture campaign whose records hold Sabbe Ruul with
no row from the PC: `dmc labels check` exits 2 with one line on standard error.

**Acceptance Scenarios**:

1. **Given** a record for Sabbe Ruul and no row from the PC, **When** an Edit to `game-state.md` adds "Sabbe Ruul",
   **Then** it is refused, naming the file, the word and the person.
2. **Given** the same, **When** the edit adds "Sabbe" alone, **Then** it is refused: a part of a full name is a label.
3. **Given** a row from the PC with the word "Sabbe", **When** the edit adds "Sabbe", **Then** it stands.
4. **Given** the same edit to `story/dm-notes.md` or a record, **Then** it stands: those files are not watched.

---

### User Story 2 - A name the PC has met is not refused (Priority: P1)

A name the player typed, a name an NPC said in quoted speech in this play session, or one quoted in a session log,
stands.

**Acceptance Scenarios**:

1. **Given** the player typed "Sabbe" earlier in the session, **Then** the edit stands.
2. **Given** DMC's reply quoted the NPC saying "Name's Sabbe. Sabbe Ruul.", **Then** it stands.
3. **Given** DMC's reply said only, in narration, "Sabbe Ruul watches you", **Then** it is refused.
4. **Given** a session log quotes "I'm Sabbe Ruul", **Then** it stands.
5. **Given** the old text already holds "Sabbe Ruul" (Edit) or the file does (Write), **Then** it stands.

---

### User Story 3 - The check never gets in the way otherwise (Priority: P1)

A malformed hook input, a folder that is not a DMC folder, a closed campaign, a campaign with no records, or any error
lets the edit through with exit 0 and no output.

---

### User Story 4 - The maintainer backtests the check on past play (Priority: P1)

`slip-test labels --folder <DMC folder> --work <folder>` reads every play session's Claude Code log of the DMC folder,
runs the same check on each past Edit, Write and MultiEdit of a watched file, with the log up to that call as the
session's log, and writes what a hand check needs: every flag, a seeded random sample of unflagged edits, and counts,
held-out sessions apart from earlier ones. `slip-test labels-score --work <folder>` reads the hand labels back and
prints the precision and the estimated misses against the pass line.

**Independent Test**: a fixture project folder with two logs, one held out; the output files and the score of a
labelled copy.

### Edge Cases

- **A Write that creates a session log**: everything in it is new; its old text is empty.
- **MultiEdit**: each edit's new text is checked against its own old text.
- **A word two persons share** (a surname): flagged once, naming every person it may mean.
- **The PC's own name**: never a label.
- **A label inside a longer word** ("Kolem"): not a match; matches are whole words.
- **A name part that is also an ordinary word** ("Brook"): matched only with its capital, so "the brook" is not one.
- **In the backtest, a Write whose log has no `originalFile`**: its old text is unknown; it is checked as if new and
  counted apart.
- **In the backtest, today's records stand for the records at the time** of the edit, and session logs count as met
  only when their "Played on" date is before the edit's day, or when they give no such date, as the hook counts them
  (research R4); the summary counts those with no date.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (watched files)**: The check looks only at an Edit, Write or MultiEdit whose file is the active campaign's
  `game-state.md`, `story/canon.md`, `story/summary.md` or a file in `story/sessions/`.
- **FR-002 (labels)**: The labels are the names Clarifications list: records of the campaign
  and of the campaigns it continues, and the minor table; full names, `name` rows, and full-name parts that start with a
  capital and are not common words. The PC is not a label.
- **FR-003 (new text)**: A label is checked only when the edit adds it: it is in the new text and not in the old.
  Longer labels are matched first, and each part of the text is matched once.
- **FR-004 (met)**: A label is met when one of Clarifications' four sources holds it.
- **FR-005 (refusal)**: An edit that adds an unmet label is refused before it runs: exit code 2 and one line on standard
  error, which Claude Code gives to DMC. The line names the file, the first unmet word and its person (every person for
  a shared word), how many more there are, and the two ways on.
- **FR-006 (never in the way)**: Anything else, an error included, exits 0 with no output.
- **FR-007 (backtest)**: `slip-test labels` writes `flags.tsv` (one row a flag), `sample.tsv` (a seeded random sample of
  unflagged watched edits that add a capitalised word), and `summary.txt` (logs read, edits checked, flags, edits with an
  unknown old text), with each row marked held out or not by the session's start (`--since`, default 2026-11-18). Both
  TSV files have an empty `real` column for the hand check. Its work folder must be outside the DMC folder, because the
  rows quote play.
- **FR-008 (score)**: `slip-test labels-score` reads the labelled files and prints, for held-out rows: flags checked,
  real flags, precision with a 90% Wilson interval, the pass line's verdict (80% or more of at least 20 checked flags),
  and misses in the sample with the estimated count over all unflagged edits.
- **FR-009 (no play change)**: No kit file changes. `dmc labels check` is in `dmc` so the wiring PR adds one hook line
  and nothing else.
- **FR-010 (documentation)**: `.docs/dmc-reference.md`, `.docs/architecture.md`, `.docs/development.md` § The slip
  test, `.docs/roadmap.md` and `.docs/decisions.md`.

## Success Criteria *(mandatory)*

- **SC-001**: Every acceptance scenario of User Stories 1 to 3 is a test that passes.
- **SC-002**: The backtest's output and score on a fixture match a key written before the code.
- **SC-003 (the trial, on the maintainer's computer; the pass line of #258, fixed before the run)**: on held-out play
  sessions, 80% or more of the check's flags are real on a hand check of 20 or more flags (all of them, or a seeded
  random 60 when there are more). The misses are estimated from a seeded random 100 unflagged edits. If the held-out
  sessions give fewer than 20 flags, the trial is undecided and waits for more play. The pass line is posted on #258
  before the run.
- **SC-004 (after a pass, in the wiring PR)**: a small fork test with the slip-test runner (#249) shows that DMC, after
  a refusal, makes a correct change and not a second wrong one (#258 § For the spec).

## What depends on #263

- **"Met, but not by name."** The check can only say the PC has not met a name. A person the PC knows by sight but not
  by name ("the curio-seller") has no fact to say so; #263's fact would let the refusal say "describe them as the PC
  knows them".
- **Names the PC learned before the records existed.** The records start with migration 010's rows. A name the PC
  learned in play that no row from the PC holds, and that no player message or quoted line of the logs holds, is a
  false flag. The trial measures how many; #291's audit can add the rows.
- **The data at the time of a past edit.** The backtest uses today's records (research R4). #263's facts with sources
  would let it date when the PC met each person.
