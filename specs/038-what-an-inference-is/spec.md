# Feature Specification: Say what an inference is, and that it is not a fact

**Feature Branch**: `claude/project-thread-vcxomv` (spec 038)

**Created**: 2026-11-29

**Status**: Implemented

**Input**: Issue #261 (Slips 3.1, part of #242, plan #238). Two kit rules did not fit together:
`kit/skills/dmc-update-game-state/SKILL.md:16` told DMC to mark what it inferred "as an inference" or leave it out,
"because whatever is in this file is later narrated as fact", while `kit/dm-rules.md:71` says "If the files say it,
that is what is true" and `.docs/architecture.md` "The files are the truth". No rule said what DMC does when it reads
a marked line, and a sheet or a canon line had no rule to mark one at all. The issue's evidence: "immune to cold" from
a species default, a fly speed for a character who cannot fly, "has not slept since dawn", "thinks like a
quartermaster", a tag "(the bow)" on a quotation about a ribbon; each was inferred, written as fact and later narrated
as fact.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A marked line is not narrated as fact (Priority: P1)

At a save, DMC writes "has not slept since dawn (inference)" for an NPC nobody played. Later DMC reads the line. It
does not narrate the NPC's tiredness as settled or build a scene on it; if it matters, it asks the player, and
otherwise keeps the detail vague.

**Acceptance**: `kit/dm-rules.md` § Accuracy and consistency, item 1, says a line marked `(inference)` is a guess:
never narrated as settled or built on; ask, or keep it vague.

### User Story 2 - Every file marks an inference the same way (Priority: P1)

DMC infers something play never settled (who slept, what someone is like) and writes it to a sheet, a record, canon
or `game-state.md`. In every file it carries the same mark, or it is not written.

**Acceptance**: the same item says to write such a thing only so marked, or not at all. It is in the always-loaded
rules, so it covers every file; `dmc-update-game-state` points at it instead of wording a rule of its own. A record
writes the mark as its source `inference` (`records-format.md` § Sources, unchanged), which `dmc` prints as
` (inference)`, the same mark.

### Edge Cases

- A fact from campaign setup, or a detail DMC invents and speaks: not an inference. Setup is a source of its own, and
  item 4 already makes a spoken invention canon to log. An inference is a guess at what play did not settle.
- A sheet held in a record, printed without sources (the prompt hook's sheet lines, `dmc sheet`): the mark is not
  shown there. The resume reads the print with sources. Not changed here; see Assumptions.
- Lines already in a campaign, inferred and unmarked: nothing can tell them from fact without the player. No
  migration; #263's listing of inferences for the player to rule on is the later route.

## Requirements *(mandatory)*

- **FR-001**: `kit/dm-rules.md` § Accuracy and consistency, item 1, right after "If the files say it, that is what is
  true.", says a line marked `(inference)` is a guess.
- **FR-002**: The same sentence says DMC never narrates such a line as settled or builds on it, and asks or keeps it
  vague.
- **FR-003**: The next sentence is the one home of the rule to mark an inference: what DMC infers and play never
  settled (examples: who slept, what someone is like) is written only so marked, or not at all.
- **FR-004**: `dmc-update-game-state` step 5 keeps its reason (the file is later narrated as fact) and points at
  CLAUDE.md § Accuracy and consistency, with the mark `(inference)`, instead of its own wording "as an inference".
- **FR-005**: `.docs/architecture.md`'s design rule "The files are the truth" says the same, naming the record source
  `inference`; `.docs/campaign-files.md`'s "Files against memory" notes it.
- **FR-006**: `kit/dm-rules.md` stays within its cap of 32,510 bytes and 212 lines: the rule is paid for by cuts that
  change no instruction.
- **FR-007**: A toolkit test holds FR-001 to FR-005 in place.

## Success Criteria *(mandatory)*

- **SC-001**: `kit/dm-rules.md` is at most 32,510 bytes and 212 lines. Result: 32,479 → 32,503 bytes (+24), 212 lines.
- **SC-002**: `ToolkitTests.AnInferenceIsAGuessNotAFact` passes, and fails if a later cut drops the rule.
- **SC-003**: Slip test: not run. The issue fixes no pass line and says this change gives no measured decrease by
  itself: today almost no line carries the mark (three lines in all the files of the two campaigns mention an
  inference, none in a sheet or `game-state.md`), so a replay of past play would read no marked line, and the cloud
  session that made this change has no Claude Code logs or file history to replay. Its effect is measured with #263's
  inference listing.

## Assumptions

- The mark's form is `(inference)`, as a record's source prints (`RecordSheet.Mark`, ` (inference)`), so a Markdown
  file and a printed record carry the same text. Its place on the line is not fixed.
- The readers that print a record's sheet without sources (`RecordSheet.Printed`: the prompt hook's sheet lines,
  `dmc sheet`, `dmc size`, `check`'s sample lines) drop the mark. Showing it there is a change to `dmc`'s output, not
  to words, and is left to #263's follow-up.
