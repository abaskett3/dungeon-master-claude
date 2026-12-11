# The calendar

Every campaign keeps one calendar, chosen when it starts; a sequel keeps its predecessor's. `calendar.json` names it,
and `dmc` reads and writes every date with it.

## The campaign's calendar

- `"calendar": "harptos"`: the Forgotten Realms' calendar as written, with no weekdays
  (`templates/calendars/harptos.json`). The default: a campaign with no `calendar.json`, or one that names none,
  keeps it.
- `"calendar": "greyhawk"`: the Greyhawk calendar (`templates/calendars/greyhawk.json`).
- A calendar of the player's own, written out as `"calendar": { ... }` in the shape of those files:
  `name`, `era`, `months` in order (each `name` and `days`, and `"festival": true` for a festival; a one-day entry is a
  named day, written by its name), an optional `leap` day (`name`, the month it comes `after`, `every` so many years)
  and an optional `week` (its `days`, and `"monthly": true` when each month starts it again).
- `"week": { "days": [...] }` next to `calendar` gives a calendar a week of its own: Harptos with seven-day weeks is
  `"calendar": "harptos"` with the week Monday to Sunday.
- A week that runs through the year needs `"weekday": { "date": "<a date>", "is": "<its weekday>" }`, one date whose
  weekday is known; every other weekday is counted from it. A monthly week, or none, needs no reference.

## Writing a date

- Write a date as its day, its month and its year: `the 12th of Eleint, 1493 DR`. A named day by its name and year:
  `Highharvestide, 1493 DR`. Never a day its month does not have, never a day number on a named day.
- Write no weekday. When the calendar has a week, `dmc` gives every date it returns its weekday (`Sunday the 30th of
  Eleint, 1493 DR`): take the weekday from there, from `dmc calendar today <campaign>`, or from `dmc calendar day
  <campaign> "<date>"`. Never count one yourself.
- How much time passes is yours to say; the date it lands on is in the campaign's calendar: count the days through its
  festivals, and check with `dmc calendar day` when it matters.
- A festival's name on its own (`Highharvestide is the miller's one day off`) is the holiday, not a date.

## Converting another calendar

A campaign that kept another calendar is converted into Harptos with seven-day weeks by migration 012, from a
`calendar.json` the player's rulings fill:

```json
{
  "calendar": "harptos",
  "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] },
  "weekday": { "date": "the 1st of Hammer, 1494 DR", "is": "Tuesday" },
  "old": {
    "months": ["Hammer", "Alturiak", "Ches", "Tarsakh", "Mirtul", "Kythorn", "Flamerule", "Eleasis", "Eleint",
               "Marpenoth", "Uktar", "Harvestmoon", "Nightal"],
    "days": 28,
    "aliases": { "the first month": "Hammer", "the second month": "Alturiak" },
    "aliasSpan": "The first winter",
    "newYearMonth": "Hammer"
  },
  "spans": [
    { "name": "The first winter", "from": "the 1st of Nightal", "until": "the 5th of Alturiak",
      "anchor": "the 1st of Hammer", "to": "the 1st of Hammer, 1493 DR" },
    { "name": "The summer", "from": "the 6th of Alturiak", "until": "the 28th of Uktar",
      "anchor": "the 4th of Flamerule", "to": "Midsummer, 1493 DR" }
  ],
  "lines": [ { "files": "digests/the-first-winter/", "spans": ["The first winter"] } ],
  "default": ["The first winter", "The summer"],
  "holidays": ["Midsummer", "harvest festival", "New Year"]
}
```

- `old`: the old months in order and the days of each; other names a month is written by (`aliases`), with the span
  they always take (`aliasSpan`); and the month `the Nth day of the new year` counts in (`newYearMonth`).
- `spans`: each run of old days (`from`, `until`, in old dates; it may run round the old year's end) with its anchor,
  a day both calendars have, and the anchor's Harptos date (`to`). An old date moves to the same count of days from
  `to` as it was from `anchor`, so its weekday stays.
- `lines`: which spans a line takes, by its file (`files`, a path prefix) or its words (`text`); the first that matches
  wins, else `default`. The first span in the list that holds a date places it.
- `holidays`: the words whose lines the player reviews, listed `keep` until they rule otherwise.
