# Feature Specification: Voice and what a person knows in the hook's sheet lines

**Feature Branch**: `claude/project-thread-v8la4f` (spec 052)

**Created**: 2026-12-01

**Status**: Built; the slip test is pending

**Input**: Issue #253 (Slips 2.2, part of #241, plan #238), narrowed. The issue asked for Voice, "Names they use" and
"What they know" in the hook's sheet lines, shown when a person speaks or is named or at each new scene, under a
header that does not say "what their sheets say now". Names are covered since part A of #263 by the record rows
(spec 032), which the hook prints once per scene, so this spec takes Voice and "What they know", the timing and the
header. The oracle gate of #270 passed (fact and voice slips about a person 0.40 to 0.19 a reply).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A speaker's voice and knowledge are next to the message (Priority: P1)

The player speaks to Hala in a scene with Tam. Before DMC answers, the hook prints Hala's voice line and the latest
of what she knows, from her sheet or her record, as well as her looks and the rest of the sheet lines.

**Why this priority**: it is the issue. A fact read tens of thousands of tokens back is not used (log `082db04e`), and
84% of replies with NPC speech made no lookup (#237).

**Independent Test**: a campaign whose sheets have `Voice` and `## What they know`, then the hook.

**Acceptance Scenarios**:

1. **Given** a present person whose sheet has a `- **Voice**:` line, **When** they are due, **Then** the line prints
   after their looks; on a sheet with a play card, the card's.
2. **Given** a present person whose sheet has a `## What they know` section, **When** they are due, **Then** its lines
   with text print under a `## What they know` line, comments left out, up to the next `#` or `##` heading; over 1,200
   bytes as printed (with each line's file prefix), the latest are kept and one line counts the earlier ones; a latest
   line longer than that is cut short with an ellipsis.
3. **Given** a sheet held in a record (spec 036), **Then** the same lines print from its print.
4. **Given** less room than everyone's lines take, **Then** every person's looks and voice come first, then knowledge,
   then the other field lines; a person whose looks and voice did not fit gets nothing (so a later message shows them).

### User Story 2 - Once in each scene (Priority: P1)

**Acceptance Scenarios**:

1. **Given** a person shown in this scene less than 100,000 tokens ago, **Then** they are skipped; after that, shown again.
2. **Given** a change of who is present, a return to an earlier set of people included, **Then** the new scene's
   people are shown at once.
3. **Given** a Read of their sheet or record, or a `dmc records show`, **Then** that does not stand in for the lines.

### User Story 3 - The header does not give a wrong line authority (Priority: P2)

1. **Given** any sheet lines, **Then** the header says they can be out of date and names the scene.

## Requirements *(mandatory)*

- **FR-001**: `SheetReminder.Fields` MUST include `Voice`, after Looks.
- **FR-002**: The hook MUST print a due person's `## What they know` lines as US1 scenario 2 says, at most
  `KnowsCapBytes` (1,200) bytes a person as printed, heading and count line included; the count line is reserved
  only when a line is left out.
- **FR-003**: `Lines` MUST place, in three passes, every person's looks and voice lines (whole, or the person is left
  out and gets nothing more), then each shown person's knowledge block (whole, or left out), then the rest of each
  shown person's field lines (whole, or left out); a person with no looks or voice line is shown in the later passes
  when their lines fit. (The first build placed all field lines first; #253's quick check found that in a crowded
  scene they filled the cap, so the speaker's knowledge reached the hook in only 62% of speaker-runs.) Only a person with neither field lines nor knowledge goes to the canon reminder.
- **FR-004**: A person MUST be due unless the log's current part shows them under this scene's key less than
  `Refresh` (100,000) tokens ago, counting only headers since the latest header of another scene. The key is
  `RowsReminder.SceneKey` of the present people's sheet titles. Reads do
  not count (spec 049's `Reads`, `ShowsIn` and their tests are removed).
- **FR-005**: The header MUST be `Sheets, scene <key> (lines from their sheets, which can be out of date; read the
  sheet for more): <names>`.
- **FR-007** (2026-12-10, after the #335 replay): when any "What they know" lines print, the line
  `SheetReminder.KnowsRule` MUST follow the header once ("A person knows only their "What they know" lines and what
  they saw or were told in play; the brief, the summary and the DM's notes are not theirs to know."), its bytes counted
  in the cap with the first knowledge that fits; with no knowledge printed it MUST NOT print.
- **FR-006**: The documents: `.docs/dmc-reference.md` § context-check, `.docs/architecture.md`,
  `.docs/decisions.md`, `.docs/roadmap.md`.

## Success Criteria *(mandatory)*

- **SC-001**: Every test passes, in process and through the published binary.
- **SC-002 (the slip test, on the maintainer's computer)**: the pass line fixed on #253 before the run. The draft:
  replies with a fact or voice slip about a person decrease by 1/3 or more against the released hook, with a one-sided
  permutation p below 0.05, at #270's 39 fork points, 3 runs a point an arm.
- **SC-003 (the cost)**: the added mean is at most 1,000 tokens a typed play turn, over the archive of play logs on the
  audited copy, measured as T050 of spec 036 measured it.

## Assumptions

- Old logs' `Sheets of …` headers are not read: after the upgrade, each present person is shown once more.
- A person whose knowledge did not fit is in the header and is not shown it again in this scene.
- The sheet's newest knowledge is at the end of the section, as the template's comment and the sheet-update skill add it.
- No migration (Development 2): no campaign file changes shape. 0 bytes in `kit/` (Development 1); the hook's own cost
  is SC-003.
