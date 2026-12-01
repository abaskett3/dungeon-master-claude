# Contract: `dmc state` and the hook's check of `game-state.json`

```
dmc state show <campaign> [--folder PATH]
dmc state check <campaign> [--folder PATH]
dmc state draft <campaign> [--folder PATH]
dmc records edited < hook-input.json      (routes game-state.json here)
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
- **In-world date and time**: the 15th of Flamerule, 1492 DR, dusk (s5.2)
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

## Plan and standing orders

- o2: Wren → Tobin: Fetch his cousin's boat; due the 17th of Flamerule, 1492 DR (s5.1)

## Quests

### Active

- Clear Mara's brother's name (s3.1)
…
```

Order of the sections: the opening facts (no `section`), then Scene, Party status, Combat tracker, Plan and standing
orders, Quests, Clocks, Reserved by the player, Pending, then any other section in file order. An empty section prints
`- none`. Scene prints Location, In-world date and time and Conditions, then Present (each person whose place is the
scene, in `places` order, with their sources: `here` or `here, <spot>`, or, in a file from before the rule below, the
Location's words, ignoring case, or the Location followed by a comma and more), then What is happening, then its other facts and lists. A list that
is not its section's own prints on one line, `- **List**: a; b`. Party status prints a `###` block for each person
with facts there, opening with `- **Place**:` (`here` printed as the Location, with its spot), then `### With the party, not companions`. Plan and standing orders
prints only open orders. A done or dropped order prints nowhere.

The readers in `dmc` get the same lines without sources, through `GameStateText.Lines`; a campaign with no
`game-state.json` gives `game-state.md`'s lines.

## `check`

The full save's list. One line a finding, then `N findings` (`no findings` when there are none), exit 0:

| Finding | Line |
|---|---|
| A rule the file breaks | as the hook's refusal, without `dmc records:` and the closing sentence |
| A What is happening or Pending entry, or The player was about to, whose source is a scene of an earlier session | `game-state.json list entry 3 (What is happening): from s5.2, before this session: still so now? Write it again with a scene of this session, or take it off` |
| An open order | `open order o2: Wren → Tobin: Fetch his cousin's boat; due … (s5.1): did this session carry it out or call it off? Then close it (done or dropped, with the scene); if not, keep it with a reason` |
| An order past its due date (the state's in-world date is after `due`) | `order o2 is past its due date (the 17th of Flamerule, 1492 DR)` |
| An order kept open at more than two full saves | `order o2 has been kept open at 3 full saves: settle it in play, or drop it` |
| A `Looks` entry whose `until` is a date before the state's in-world date | `<record> list N (<person>'s Looks, until <until>): its date has passed: take it off, or set a new end` |
| A `Looks` entry whose `until` is not a date | `<record> list N (<person>'s Looks, until <until>): temporary: keep it on, or take it off` |
| A line of the latest session log or `dm-notes.md` holding an open order's first 20 characters | `story/sessions/session-007.md:41 restates order o2: name it by its id instead` |

Exit 1 when the campaign has no `game-state.json`.

## `draft`

Migration 012's draft. Writes `backups/<backup>.state-draft.json` beside the marked backup (else the latest): one
entry for each line of `game-state.md` that holds content, `{ kind, line, section, person, key, text, source }`, its
kind `fact`, `list`, `present` or `combat`, its source the scene mark of the brackets after its label (`**Location** (s5.2):`), else of its value, the latest when it has several, else null. Prints
`draft: <path>, N entries (M with a source)` and exits 0. Writes nothing in the campaign. Exit 1, one line, when the
campaign has no `game-state.md` or the draft exists.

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
   - an order id that is not `o` and a number, or used twice;
   - an order with no `by`, `to` or `text`, a date with no year in its text or `due`, a state other than `open`,
     `done` or `dropped`, a done or dropped order with no `closed` (a source), an open order with one, or a `kept`
     entry with no reason or source.
3. A fact or place whose value the edit changed, with a source that is not a scene of the session in play (`sN.M`
   where N is the latest session log's number), `player: "…"` or `inference`.
4. A change of the in-world day that leaves a player character (a `pc-` sheet or record) with no place.
5. A change of the scene's Location with nobody's place there (`here`, or the Location's words), so Present never
   prints `none` because the places were left behind.

Rules 3 to 5 compare with the file as it was: the hook input's `tool_response.originalFile`, or the Edit undone.
A Write with neither is checked as a new file (rules 1 and 2 only).

An edit that passes and changes the scene's Location prints a note as the hook's `additionalContext` (research R13,
R14): `dmc records: game-state.json: the scene moved to "<Location>". Moving with it ("here"): <person>[ (<spot>)],
…. Not in it: <person> (<place>); …. [A fight is running: <name> at <cell>; …; if it moved with the scene, rewrite
its cells, or end it.] Check this against the story now: give anyone who stayed behind the place they stayed in, anyone
who is in the new scene "here", and a spot only inside the new scene.` Past eight people with a place of their own it
gives their count; with none, "Nobody has a place of their own."
