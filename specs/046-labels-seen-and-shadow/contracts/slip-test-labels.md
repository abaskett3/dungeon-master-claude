# Contract: `slip-test labels --shadow` (spec 046 changes to spec 039's and spec 043's contracts)

```
slip-test labels --folder <DMC folder> [--records-from <DMC folder>] [--shadow] --work <folder> [--since yyyy-MM-dd] [--sample N] [--check N] [--seed N]
```

## Always

A session log counts as seen only when its "Played on" day is before the day the edit's play session started, or it
gives no day (spec 039's rule used the edit's day). The check is the one `dmc labels check` runs (spec 046's
`contracts/dmc-labels.md`).

## With `--shadow`

- The DMC folder's `.dmc/labels-shadow.tsv` must exist; else one line, `no shadow log in <path>: …`, exit 1, and
  nothing is written. A file whose first line is not the header is refused the same way.
- A held-out edit's flags are the shadow rows with its log's id and its tool call's id; an edit with none has no flags,
  whatever the replay found. Edits before the held-out day keep the replay's flags (reported apart, as before).
- The sample of unflagged edits is drawn from the held-out edits with no shadow row, as before.
- `summary.txt` adds: `held-out flags from the shadow log: <path>`, `shadow log rows: N`, `shadow log rows of a
  held-out session with no edit in its log: N`, `held-out edits flagged by the replay, not the shadow log: N`, and
  `held-out edits flagged by the shadow log, not the replay: N`.
- `labels-score` is unchanged. `--shadow` with `labels-score` is the usage line.
