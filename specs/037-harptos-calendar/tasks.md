# Tasks: The Harptos calendar, with a year on every date

**Input**: [spec.md](spec.md), [plan.md](plan.md). Spec 036 has merged; built on spec 050's branch (PR #327), which merges first (D3).

## Phase 1: Setup

- [X] T001 Rebase on `main` after spec 036 merged (2026-12-01)
- [X] T001a Rebase on spec 050's branch (PR #327); again on `main` when it merges
- [X] T002 File the issue for this spec (the player approved its text): #302, named in spec.md

## Phase 2: The calendar

- [X] T003 `src/Dmc.Cli/Calendar/Harptos.cs`: months, festival days, Shieldmeet, day of the year to and from a date, a date's text; `RecordDates.Months` reads from it
- [X] T004 [P] Tests `tests/Dmc.Tests/Calendar/HarptosTests.cs`: Midsummer is day 213; the 30th of Hammer then Midwinter; Shieldmeet in 1492, not 1493; a date past the year's end rolls into the next
- [X] T005 `src/Dmc.Cli/Calendar/OldCalendar.cs` and `Anchors.cs`: the 13 x 28 calendar, "the first/second month", "the Nth day of the new year", spans from `calendar.json`
- [X] T006 [P] Tests: Day 1 (the 10th of Nightal) is the 12th of Nightal 1492; Day 49 is the 30th of Hammer 1493 and Day 50 Midwinter; the 28th of Kythorn is the 27th of Flamerule; the 18th of Eleasis is the 12th of Eleint; the 19th of Ches is the 25th of Tarsakh; a weekday is kept

- [X] T006a Festival days as dates and the shared type: `RecordDates` reads festival names and refuses a day above 30 or an ordinal on a festival; spec 050's `InWorldDate` orders by day of the year (tests: an order due the 1st of Marpenoth is past due on the 2nd, not on Highharvestide)
- [X] T006b The weekday from `calendar.json`'s reference and `Harptos.Full` (tests: Wednesday the 12th of Eleint 1493 plus 111 days is Tuesday the 1st of Hammer 1494; the 30th of Eleint 1493 is a Sunday, Highharvestide a Monday; no reference prints no weekday; a date with no year is left as written)
- [X] T006c Full dates on the way out: `GameStateText.Lines`, `dmc records show`, `dmc recall`, `dmc lookup` (tests: each prints the full date; no file changes)

## Phase 3: The draft and the run (User Stories 1 and 2)

- [X] T007 `dmc calendar draft <campaign>`: the change list in groups, `?` for a date it cannot place; writes only `backups/<campaign>.calendar-draft.md`
- [X] T008 `dmc calendar apply <campaign> --yes`: refuses a draft with `?` or without `approved:`; verify, backup, changes, new closing backup pair and `.closed` for a closed campaign; the accounting
- [X] T009 [P] Tests: the draft of a fixture campaign matches its golden list; the run on a closed fixture leaves it closed, keeps the old closing backup, and `verify` passes against the new one; a moved line refuses the run with nothing written
- [X] T010 The draft of both real campaigns, on scratch copies (their closing backups), matches `D:\Claude\037-calendar\changes.md` (the prototype): 1,252 of 1,272 date lines the same; 14 festival dates with a weekday now `Wednesday, Midsummer, 1493 DR` (the kit's form); 4 ranges across a month's end (`the 27th to the 5th of the second month`) the prototype placed in one month, now the 27th of Hammer to the 2nd of Alturiak; 2 `the 29th of Nightal` (old Nightal had 28 days) left `?` for the player

## Phase 4: The kit (User Story 3)

- [X] T011 `kit/templates/calendar.md` (installed as `templates/calendar.md`; `kit/` has no other place for it); `kit/dm-rules.md` § Time and distance (no weekday written, take it from `dmc`); the game-state template's date line; `dmc-new-campaign`'s first date with a year and the weekday reference in `calendar.json` (a sequel copies its predecessor's)
- [X] T012 `kit/migrations/013-harptos-calendar.md` (standard 13), with the canon lines the player ruled, the weekday reference and the quarter-day rule, and its golden fixture
- [X] T013 `calendar.json` for both campaigns from the player's rulings, given to the run with `draft --calendar` (written to the project files, not the repository: campaign facts)

## Phase 5: Polish

- [X] T014 Docs: `.docs/campaign-files.md`, `dmc-reference.md`, `decisions.md`, `roadmap.md`
- [ ] T015 Publish, `dotnet test`, CI
- [ ] T016 Run migration 013 on scratch copies of both campaigns; then, on the player's word, on the real ones
- [ ] T017 The slip test: state in #302 whether it can run (no campaign is in play; the Highharvestide sequel is the first) and what runs instead; any counted run only on the player's OK, one a night on the player's PC
- [ ] T018 `/speckit-converge` until a pass adds no tasks; the code review on the PR
- [X] T019 Merge spec 050's branch after it kept `game-state.md` (its FR-019): resolve the kit and docs with its line
  shapes, read its clock time and sunrise table through `InWorldDate` (a festival day takes the month before), rebuild
  migration 013's fixture on 012's new output, and list `quest-history.json` in the migration's `touches`
