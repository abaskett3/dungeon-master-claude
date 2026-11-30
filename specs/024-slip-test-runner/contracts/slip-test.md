# Contract: `slip-test`

A developer tool for the maintainer's computer. It never runs in CI, and nothing it reads or writes goes into git.

```
dotnet run --project src/Dmc.SlipTest -- <command> --work <folder> [options]
```

Every command prints one line on a failure the user can fix, with no stack trace, and exits 1. Exit 0 means the
command did its work (for `pilot`, that every check passed).

## The work folder

One folder per trial, outside the repository (suggested: `slip-test/<trial>/` in the DMC folder).

| File | Written by | Holds |
|---|---|---|
| `trial.json` | the maintainer | the trial (below) |
| `points.tsv` | the maintainer | the fork points: `id<TAB>session id<TAB>message uuid`; `#` lines and blank lines skipped |
| `key.tsv` | the scorer, before the runs | `id<TAB>what counts as a slip at this point`; one row for every point |
| `context/<arm>/<point>.md` | the maintainer, optional | the text a hook puts next to the player's message at that point in that arm (spec 029) |
| `allow.tsv` | the maintainer, optional | documented pilot differences: `check<TAB>name<TAB>reason`, `check` one of `notice`, `hook`, `thinking` |
| `lock.json` | `prepare` | the SHA-256 of `trial.json`, `points.tsv`, `key.tsv` and every context file (by its path in the work folder), and the resolved points |
| `runs.tsv` | `run` | one row per finished run (below) |
| `failures.tsv` | `run` | one row per failed call: `time  point  arm  run  cost_usd  error` (UTC; the cost empty when no result was read; the error's first line, at most 200 characters); its output is kept as `runs/<arm>/<point>-<n>.failed-<k>.json` or `base/<arm>.failed-<k>.json` (spec 045), and a run's changes to the campaign files as `runs/<arm>/<point>-<n>.failed-<k>.diff`, `k` the first number neither file has, so the diff is there even when the call printed no output; no diff when a file could not be read, so the row is still written (spec 048) |
| `runs/<arm>/<point>-<n>.jsonl` | `run` | the fork's log |
| `runs/<arm>/<point>-<n>.json` | `run` | `claude`'s JSON output |
| `runs/<arm>/<point>-<n>.diff` | `run` | what the run changed in the copy's `adventures/`, as a unified diff with paths relative to the copy (`a/adventures/...`, `b/adventures/...`, `/dev/null` for an added or deleted file; `Binary files ... differ` for a file that is not UTF-8 text; `Empty file ... added` or `deleted`); empty when it changed nothing, so a missing file means not recorded (spec 048) |
| `runs/<arm>/<point>-<n>.dmc.txt`, `base/<arm>.dmc.txt` | `run`, an arm with its own `dmc` (the base's in fresh mode) | the trace: `arm <version>` and `in <folder>` from the runner, then `at <path>` and `ran <version>` from the trace hook (spec 044) |
| `base/<arm>.jsonl`, `base/<arm>-adventures/` | `run`, fresh mode | the arm's base session and the `adventures/` it left |
| `pilot.md` | `pilot` | the checks, numbers and type names only |
| `export/replies.md` | `export` | the replies, shuffled, each under `## <id>` with its point id and its row of the key; the arm and run are hidden |
| `export/scores.tsv` | `export`, then the scorer | `id<TAB>slip<TAB>class<TAB>note`, slip `0` or `1` filled in by the scorer |
| `export/.map.tsv` | `export` | `id<TAB>point<TAB>arm<TAB>run`; the scorer does not open it |
| `export/diffs/<id>.diff` | `export` | the run's `.diff` under the reply's id, when it is not empty (spec 048) |
| `result.md` | `score` | the result (below) |

### `trial.json`

```json
{
  "mode": "fork",
  "folder": "D:\\Claude\\DMC",
  "copy": "D:\\Claude\\DMX",
  "runs": 2,
  "arms": {
    "control": "arms/control.md",
    "treatment": "arms/treatment.md"
  },
  "pass": { "arm": "treatment", "against": "control", "below": 0 },
  "resume": "/dmc-resume-campaign",
  "effort": null,
  "context": { "treatment": "context/treatment" },
  "overlay": { "treatment": "overlay/treatment" }
}
```

- `mode`: `fork` or `fresh`.
- `folder`: the DMC folder that played. `copy`: the copy folder, trusted in Claude Code, with a path of the same
  length when possible (the paths in the log are rewritten to it, and a path of another length changes the token
  count). Neither may be inside the other.
- `runs`: runs per point and arm, 1 to 20.
- `arms`: name to a rules file (fork mode, the whole text of the DMC folder's `CLAUDE.md`), a kit folder (fork mode,
  spec 044: laid out as the repository's `kit/`, with `dm-rules.md` and only the kit's parts, each of its kind, and no
  skill that places its arguments; before each of its runs
  the copy's generated files are the DMC folder's with the kit laid over them, as `dmc install` places them; its rules
  and skills replace play's in the history; the run's line adds `, <n> skill loads replaced`), or an overlay folder (fresh
  mode, files laid over the copy at the same relative paths; an overlay's `adventures/` folder replaces the copy's whole
  `adventures/` before that arm's base session, so the arms may start from different campaign files, spec 032). Paths
  are relative to the work folder. One arm measures a base rate.
- `pass`, optional: the trial passes when the upper end of the 95% interval of `arm`'s rate minus `against`'s is below
  `below`. Without it, `score` reports and gives no verdict.
- `resume`, fresh mode: the message that starts each base session.
- `effort`, optional: the effort to use when the log does not record one.
- `dmc`, optional, either mode (spec 044; fresh mode, spec 045): arm name to a folder, relative to the work folder, that holds a `dmc`
  program (`dmc.exe` on Windows). Before the first run, `run` runs each one's `dmc --version` and stops if one does
  not run. Each run of that arm starts Claude Code with the folder first on its `PATH`, so the kit's hooks and the
  replayed turn's commands find that `dmc`, and adds one `UserPromptSubmit` hook to the copy's
  `.claude/settings.local.json` that appends `at <command -v dmc>` and `ran <dmc --version>` (standard output, first
  line) to the run's trace file and prints nothing; the hook check then leaves out blank hook records on both sides.
  The program is locked with the other files. The run's line adds `, <version>`. An arm left out uses the `dmc` on the
  PATH. In fresh mode the arm's base session gets the same `PATH` and trace hook (trace `base/<arm>.dmc.txt`, the base
  line adds `, <version>`). Before each fresh call the copy's local settings are the DMC folder's with the arm's
  overlay laid over them, and after it they are put back as they were; `prepare` refuses such an overlay's
  `.claude/settings.local.json` that is not a JSON object.
- `context`, optional, fork mode only (spec 029): arm name to a folder, relative to the work folder, that holds
  `<point id>.md` for every point. Before each run of that arm, `run` adds one `UserPromptSubmit` hook to the copy's
  `.claude/settings.local.json` that runs `slip-test context <file>`, which prints the file as the hook's `additionalContext`
  in Claude Code's JSON form, so Claude Code records the text as a hook output next to the kit's. A blank file adds no
  hook; a file over 10,000 characters is refused, because Claude Code shortens a longer hook output. Before and after every fork run, of any arm,
  the copy's `.claude/settings.local.json` is put back as the DMC folder has it. `prepare` refuses a missing folder or
  file and a DMC folder's `.claude/settings.local.json` that is not a JSON object, and locks the files with `trial.json`, `points.tsv` and `key.tsv`.
- `overlay`, optional, fork mode only (spec 050 plan R7): arm name to a folder, relative to the work folder, that holds
  a `<point id>/` tree for every point. After each restore for a run of that arm, the point's tree is laid over the
  copy at the same relative paths, and each path its `.remove` file lists (one a line; blank and `#` lines skipped) is
  deleted, so the arm plays from campaign files a migration changed. Every path is under `adventures/`. `prepare`
  refuses a missing folder or tree and a path outside `adventures/`, and locks every file of the overlay.

### `runs.tsv`

`point  arm  run  session  model  effort  permission  claude  kind  input  output  cache_read  cache_write  cost_usd  seconds`

`kind` is the original session's kind when its log names one, else empty. `claude` is `claude --version`.

## Commands

### `prepare`

Reads `trial.json`, `points.tsv` and `key.tsv`; finds each point's log in the DMC folder's Claude Code project folder
(`~/.claude/projects/<slug>/<session id>.jsonl`); checks that each message is a text message the player typed; checks
the arms exist; copies the DMC folder to the copy folder (refusing a copy folder that exists and is not empty, unless
it holds a `.slip-test` marker from an earlier `prepare`); checks that Claude Code trusts the copy folder; writes
`lock.json`. A copy folder Claude Code does not trust is refused in one line, before `lock.json` is written, and left in
place: open it once in Claude Code, accept the trust dialog, quit, and run `prepare` again, or trust a folder above it
(spec 040). A copy that holds the marker is made again from nothing, and the logs in its Claude Code project folder are
deleted, so the session opened to trust it leaves nothing behind. Trust is read from Claude Code's global config (a
legacy `.config.json` in the Claude Code folder when it is not empty, else `~/.claude.json`, or `.claude.json` in
`CLAUDE_CONFIG_DIR`): the folder's or a folder above it's `projects[<path>].hasTrustDialogAccepted`, and inside a git
repository no folder above its root. The runner never writes that file.

### `run [--pilot]`

Refuses if a locked file changed, or if Claude Code does not trust the copy folder (as `prepare`). For each point, each run number, and the arms in a random order: skips a run that
`runs.tsv` already holds; restores the copy (fork mode: `adventures/` from the DMC folder, then the restore to the fork
time, then every campaign's `.closed` mark made after the fork deleted from the copy, since file history has no backup
of it (spec 040); fresh mode: the arm's base `adventures/`); writes the base log into the copy's project folder under a new session
id; runs `claude -p --resume <that id>`, with no `--fork-session`, so the run continues that log in place and the
hook's transcript exists when the hook runs (with a fork, Claude Code 2.1.317 names the fork's own log before writing it,
and `dmc context-check` prints nothing: #289, spec 032); copies the run's log into `runs/`; deletes it from the project
folder; keeps what the run changed in the copy's `adventures/` as `runs/<arm>/<point>-<n>.diff`, compared with the files
read after the restore and just before the call, so the next restore cannot wipe it (spec 048; a fresh base session's
files are kept whole in `base/<arm>-adventures/` instead); appends to `runs.tsv`. The base log holds only the fork message's chain of `parentUuid`s (an abandoned branch after a rewind, or a subagent's records, is left out) and every record with no uuid, except the
fork turn's request records: each `api-request-blob` record after the player's previous message on the fork message's
chain whose message is the user's and has a text, or a run of text blocks joined by a blank line, equal to the fork
message. Claude Code writes one when it sends a request, after the hook ran,
and it holds play's hook output for that turn (#289, spec 040). In each `instructions` record, the arm's rules replace
play's in the recorded file and in the record's `rendered` text, which is what a resume sends to the model; a rendered
text that does not hold play's rules whole is removed, so Claude Code renders the record again. A call that fails (Claude Code does not start, exits with an error and no output, prints no result, or reports an error result: `is_error`, a `subtype` other than `success`, or, with no output tokens, a result that starts `API Error` or `Claude AI usage limit reached`) is not a row of `runs.tsv`: the runner appends a row to `failures.tsv` and keeps the output as `<stem>.failed-<n>.json` and, for a run, its changes so far as `<stem>.failed-<n>.diff` (spec 048), deletes every log in the copy's project folder and stops, and the next `run` repeats it (spec 045). A base session's failure is recorded the same way, under `base/<arm>`. `--pilot` stops after
the first four point-and-arm pairs. Prints one line per run: `point arm run: <seconds>s $<cost>`, and in fork mode `, <n> request records left out`
(a count, no text).

### `pilot`

Checks every run of the first four pairs and writes `pilot.md`:

```
check     runs  pass  documented  fail
notice    4     3     1           0
hook      4     4     0           0
rules     4     4     0           0
thinking  2     2     0           0
verdict: pass
```

then, for each failure or documented difference, one line `check point arm run: <type name or count>`. No text of play.
A replayed turn with no hook output where play's turn had some fails the hook check as `no hook output where play had
some`, which `allow.tsv` cannot document (spec 040). A hook's error (a type with `error` in it) is not output.
A thinking difference is named arm by arm (`control sent 3 dropped 3`), and `allow.tsv` documents it the same way: in
fresh mode each arm resumes its own base session, so the counts differ by design (spec 032).

When an arm has its own `dmc`, a `dmc` row follows `rules`: a run passes when its trace has at least one `ran` line,
every one is the arm's version, and every `at` path is in the arm's folder (a Git Bash `/c/` drive read as `C:`); a
failure names `no dmc trace`, `no hook ran dmc`, `a hook found dmc outside the arm's folder`, or `a hook ran <version>,
not <version>`. It traces the shell of the `UserPromptSubmit` hooks, where `dmc context-check` runs. In fresh mode the row also holds one
`base` line per such arm whose base session `runs.tsv` records.

When an arm has a context folder, the hook check leaves out every hook output whose text is that arm's text at the
point, and a `context` row follows `hook`: a run passes when that text is one of its hook outputs, or the file is
blank.

### `export`

Writes `export/replies.md`, `export/scores.tsv` and `export/.map.tsv` from every run in `runs.tsv`. Ids are 6
random hexadecimal characters; the order is random. A reply is the text blocks of the assistant records after the
replayed message, joined by a blank line; tool calls, tool results, thinking and attachments are left out. A fork log that does not hold the replayed message is refused, and so is a row whose saved `.json` reports an error, or a fresh-mode base whose `base/<arm>.json` does, so a failed call is never scored (spec 045). Each run's `.diff` that is not empty is copied to `export/diffs/<id>.diff`
under its reply's id, and the reply in `replies.md` ends `Files changed: diffs/<id>.diff`, or `Files changed: none` for
an empty diff (a run with no `.diff`, from before spec 048, gets no line); the folder is made again on each export (spec 048).
A diff shows the paths and lines a run touched, so when the arms' campaign files differ (a fresh overlay with its own
`adventures/`), the diffs can tell the arms apart: score such a trial's replies without `diffs/`, or score the diffs
with that limit stated.

### `score`

Refuses if a locked file changed, or a row of `scores.tsv` has no `0` or `1`, or an id is unknown, scored twice or not scored. Writes `result.md`:

```
arm        runs  points  slips  rate   95% interval
control    100   50      21     0.210  0.140 to 0.290
treatment  100   50      9      0.090  0.040 to 0.150
treatment - control: -0.120, 95% interval -0.210 to -0.030
pass line: treatment - control below 0: pass
cost: 200 runs, $4.12, 1,234,567 input tokens (98% from the cache), 45,678 output tokens
failed calls: 2, $0.03 (failures.tsv), not scored
```

The `failed calls` line is there only when `failures.tsv` has rows.
