# Feature Specification: The steps that write lines with no source

**Feature Branch**: `claude/project-thread-l7hjqc` (spec 041)

**Created**: 2026-11-29

**Status**: Draft (the trace of work item 1 and the slip test run on the maintainer's computer)

**Input**: Issue #262 (Slips 3.2, part of #242, plan #238), with its comment of 2026-11-26 (the errand step).

## Background

The story files hold lines that no play and no player message produced. #263 (parts A and B, specs 032 and 036) gives
every row, fact and list entry a source, refuses a `player: "…"` quotation that is not in the session's messages
(`src/Dmc.Cli/PersonRecords/RecordEdit.cs`, `UnsaidQuotation`), and leaves source marks out of the play-card budget
(`src/Dmc.Cli/Size/ReadSet.cs`, the `Unmarked` print). Those repair the data and refuse a bad edit. They do not change
the steps whose instructions let DMC write the lines. This spec changes those instructions.

The steps, and what in the kit let each write a line with no source:

| Step | Known case | What let it | Source |
|---|---|---|---|
| Campaign setup and the sequel import | A carried character given a fly speed, a history of flights and a sample line that she flies (2026-11-05, log `9eec3bdf`) | `dmc-character-sheet-update` § New character: "use species or class defaults only where the files and play say nothing", which contradicts `kit/dm-rules.md` § Accuracy 4, "A species or class never says what an established character can do" | #262, #237 |
| The sheet audit | "(Samples rewritten to her voice by the player, sheet audit 2026-11-11)" after a yes to a respelling DMC offered; the question named one rule, not the Names line the same sample broke (log `3fc12a3c`) | Nothing said a yes is not the player's words; the full save's records bullet asks the player about a line without saying to show it whole with every finding | #262, #237 |
| A ruling that does not reach each copy | The fly speed removed on 2026-11-15 (s59.1); the sample that says she flies kept, on the sheet and on the play card | No step said to find the other lines that hold a changed fact | #262, #237 |
| A migration that fills a field | Migration 003 (the "Names they use" lines, run on Rorn's Landing on 2026-11-11 at 03:44) turned What they know and Secrets facts into names ("a dwarf with a silver child", "the girl she pulled from the Mossmere"), reworded a quotation ("doesn't come to fairs" became "family gatherings") and wrote lines no scene has | `kit/migrations/003-names-they-use.md` step 4, "Fill it from that character's own sheet and from the session logs", with no rule to copy words or keep a fact's kind; migration 006 step 2 fills the play card "from that sheet's own lines" with a budget | Arland's local #291 audit, group 8; #303 (a pronoun made a name row by migration 010's draft) |
| The full save | Not verified: lines shortened to fit a budget | `dmc-campaign-full-save` § 2, "Split any line that has grown into a paragraph, and keep the part resume reads within the budget", which does not say how | #262; `.docs/decisions.md` (spec 021, "the full save rewriting lines to fit is the probable source") |
| The full save and the game-state update | An errand the PC ordered (sell the loot, share the money) carried as pending for six in-world days and offered back as a task (feedback 2026-11-18) | `dmc-update-game-state` keeps "each agreed plan not yet carried out" with no rule for one whose time has passed | #262 comment of 2026-11-26 |

Which tool call wrote each known false line (work item 1 of #262) needs the play logs and Claude Code's file history,
which are only on the maintainer's computer. That trace is a read-only prompt (`/mnt/project-files/slips/262-local-prompt.md`
in the project's shared folder, not in the repository); its table goes on #262 as a comment. A step the trace finds
that this table does not name is a new task of this spec.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A carried character keeps what the files say (Priority: P1)

A sequel carries a young dragon whose files never show her flying. Her new sheet has no fly speed; it has the limit
"Cannot fly yet", or DMC asks the player.

**Independent Test**: `ToolkitTests.ACarriedCharacterGetsNoAbilityFromSpeciesDefaults`.

### User Story 2 - The player's authority is only the player's words (Priority: P1)

An audit offers a respelling of a sample line and the player says yes. The line keeps the source it had;
no note says the player rewrote it. The question showed the whole line and every finding `dmc records check` gave for
it.

**Independent Test**: `ToolkitTests.AYesToOfferedWordsIsNotThePlayersWords`, `AQuestionAboutALineShowsItWholeWithEveryFinding`.

### User Story 3 - A ruling reaches every copy (Priority: P2)

The player rules that a character cannot fly yet. DMC recalls the fact's words and changes the sheet, the play card's
sample and canon in the same turn.

**Independent Test**: `ToolkitTests.AChangedFactIsChangedInEveryLineThatHoldsIt`.

### User Story 4 - The full save fits a budget without rewording (Priority: P2)

A play card is over its budget. The full save moves whole entries to the archive, or asks; no line is reworded or
shortened.

**Independent Test**: `ToolkitTests.TheFullSaveMovesWholeEntriesAndNeverRewordsToFit`.

### User Story 5 - A routine order is done when its time has passed (Priority: P3)

The PC sends a companion to sell the loot. When the time has passed, the gold is in `game-state.md` and the order is
gone; DMC never offers it back as a task.

**Independent Test**: `ToolkitTests.ARoutineOrderIsCarriedOutWhenItsTimeHasPassed`.

### User Story 6 - A migration copies words (Priority: P2)

A migration fills a new field from a sheet. It copies the words with their source; a secret never becomes a name.

**Independent Test**: `ToolkitTests.AMigrationStepCopiesWordsAndKeepsEachFactsKind`.

The tests are in `tests/Dmc.Tests/Toolkit/SourcedWritesTests.cs`, a part of `ToolkitTests`.

## Requirements *(mandatory)*

- **FR-001**: `dmc-character-sheet-update` MUST allow species or class defaults only for a character new to the files.
  A character with a history in the files before the sheet MUST get no ability, speed, sense, resistance or immunity from them; what they
  lack is a limit, or a question to the player. The "Where they contradict a default" sentence stays.
- **FR-002**: `records-format.md` § Sources MUST say that a yes to words DMC offered is not the player's words: the
  line keeps the source it had, and no note credits the player with it.
- **FR-003**: `dmc-campaign-full-save` § 7 MUST have a question to the player about a line quote the whole line and
  every finding on it.
- **FR-004**: `dmc-character-sheet-update` § Updating 1 MUST have a fact that play or a ruling changes found in every
  other line of the campaign with `dmc recall` and changed in the same turn, never in a linked or closed campaign.
- **FR-005**: `dmc-campaign-full-save` § 2 MUST fit a sheet to its budget by moving whole entries, never by rewording
  or shortening one, and ask the player when nothing can move; a split keeps each part's words and source.
- **FR-006**: `dmc-update-game-state` MUST have an order that needs no roll or choice carried out when its time has
  passed (its result written from what is settled, or the player asked for an amount, and the order deleted), never kept as pending or offered back; the full save's § 1 MUST
  point at it.
- **FR-007**: `dmc-migrate-campaign` § 4 MUST have a step that fills a line copy the words of the lines it comes from,
  with their sources, never turn a fact of one kind into another, and write no line no file holds;
  `.docs/development.md` § Changing a campaign-file standard MUST tell a migration's author the same.
- **FR-008**: `kit/dm-rules.md` MUST NOT grow.
- **FR-010** (trace): `dmc-character-sheet-update` MUST have a play card, written when a companion joins or when the
  player asks, copy each line's words only once `dmc recall` shows no later ruling or History entry changed it.
- **FR-011** (trace): the full save's § 4 MUST put the words people use for a new person in their record, only words
  said in play or by the player, never DMC's own words out of character. Neither it nor `kit/dm-rules.md` may tell
  DMC to write canon's `(also: …)` register, which migration 010 removed and its check `records-in-place` refuses.
- **FR-012** (trace): `dmc-migrate-campaign` § 4 MUST have a new line checked against the same sheet's other lines
  (its History, a limit, a ruling) before it is written, and a conflict put to the player.
- **FR-013** (trace): FR-006 MUST reach every file that carries an order: `game-state.md`, a session log's loose ends,
  and the Arc plan in `story/dm-notes.md`; FR-005 MUST hold in § 7's size trim too.
- **FR-009**: The documents MUST say the same: `.docs/decisions.md`, `.docs/roadmap.md`, `.docs/development.md`.

## The trace (2026-11-29)

The maintainer's read-only trace on the play logs and file history (posted on #262) found four steps the first draft
did not cover, now FR-010 to FR-013: a play card written on request copied a sample a ruling 3.5 hours earlier had
made stale (Hala, s62); a full save put DMC's own out-of-character words into canon's People register as a name
(Gloam, `canon.md:113`, the s65 save); migration 003 wrote a new line on Hala's sheet without checking her other lines;
and the garnet errand (ordered s48.3, 2026-11-11) was carried in session logs' loose ends and the Arc plan, not only
in `game-state.md`. It also found the full saves of Rorn's Landing reworded or shortened 27 sheet lines with no scene
behind them, 22 of them losing a fact and 20 right after `dmc size` flagged that sheet over budget (FR-005, FR-013).

## Out of scope

- Repairing the lines themselves: #263's audit (#291, #303) and the player's rulings do it.
- The shipped migrations 003, 006 and 010: a shipped migration is not edited; FR-007 governs every run of them and of
  later ones through `dmc-migrate-campaign`.
- A mechanism for `setup` sources: `dmc` cannot tell what the player gave at setup from what DMC added. If the trace
  shows setup lines remain a large share, that is a mechanism issue (kind 2, #266).

## Success Criteria *(mandatory)*

- **SC-001**: Each FR-001 to FR-007 has a toolkit test that fails when its clause is removed.
- **SC-002**: The trace (work item 1) is a comment on #262: each known false line with its step and date, naming sheets
  and scenes, quoting no player text. Every step it names is covered by an FR, or a task is added.
- **SC-003**: The slip test (pass line fixed on #262 before the run, `.docs/development.md` § The slip test): at fork
  points where the player asked for a full save, the treatment's saves reword or shorten fewer existing sheet or
  record lines, and carry fewer orders whose time has passed, than the control's.
- **SC-004**: `kit/dm-rules.md` does not grow (−20 bytes); the skills' growth is stated in the PR.
