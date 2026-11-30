---

description: "Tasks for spec 036: the rest of a sheet as facts and free-text lists, with sources"
---

# Tasks: The rest of a sheet as facts and free-text lists, with sources

**Input**: `specs/036-sheet-facts/` (plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md)

**Tests**: included. Contract tests run in-process and on the binary; the migration has a golden fixture. Every
fixture uses invented names only (spec 032's cast: Pim, Hessa and Benno Kettering, Ilvane Vell, Grumbald,
Nettlebone, Quenby Tolliver).

**Documentation**: every type and member added or changed gets an XML doc comment, private ones included.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: the user story of spec.md (US1 to US7)

---

## Phase 1: Foundational (blocks every story)

- [X] T001 Extend `src/Dmc.Cli/PersonRecords/RecordModel.cs`: `Fact` (key, value, section, card, source, problems), `ListEntry` (list, text, section, card, source, problems), and `PersonRecord` gains `Sheet`, `Facts`, `Lists`
- [X] T002 Extend `src/Dmc.Cli/PersonRecords/RecordFiles.cs` to read `sheet`, `facts` and `lists` (a number value as its text; unknown keys and wrong types as problems)
- [X] T003 Write `src/Dmc.Cli/PersonRecords/RecordDates.cs`: rule F of data-model.md (an ordinal day needs a month, a range ends with one, a year when the calendar has one) and the calendar's year read from `game-state.md`
- [X] T004 Extend `src/Dmc.Cli/PersonRecords/RecordRules.cs` with rules 8 to 12 (data-model.md), dates on limits and `when` too, and `SceneBook` carrying whether the calendar has a year
- [X] T005 [P] Tests `tests/Dmc.Tests/PersonRecords/RecordFactsTests.cs`: each new rule refused with its line, the good record passing, a number value taken as text
- [X] T006 [P] Tests `tests/Dmc.Tests/PersonRecords/RecordDatesTests.cs`: day with month, day alone, ranges, a year required and given, "the 3rd floor" refused

## Phase 2: User Stories 1 to 4 (the check after each edit) (P1)

- [X] T007 [US3] In `src/Dmc.Cli/PersonRecords/RecordEdit.cs`, the keys note (research R6), and the quotation check over facts and lists
- [X] T008 [US1] [US2] [US3] [US4] Rows in `tests/Dmc.Tests/PersonRecords/RecordsEditedContract.cs`: a second value refused (exit 2), a day alone refused, a new key noted, a fact with no source refused, a new quotation on a fact checked

## Phase 3: User Story 7 and the print (P1)

- [X] T009 Write `src/Dmc.Cli/PersonRecords/RecordSheet.cs`: `Print(record, sources)` (data-model.md § Print, the ability and attacks tables included) and `Sheets(campaignFolder)`, the person sheets of a campaign as (file, lines): each Markdown sheet, then each record's print whose `sheet` file is not there
- [X] T010 [US7] `dmc records show` facts and lists, and `--card`, `--sheet`, `--all` (contracts/dmc-records.md) in `src/Dmc.Cli/PersonRecords/RecordText.cs` and `src/Dmc.Cli/Commands/RecordsCommand.cs`
- [X] T011 [P] Tests `tests/Dmc.Tests/PersonRecords/RecordSheetTests.cs`: the print of the contract's record, the card as a view, the tables, sections in the template's order with History last, the print read back by `SheetText` giving the same fields
- [X] T012 Rows in `tests/Dmc.Tests/PersonRecords/RecordsCommandContract.cs` for the new flags

## Phase 4: User Story 5 (the readers) (P1)

- [X] T013 [US5] `src/Dmc.Cli/Size/ReadSet.cs` lists sheets through `RecordSheet.Sheets`; the play-card budget on the card without sources
- [X] T014 [US5] `src/Dmc.Cli/Retrieval/SheetReminder.cs` lists sheets through `RecordSheet.Sheets`
- [X] T015 [US5] `src/Dmc.Cli/Sheets/SheetExport.cs` lists sheets through `RecordSheet.Sheets`
- [X] T016 [US5] `src/Dmc.Cli/PersonRecords/RecordCheck.cs`: samples and sheet titles through `RecordSheet.Sheets`; the `sheet-and-record` finding
- [X] T017 [P] [US5] Tests: a fixture person as a Markdown sheet and as a record give the same `dmc size` parts, hook sheet lines and export check

## Phase 5: User Story 6 (the migration) (P1)

- [X] T018 [US6] `dmc records draft <campaign> --sheets` in `src/Dmc.Cli/PersonRecords/RecordDraft.cs` (research R7), with a contract row
- [X] T019 [US6] `sheets-in-records` in `src/Dmc.Cli/Campaign/MigrationChecks.cs`, with tests in `tests/Dmc.Tests/Campaign/MigrationChecksTests.cs`
- [X] T020 [US6] `kit/migrations/011-sheet-facts.md` (spec FR-013)
- [X] T021 [US6] Golden fixture `tests/Dmc.Tests/Fixtures/migrations/011/` (`before/`, `after/`, `accounting.tsv`)

## Phase 6: The kit and the documents

- [X] T022 `kit/skills/dmc-character-sheet-update/records-format.md`: facts and lists, with a worked example of each and the date rule
- [X] T023 The skills: character-sheet update, resume (§ 2 item 5: `dmc records show --card` or `--sheet` for a person whose record prints their sheet), full save, new campaign; `kit/dm-rules.md` unchanged
- [X] T024 Documents: `.docs/campaign-files.md`, `.docs/architecture.md`, `.docs/dmc-reference.md`, `.docs/roadmap.md`, `.docs/decisions.md`

## Phase 7: Polish

- [X] T025 The token cost (constitution Core 3): the resume's `dmc size` and an average play turn's hook output for the fixture before and after, and the bytes each skill and `records-format.md` changed
- [X] T026 SC-002: the date rule's hits on a read-only copy of the long campaign's sheets, 50 checked by hand (390 hits; 4 of 50 false, 8%: a spell slot's "1st", two ranges with a word before "to", "the 5th of the second month")
- [X] T027 Publish, `dotnet test` (passed locally on the branch), CI (PR #304, merged 2026-11-29; T053 in PR #305)
- [X] T028 Run migration 011 live once in a scratch DMC folder (2026-11-28: a copy of Rorn's Landing in `D:\Claude\dm-036`, migrations 009 and 010 whole and one sitting of 011, headless, $10.85; findings in T043) (`.docs/development.md` § Changing a campaign-file standard, step 5)
- [X] T029 If the change alters how DMC plays (CLAUDE.md § Git and GitHub, "Slip test", says what counts), run the slip test against the pass line in the issue and put the result in the PR (2026-11-30: stopped at 10 points by the pass line's stopping rule, the control's share 0.100 below 0.15, so underpowered, no pass or fail; both arms 3 slip replies of 30, Hala's scenes 1 of 18 each; result on #291 and in PR #304's description. The player chose to keep part B on that result, 2026-11-30)
- [X] T030 `/speckit-converge` until a pass adds no tasks (2026-11-28: the first pass added T044 to T050; the second, after them, added none. T050 waits for the player's audit sittings)

## Phase 8: Found in the build, open

- [X] T031 `dmc recall` searches a record's print with sources as a sheet (`src/Dmc.Cli/Retrieval/RecallScope.cs`, `Recall.cs`), so a fact moved into a record is still found; a hit names the sheet's path and the print's line
- [X] T036 `dmc lookup <campaign> <heading>` searches each record's print with sources as a sheet (`src/Dmc.Cli/Retrieval/Lookup.cs`). (The canon reminder reads only `canon-archive.md`, not sheets: nothing to change there.)
- [X] T032 `dmc campaign sequel` and the closing sample read a closed campaign's records that hold sheets (`src/Dmc.Cli/Campaign/SequelDigest.cs`, `SampleDraw.cs`): each fact and entry a unit, worded as the print words it, so a copied digest line matches; a record of rows and limits alone is not a source, as before
- [X] T033 `dmc size` marks a companion's printed sheet with no card entry as having no play card, and reads one with a card to its end (`ReadSet.SheetPart`), with a test
- [X] T034 The date rule takes up to two words before a range's joint ("the 14th night to the 18th of Eleasis") and "of the <ordinal> month", the two kinds of false hit SC-002's sample found
- [X] T037 `dmc-generate-image-prompt` reads a sheet held in a record with `dmc records show --all`
- [X] T038 A sheet's title bracket (`# Rorn (Hysvearorn)`) was lost in the print, which titled it with the record's person (`Rorn`): a record keeps the sheet's whole title in `"title"` (the person's name with a bracket after it; it needs `sheet`), and the print uses it, so Party status blocks and `dmc sheet` still match it
- [X] T039 Every date has a year, always (the player's ruling, 2026-11-28), and a month is a Harptos month (`RecordDates.Months`): drop `CalendarHasYear`; an ordinal followed straight by another capitalised word is a name; tests, fixtures, migration 011 step 5, `records-format.md`, the docs
- [X] T040 A PC's "Player character" marker is no fact (the player's ruling on ASSUMED 11, 2026-11-28): the print writes it for a `pc-` sheet; migration 011 accounts the line as `dropped:sheet-kind-marker`; fixtures
- [X] T041 The `-history.md` archives move into `records/<name>-history.json` (the player's ruling on ASSUMED 7): the list shape, `dmc` prints it as the archive, recall searches it, the resume never reads it, the full save moves old History entries into it; migration 011 and its fixture
- [X] T042 `minor-npcs.md` moves into records (the same ruling): one table file, `records/minor-npcs.json` (the player chose it over a record a person, 2026-11-28), one entry a person with the six columns and a source, printed as `minor-npcs.md`; `show --history` and `show --minor`; migration 011 step 7, its drops and fixture
- [X] T043 The live run of 2026-11-28 (T028, a copy of Rorn's Landing, migrations 009 to 011, one sitting): a credited line moved within its file is no new credit (`RecordEdit.CopiesCredits`); a range with a month at both ends takes the year at its end; quotations are not date-checked; migration 011 never deletes a file (the player removes the finished files with one command at the end of each sitting, step 8), takes an `s0` with no log as `setup`, and keeps a template field of several facts as one fact
- [X] T035 `dmc size` measures a printed sheet with its source marks, which the resume reads, and compares the budget without them (`Part.MarkCharacters`, `Part.BudgetTokens`; #262)

## Phase 9: Convergence

- [X] T044 [F1, FR-014] `kit/dm-rules.md` grew 3 bytes with the `character-sheets/` table line (T042): word it so the file does not grow
- [X] T045 [F2, FR-004] The edit hook checks a new quotation of the player (`player: "…"`) in an archive's entries and the minor table's entries against the session's messages, as for a record (`RecordEdit`, which now returns before the check for them)
- [X] T046 [F3, SC-001] Contract rows through `dmc records edited` for FR-002 (a checked key's bad value), FR-003 (a list entry with no list or no text) and FR-007 (no `sheet`, a bad `sheet`, two records with one `sheet`, a `title` without `sheet`)
- [X] T047 [F4, SC-002] Measure the date rule's false refusals again on the long campaign's sheets (read only), on a sample of 50 of its hits, now that it needs a year, takes only Harptos months, reads an ordinal before a name as a name and skips quotations (2026-11-28, on the copy in `D:\Claude\dm-036`: 658 hits, 373 with no month and 285 with no year; 1 of 50 false, "former 58th informant": 2%, under SC-002's 10%)
- [X] T048 [F5] `dmc lookup` searches the prints of a campaign's archives and minor table where their Markdown files are gone (`Lookup.cs`, `RecordArchives.Printed`)
- [X] T049 [F6] The requirements' text to the player's rulings: FR-005's quotations and ranges, FR-007's archive (now `records/<name>-history.json`) and `title`, FR-008's PC marker, FR-013's archives and minor table and the player removing finished files; `.docs/decisions.md`'s "Not ruled by the player" line
- [X] T051 The code review of PR 304: items 1 to 3 and 5 to 10 as the player approved them; item 4 as the player ruled (only an ordinal next to a Harptos month name is a date, ASSUMED), with tests for "5th level", "3rd-level spells", "1st 4, 2nd 2" and "former 58th informant" passing and a month date with no year refused; SC-002 again on the copy: 283 hits, 0 of 50 false
- [X] T052 A warning, not a refusal, for `the` and an ordinal with no month next to it ("on the 14th"): a note after the edit asking for the month and year (`RecordDates.Warning`, `RecordRules.DayNotes`), with tests (the player, before the audit)
- [X] T053 Sitting 1 (Hala) on the copy showed the review's join doubling the sheet's own punctuation ("child;; Tam"): an entry that ends in its own `;`, `,` or `.` is followed by a space, any other by `; `, and a `;` goes after the source mark
- [X] T054 Sitting 2 (Kibil) on the copy printed "his flank. (setup); Mended": an entry's full stop goes after its source mark too, as `;` and `,` do ("flank (setup). Mended"); an ellipsis stays before it (`RecordSheet.EndsInSeparator`), with a test
- [X] T050 [F7, SC-004, SC-005] After the player's audit sittings migrate the copy whole: `dmc campaign verify` passes on it (SC-005), and the resume's tokens and an average turn's hook output are measured against before (SC-004) (2026-11-30, on #291: verify passes at standard 11, 15 standing lines dropped; the resume 77.5k to 78.8k; the hook +782 tokens a turn over 4,126 turns, nearly all of it part A's rows, and −144 with the rows left out)

## Dependencies

Phase 1 blocks all. Phase 3's T009 blocks Phase 4 and T021. T020 needs T018 and T019. T025 needs Phase 4.
