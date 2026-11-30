# Feature Specification: A pronoun is never a row, and an ordinal above 30 is never a day

**Feature Branch**: `claude/project-thread-se92c5` (spec 047)

**Created**: 2026-11-30

**Status**: Draft

**Input**: Issue #303 item 2 (part of #263): "'she' read as Shale. A sample line of Callan Ashgrove's sheet that says
'she' is matched as a name word for Shalefire Stoutheart, so the sample check reports a break that is not one." The
maintainer, kicking off the quick fixes (2026-11-30): migration 010 must never turn a pronoun into a name row, and the
date warning must not fire on an ordinal above 30 ("the 58th informant").

## Background

Migration 010 (spec 032) moves each sheet's "Names they use" lines into rows of `records/<name>.json`. On Rorn's Landing
(spec 036's live run, 2026-11-28, on the copy `D:\Claude\dm-036`) Callan Ashgrove's line says "Kole is 'she'", so a row
with the word `she` was drafted. The record index (`RecordIndex`) holds every usage and name row's word, so the sample
check (`RecordCheck.Samples`) then read "she" in Callan's sample line to Shale as a word that means someone else to him:
`sample-breaks-rows`, a break that is not one. The same index serves the prompt reminder's names.

Spec 036's date warning (T052) asks for a month and year where `the` comes before an ordinal with no month next to it.
"the 58th informant" got it, though no Harptos month has a 58th day (each has thirty; the festival days have names).

Items 1, 3 and 4 of #303 are the player's rulings in the sheet audit (#291 point 4) and are not part of this spec.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - The migration never writes a pronoun as a name (Priority: P1)

The player migrates a campaign to standard 10. A Names line that calls someone "she" or "him" gives no row: `dmc records
check --draft` reports any such row as `pronoun-row`, and DMC removes it without asking the player for a ruling.

**Acceptance Scenarios**:

1. **Given** a draft row whose word is a pronoun (any case, spaces around it), **When** the check runs, **Then** it
   reports `pronoun-row` naming the line, the word and the person.
2. **Given** two Names lines of one sheet that differ only by a pronoun row, **When** the check runs, **Then** there is
   no `names-lines-differ` finding for it.
3. **Given** a word that starts like a pronoun ("Shelly"), **Then** it is no finding.

### User Story 2 - A pronoun is no one's name in a check or reminder (Priority: P1)

A record already holds a pronoun row (written before this fix). "she" in a sample line or the player's message names no
one, so the sample check gives no finding for it and the reminder names no one for it.

**Acceptance Scenarios**:

1. **Given** a record with a usage row `she` from Pim for Hessa and Pim's sample to Nettlebone that says "she", **When**
   `dmc records check` runs, **Then** no finding names "she".
2. **Given** the same record, **Then** the index finds no word in "she says look" and `Named("Is she here?")` is empty.

### User Story 3 - An ordinal above 30 gets no date warning (Priority: P2)

**Acceptance Scenarios**:

1. **Given** "wrote to the 58th informant" or "rode with the 31st", **Then** there is no warning.
2. **Given** a run with no day in it ("the 31st or the 58th"), **Then** there is no warning; **given** "back on the
   14th or the 31st", **Then** the warning stands.
3. **Given** "ready on the 30th", **Then** the warning stands, as before.

## Requirements *(mandatory)*

- **FR-001**: `dmc records check --draft` MUST report a row whose word, trimmed, is an English personal pronoun
  (subject, object, possessive or reflexive, every person and number, and the old second person: "thee", "thou",
  "thy", "thine", "thyself", "ye") as `pronoun-row: <line> ("<word>" for <person>):
  "<word>" is a pronoun, not a name: remove the row`.
- **FR-002**: The draft's Names-line comparison MUST leave pronoun rows out.
- **FR-003**: The record index MUST NOT hold a pronoun row, and the reminder's "called" line and the label check MUST
  leave one out, so no check, reminder or label reads one as a name.
- **FR-003a**: `dmc records check` MUST report a pronoun row of a written record as `pronoun-row`, and the edit hook
  MUST give a note when one is added; neither refuses (spec Assumptions). A pronoun row is in no other finding or
  note (`ambiguous-no-speaker`, `rows-disagree`, a word that means two persons).
- **FR-004**: Migration 010 and `records-format.md` MUST say a pronoun is never a row.
- **FR-005**: `RecordDates.Warning` MUST skip a run of ordinals none of which is from 1 to 30 (ASCII digits only; any
  other digit is no day and never throws). A run with a day in it is warned of as before. The error rule (a month date
  with no year) is unchanged.
- **FR-006**: `.docs/dmc-reference.md`, `decisions.md` and `roadmap.md` say what changed.

## Success Criteria *(mandatory)*

- **SC-001**: The tests of each scenario pass, and the whole suite passes on CI.
- **SC-002**: On the maintainer's computer, `dmc records check rorns-landing` on the copy `D:\Claude\dm-036` no longer
  gives the `sample-breaks-rows` finding for Callan's "she" (not run in this session: the copy is on the maintainer's
  computer).

## Assumptions

- A refusal of a pronoun row in `RecordRules` would block every edit of a campaign whose records already hold one (the
  audited copy may), so a written record is not refused; the index ignores the row instead.
- A pronoun list is English, as every campaign's text is.
