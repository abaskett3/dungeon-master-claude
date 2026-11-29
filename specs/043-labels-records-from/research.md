# Research: The label backtest reads the campaigns from an audited copy

## R1. Where the backtest reads a campaign

- **Decision**: pass the campaigns' folder to `LabelSet.Build` in `LabelBacktest.Collect`, and keep `Place(dmc, …)` on
  `--folder`.
- **Rationale**: `Collect` calls `LabelSet.Build(dmc, campaign)` once a campaign (`src/Dmc.SlipTest/LabelBacktest.cs`,
  in `Collect`). `Build` reads the records of `adventures/<campaign>` and of the campaigns it continues
  (`RecordIndex.Earlier(dmcFolder, campaign)`), and the PCs' texts (`src/Dmc.Cli/Labels/LabelSet.cs:60-84`).
  `MetWords.Read` reads the session logs of `labels.Folders`, the folders `Build` chose (`src/Dmc.Cli/Labels/MetWords.cs:58-63`).
  So one argument moves the records, the PCs' sheets and the session logs together, as the spec's clarification asks.
  `Place` decides the campaign from the log's working folder and checks that the campaign exists in `--folder`
  (`LabelBacktest.cs`, `Place`). The logs name paths in `--folder`, so it stays there.
- **Alternatives considered**: reading only `records/` from the copy and the session logs from `--folder`. That needs a
  change to `LabelSet` or `MetWords` in `dmc` for a developer tool. The session logs are the same in both folders
  (checked 2026-11-29 with `diff -rq` of `story/`: only `canon.md` and `dm-notes.md` differ), so it would give the same
  flags for more code.

## R2. The work folder's guard

- **Decision**: call `Folders.GuardWrite(<flags.tsv>, recordsFrom, claudeHome)` as well, when `--records-from` is given.
- **Rationale**: `GuardWrite` refuses a path inside a folder or inside that folder's Claude Code project folder
  (`src/Dmc.SlipTest/Folders.cs:54-59`). The copy is a DMC folder, and `D:\Claude\dm-036` has its own project folder
  (`~/.claude/projects/D--Claude-dm-036`, from the audit sittings). Both hold play.
- **Alternatives considered**: none; the spec 039 rule covers any folder that holds play.

## R3. The summary lines

- **Decision**: after the `held out:` line, write `campaigns read from: <full path>` and `records: today's, not as they
  were at each edit (spec 039 research R4)`.
- **Rationale**: `labels-score` reads only the line whose key is `eligible unflagged edits, held out`
  (`LabelBacktest.cs`, `Score`), so new lines change no score. The lines come before the counts, which are written in
  key order, so they never sort among them.
- **Alternatives considered**: a line only with the option. The records are today's in every run (spec 039 research
  R4), so both lines are always written.
