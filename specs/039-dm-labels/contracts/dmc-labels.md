# Contract: `dmc labels check`

```
dmc labels check < hook-input.json
dmc labels [--help]
```

The `PreToolUse` check of spec 039. Not in `kit/settings.json` until the trial of #258 passes; the wiring PR adds:

```json
"PreToolUse": [ { "matcher": "Edit|Write|MultiEdit", "hooks": [ { "type": "command", "command": "dmc labels check", "timeout": 30 } ] } ]
```

## Input

Claude Code's `PreToolUse` JSON on standard input. Fields read: `cwd` (or `CLAUDE_PROJECT_DIR`), `tool_name`,
`tool_input.file_path`, `tool_input.old_string` and `new_string` (Edit), `tool_input.edits[]` (MultiEdit),
`tool_input.content` (Write), `transcript_path`.

## What it checks

Only an Edit, Write or MultiEdit of the active campaign's `game-state.md`, `story/canon.md`, `story/summary.md` or
`story/sessions/<file>.md`, when the campaign is open and has `records/`. For each pair of old and new text (a Write's
old text is the file on disk), each label the new text holds and the old does not, unless the player has met it
(spec.md § Clarifications).

## Output

- **Refused**: exit 2, nothing on stdout, one line on stderr:

  ```
  dmc labels: <file>: "<word>" is your label for <person>[ (also: "<word>", …)], and the player has not met that name: no row from <PC> has it, and no player message or quoted line does. Describe the person as <PC> knows them; if <PC> has learned the name in play, first add the row from <PC> with its source.
  ```

  `<person>` is `any of <a>, <b>` for a word that names several. `<PC>` is "the PC" when no PC is found.
- **Anything else**, bad input and errors included: exit 0, no output.
- **Usage**: `dmc labels` or `--help` prints the help; another subcommand, or an argument after `check`, is a one-line
  error with exit 2.
