# Contract: `dmc labels check` (spec 046 changes to spec 039's contract)

```
dmc labels check [--shadow] < hook-input.json
dmc labels [--help]
```

Spec 039's contract (`specs/039-dm-labels/contracts/dmc-labels.md`) stands, with these changes.

## Seen, not met

A label is let through when DMC's replies in this play session hold it (all their text, not only quoted speech), when a
session log of the campaign or of a campaign it continues, played before the day this play session started or with no
"Played on" day, holds it (all its text), or when the name without its leading titles (`ReadSet.CommonWords` and
recruit, ironmaster, mr, mrs, ms, lt, 1st, 2nd, 3rd, class) is held by any source; a name whose rest is one title,
common word or word under three letters ("The Old King") has no such bare name. A name that starts with "the", "a" or
"an" and has a later word that starts in lower case is not a label, but a part of it that is a name ("Brackley") still
is.

## Refusal line

```
dmc labels: <file>: "<word>" is your label for <person>[ (also: "<word>", …)], and the player has not met that name: no row from <PC> has it, and no player message, reply or session log does. Describe the person as <PC> knows them; if <PC> has learned the name in play, first add the row from <PC> with its source.
```

## `--shadow`

The same decision, never a refusal. For each flag, one row is appended to `<DMC folder>/.dmc/labels-shadow.tsv`, with
this header row first when the file is new:

```
time	session	tool_use_id	campaign	file	tool	word	persons	line
```

`time` is UTC in round-trip form; `session` and `tool_use_id` are the hook input's (empty when it has none); `persons`
are joined with `; `; `line` is the first line of the new text that holds the word. Cells have tabs and line breaks as
spaces. Exit 0 and no output always, a write that fails included.

## In the play settings

```json
"PreToolUse": [ { "matcher": "Edit|Write|MultiEdit", "hooks": [ { "type": "command", "command": "dmc labels check --shadow >/dev/null 2>&1 || true", "timeout": 30 } ] } ]
```

A usage mistake (`check` with any argument but `--shadow`) is one line with exit 2, as before.
