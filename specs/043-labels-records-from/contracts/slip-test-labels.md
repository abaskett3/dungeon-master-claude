# Contract: `slip-test labels --records-from`

This changes `specs/039-dm-labels/contracts/slip-test-labels.md` (spec 039, frozen) in two places. Everything else in
that contract stands.

```
dotnet run --project src/Dmc.SlipTest -- labels --folder <DMC folder> [--records-from <DMC folder>] --work <work folder> [--since yyyy-MM-dd] [--sample N] [--check N] [--seed N]
```

## `--records-from`

Optional. It names the DMC folder each campaign is read from: the campaign's records, its PCs' sheets and its session
logs, and those of the campaigns it continues. The Claude Code logs, the session kinds, the held-out days and the
campaign and file of each edit still come from `--folder`. Without it, the campaigns are read from `--folder`.

Refused in one line, with nothing written:

- `--records-from` is not a DMC folder, or is empty or malformed: `slip-test: <folder> is not a DMC folder`. The same
  holds for `--folder`.
- The work folder is inside it or inside its Claude Code project folder: the same refusal as for `--folder`, which
  names the folder: `slip-test: refused to write <path>: it is inside <folder> or its Claude Code logs`.
- `--records-from` with no value, or with `labels-score`: the usage line.

A campaign that `--folder` has and the campaigns' folder lacks, or has without `records/`, counts its edits under
`watched edits in a campaign with no records`, as before. A campaign that only the campaigns' folder has is checked:
an edit is placed when its campaign is in either folder.

## `summary.txt`

Two lines follow the `held out:` line and come before the counts, in every run:

```
campaigns read from: <the campaigns' folder, full path>
records: today's, not as they were at each edit (spec 039 research R4)
```

`labels-score` reads the summary as before.
