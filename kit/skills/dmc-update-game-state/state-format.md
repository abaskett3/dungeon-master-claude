# The game state's lines: game-state.md

From migration 012, `game-state.md` has a `## Places` section, and every line has one of a few shapes, the scene it
comes from last in brackets. Read the file before you change it; change it with Edit, one edit a reply. `dmc` checks
it right after each edit and refuses bad lines in one line naming their numbers and the fix (the latest scene, the
year, the full name): make that fix in one edit, or put it back as it was, before you reply. A file with no `## Places` section has not had its migration: keep the template's layout.

```markdown
# Game state

- **Campaign**: Kettle Run (setup)
- **Current session**: 6 (s6)
- **Last full save**: 2026-11-28 21:10, session 5, through scene 4 (s5.4)

## Scene

- **Location**: the barge, galley (s6.2)
- **In-world date and time**: the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM) (s6.2)
- **The player was about to**: ask Hessa about the bell (s6.2)

### What is happening

- Hessa is boiling eels. (s6.2)

## Places

- Hessa Kettering: here, by the stove (s6.2)
- Benno Kettering: the quay, selling eels (q1) (s6.1)

## Party status

### Benno Kettering

- **HP**: 14 / 22 (temp 0) (s6.1)

## Quests

### Active

- q1: Hessa Kettering → Benno Kettering: Sell the eels at the quay; due the 4th of Eleint, 1492 DR, noon (about 12 PM) (s5.4)
- q2: Benno Kettering → Benno Kettering: Find the lost bell; with Pim Kettering (s1.3)
```

## The shapes

- **A fact**: `- **Label**: value (source)`, one value a label within its section and person. `dmc` refuses a second
  line with the same label: change that line instead.
- **A list entry**: `- text (source)`, one fact in free text: one event, one clock, one rule, one reserved item, one
  pending roll or question. Several facts are several lines. An entry belongs to the `### ` heading above it, or to
  its section (`## Clocks`, `## Pending`). A quest is never a list entry.
- **The source**, last, in brackets: a scene of this campaign (`s6.2`), a scene of a campaign this one continues
  (`the-silver-egg s8`), the player's own words quoted exactly (`player: "…"`), `setup`, or `inference` for what you
  inferred and play never settled. One source a line. A changed value carries a scene of the session in play, the
  player's words or `inference`: `dmc` refuses a change that keeps an older scene. A date in any line is a full date.
- `- none` stands for an empty list. HTML comments are skipped.

## The scene

`Location` (specific enough to resume from), `In-world date and time` (a full date: the day, the month and the year
in the Harptos calendar, or a festival day, with no weekday (`dmc` prints it; see `templates/calendar.md`),
and one clock time beside the words, `the 3rd of Eleint, 1492 DR, dusk (about 7:35 PM)`: you turn the words into the
time, and `dmc` compares quests' deadlines with it; it refuses a time with no clock time or with two, and tells you
the month's sunrise and sunset), `Conditions` (weather, light) when they matter, `The player was about to` (only what
the player said), and `### What is happening`: the present situation, events only, one a line. No Present line: who
is here is under Places.

## Places

Where each person is, once: `- Name: place (source)`, one line a person, at most, by their full name. A person in the
scene has the place `here` (or `here, by the stove` for a spot inside the scene; someone in another room or place is
not `here`): they move with the scene when its Location changes. `dmc` refuses a place written in the Location's own
words: write `here`. Anyone else has the place they are in. When someone leaves the scene, give them the place they go
to; when the scene moves without someone, give them the place they stay in, in the same edit as the Location. After
an edit that changes the Location, `dmc` names who moved with it, who did not, and a running fight's cells: check that
against the story before you reply. Never write where a person is anywhere else in this file: not in a party block,
HP, Lodging or any other line. Every player character has a place: `dmc` refuses a new in-world day that leaves one
without. A person away on a quest names it (`the quay, selling eels (q1)`).

## Party status

A `### Name` block for each PC and companion, and nobody else: everyone travelling with the party as one of its own,
or directed by the player in a fight. Its lines are facts: HP (current / max, temp), Hit dice left, Spell slots
left, Class resources, Conditions (with what is left of each), Concentrating on, Exhaustion, Death saves,
Inspiration, Gold, Consumables. Someone with the party who is not a companion (a rescued NPC, a prisoner, a guest) is
one entry under `### With the party, not companions`, with what matters now.

## Quests

Every commitment someone in the story made, one line with an id (`q` and the next number neither this file nor
`quest-history.json` has used): an order, an errand, a promise, an agreed plan, a goal.

`- q3: by → to: what is to be done; with names; due or ask a time (source)`

`by` gave or made it, `to` carries it out (the PC for the party's own plan), the text keeps the words said, `with`
names anyone else it involves. Add one only when someone commits to it, not for every passing remark.

- **A deadline** (`; due …`): when the words give a time, write the full date and a clock time you choose in the
  story's context, the words beside it: `due the 14th of Flamerule, 1492 DR, after lunch (about 1 PM)`. `dmc` refuses
  a deadline it cannot read.
- **A check-by time** (`; ask …`), for a quest that waits on an event (`when the snow comes`): the time to ask whether
  it has come. Never guess a deadline for an event: an event that comes late would leave the quest missed.
- **A goal** has neither.

Open quests stand under `### Active`. When the in-world time passes a deadline, `dmc` notes it after the edit, and
the resume's `dmc state show --missed` lists it: mark it done if it was done in time, and let the story react to a
miss. When a check-by time passes, `dmc` asks whether its event came. When a quest is carried out, end its line with
`; done s6.3`, the scene it ended in; called off, `; dropped s6.3`; its time passed, `; missed s6.3`; and leave the
line where it stands: the print sorts it, and the full save's archive moves it. A closed quest is never edited, and no quest is ever
deleted: a late follow-up (the pickup a day late) is a new quest. Never write a quest again in other words: a session
log's loose end or a `dm-notes.md` line names it by its id (`q3`). At a full save, `dmc state check` lists each open
goal and each quest past its time, then `dmc state archive` moves every closed quest, and every open one past its
deadline as missed, to `quest-history.json`, which the resume does not read and nobody edits.

A standing rule with nothing to carry out (a watch rota, a signal code, camp rules) is not a quest: while the party is
where it holds, it is an entry under `## Standing rules`; once it is not in play, it is a fact of `story/canon.md`.

## Combat

`No fight in progress.` with no fight running. A fight replaces it, rewritten whole in one edit a reply:

```markdown
- **Round**: 2
- **Current turn**: Benno Kettering: movement 10 ft used, 20 ft left; action used, bonus action, reaction and object interaction unused

| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |
|---|---|---|---|---|---|---|---|
| 17 | Benno Kettering | 14 | 14 / 22 | none | E4 | yes | |

- Troll: AC 15, HP 84, speed 30 ft, regains 10 HP a turn unless hit by fire or acid
  - bite: +7, 1d6+4 piercing, reach 5 ft
```

A row's cell is the map cell and matches `maps/live.json`. Each enemy's block gives its AC, HP, speed, save DCs,
traits, then every attack with its bonus, damage, reach or range and anything it needs. When the fight ends, put back
`No fight in progress.`
