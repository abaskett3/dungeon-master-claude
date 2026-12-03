# Contract: `dmc state` and the hook's check of `game-state.json`

> **FR-019 (2026-12-02):** the state is `game-state.md` in checked line shapes, not `game-state.json`; read every
> `game-state.json` below as `game-state.md`. Changes: `show --missed` prints only the open quests whose `due` or `ask`
> has passed (or `no quest's time has passed`), for the resume; a refusal names the line (`game-state.md line 35: …`)
> and a line `dmc` cannot read is refused with the shapes; a Present line, a place in a party block and a Plan and standing
> orders entry are refused; a quest's own line gives its state under any heading (T048); a refusal names up to three
> breaks with the fix `dmc` can give (the latest scene, the year, the full name); `archive` takes the quest lines out of the file and
> puts `- none` under a heading it empties; the hook checks the file only once it is checked (standard 12, or a
> `## Places` section). The current text: `.docs/dmc-reference.md` § state.

```
dmc state show <campaign> [--folder PATH]
dmc state check <campaign> [--folder PATH]
dmc state draft <campaign> [--folder PATH]
dmc state archive <campaign> [--folder PATH]
dmc records edited < hook-input.json      (routes game-state.json and quest-history.json here)
```

`<campaign>` is found as `dmc records` finds it. `--folder` names the DMC folder; without it, the folder `dmc folder`
prints. Errors are one line, `dmc state: <message>`: exit 2 for a usage mistake (no subcommand, an unknown one, no
campaign, a second campaign, `--folder` with no path), exit 1 for a campaign or state that cannot be used. `--help`
prints the usage and exits 0.

## `show`

Prints `game-state.json` in the shape of `templates/game-state.md`, each entry ending with its source in brackets, and
exits 0. Exit 1, one line, when the file does not read (`game-state.json: not valid JSON (line N)`, an unknown key, a
wrong type) or the campaign has none (`<campaign> has no game-state.json (it comes with the game-state migration)`).

```
# Game state

- **Campaign**: The Reed Ferry (setup)
- **Current session**: 6 (s6)

## Scene

- **Location**: the Marrow ford (s5.2)
- **In-world date and time**: the 15th of Flamerule, 1492 DR, dusk (about 9:15 PM) (s5.2)
- **Daylight**: in Flamerule, sunrise about 5:00 AM, sunset about 9:15 PM
- **Present**: Wren, Mara Quill (s5.2)
- **What is happening**: the ferry is late again (s5.2)
- **The player was about to**: ask the toll-keeper about the fog (s5.2)

## Party status

### Wren

- **Place**: the Marrow ford (s5.2)
- **HP**: 31 / 31 (s5.2)

### With the party, not companions

- Tobin, a rescued miner: HP 9 / 9 (s5.1)

## Combat tracker

No fight in progress.

## Standing rules

- One whistle means come back to camp (s4.2)

## Quests

### Active

- q2: Wren → Tobin: Fetch his cousin's boat; due the 17th of Flamerule, 1492 DR, noon (about 1 PM) (s5.1)
- q1: Wren → Wren: Clear Mara's brother's name; with Mara Quill (s3.1)

### Missed

- none

### Closed this session

- q3: Mara Quill → Wren: Ask at the toll house about the fog; done s6.1 (s5.2)
…
```

Order of the sections: the opening facts (no `section`), then Scene, Party status, Combat tracker, Standing rules,
Quests, Clocks, Reserved by the player, Pending, then any other section in file order. An empty section prints
`- none`. Scene prints Location, In-world date and time and Conditions, then Present (each person whose place is the
scene, in `places` order, with their sources: `here` or `here, <spot>`, or, in a file from before the rule below, the
Location's words, ignoring case, or the Location followed by a comma and more), then What is happening, then its other facts and lists. A list that
is not its section's own prints on one line, `- **List**: a; b`. Party status prints a `###` block for each person
with facts there, opening with `- **Place**:` (`here` printed as the Location, with its spot), then `### With the party, not companions`. The `- **Daylight**:`
line, after In-world date and time, prints with sources only (the readers in `dmc` do not get it): the month's sunrise and
sunset (FR-013). Quests prints `### Active` (open quests not past their `due`; `SceneRead.Text` takes words from this
heading), `### Missed` (open quests past their `due` by `QuestClock`, with `, passed`, and quests closed as `missed`) and
`### Closed this session` (done and dropped quests), each quest as `qN: <by> → <to>: <text>[; with <names>][; due
<due>| ; ask <ask>][, passed][; <state> <closed>]`.

The readers in `dmc` get the same lines without sources, through `GameStateText.Lines`; a campaign with no
`game-state.json` gives `game-state.md`'s lines.

## `check`

The full save's list. One line a finding, then `N findings` (`no findings` when there are none), exit 0:

| Finding | Line |
|---|---|
| A rule the file breaks | as the hook's refusal, without `dmc records:` and the closing sentence |
| A What is happening or Pending entry, or The player was about to, whose source is a scene of an earlier session | `game-state.json list entry 3 (What is happening): from s5.2, before this session: still so now? Write it again with a scene of this session, or take it off` |
| An open quest past its `due` by the scene's time (`QuestClock`) | `quest q2: Wren → Tobin: Fetch his cousin's boat; due …, passed (s5.1): its time has passed; dmc state archive moves it to the history as missed. If it was done in time, mark it done (with the scene) first` |
| An open quest past its `ask` | `quest q4: …: has its event come? Close it (done or dropped, with the scene), or set a new "ask"` |
| An open goal (no `due`, no `ask`) | `open goal q1: …: did this session finish it or drop it? Then close it (done or dropped, with the scene); if not, it stays open` |
| A rule `quest-history.json` breaks, or a quest id it holds used again in `game-state.json` | `game-state.json quest 2: id q3 is already in quest-history.json; a new quest takes the next free number` |
| A `Looks` entry whose `until` is a date before the state's in-world date | `<record> list N (<person>'s Looks, until <until>): its date has passed: take it off, or set a new end` |
| A `Looks` entry whose `until` is not a date | `<record> list N (<person>'s Looks, until <until>): temporary: keep it on, or take it off` |
| A line of the latest session log or `dm-notes.md` holding an open quest's first 20 characters | `story/sessions/session-007.md:41 restates quest q2: name it by its id instead` |

Exit 1 when the campaign has no `game-state.json`.

## `draft`

Migration 012's draft. Writes `backups/<backup>.state-draft.json` beside the marked backup (else the latest): one
entry for each line of `game-state.md` that holds content, `{ kind, line, section, person, key, text, source }`, its
kind `fact`, `list`, `present` or `combat`, its source the scene mark of the brackets after its label (`**Location** (s5.2):`), else of its value, the latest when it has several, else null. Prints
`draft: <path>, N entries (M with a source)` and exits 0. Writes nothing in the campaign. Exit 1, one line, when the
campaign has no `game-state.md` or the draft exists.

## `archive`

The full save's last state step (FR-016). Moves from `game-state.json` to the end of `quest-history.json`, in the
state's order, every done or dropped quest, and every open quest past its `due` by the scene's time as `missed`, its
`closed` the source of the scene's In-world date and time. Writes the history first, then the state, both in the
file's layout (one entry a line). Prints a line for each (`q1: missed (due …)`, `q3: done`), then `archived N to
quest-history.json`, or `nothing to archive`, and exits 0. Exit 1, one line, when the campaign has no
`game-state.json`, either file does not read, or the state breaks a rule (archive moves nothing from a broken file).
A second run has nothing to move.

`quest-history.json` is `{ "quests": [ … ] }`, each quest in the state's shape, every one closed (`done`, `dropped` or
`missed`, with `closed`). An id it holds is never used again in `game-state.json`.

## The hook

`dmc records edited` (the `PostToolUse` hook after Edit, MultiEdit and Write) routes an edit of
`adventures/<campaign>/game-state.json` here. A refusal is one line on stderr, exit 2:
`dmc records: <what>. Fix game-state.json now, or put it back as it was.` Anything else exits 0 with no output.

Refused, in this order (the first problem only):

1. The file does not parse, or has an unknown key or a wrong type (`game-state.json: …`).
2. A rule of the file, each named by its entry (`game-state.json fact 4 (Location): …`):
   - no key, no value, no list, no text, no person, no place;
   - no source, a source in no shape, or a scene the session logs lack (a scene in play counts);
   - a date with no year, in a fact's value, an entry's text or a place;
   - a stored `Present` fact (it prints from `places`);
   - a second value for a key in one section and person;
   - a fact with a `person` outside the Party status section;
   - a second place for one person;
   - a place in the Location's words (the same words, or the Location and a comma and more) and not `here`;
   - a `person` no record, minor entry or sheet has;
   - the scene's In-world date and time with no clock time beside its words (the refusal gives the month's sunrise
     and sunset: `write the clock time beside the words (dusk (about 7:35 PM)); in Flamerule, sunrise about 5:00 AM,
     sunset about 9:15 PM`), or with two;
   - a list named Active, Completed or Failed or abandoned (a quest goes in `quests`), or Standing orders (a plan is a
     quest; a rule with nothing to carry out is the list `Standing rules`);
   - a quest id that is not `q` and a number, used twice, or held by `quest-history.json`;
   - a quest with no `by`, `to` or `text`, a `with` name no record, minor entry or sheet has, a date with no year in
     its text, a `due` or `ask` that is not a full date with one clock time, both a `due` and an `ask`, a state other
     than `open`, `done`, `dropped` or `missed`, a closed quest with no `closed` (a source), or an open quest with one.
3. A fact or place whose value the edit changed, with a source that is not a scene of the session in play (`sN.M`
   where N is the latest session log's number), `player: "…"` or `inference`.
4. A change of the in-world day that leaves a player character (a `pc-` sheet or record) with no place.
5. A change of the scene's Location with nobody's place there (`here`, or the Location's words), so Present never
   prints `none` because the places were left behind.
6. A done, dropped or missed quest whose entry the edit changed (`quest q3 is done, so it is never edited; a late
   follow-up is a new quest`), or taken out (`… leaves game-state.json only through dmc state archive at the full
   save`); an open quest taken out (`quest q2 was taken out; close it instead ("state": done, dropped or missed, with
   "closed"), so what happened stays known`). An open quest may be rescheduled.

Rules 3 to 6 compare with the file as it was: the hook input's `tool_response.originalFile`, or the Edit undone.
A Write with neither is checked as a new file (rules 1 and 2 only).

An edit that passes and changes the scene's Location prints a note as the hook's `additionalContext` (research R13,
R14): `dmc records: game-state.json: the scene moved to "<Location>". Moving with it ("here"): <person>[ (<spot>)],
…. Not in it: <person> (<place>); …. [A fight is running: <name> at <cell>; …; if it moved with the scene, rewrite
its cells, or end it.] Check this against the story now: give anyone who stayed behind the place they stayed in, anyone
who is in the new scene "here", and a spot only inside the new scene.` Past eight people with a place of their own it
gives their count; with none, "Nobody has a place of their own."

An edit that passes and moves the in-world time past an open quest's `due` or `ask` prints a note too (FR-014):
`game-state.json: the in-world time moved. q1's time (<due>) has passed: it now prints as missed. Was it done in time
(mark it done), or missed? Does anyone react?`, and for an `ask`, `q1 waits on an event (<text>): has it happened?
Close it, or set a new "ask".` Notes are joined in one `additionalContext`.

An edit of `adventures/<campaign>/quest-history.json` is refused unless every quest the file held before is unchanged
and in place, and the history and the state pass their rules: `dmc records: quest-history.json: quest 2 (q3) was
changed or removed; the history is never edited, only added to (a late follow-up is a new quest). Put
quest-history.json back as it was.`
