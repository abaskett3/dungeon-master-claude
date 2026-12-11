---
standard: 15
title: The campaign names its calendar, so a campaign kept in Harptos with seven-day weeks keeps its weekdays
shipped: spec 056
touches: [calendar.json]
drops: []
checks: [calendar-named]
---

# The campaign's calendar

## What changes

A campaign now names the calendar it keeps in `calendar.json` (`templates/calendar.md`): a calendar of the kit
(`harptos`, Harptos as written, with no weekdays, or `greyhawk`), or one of its own. A `calendar.json` that names none
means Harptos as written, which has no week. Campaigns started before this kept Harptos with seven-day weeks, Monday to
Sunday, running through the festival days. This migration writes that calendar into their `calendar.json`, so every
date keeps the weekday it was played on. Nothing else changes.

## Steps

Every step first checks whether it is needed.

1. **No file.** If the campaign has no `calendar.json`, there is nothing to do: the campaign keeps Harptos as written,
   with no weekdays. Go to step 3.
2. **The calendar.** If `calendar.json` has no `"calendar"` line, add these two lines at the top of its object, with
   one Edit, leaving every other line as it is:

   ```json
     "calendar": "harptos",
     "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] },
   ```

   A file that already names its calendar is left as it is.
3. **Check.** Run `dmc calendar today <campaign>`: it prints the in-world date, with its weekday when the campaign's
   calendar has a week. Read it to the player.

## Judgments

- **The weekdays the player played** stay: never change the `weekday` line or any date.
- **A campaign the player wants in another calendar** (Harptos as written, Greyhawk, or their own) is a change of
  calendar, not this migration: tell the player it is not done here, and leave the file as step 2 writes it.

## Declared drops

None: `calendar.json` gains two lines and loses none.

## Done when

The check passes: `calendar-named` (`calendar.json`, when the campaign has one, names a calendar that reads, and has
the weekday reference its week needs).
