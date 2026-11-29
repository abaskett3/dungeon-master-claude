# Tasks: The steps that write lines with no source

- [x] T001 FR-001: species defaults only for a character new to the files (`dmc-character-sheet-update` § New character)
- [x] T002 FR-002: a yes is not the player's words (`records-format.md` § Sources)
- [x] T003 FR-003: a question about a line shows it whole, with every finding (`dmc-campaign-full-save` § 7)
- [x] T004 FR-004: a changed fact is recalled and changed everywhere (`dmc-character-sheet-update` § Updating 1)
- [x] T005 FR-005: the full save moves whole entries to fit, never rewords (`dmc-campaign-full-save` § 2)
- [x] T006 FR-006: a routine order is carried out when its time has passed (`dmc-update-game-state`, full save § 1)
- [x] T007 FR-007: a migration step copies words and keeps each fact's kind (`dmc-migrate-campaign` § 4, `.docs/development.md`)
- [x] T008 SC-001: `tests/Dmc.Tests/Toolkit/SourcedWritesTests.cs`
- [x] T009 FR-009: `.docs/decisions.md`, `.docs/roadmap.md`, `.docs/development.md`
- [x] T010 SC-002: the trace on the maintainer's computer (the local prompt); its table on #262
- [x] T013 FR-010 to FR-013, the four steps the trace found: the play card on request, names only from play or the player (and no `(also: …)` in the full save or `kit/dm-rules.md`), a migration's new line checked against its sheet, an order in every file that carries it; the size trim moves whole entries; their tests
- [ ] T011 SC-003: fix the slip test's pass line on #262, run it against a control at the same time, state the result in the PR
- [ ] T012 Converge after T010 and T011
