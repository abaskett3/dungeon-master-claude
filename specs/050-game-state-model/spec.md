# Feature Specification: The game state as facts with one home, open orders that close, and the PC's place

**Feature Branch**: `claude/project-thread-yu5vno` (spec 050)

**Created**: 2026-11-30

**Status**: Draft. The design choices under Clarifications were ruled by the player on 2026-11-30.

**Input**: Issue #326, the first sub-issue of #264 (Slips 3.4, part C of #263's model, part of #242, plan #238), its first group of files:
`game-state.md`. Its requirements are in #264's comments: one fact, one place, and temporary worn items (from #286's
slip test, 2026-11-26); the PC's place after a time jump (moved from #263, 2026-11-26); and stale orders at the full
save (moved from #262 when spec 041's slip test failed, 2026-11-30). The gate (#263 released and measured) is met:
part A shipped in 0.5.0, part B (#291, migration 011) in 0.5.0, and #323's hook fix in 0.5.1.

## Background

Parts A and B moved the people into JSON records that `dmc` checks after each edit and prints back as the sheet
(spec 032, spec 036). `game-state.md` is still free Markdown with no source on a line. It is the file DMC changes most:
2,733 changes in the 114 play logs measured on 2026-11-18, about one for each player message (#264's table). Its
template (`kit/templates/campaign/game-state.md`) is almost all labelled lines.

Slips that the record ties to this file:

- **A second line left stale.** Every slip in both arms of #286's slip test was of one class: a `game-state.md` line
  left stale while another line about the same thing was updated (an item's place in one case; a scene summary against
  Location in the other). Treatment 8, control 7 (#264, comment of 2026-11-26).
- **Orders that never close.** Spec 041's slip test (#262) found category (c), an order or errand left pending after
  play had settled it, flat in both arms: 67 lines in the control and 65 in the treatment over 60 runs each, about 1 a
  run. Neither kit closes stale orders at a full save. The trace on #262 (2026-11-29) found the garnet errand carried in
  `game-state.md`, three session logs' loose ends, `dm-notes.md` (an Arc plan beat), `summary.md` and a play card, for
  six in-world days, until DMC offered it back to the player.
- **A temporary worn item kept for about 55 sessions** on a character's Wearing line after play had moved on. The player
  ruled it off (#264, 2026-11-26).
- **The PC's place "not set" after a time jump** across a night. DMC filled it from a sheet's habitual-location line,
  away from everyone in the last scene (feedback of 2026-11-23; #263, 2026-11-26).

Readers of `game-state.md` in `dmc` today (unverified as complete; found by `grep -rn "game-state.md" src/Dmc.Cli`):
`Size/ReadSet.cs:130` (the resume's read set and budget), `Size/ArcFlags.cs:189`, `Retrieval/SceneRead.cs:50`
(`dmc recall --scene`), `Retrieval/RowsReminder.cs:59` and `Retrieval/SheetReminder.cs:101` (the prompt hook's
Present line), `Sheets/SheetExport.cs:53` and `Sheets/SheetCheck.cs:311` (`dmc sheet`'s Now panel), and the label check
(`Commands/LabelsCommand.cs:32`).

## Clarifications

### Rulings before this spec (#263, 2026-11-18 and 2026-11-26)

- Q: Do all the adventure files move to the model? → A: Yes, in this order: part A, part B, `game-state.md` (#264), the
  session logs last (#263, D8 item 2).
- Q: The format? → A: JSON (#263 item 11).
- Q: How DMC writes it? → A: Edit on the JSON, with `dmc` checking right after each edit in a `PostToolUse` hook that
  refuses in one line (#263 point 4: arm B won, 0 wrong rows against 4).
- Q: Dates? → A: A fact with a date holds a full in-world date, with its year (#263; spec 036 FR-005). The calendar
  becomes Harptos in its own spec (#302).

### Session 2026-11-30 (proposed to the player and accepted as a whole)

- Q: Scope of this spec? → **Ruled by the player, 2026-11-30**: `game-state.md` only, as #264's first group, with its own sub-issue and the
  next free migration number at merge (012 if #302 has not taken it). Canon, `dm-notes.md`, the session logs and the
  summary are later groups. The expiry of a temporary worn item goes on the Looks entries of the person records,
  because part B holds what people wear there (`kit/templates/pc-sheet.md:14`, "Looks (worn now)").
- Q: Format and write path? → **Ruled by the player, 2026-11-30**: `game-state.md` becomes `state.json` (named `game-state.json` by the ruling on the plan, below), which `dmc` prints back as
  `game-state.md`'s shape for every reader, as part B prints a record as its sheet. Fallback, if SC-004's turn cost is
  over its bound: keep Markdown, with a strict line format that the same hook checks.
- Q: Which facts have one home? → **Ruled by the player, 2026-11-30**: each person's place is held once (`places`), and the Present line and
  the PC's place print from it; an item's place is held only on its owner's record (part B's Inventory and Wardrobe);
  "What is happening" holds events only. `dmc` does not check prose for contradictions (#237's prose check: 57% false
  findings).
- Q: Orders and errands? → **Ruled by the player, 2026-11-30**: one entry each, with who gave it, a source, an optional due (a full date or a
  condition) and a state (`open`, `done`, `dropped`). At the full save `dmc` lists each open order; DMC closes it or
  keeps it with a reason and a source. A session log's loose ends and `dm-notes.md` name an order by its id, never
  restate it.
- Q: Temporary worn items? → **Ruled by the player, 2026-11-30**: a Looks entry may carry `until`: a full date, a scene, or a condition.
  `dmc` lists one whose date has passed; at each full save it lists every entry marked temporary with no date.
- Q: The PC's place after a time jump? → **Ruled by the player, 2026-11-30**: `dmc` refuses an edit that changes the in-world day and leaves
  the PC's place unset. Not "rewritten on every change of time": the time moves on most turns.
- Q: Slip test? → **Ruled by the player, 2026-11-30**: spec 041's 20 full-save fork points (t02 to t21), 3 runs a point an arm, scored blind
  for stale orders and pairs of game-state lines that contradict each other, plus a turn-cost check. The runner gains
  a step that converts each restored copy for the treatment arm, because fork mode restores the Markdown file. The pass
  line goes on the sub-issue before any run.

### Session 2026-11-30, the plan (proposed in plan.md and accepted as a whole)

- Q: The file's name? → **Ruled by the player, 2026-11-30**: `game-state.json` (plan R2), not `state.json`.
- Q: What the resume reads? → **Ruled by the player, 2026-11-30**: `game-state.json` itself, Read whole, so the first
  Edit needs no second read; the print is for `dmc`'s readers and the player (plan R1).
- Q: A changed value's source? → **Ruled by the player, 2026-11-30**: a fact whose value an edit changes carries the
  scene in play, the player's words or `inference` (plan R3).
- Q: The slip test's treatment state? → **Ruled by the player, 2026-11-30**: an overlay of each fork point's migrated
  state, laid over the restored copy; an agent rules the conflicts and the player spot-checks them (plan R7).

### Session 2026-12-01, the quest log (the player's points, then the design they accepted)

After two quick checks failed (research R13, R14) and a design brainstorm with the player in #326's thread. The player's
own points, from the thread:

- Q: Does every errand have a time or a place? → **The player, 2026-12-01**: no. Time is not a property of an errand,
  only of some (a goal to train someone by the end of a stay had none). Errands need no place.
- Q: A vague time ("at first light")? → **The player, 2026-12-01**: DMC decides the time, roughly, by the season's
  daylight, and writes it with the words: "meet at first light by the gate; 5:15 AM".
- Q: An errand whose time passes unplayed? → **The player, 2026-12-01**: it has expired and is final; NPCs react to it
  (a runner sent the next day; a shopkeeper: "you took your time"). Showing up late is a new thing, never an edit of the
  first. Missed and completed errands are remembered as they were, for NPCs to act on later.
- Q: What is it? → **The player, 2026-12-01**: a quest log, as in any RPG: some entries expire, some do not, and
  expired and complete ones move to a history page.
- Q: Scope? → **The player, 2026-12-01**: one problem at a time. The backlog's effect on the slip test's score is
  left for the pass line.
- Q: Go? → **The player, 2026-12-01**: approved the plan (a paper check, the test-setup fixes, this design, a quick
  check a stage, then the full trial). The paper check (research R15) found the design worth building.
- Q: Who turns "first light" or "lunch" into a time? → **The player, 2026-12-01**: DMC, the model, interprets and
  writes a hard value; no word list could cover every phrase. `dmc` only compares clock times, refuses a time without
  one, and prints the month's sunrise and sunset as a reference (FR-013).
- Q: The design below? → **Accepted by the player, 2026-12-01**, with FR-013 as above and no tiers.

The design from those points, **accepted by the player on 2026-12-01** (FR-012 to FR-018, research R15, data-model.md § Quest):

- Standing orders, errands, plans and the Quests lists become one quest log (`quests`). A quest may have a deadline,
  a check-by time for a quest tied to an event, or neither (a goal).
- `dmc`, not DMC, tells that a deadline has passed: a quest past its deadline prints as missed, with no edit needed.
- Closed quests are frozen, move to a history file at the full save (`dmc` moves them), and name the NPCs involved;
  `dmc` prints a person's recent history when they come into the scene.
- The full save lists the open goals, which no clock closes.

### Session 2026-12-02, the file stays Markdown (SC-004's fallback; proposed, for the player's review)

- Q: Stage A's quick check (#326, 2026-12-01)? → No go: (c)+(d) passed at 0.67 times the control, but (a), (b) and (e)
  rose, and a turn cost 18% more (input 8.1M against 6.0M tokens a run), over SC-004's +8% bound.
- Q: What next? → **The player, 2026-12-02**: the middle way. SC-004 already names it: over the bound, FR-001 falls
  back to Markdown with a checked line format.

The design proposed from that ruling (FR-019):

- `game-state.md` stays. Its lines take the shape `dmc state show` prints today: a fact `- **Key**: value (source)`, a
  list entry `- text (source)`, a quest `- q2: by → to: text; with …; due … (source)`, the source last in brackets.
- One new section, `## Places`, one line a person (`- Wren: here, by the hearth (s5.2)`), is the one home of where
  people are. The Present line and the place lines in the party blocks are no longer written; `dmc state show`
  prints Present from Places, as now.
- `dmc` reads the file into the same model as the JSON, so the rules, the check after each edit, the scene-move note,
  the quest clock, `dmc state check` and `dmc state archive` stay as built. A line `dmc` cannot read is refused, with
  the shape it wants.
- The resume reads `game-state.md` itself, so the first edit needs no second read, and runs `dmc state show --missed`
  for the quests whose time has passed (a line each).
- `quest-history.json` stays JSON: the resume never reads it.
- Migration 012 reshapes `game-state.md` in place: sources on every line, the Places section, the quest log.
- Folded in: the full save's check takes off an earlier "The player was about to" line and never asks for it to be
  written again (the (b) rise); the test setup closes done quests with the scene that closed them, or leaves them open
  for the save (the (e) rise).
- Cost: the file stays the size of the old one plus its source marks; the quick check measures it against the +8% bound.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A fact has one home, so an update cannot leave a contradiction (Priority: P1)

DMC moves Kibil from the dock to the inn. It changes Kibil's place once. The Present line of the scene at the dock no
longer names Kibil, and the scene at the inn does, because both are printed from the one place.

**Why this priority**: it is the class of every slip in #286's slip test.

**Independent Test**: a fixture state with a person's place changed by one edit; the print's Location, Present and
party lines agree.

**Acceptance Scenarios**:

1. **Given** a state where Kibil's place is the dock, **When** DMC changes it to the inn, **Then** the print names him
   present only at the inn.
2. **Given** a state, **When** DMC adds a second place for a person, **Then** the edit is refused in one line naming
   the person and the first place.

---

### User Story 2 - An open order is closed or kept on purpose at the full save (Priority: P1)

The PC orders a companion to sell the loot. Play settles it two scenes later. At the full save `dmc` lists the order
as open; DMC marks it `done` with the scene that settled it. Nothing copies it forward as a loose end.

**Why this priority**: category (c) of spec 041's test, about one stale order a full save in both arms.

**Independent Test**: `dmc state check` on a fixture with an open order lists it; with the order `done`, it lists
nothing.

**Acceptance Scenarios**:

1. **Given** an open order, **When** the full save runs `dmc state check`, **Then** the order is listed with its source.
2. **Given** an order marked `done` with no source for the closing, **Then** the edit is refused.
3. **Given** a session log whose loose ends restate an open order's text, **Then** the check lists it (the log should
   name the order's id).

---

### User Story 3 - The PC's place is set after a time jump (Priority: P1)

DMC moves the in-world date from one day to the next after a night's rest and leaves the PC's place empty. The edit is
refused: the PC's place is required when the day changes.

**Independent Test**: an edit hook input that changes the date and empties the PC's place; `dmc` exits 2 with one
line.

---

### User Story 4 - A temporary worn item comes up for review (Priority: P2)

A companion wears a borrowed cloak `until` the end of the festival. When the in-world date passes the festival's end,
`dmc` lists the cloak at the next full save for DMC to keep or move to the wardrobe.

**Independent Test**: a fixture record with a Looks entry whose `until` date has passed; the full save's check lists
it.

---

### User Story 5 - The resume, the hook and `dmc sheet` read the same state as before (Priority: P1)

After the migration, the resume prints the state with `dmc state show` and reads the same facts it read from
`game-state.md`. The prompt hook's Present line, `dmc recall --scene` and `dmc sheet`'s Now panel read the print.

**Independent Test**: a fixture `game-state.md` and its migrated `game-state.json` give the same output from each reader.

---

### User Story 6 - The migration converts the file and accounts for every line (Priority: P1)

The migration converts each labelled line with `dmc`, puts the free text (orders, What is happening) to the model one
fact an entry, asks the player to rule each order with no source, and `dmc campaign verify` accounts for each line.

**Independent Test**: the migration's golden fixture passes `MigrationGoldenTests`.

### User Story 7 - A passed deadline shows as missed without anyone noticing it (Priority: P1, 2026-12-01)

Marta the tailor says the cloaks will be ready on the 14th at 2 PM. The story skips to the morning of the 15th without Pim going. Nobody
edits the quest, yet the print shows it under Missed, and the edit that moved the time noted it: "done before its time,
or missed? Does anyone react?" On the 15th Pim picks the cloaks up: a new quest, done; the missed one is not edited.

**Why this priority**: 155 of the 226 stale-order items in the four scored sets had a time that had passed (R15).

**Independent Test**: a fixture with an open quest due the 14th at 2 PM and a scene time of the 15th, morning prints it under
Missed; an edit that changes the missed quest's text is refused.

---

### User Story 8 - An NPC remembers what happened with them (Priority: P2, 2026-12-01)

Weeks later Marta comes into the scene. The edit that puts her `here` notes her latest history entries, among them the
missed pickup, so Marta can say "you took your time last time" without DMC opening the history.

**Independent Test**: a fixture history with three entries naming Marta; an edit that sets Marta's place to `here` passes
with a note listing them.

### Edge Cases

- **A campaign before the new standard** keeps `game-state.md` and every reader reads it as today.
- **Mid-fight**: the combat tracker changes once a reply in one edit today (`kit/templates/campaign/game-state.md`, the
  tracker comment). Its shape in JSON, and the cost of that edit, are measured in the plan (SC-004).
- **A person away from the party** (a companion sent on an errand) has a place that is not the scene's; the Present
  line leaves them out.
- **A time jump with no PC** (a scene that cuts to the villains) is out of this rule only if the player rules so;
  the rule still holds, since the PC is somewhere (part of the ruling of 2026-11-30).
- **The in-world date with no year** before #302: the date check of spec 036 FR-005 applies as it does to records.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001 (state file; FR-019 replaced the format, chosen by the player 2026-12-02)**: A campaign at the new standard holds `game-state.json` in place of `game-state.md`: the fields
  of the template's opening, scene, party status, combat tracker, plan and standing orders, quests, clocks, reserved
  items and pending, as facts (`{ key, value, source }`) and lists (`{ list, text, source }`) in the records' shapes.
- **FR-002 (places)**: `places` holds one entry a person: `{ person, place, source }`. `dmc` refuses a second entry for
  a person, and a person that is not in the records or `minor-npcs.json`.
- **FR-003 (the PC's place)**: `dmc` refuses an edit that changes the in-world day of the scene and leaves a PC with no
  place.
- **FR-004 (orders; becomes FR-012 when the player accepts the quest log)**: `orders` holds one entry an order or errand: `{ id, by, to, text, source, due?, state, closed? }`.
  `state` is `open`, `done` or `dropped`; a `done` or `dropped` order needs `closed`, a source. A `due` date is a full
  date.
- **FR-005 (full-save check)**: `dmc state check <campaign>` lists, one line each: every open order with its source;
  every order past its due date; every temporary Looks entry past its `until` date, and every one with no date; a
  session log's loose end or a `dm-notes.md` line that restates an open order's text word for word.
- **FR-006 (temporary worn items)**: a Looks entry in a person record may carry `until`: a full date, a scene id or a
  condition's text. Only a date is compared with the in-world date.
- **FR-007 (the check after each edit)**: the existing `PostToolUse` hook (`dmc records edited`, `kit/settings.json`)
  checks `game-state.json` too, and refuses a bad edit in one line, exit 2, as for records.
- **FR-008 (the print)**: `dmc state show <campaign>` prints the state in the template's shape, with the Present line
  and each party member's place from `places`. Every reader listed under Background reads the print where
  `game-state.md` is gone.
- **FR-009 (migration)**: a new migration converts `game-state.md` to `game-state.json`: `dmc` drafts the labelled lines; the
  model splits the free text one fact an entry; the player rules each order and place with no source; `dmc campaign
  verify` accounts for each line. Not while the campaign is in play.
- **FR-010 (kit)**: `dmc-update-game-state`, `dmc-campaign-full-save` and `dmc-resume-campaign` read and write the
  state for a campaign at the new standard. `kit/dm-rules.md` does not grow (it is at its cap, #262).
- **FR-011 (documents)**: `.docs/campaign-files.md`, `.docs/architecture.md`, `.docs/dmc-reference.md`,
  `.docs/roadmap.md` and `.docs/decisions.md` change in the same PR.

- **FR-012 (the quest log)**: `quests` replaces `orders` and the `Plan and standing orders` and `Quests` sections:
  one entry a commitment someone in the story made (an order, an errand, a promise, a plan, a quest),
  `{ id, source, by, to, text, with[], due?, ask?, state, closed? }`. `text` keeps the words said ("at first
  light"). `due` is a deadline: a full date and a time of day. `ask` is a check-by time for a quest that waits on an
  event ("when the snow comes"): a full date and a time of day. A goal has neither. `with` names the other people
  involved. `state` is `open`, `done`, `dropped` or `missed`; a closed quest needs `closed`, a source. A rota, a
  signal or a house rule is not a quest: it stays a list entry (`Standing rules`).
- **FR-013 (a time of day)**: DMC interprets the words ("after lunch", "at first light") and writes a clock time with
  them: "after lunch (about 1 PM)". `dmc` reads only the clock time and never interprets words. A `due` or `ask`
  without a full date and a clock time is refused, and so is a scene `In-world date and time` without a clock time
  ("dusk (about 9:15 PM)"). `dmc state show` prints the month's sunrise and sunset beside the scene's date, from a
  table of one row a Harptos month, so DMC reads dawn and dusk the same way each time (research R15).
- **FR-014 (missed, by the clock)**: an open quest whose `due` is before the scene's in-world date and time prints
  under Missed, not Active, with no edit. An edit that moves the in-world time past a `due` or an `ask` passes with a
  note (the hook's `additionalContext`) naming each such quest: for a `due`, "done before its time, or missed? Does
  anyone react?"; for an `ask`, "has it happened?".
- **FR-015 (closed is frozen)**: `dmc` refuses an edit that changes a closed quest's `by`, `to`, `text`, `with`,
  `due`, `ask` or `state`. A late follow-up is a new quest.
- **FR-016 (history)**: at the full save, `dmc state archive <campaign>` moves every closed quest, and every open one
  past its `due` as `missed`, from `game-state.json` to `quest-history.json`, in order, unchanged. The resume does
  not read the history. `dmc` refuses an edit of `quest-history.json` that changes or removes an entry.
- **FR-017 (who remembers)**: an edit that brings a person into the scene (their place becomes `here`) passes with a
  note listing up to three of their latest history entries and any closed quest still in `game-state.json` that names
  them (`by`, `to` or `with`).
- **FR-018 (the full save's quest check)**: `dmc state check` lists every open quest with neither `due` nor `ask`
  ("did this session finish or drop it?"), every open quest past its `ask`, and every quest past its `due` that
  `dmc state archive` will move as missed, so DMC can mark one `done` first.
- **FR-019 (Markdown with a checked line format; chosen by the player 2026-12-02, SC-004's fallback)**: the state stays in
  `game-state.md`, each line in the shape `dmc state show` prints (a fact, a list entry or a quest, its source last in
  brackets), with a `## Places` section as the one home of where each person is; no Present line and no place line in
  a party block is written. `dmc` reads the file into the model FR-001 to FR-018 describe and applies their rules
  unchanged; a line it cannot read is refused after the edit, naming the shape. The resume reads the file and
  `dmc state show --missed`. `quest-history.json` is unchanged.

### Key Entities

- **State**: one campaign's present moment, as facts and lists with sources.
- **Place**: where one person is, held once.
- **Order**: an order or errand, with who gave it, its state and the source of its opening and its closing (becomes a
  quest under FR-012).
- **Quest**: a commitment someone in the story made, with an optional deadline or check-by time, its state and who
  else it involves.
- **Quest history**: closed quests, frozen, in `quest-history.json`, which the resume does not read.
- **Temporary worn item**: a Looks entry of a person record with an `until`.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Each rule of FR-002 to FR-007 refuses its case in one line through the hook and lets the good case
  through, in the contract tests.
- **SC-002**: Each reader gives the same output from a migrated fixture as from its `game-state.md` (User Story 5).
- **SC-003 (the outcome)**: With the slip test, stale orders and contradicting game-state lines per full save decrease
  by 1/3 or more with a one-sided permutation p below 0.05, and no category of spec 041's score rises. The pass line,
  fork points and runs are fixed on the sub-issue before any run.
- **SC-004 (cost, constitution Core 3)**: the resume's tokens and an ordinary play turn's tokens (the Edit of the state
  included) after the migration, against before, on the long campaign. The bound for a turn is +8% (#270's measured
  5% to 8%); over it, FR-001 falls back to Markdown with a checked line format.
- **SC-005**: The migration on a copy of the long campaign passes `dmc campaign verify`, every line accounted for.

## Assumptions

- Migration 011 has run on the campaign; its people are in records.
- The state is one file. The plan measures whether one file or a few smaller ones (scene, party, orders) is cheaper
  to Read before an Edit.
- `dmc` cannot know if an entry is true. It knows its source and its date.

## Out of Scope

- Canon, `dm-notes.md`, the session logs and the summary (#264's later groups).
- A check of what free text says.
- The Harptos calendar (#302).
- A growth of `kit/dm-rules.md`.
