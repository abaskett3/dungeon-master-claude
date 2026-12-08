# Plan 056: a campaign's calendar, chosen when it starts (#337)

## Goal and done line

Goal (#337; the player, 2026-12-07): a campaign keeps the calendar it started with, Harptos proper by default,
Greyhawk's or the player's own as options; a sequel keeps its predecessor's. `dmc` holds no calendar in code. The
player gains campaigns in any world, in its own calendar.

Done when:
1. Output tests, written first against today's code, pin `dmc calendar today` and `day`, `records show`, `recall`,
   `lookup` and the record-date messages for a campaign with no `calendar` key; they pass unchanged after.
2. `HarptosTests.cs` keeps every assertion against `harptos-seven-day`; only its calls change.
3. New tests for `harptos`, `greyhawk` and a custom definition: year length, leap day, parse and print, refusals,
   Greyhawk's weekday (none on a festival day); a Harptos-proper date prints bare (`Midsummer, 1493 DR`).
4. `grep -rnE "Hammer|Eleint|Midsummer|Highharvestide|Fireseek|DR\\b" src/` hits only comments and tests.
5. A bad `calendar` (unknown name, broken definition) gets a one-line refusal from every command that reads dates.

## The changes

**A definition** (JSON): `name`, `era` (required: a year is 3-4 digits with the era, or 4 digits, as
`Harptos.cs:254` reads it today), `months` in order as `{ "name", "days" }` (a one-day entry is a named day, written
by its name, never a number), optional `leap` `{ "name", "after", "every" }`, optional `week` `{ "days": [...] }`
(weeks run through every day, or with `"monthly": true` start again on each month's 1st, named days having no
weekday; no `week`, no weekday). Three ship in `kit/templates/calendars/`: `templates/` is already generated
(`src/Dmc.Cli/Kit/GeneratedFiles.cs:32`), a `kit/calendars/` would need a new table entry (`:28-35`), and the model can
copy one to write the player's own. `dmc` reads them from its embedded `kit/` (`Dmc.Cli.csproj:70`).

- `harptos.json`: the months and named days of `Harptos.cs:57-62`, Shieldmeet every 4 after Midsummer, no week.
- `harptos-seven-day.json`: the same, week Monday to Sunday (`Harptos.cs:65`).
- `greyhawk.json`: Needfest first, twelve 28-day months, four 6-day festivals (360 days), era CY, week Starday to
  Freeday, monthly. Source: *Dungeon Master's Guide* (2024), p. 146 (months, festivals, weekdays) and the "576 CY
  (Common Year)" of chapter 5; its wheel spells "Godmonth", which the file keeps.

**Code** (`src/Dmc.Cli/Calendar/`):

- `Harptos.cs` becomes `CalendarSystem.cs`, an instance built from a definition, keeping every member: `IsLeap`,
  `DaysIn`, `FromMonth`, `FromFestival`, `FestivalName`, `Parts`, `Text`, `FullText`, `Ordinal`, `Absolute`,
  `FromAbsolute` (its `365.25`, `:200`, from the definition's mean year), `DaysBetween`, `Weekday` (`% 7`, `:218-219`,
  from the week's length), `WeekdayIndex`, `Find`, `First`, `MonthIndex`, `Full`, `YearForm`. Slots from `months`
  (`:84-100`); regexes (`:237-268`) built once per instance from escaped names; one instance per campaign per command.
  Definitions parse with `JsonDocument`, as `CalendarFile.cs:31` does (AOT-safe). `HarptosDate` becomes
  `CalendarDate`.
- `CalendarFile.cs`: `Load(campaignFolder)` returns the campaign's calendar and reference: `calendar` a shipped name
  or a definition object; absent, `harptos-seven-day` (decision 1); unknown or broken, a `DmcException` with one line.
  Its callers: `RecordsCommand.cs:87`, `RecallCommand.cs:62,69`, `LookupCommand.cs:54`, `CalendarCommand.cs:118,152`,
  `MigrationChecks.cs:315`. `Check` and `Write` (`:86,105`) have no callers (`grep -rn "CalendarFile\.\(Check\|Write\)"
  src tests`) and go.
- `Calendar.Harptos.Full(line, reference)` becomes `calendar.Full(line)`: `RecordsCommand.cs:94,99`,
  `RecallCommand.cs:64,71`, `LookupCommand.cs:56`. `CalendarCommand.cs:20,29,100,103` name the campaign's calendar;
  `:151-154` prints the bare date when the calendar has no week, and the no-reference note only when it has one.
- `PersonRecords/RecordDates.cs`: month alternations (`:16,19,27,31`), the day limit (`IsDay`, `:128-129`) and the
  messages (`:68,71,77,82,121`: calendar name, era, month length, a named day) come from the calendar. It gets it from
  the `SceneBook` (`RecordRules.cs:322-331`): `Lenient` takes an optional calendar, which `MigrationChecks.cs:280,355,
  370,390` load from the campaign; `DayNotes` (`RecordRules.cs:138`) gets the book from `Check`. Hook output goes the
  same way (`RecordEdit.cs:81`, `kit/settings.json:149`).
- `OldCalendar.cs`, `CalendarDraft.cs` (migration 012; `CalendarDraft.cs:136,174-197`) use the `harptos-seven-day`
  instance; converting into other calendars is out of scope (#337).

**Kit** (bytes measured at build):

- `templates/calendar.md`: the Harptos table and week (`:5-31`, 1,019 bytes) go to the definitions. "Writing a date"
  stays, for any calendar, with `:36` saying `dmc` gives the weekday when the calendar has a week. A short section
  names the shipped calendars and a custom definition's shape. About -600 bytes of 3,801.
- `migrations/012-harptos-calendar.md:14,29`: point at `templates/calendars/harptos-seven-day.json` for the table
  (012 has not run on the closed campaigns, `.docs/roadmap.md:67`).
- `dm-rules.md:91`: "(Harptos, no weekday)" becomes "(its calendar, no weekday)": +5 bytes.
- `dmc-new-campaign/SKILL.md:99-100`: `calendar.json` names the calendar: the module's or setting's, else ask,
  Harptos by default, Greyhawk or the player's own (from a file in `templates/calendars/`); a weekday reference only
  when the week is not monthly; a sequel copies its Continues campaign's `calendar` and `weekday`, and writes no
  `calendar` when it has none. `:100` "Harptos" becomes "its calendar". About +350 bytes.
- `dmc-resume-campaign/SKILL.md:23`: "the in-world date with its weekday, and use that weekday" becomes "the
  in-world date, and use any weekday it gives": about +5 bytes. `dmc size` unchanged.
- `records-format.md:85`: "Harptos" becomes "campaign's": +3 bytes.

## Simpler ways considered

Named calendars in code: rejected by the player (a world's own calendar could not be played). One Harptos file plus a
week in `calendar.json`: the default would need a week in code.

## Migration

None proposed: `calendar` is a new optional field, and a file without it reads as the calendar it was written for
(`.docs/development.md` § Changing a campaign-file standard). The issue asked for one: maintainer question 1.

## Tests and documents

As the done line; `ToolkitTests` sees the definitions. Documents: `.docs/campaign-files.md`,
`dmc-reference.md`, `user-guide.md`, `architecture.md`, `decisions.md` (new entry; "The Harptos calendar" marked
superseded in part), `roadmap.md`.

## Decisions taken

1. **No `calendar` means `harptos-seven-day`**: every campaign so far keeps it (`decisions.md` "The Harptos
   calendar"). New campaigns write `calendar`, so the default seen at a start is Harptos proper.
2. **A one-day month is a named day**: Harptos's festivals and Greyhawk's festival weeks fit one list.
3. **A `monthly` week** fits Greyhawk: each 28-day month is four weeks (DMG 2024 p. 146) and its 360-day year is
   no whole number of weeks, so each month's 1st is a Starday and no campaign needs a weekday reference.
4. **Harptos proper has no `week`**: it prints no weekday (the player, 2026-12-07), so tendays need no support.
5. **`era` is required**, so a year reads as today.

## For the maintainer

1. **Migration**: none, against the issue's migration 015. Recommended: the field is optional and the default keeps
   every campaign's meaning; a migration would only write the default down.
2. **Slip test**: none. Play changes for existing campaigns are `dm-rules.md:91` (+5 bytes), the resume line, and
   `calendar.md` losing a table that only new-campaign and migration 012 point to (`grep -rn "calendar.md" kit`); the
   hook's and `dmc`'s output are pinned identical by done line 1. No play log uses another calendar. Recommended:
   none, as `.docs/development.md` § The slip test allows a PR to say why.
3. **Branch**: `claude/project-thread-onwin4` (this session's), not `056-campaign-calendar`.
