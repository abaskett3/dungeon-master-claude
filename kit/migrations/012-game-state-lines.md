---
standard: 12
title: The game state's lines get sources, one place a person and a quest log, which dmc checks
shipped: spec 050
touches: [game-state.md]
drops: [state-standing-line]
checks: [state-checked]
---

# The game state's checked lines

## What changes

`game-state.md` stays, and each of its lines takes a fixed shape that `dmc` reads, with the scene it comes from last
in brackets. Where each person is is held once, in a new `## Places` section (the Present line is no longer written:
`dmc state show` prints it). Every order, errand, plan and quest is one line of a quest log, with an id, open until it
is done, dropped or missed; one whose time has passed shows as missed by itself. `dmc` then refuses, right after each
edit, a line it cannot read, a second value for one fact, a changed fact with no scene of the session in play, a date
with no year, a scene time or a deadline with no clock time, and a new day that leaves a player character with no
place. You rule on every line that cites no scene. The file stays about its size, plus a source on each line.

## Before the backup

Tell the player this migration rewrites the game state, that it asks them where each line without a scene comes from,
and that it is best done out of play, after a full save. Ask whether to go on now. On a no, stop: nothing has changed.

## Steps

Read `state-format.md` of the `dmc-update-game-state` skill for the lines' shapes before you start. Every step first
checks whether it is needed, so a campaign already in shape is left as it is.

1. **Already done?** If `game-state.md` has a `## Places` section and `dmc state check <campaign>` lists no rule it
   breaks, the migration has run: go to step 8.
2. **The draft.** Run `dmc state draft <campaign>`. It writes one entry for each line of `game-state.md` beside the
   backup the migration just made, with the line, its section, its person (a Party status block) and a source where
   the line cites a scene (the latest, when it cites several). If it says the draft exists, use it.
3. **Facts and lists.** A labelled line (`- **Key**: value`) stays a fact, its source moved to the end in brackets.
   Copy the words; never add, merge away or improve a fact. A line that holds several facts (a What is happening line
   of three events) becomes one entry for each, under a `### ` heading of its name (`### What is happening` in Scene),
   and a label that comes twice in one section and person (two Just now lines) becomes such a list too. The scene's
   `In-world date and time` keeps its words and gets one clock time beside them (`dusk (about 9:15 PM)`), from the
   month's sunrise and sunset that `dmc` gives when it refuses one without. A Pending line that is a rule for how to
   run the game (the player rolls every die, check the files first) is not state: it moves to `story/dm-notes.md`.
4. **Places.** Add `## Places` after Scene. The Present line goes: write one line for each person it names,
   `- Name: here (source)` (they are in the scene, and move with it), under the name their record has (`Mara Quill`,
   not `Mara`). A spot goes after it only inside the scene (`here, by the hearth`); someone the line puts in another
   room or place (`Wren, upstairs asleep` while the scene is the kitchen) gets that place, not `here`. A Party status
   block's location line is that person's place, and so is a location written inside another line (`HP 20 / 31, at
   the forge` in a block): the place takes it and the line loses it. One place a person: when the Present line and a
   location line disagree, the player rules (see Judgments), and the other words go. A place in the Location's words
   is `here`. Every player character gets a place; ask the player where one is when nothing says it.
5. **Quests.** Each line under Plan and standing orders, each quest under Quests, each line under Pending that tells
   someone to do something (an errand, a watch, a sale) and can be carried out, and each such errand written inside a
   person's line or the With the party block, becomes one quest line under `## Quests`: `- q1: by → to: text (source)`,
   ids `q1`, `q2` and on, `by` who gave it (the player character for the party's own plan or quest), `to` who carries
   it out, the text in the line's words, `; with` anyone else it names. Several errands on one line are one quest
   each. A line with a time gets `; due` its date and a clock time you choose from its words (`by the 17th` runs to the
   end of that day; `at first light` is a time near sunrise). A plan that waits on an event (`when the snow comes`)
   gets `; ask` the time to ask whether it came, never a guessed deadline. An active quest stands under `### Active`.
   A completed one ends `; done` and the scene it ended in, a failed or abandoned one `; dropped` and its scene, both
   under `### Closed this session`; when no line says the scene it ended in, ask the player, or leave it open for the
   next full save to close. A quest whose time has passed before the migration stays open: `dmc` shows it as missed,
   and the full save archives it. A loose end in the latest session log or in `dm-notes.md` that is the same quest now
   names it by its id (`q2`) instead of its words. A standing rule with nothing to carry out (a watch rota, a signal
   code, camp rules) is not a quest: it goes under `## Standing rules`. The headings `### Completed` and `### Failed or
   abandoned` go, and `### Missed` and `### Closed this session` come in their place.
6. **Sources and dates.** Each fact, entry, place and quest gets the scene its line cites (`(s12.1)`; the latest when
   it cites several), `(setup)` for what the campaign began with, or the player's words. When a line cites no scene,
   put it to the player with the line: they name the scene, keep it on their own words (`(player: "…")`, quoting
   their answer), or drop it. Never write `inference` for a line that came from the file. Every date gets its month
   and year (`the 17th of Flamerule, 1492 DR`) from the line, the scene's session log, the in-world date or the player.
7. **The file.** Rewrite `game-state.md` with Write, in the shapes of `state-format.md`; `dmc` checks it after the
   write: fix each line it refuses. Then run `dmc state show <campaign>`, compare it with the backup's `game-state.md`
   line by line, and put any difference to the player.
8. **Account.** Run the list form of the verify command, as the `dmc-migrate-campaign` skill says. Account each line
   it lists as `reworded`, with an anchor in `game-state.md` that now holds it (its words, or the line or heading that
   now places it): the Present line by `## Places`, a line now a quest by its text, a Plan, Completed or Failed heading
   by `## Quests`. Account a line the migration took out with nothing in its place (the template's `- none` under a
   heading that went) as `dropped:state-standing-line`.

## Judgments

- **Only what the file says.** One line may become several entries; no entry says more than its line did.
- **One home.** A person's place is held once, under Places; a quest once, under Quests. When two lines disagree (the
  Present line and a block's location), the player rules which is right.
- **A quest or a fact?** A line that asks or promises someone to do something is a quest; one that says how things
  are (a roll waiting, a choice in front of the player) stays a Pending entry, and one that holds with no end to reach
  (a rota, a signal) is a Standing rules entry. When in doubt, keep it an entry and ask.
- **A temporary look.** A worn item that is meant to come off (a disguise, a borrowed cloak) is on the person's record,
  not here; when the state names it, add `until` to its Looks entry in the record only if the player agrees.

## Declared drops

Every other line stays in `game-state.md`, or is accounted as `reworded` where it now stands.

- `state-standing-line`: a line the new shape has no place for and that held nothing: an empty list's `- none` under a
  heading that went, or the heading itself (`### Completed`, `### Failed or abandoned`).

## Done when

The check passes: `state-checked` (`game-state.md` has its `## Places` section and passes `dmc`'s rules: every line
read, one value a key, a source on every entry, full dates and clock times, one place a person, quest ids, deadlines
and states).
