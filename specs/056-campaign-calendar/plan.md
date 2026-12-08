# Plan 056: a campaign's calendar, chosen when it starts (#337)

## Goal and done line

Goal (#337; the player, 2026-12-07 and -08): a campaign keeps the calendar it started with: Harptos proper by
default, Greyhawk, or any the player makes up (such as Harptos with seven-day weeks); a sequel keeps its
predecessor's. `dmc` holds no calendar in code.

Done when:
1. Output tests, written first against today's code, pin `dmc calendar today` and `day`, `records show`, `recall`,
   `lookup` and the record-date messages for today's campaigns; they pass unchanged after migration 015.
2. `HarptosTests.cs` keeps every assertion against a seven-day Harptos fixture; only its calls change.
3. New tests for `harptos`, `greyhawk` and a custom definition: year length, leap day, parse and print, refusals,
   Greyhawk's weekday (none on a festival day); a Harptos-proper date prints bare (`Midsummer, 1493 DR`).
4. `grep -rnE "Hammer|Eleint|Midsummer|Highharvestide|Fireseek|DR\\b" src/` hits only comments and tests.
5. A bad `calendar` (unknown name, broken definition, a `weekday` with no week) gets a one-line refusal.

## The changes

**A definition** (JSON): `name`, `era` (required: a year is 3-4 digits with the era, or 4 digits, as
`Harptos.cs:254` reads it today), `months` in order as `{ "name", "days", "festival" }` (a one-day festival is written
by its name, never a number), optional `leap` `{ "name", "after", "every" }`, optional `week` `{ "days": [...] }`
(weeks run through every day, or with `"monthly": true` start again on each month's 1st, festivals having no
weekday; no `week`, no weekday). Two ship in `kit/templates/calendars/`: `templates/` is already generated
(`Kit/GeneratedFiles.cs:32`), `kit/calendars/` would need a table entry (`:28-35`), and the model can copy one
for a campaign's own, inline in `calendar.json`. `dmc` reads them from its embedded `kit/` (`Dmc.Cli.csproj:70`).

- `harptos.json`: the months and named days of `Harptos.cs:57-62`, Shieldmeet every 4 after Midsummer, no week.
- `greyhawk.json`: Needfest first, twelve 28-day months, four 6-day festivals (360 days), era CY, week Starday to
  Freeday, monthly. Source: *Dungeon Master's Guide* (2024), p. 146 and chapter 5 ("576 CY"); its wheel
  spells "Godmonth", kept.

**Code** (`src/Dmc.Cli/Calendar/`):

- `Harptos.cs` becomes `CalendarSystem.cs`, an instance built from a definition, keeping every member: `IsLeap`,
  `DaysIn`, `FromMonth`, `FromFestival`, `FestivalName`, `Parts`, `Text`, `FullText`, `Ordinal`, `Absolute`,
  `FromAbsolute` (its `365.25`, `:200`, from the definition's mean year), `DaysBetween`, `Weekday` (`% 7`, `:218-219`,
  from the week's length), `WeekdayIndex`, `Find`, `First`, `MonthIndex`, `Full`, `YearForm`. Slots from `months`
  (`:84-100`); regexes (`:237-268`) built once per instance from escaped names; one instance per campaign per command.
  Definitions parse with `JsonDocument`, as `CalendarFile.cs:31` does (AOT-safe). `HarptosDate` becomes
  `CalendarDate`.
- `CalendarFile.cs`: `Load(campaignFolder)` returns the campaign's calendar and reference: `calendar` a shipped name
  or a definition object; absent, `harptos`; unknown, broken, or a `weekday` with no week (a file migration 015 has not
  reached), a `DmcException` with one line.
  Callers: `RecordsCommand.cs:87`, `RecallCommand.cs:62,69`, `LookupCommand.cs:54`, `CalendarCommand.cs:118,152`,
  `MigrationChecks.cs:315`. `Check` and `Write` (`:86,105`) have no callers (grep) and go.
- `Calendar.Harptos.Full(line, reference)` becomes `calendar.Full(line)`: `RecordsCommand.cs:94,99`,
  `RecallCommand.cs:64,71`, `LookupCommand.cs:56`. `CalendarCommand.cs:20,29,100,103` name the campaign's calendar;
  `:151-154` prints the bare date when the calendar has no week, and the no-reference note only when it has one.
- `PersonRecords/RecordDates.cs`: month alternations (`:16,19,27,31`), the day limit (`IsDay`, `:128-129`) and the
  messages (`:68,71,77,82,121`: calendar name, era, month length, a named day) come from the calendar. It gets it from
  the `SceneBook` (`RecordRules.cs:322-331`): `Lenient` takes an optional calendar, which `MigrationChecks.cs:280,355,
  370,390` load from the campaign; `DayNotes` (`RecordRules.cs:138`) gets the book from `Check`. Hook output goes the
  same way (`RecordEdit.cs:81`, `kit/settings.json:149`).
- `OldCalendar.cs`, `CalendarDraft.cs` (migration 012; `CalendarDraft.cs:136,174-197`) use the campaign's calendar,
  which 012 now writes; converting into other calendars is out of scope (#337).

**Kit** (bytes measured at build):

- `templates/calendar.md`: the Harptos table and week (`:5-31`, 1,019 bytes) go to the definitions. "Writing a date"
  stays, for any calendar, with `:36` saying `dmc` gives the weekday when the calendar has a week. A short section
  names the two shipped and a made-up one's shape. About -600 bytes of 3,801.
- `migrations/012-harptos-calendar.md:14,29,37`: 012 writes migration 015's seven-day Harptos into `calendar.json`
  with the weekday (012 has not run on the closed campaigns, `.docs/roadmap.md:67`).
- `migrations/015-campaign-calendar.md` (new): see Migration.
- `dm-rules.md:91`: "(Harptos, no weekday)" becomes "(its calendar, no weekday)": +5 bytes.
- `dmc-new-campaign/SKILL.md:99-100`: `calendar.json` names the calendar: the module's or setting's, else ask:
  Harptos by default, Greyhawk, or any the player makes up, written inline from their words; a weekday reference
  only when the week runs through the year; a sequel copies its Continues campaign's `calendar` and `weekday`. `:100` "Harptos" becomes "its calendar". About +350 bytes.
- `dmc-resume-campaign/SKILL.md:23`: "the in-world date with its weekday, and use that weekday" becomes "the
  in-world date, and use any weekday it gives": about +5 bytes. `dmc size` unchanged.
- `records-format.md:85`: "Harptos" becomes "campaign's": +3 bytes.

## Simpler ways considered

Named calendars in code: rejected by the player (a made-up calendar could not be played). Seven-day Harptos as a
shipped choice: rejected by the player (2026-12-08); it is one campaign's own calendar.

## Migration

Migration 015, as #337 asked. Every campaign so far keeps Harptos with seven-day weeks (`decisions.md` "The Harptos
calendar"), but a file with no `calendar` now reads as Harptos proper. 015 writes that calendar, as a definition the
migration file holds, into each `calendar.json` that has a `weekday` and no `calendar`. Its check `calendar-named`
passes when `dmc calendar today` reads the file. Until 015 runs, `dmc` refuses the file and names the migration.

## Tests and documents

As the done line, plus 015's fixture. Documents: `.docs/campaign-files.md`,
`dmc-reference.md`, `user-guide.md`, `architecture.md`, `decisions.md` (new entry; "The Harptos calendar" marked
superseded in part), `roadmap.md`.

## Decisions taken

1. **No `calendar` means Harptos proper**, the player's default; migration 015 keeps today's campaigns on theirs.
2. **Festivals are entries of `months`** with `festival`: Harptos's days and Greyhawk's six-day ones fit one list.
3. **A `monthly` week** fits Greyhawk: each 28-day month is four weeks and its 360-day year is
   no whole number of weeks, so each month's 1st is a Starday; no weekday reference.
4. **Harptos proper has no `week`**: it prints no weekday (the player, 2026-12-07), so tendays need no support.
5. **`era` is required**, so a year reads as today.
6. **What a made-up calendar can hold**: any months and named days, one leap day every N years, a week that runs
   through the year, restarts each month, or is absent. Moons and other leap rules wait for a player who needs them.

## For the maintainer

1. **Slip test**: none. Play changes for existing campaigns are `dm-rules.md:91` (+5 bytes), the resume line, and
   `calendar.md` losing a table only new-campaign and 012 point to (`grep -rn "calendar.md" kit`); `dmc` and hook
   output are pinned by done line 1. No play log uses another calendar. Recommended:
   none, as `.docs/development.md` § The slip test allows a PR to say why.
2. **Branch**: `claude/project-thread-onwin4` (this session's), not `056-campaign-calendar`.
