# Contract: `slip-test labels` and `labels-score`

```
dotnet run --project src/Dmc.SlipTest -- labels --folder <DMC folder> --work <work folder> [--since yyyy-MM-dd] [--sample N] [--check N] [--seed N]
dotnet run --project src/Dmc.SlipTest -- labels-score --work <work folder>
```

Defaults: `--since 2026-11-18`, `--sample 100`, `--check 60`, `--seed 258`. The work folder must be outside the DMC
folder and its Claude Code project folder, because the sheets quote play.

## `labels`

Reads every `*.jsonl` in `~/.claude/projects/<DMC folder's slug>/`. Leaves out a log whose `sessionKind` is set and is
not `interactive`. A log is held out when its first record's local day is on or after `--since`. For each Edit, Write
and MultiEdit of a watched file (contracts/dmc-labels.md) in a campaign of the DMC folder that has `records/`, it runs
the check with the log up to that call as the session's log and the session logs played before that day.

Writes:

- `flags.tsv`: `id held check log time campaign file tool word persons line real note`, one row a flag. `check` is
  `yes` for every held-out flag when there are at most `--check` of them, else for a seeded random `--check`.
- `sample.tsv`: `id log time campaign file tool added real note`, a seeded random `--sample` of the held-out edits with no
  flag that add a line holding a capitalised word; `added` is the lines the edit adds.
- `summary.txt`: the held-out day and seed, then `key: value` lines: logs read, left out (by kind), held out, before;
  per part, watched edits checked, edits flagged, flags, writes with no original file; eligible unflagged edits, flags
  to check, the sample's size. The same text is printed.

## The hand check

Fill `real` with `yes` or `no`. A flag is real when the word names a person whom the PC had not met by that name at the
time, as the session logs and the Claude Code log up to the edit show. A sampled edit is `yes` when it adds such a name
(a miss). `note` is free.

## `labels-score`

Prints, and writes to `score.txt`:

```
held-out flags to check: <n> (real <r>, not real <f>, unlabelled <u>)
precision: <p>% of <n> (90% interval <low>% to <high>%)
pass line, 80.0% or more real of at least 20 checked flags: pass | fail | undecided: … | not scored: …
misses: <m> of <k> sampled unflagged edits add an unmet name (<share>%, 90% interval …); about <x> of <e> eligible edits (<low> to <high>)
```

The interval is Wilson's. A label other than `yes`, `no` or empty is a one-line error.
