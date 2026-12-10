# The calendar

Every campaign keeps the Harptos calendar of the Forgotten Realms.

## The year

Twelve months of 30 days, and five festival days that belong to no month, in this order:

| Month or festival | Days |
|---|---|
| Hammer | 1 to 30 |
| **Midwinter** | one day |
| Alturiak, Ches, Tarsakh | 1 to 30 each |
| **Greengrass** | one day |
| Mirtul, Kythorn, Flamerule | 1 to 30 each |
| **Midsummer** | one day |
| **Shieldmeet** | one day, after Midsummer, only in a year divisible by four (1492, 1496) |
| Eleasis, Eleint | 1 to 30 each |
| **Highharvestide** | one day |
| Marpenoth, Uktar | 1 to 30 each |
| **The Feast of the Moon** | one day |
| Nightal | 1 to 30 |

New Year is the 1st of Hammer. Years are counted DR (Dalereckoning). A year has 365 days, 366 with Shieldmeet.

## The week

Seven days, Monday to Sunday. The weeks run straight through festival days and Shieldmeet: the day after Sunday the
30th of Eleint is Monday, Highharvestide. Each campaign's `calendar.json` holds one date whose weekday is known, its
weekday reference, and every other weekday is counted from it.

## Writing a date

- Write a date as its day, its month and its year: `the 12th of Eleint, 1493 DR`. A festival day by its name and year:
  `Highharvestide, 1493 DR`. Never a 31st, never a day number on a festival day.
- Write no weekday. `dmc` gives every date it returns its weekday (`Sunday the 30th of Eleint, 1493 DR`): take the
  weekday from there, from `dmc calendar today <campaign>`, or from `dmc calendar day <campaign> "<date>"`. Never count
  one yourself.
- How much time passes is yours to say; the date it lands on is in this calendar: count the days through the festival
  days, and check with `dmc calendar day` when it matters.
- A festival's name on its own (`Highharvestide is the miller's one day off`) is the holiday, not a date.

## Converting another calendar

A campaign that kept another calendar is converted by migration 012 from a `calendar.json` the player's rulings fill:

```json
{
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
