---
standard: 12
title: The game state moves into game-state.json, as facts with sources, places and a quest log
shipped: spec 050
touches: [game-state.md, game-state.json]
drops: [state-standing-line]
checks: [state-in-json]
---

# The game state as facts

## What changes

`game-state.md` becomes `game-state.json`: each line one fact or list entry with the scene it comes from, where each
person is held once (the Present line prints from it), and every order, errand, plan and quest in one quest log, each
held once with an id and open until it is done, dropped or missed; one whose time has passed shows as missed by
itself. `dmc` then refuses a second value for one fact, a changed fact with no scene of the session in play, a date
with no year, a scene time or a deadline with no clock time, and a new day that leaves a player character with no
place. You rule on every line that
cites no scene. The state reads the same as before: `dmc state show` prints it. The file is a little larger to read at
resume (about 4 tokens in 100 of a long campaign's resume).

## Before the backup

Tell the player this migration rewrites the game state, that it asks them where each line without a scene comes from,
and that it is best done out of play, after a full save. Ask whether to go on now. On a no, stop: nothing has changed.

## Steps

Read `state-format.md` of the `dmc-update-game-state` skill for the file's shape before you start. Every step first
checks whether it is needed, so a campaign already in shape is left as it is.

1. **Already done?** If the campaign has `game-state.json` and no `game-state.md`, the migration has run: go to step 8.
2. **The draft.** Run `dmc state draft <campaign>`. It writes one entry for each line of `game-state.md` beside the
   backup the migration just made, with the line it came from, its section, its person (a Party status block) and a
   source where the line cites a scene (the latest, when it cites several). If it says the draft exists, use it.
3. **Facts and lists.** Each labelled line (`- **Key**: value`) is a fact: its label the key, the `## ` heading its
   `section`, the `### ` block under Party status its `person`. Each other bullet is a list entry: the `### ` heading
   above it, or the section's name, as its `list`. Copy the words; never add, merge away or improve a fact. A line
   that holds several facts (a What is happening line of three events) becomes one list entry for each, and a label
   that comes twice in one section and person (two Just now lines) is a list of that name, not two facts. The scene's
   `In-world date and time` keeps its words and gets one clock time beside them (`dusk (about 9:15 PM)`), from the
   month's sunrise and sunset that `dmc` gives when it refuses one without. A Pending line that is a rule for how to
   run the game (the player rolls every die, check the files first) is not state: it moves to `story/dm-notes.md`.
4. **Places.** The Present line is not stored: write one place for each person it names, `here` (they are in the
   scene, and move with it), under the name their record has (`Mara Quill`, not `Mara`). A spot goes after it only
   inside the scene (`here, by the hearth`); someone the line puts in another room or place (`Wren, upstairs asleep`
   while the scene is the kitchen) gets that place, not `here`. A Party status block's location line is that person's
   place, not a fact, and so is a location written inside another line (`HP 20 / 31, at the forge` in a block): the
   place takes it and the line loses it. One place a person: when the Present line and a location line disagree, the
   player rules (see Judgments), and the other words go. A place in the Location's words is `here`. Every player
   character gets a place; ask the player where one is when nothing says it.
5. **Quests.** Each line under Plan and standing orders, each quest under Quests, and each line under Pending that
   tells someone to do something (an errand, a watch, a sale) and can be carried out, becomes a quest: `id` `q1`,
   `q2` and on, `by` who gave it (the player character for the party's own plan or quest), `to` who carries it out,
   its `text` in the line's words, `with` anyone else it names, and its state. Several errands on one line are one
   quest each. A line with a time gets a `due`: its date and a clock time you choose from its words (`by the 17th`
   runs to the end of that day; `at first light` is a time near sunrise). A plan that waits on an event (`when the
   snow comes`) gets an `ask`, the time to ask whether it came, never a guessed deadline. An active quest is `open`; a
   completed one `done`, a failed or abandoned one `dropped`, each with `closed`, the scene it ended in. A quest whose
   time has passed before the migration stays `open`: `dmc` shows it as missed, and the full save archives it. A loose
   end in the latest session log or in `dm-notes.md` that is the same quest now names it by its id (`q2`) instead of
   its words. A standing rule with nothing to carry out (a watch rota, a signal code, camp rules) is not a quest: it
   becomes an entry of the list `Standing rules`, `"section": "Standing rules"`. The combat tracker, when a fight is
   running, becomes `combat`: one row object for each table row, and the enemy stat blocks as its `blocks`.
6. **Sources and dates.** Each fact, entry, place and quest gets the scene its line cites (`s12.1`; the latest
   when it cites several), `setup` for what
   the campaign began with, or the player's words. When a line cites no scene, put it to the player with the line:
   they name the scene, keep it on their own words (`player: "…"`, quoting their answer), or drop it. Never write
   `inference` for a line that came from the file. Every date gets its month and year (`the 17th of Flamerule, 1492
   DR`) from the line, the scene's session log, the in-world date or the player.
7. **The file.** Write `game-state.json` with Write, as `state-format.md` lays it out; `dmc` checks it after the edit:
   fix what it refuses. Then run `dmc state show <campaign>`, compare it with `game-state.md` line by line, and put any
   difference to the player. When the two say the same, give the player the command that removes `game-state.md`
   (PowerShell `Remove-Item game-state.md`; elsewhere `rm game-state.md`, in the campaign's folder) and ask them to run
   it (never delete a file yourself, CLAUDE.md).
8. **Account.** Once the player has removed it, run the list form of the verify command, as the `dmc-migrate-campaign`
   skill says. Account each line as `reworded`, with an anchor in `game-state.json` that now holds it (the entry's
   text, or `"key": "…"`): a heading by its section (`"section": "Scene"`), a Party status block by its person
   (`"person": "Wren"`), the Present line by its places (`"places"`), a line now a quest by its text, a Plan, Quests or quest-list heading by `"quests"`, and "No fight
   in progress." by `"combat": null`. Account the lines the print writes itself as `dropped:state-standing-line`.

## Judgments

- **Only what the file says.** One line may become several entries; no entry says more than its line did.
- **One home.** A person's place is held once, in `places`; a quest once, in `quests`. When two lines disagree (the
  Present line and a block's location), the player rules which is right.
- **A quest or a fact?** A line that asks or promises someone to do something is a quest; one that says how things
  are (a roll waiting, a choice in front of the player) stays a Pending entry, and one that holds with no end to reach
  (a rota, a signal) is a `Standing rules` entry. When in doubt, keep it an entry and ask.
- **A temporary look.** A worn item that is meant to come off (a disguise, a borrowed cloak) is on the person's record,
  not here; when the state names it, add `until` to its Looks entry in the record only if the player agrees.

## Declared drops

Every other line moves into `game-state.json` and is accounted as `reworded`.

- `state-standing-line`: what the print writes itself: the `# Game state` title, the template's opening line ("The
  present moment only…") and a list's `none`, or a quest heading with nothing under it.

## Done when

The check passes: `state-in-json` (no `game-state.md` left in the campaign; `game-state.json` is there, reads, and
passes `dmc`'s rules: one value a key, a source on every entry, full dates and clock times, one place a person, quest ids, deadlines and states).
