---
standard: 12
title: Dates move into the Harptos calendar, each with its year, and the campaign gets its weekday reference
shipped: spec 037
touches: [calendar.json, story/, records/, character-sheets/, digests/, game-state.md, dm-notes.md]
drops: []
checks: [calendar-in-place]
---

# The Harptos calendar

## What changes

The campaign keeps the Harptos calendar (`templates/calendars/harptos.json`): twelve months of 30 days, five festival
days and Shieldmeet, years in DR, with seven-day weeks of its own that run through festival days. The campaign gets
`calendar.json` naming that calendar and week, with its weekday reference, one date whose weekday is known, so `dmc` can give every date its weekday and you never count one.
A campaign that kept another calendar (months of another length, a month Harptos does not have, dates with no year)
has each of its dates moved to Harptos by an anchor date both calendars share, on a change list the player approves
first.

## Before the backup

Tell the player this migration sets the campaign's calendar to Harptos, that it asks them for one known weekday, and,
when the campaign's dates are in another calendar, that it lists every date it would change for them to approve
before any file changes. Ask whether to go on now. On a no, stop: nothing has changed.

## Steps

Read `templates/calendar.md` and `templates/calendars/harptos.json` before you start. Every step first checks whether it is needed.

1. **Already done?** If the campaign has `calendar.json` and `dmc calendar today <campaign>` prints a date with its
   weekday, and the canon's calendar is Harptos, go to step 8.
2. **Which calendar?** Read canon's calendar lines and the in-world date of the game state. When every date is a
   Harptos date (a day of 1 to 30 of a Harptos month, or a festival day by name) and has its year, there is nothing to
   convert: go to step 3, then step 8. Otherwise go to step 4.
3. **The weekday reference.** Take the game state's in-world date and the weekday the files give it (the last session
   log's in-world start, or the player). Ask the player to confirm it. Write `calendar.json` with Write:
   `{ "calendar": "harptos", "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday",
   "Sunday"] }, "weekday": { "date": "the 30th of Eleint, 1493 DR", "is": "Sunday" } }`. If a date in the files has no year, ask
   the player the year and add it in the same words (`the 3rd of Eleint, 1493 DR`), one Edit for each.
4. **The old calendar.** Ask the player, and write their answers into a file outside the campaign (in the DMC folder's
   `exports/`, say `exports/<campaign>.calendar.json`), as `templates/calendar.md` § Converting another calendar lays it
   out: the old months and their length, the other names a month has, each span of play with its anchor (a day both
   calendars have, such as New Year or Midsummer), the anchor's Harptos date with its year, which files or lines take
   which span, the holiday words to review, and the `calendar`, `week` and `weekday` of step 3. If the player gives you a prepared file, use it.
5. **The change list.** Run `dmc calendar draft <campaign> --calendar <file>`. It writes
   `exports/backups/<campaign>/<campaign>.calendar-draft.md`: every old date with its Harptos date, in groups, and each line with a
   holiday word, marked `keep`. Nothing in the campaign changes. Put to the player:
   - the counts and a few lines of each date group, then each group as a whole;
   - every `?`, a date no span holds: the player rules its date, which you write in place of the `?`;
   - each holiday group: the lines whose words must change (a holiday renamed, a festival moved to its Harptos day),
     for which you write the new words in place of `keep`. The old words may run past the holiday word, from the same
     column, to take in the phrase; a date inside them is then not changed on its own, so write it in Harptos;
   - canon's calendar lines and any other line the player rules, which you add under a heading `## Rulings`, one line
     each in the same form (`` - `story/canon.md:176:1`: old words → new words ``), the old words copied exactly from
     that column. Canon's calendar lines become the Harptos calendar, the campaign's years and its weekday reference.
6. **Approval.** When the player approves the list, set its `approved:` line to the date and their words
   (`approved: 2026-12-01, "approved"`). Never set it on your own.
7. **The run.** Run `dmc calendar apply <campaign> --yes`. It refuses a list with a `?` left or one whose words moved
   (draft again and carry the rulings over). It writes the changes and `calendar.json`, and accounts for each changed
   line in the migration's accounting file. Report its counts to the player.
8. **Check.** Run `dmc calendar draft <campaign>` again (no `--calendar`): it must list no date but `keep` lines. Run
   `dmc calendar today <campaign>` and read the date to the player.

**A closed campaign.** A closed campaign is never migrated, except when the player who closed it asks, in their own
words, for its calendar to be converted. Then steps 4 to 7 only, with no hand edit at all: every change, canon's
calendar lines included, goes on the change list, and `calendar.json` comes in through `--calendar`. The run checks
that the campaign matches its closing backup, backs it up, writes the changes, and closes it again with a new closing
backup; the old one stays. The campaign keeps its standard.

## Judgments

- **The player's anchors.** Where a span's anchor falls, and which year it is, are the player's rulings; never guess
  them. A date before the span the campaign played (a backstory "22 years ago") gets its year from the player.
- **Weekdays stay.** A date keeps the weekday it was played on: the anchors move every day of a span by the same
  count. Never write a weekday that the files do not hold; `dmc` prints it.
- **Quoted words stay.** A player's words in quotation marks are not rewritten; a note of the Harptos date may follow.

## Declared drops

None: every changed line keeps its content with its date in Harptos, and is accounted as `reworded`.

## Done when

The check passes: `calendar-in-place` (`calendar.json` is there, reads, names its calendar, and has the weekday reference its week needs, and when it
records an old calendar, no date of that calendar is left without its year).
