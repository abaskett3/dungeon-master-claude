# The game state: game-state.json

`game-state.json` in the campaign folder holds the present moment as facts with sources. Read it before you change
it; change it with Edit, one edit a reply. `dmc` checks it right after each edit and refuses a bad one in one line: fix
it, or put it back as it was, before you reply. `dmc state show <campaign>` prints it as the Markdown the other files
and the hooks read. A campaign that still has `game-state.md` has not had its migration: change that file instead, in
the layout of `templates/game-state.md`.

```json
{
  "facts": [
    { "key": "Campaign", "source": "setup", "value": "Kettle Run" },
    { "key": "Current session", "source": "s6", "value": "6" },
    { "key": "Last full save", "source": "s5.4", "value": "2026-11-28 21:10, session 5, through scene 4" },
    { "key": "Location", "source": "s6.2", "value": "the barge, galley", "section": "Scene" },
    { "key": "In-world date and time", "source": "s6.2", "value": "the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)", "section": "Scene" },
    { "key": "HP", "person": "Benno Kettering", "source": "s6.1", "value": "14 / 22 (temp 0)", "section": "Party status" }
  ],
  "lists": [
    { "list": "What is happening", "source": "s6.2", "text": "Hessa is boiling eels.", "section": "Scene" }
  ],
  "places": [
    { "person": "Hessa Kettering", "source": "s6.2", "place": "here, by the stove" },
    { "person": "Benno Kettering", "source": "s6.1", "place": "the quay, selling eels (q1)" }
  ],
  "quests": [
    { "id": "q1", "source": "s5.4", "by": "Hessa Kettering", "to": "Benno Kettering", "text": "Sell the eels at the quay by noon tomorrow",
      "due": "the 4th of Eleint, 1492 DR, noon (about 12 PM)", "state": "open" },
    { "id": "q2", "source": "s1.3", "by": "Benno Kettering", "to": "Benno Kettering", "text": "Find the lost bell", "with": ["Pim Kettering"], "state": "open" }
  ],
  "combat": null
}
```

One entry a line, `source` right after the field that names the entry, so an edit that changes a value and its source
is short. Change the lines that changed and nothing else.

## Facts and lists

- **A fact** is one key and its one value: `section` is the heading it prints under (`Scene`, `Party status`,
  `Clocks`; none for the opening lines), and `person` puts it in that person's Party status block. `dmc` refuses a
  second value for a key in the same section and person: change that fact instead.
- **A list entry** is one fact in free text: one event, one clock, one standing rule, one reserved item, one pending
  roll or question. Several facts are several entries. `list` is its heading (`What is happening`, `With the party,
  not companions`, `Clocks`, `Standing rules`, `Reserved by the player`, `Pending`). A quest is never a list entry.
- **The scene**: `Location` (specific enough to resume from), `In-world date and time` (a full date: the day, the
  month and the year, and one clock time beside the words, `the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)`: you
  turn the words into the time, and `dmc` compares quests' deadlines with it; it refuses a time with no clock time or
  with two, and tells you the month's sunrise and sunset), `Conditions` (weather, light) when they matter, `The player
  was about to`, and What is happening: the present situation, events only. Who is there and where it is are not
  restated there: they print from `places`. At a full save, `dmc state check` lists each What is happening, Pending
  or The player was about to line from an earlier session: write it again with this session's scene if it still
  holds, or take it off.

## Places

Where each person is, once: one entry a person, at most. A person in the scene has the place `here` (or `here, by the
stove` for a spot inside the scene; someone in another room or place is not `here`): the Present line prints them, and
they move with the scene when its Location changes. `dmc` refuses a place written in the Location's own words: write
`here`. Anyone else has the place they are in. When someone leaves the scene, give them the place they go to; when the
scene moves without someone, give them the place they stay in, in the same edit as the Location. After an edit that
changes the Location, `dmc` names who moved with it, who did not, and a running fight's cells: check that against the
story before you reply, and fix any place or cell it got wrong. Never write where a person is anywhere else in this
file: not in HP, Lodging or any other line. Every player character has a place: `dmc` refuses a new in-world day that
leaves one without. A person away on a quest names it (`the quay, selling eels (q1)`).

## Party status

A block for each PC and companion, and nobody else: everyone travelling with the party
as one of its own, or directed by the player in a fight. Their facts carry `"person"` and `"section": "Party status"`: HP (current / max, temp),
Hit dice left, Spell slots left, Class resources, Conditions (with what is left of each), Concentrating on,
Exhaustion, Death saves, Inspiration, Gold, Consumables. Someone with the party who is not a companion (a rescued
NPC, a prisoner, a guest) is one entry of the list `With the party, not companions`, with what matters now.

## Quests

Every commitment someone in the story made, held once with an id (`q` and the next number neither this file nor
`quest-history.json` has used): an order, an errand, a promise, an agreed plan, a goal. `by` gave or made it, `to`
carries it out (the PC for the party's own plan), `text` keeps the words said, `with` names anyone else it involves.
Add one only when someone commits to it, not for every passing remark.

- **A deadline** (`due`): when the words give a time, write the full date and a clock time you choose in the story's
  context, the words beside it: `the 14th of Flamerule, 1492 DR, after lunch (about 1 PM)`. A date with no time runs
  to the end of that day. `dmc` refuses a deadline it cannot read.
- **A check-by time** (`ask`), for a quest that waits on an event (`when the snow comes`): the time to ask whether it
  has come. Never guess a deadline for an event: an event that comes late would leave the quest missed.
- **A goal** has neither.

When the in-world time passes a deadline, the quest prints under Missed with no edit, and `dmc` notes it: mark it
`done` if it was done in time, and let the story react to a miss. When a check-by time passes, `dmc` asks whether its
event came. When a quest is carried out, set `"state": "done"`; called off, `"dropped"`; its time passed, `"missed"`;
each with `"closed"`, the scene it ended in. A closed quest is never edited, and no quest is ever deleted: a late
follow-up (the pickup a day late) is a new quest. Never write a quest again in other words: a session log's loose end
or a `dm-notes.md` line names it by its id (`q3`). At a full save, `dmc state check` lists each open goal and each
quest past its time, then `dmc state archive` moves every closed quest, and every open one past its deadline as
missed, to `quest-history.json`, which the resume does not read and nobody edits.

A standing rule with nothing to carry out (a watch rota, a signal code, camp rules) is not a quest: while the party is
where it holds, it is an entry of the list `Standing rules` with `"section": "Standing rules"`; once it is not in play,
it is a fact of `story/canon.md`.

## Combat

`null` with no fight running. A fight is one object, rewritten whole in one edit a reply:

```json
  "combat": {
    "round": 2,
    "turn": "Benno Kettering: movement 10 ft used, 20 ft left; action used, bonus action, reaction and object interaction unused",
    "rows": [
      { "init": "17", "name": "Benno Kettering", "ac": "14", "hp": "14 / 22", "conditions": "none", "cell": "E4", "acted": "yes", "readied": "" }
    ],
    "blocks": ["Troll: AC 15, HP 84, speed 30 ft, regains 10 HP a turn unless hit by fire or acid; bite +7, 1d6+4 piercing, reach 5 ft"]
  }
```

A row's `cell` is the map cell and matches `maps/live.json`. Each enemy's block gives its AC, HP, speed, save DCs,
traits, then every attack with its bonus, damage, reach or range and anything it needs. When the fight ends, set it
back to `null`.

## Sources

Every fact, entry, place and quest has a `source`: a scene of this campaign (`s6.2`), a scene of a campaign this one
continues (`the-silver-egg s8`), the player's own words quoted exactly (`player: "…"`), `setup`, or `inference` for
what you inferred and play never settled. A changed value carries a scene of the session in play, the player's words
or `inference`: `dmc` refuses a change that keeps an older scene. A date in any value or text is a full date.
