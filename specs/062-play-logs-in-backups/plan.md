# Plan 062: a campaign's play logs in its backups (issue #353)

## Goal and done line

**Goal.** Every `dmc campaign backup` ZIP also holds the campaign's Claude Code play logs. `close` does the same, checks them, then removes the originals. `restore` of an ordinary backup puts missing logs back.

**Done when** (tests in `tests/Dmc.Tests/Campaign/`, with a fake `CLAUDE_CONFIG_DIR`):

1. A backup holds, under `play-logs/`, each session of the campaign: `projects/<s>.jsonl`, `projects/<s>/**` (subagents), `file-history/<s>/**`, each with size and SHA-256 in the manifest.
2. Campaigns A and B played in turns in one DMC folder: A's backup holds A's sessions only.
3. `close --yes` checks the logs, writes the mark, then removes the originals, except a session that also wrote to another open campaign and any log written in the last 10 minutes.
4. A failed write or check removes nothing. A failed removal leaves the campaign closed and says how many logs stay.
5. `restore --yes` writes each log the backup holds that is missing or shorter on disk; it removes none.
6. `import`, `verify`, `compare`, `sequel --start` and `recall` give the same results with logs as without. Format 1 backups still read.

## The changes, file by file

- `src/Dmc.Cli/Campaign/Manifest.cs:53-62`: optional `PlayLogs` (`List<FileEntry>?`, not `required`, so format 1 manifests deserialise; the summary at `:29` amended). `CurrentFormatVersion` 1 to 2 (`:35`). An archive with logs is written as 2, one without as 1, so a plain export still opens in an older `dmc`, which refuses a 2 at `ExportSummary.cs:317`.
- `src/Dmc.Cli/Digest/LogFolder.cs:17-22`: split out `Config(environment)` (the `CLAUDE_CONFIG_DIR` or `~/.claude` base) so `file-history/` is found beside `projects/`.
- `src/Dmc.Cli/Campaign/PlayLogs.cs` (new):
  - `Find(root, name)`: reads each `*.jsonl` in `LogFolder.Default(root)` and its `subagents/`, line by line with `System.Text.Json`. A session belongs to a campaign if a `Write`, `Edit`, `MultiEdit` or `NotebookEdit` call has a `file_path` under `<root>/adventures/<campaign>/`; one that wrote to none belongs to the campaign it `Read` most, if at least 20 reads and 5 times the next. Paths are normalised before comparing: both separators, case ignored on Windows, the Git Bash `/d/...` drive form (in `cwd` 8,382 times in the maintainer's logs) turned into `D:\...`, relative ones resolved against `cwd`. It records each file's length then. `Digest/Session.cs:389` keeps only a file's base name, so it cannot be reused.
  - `Hash` then `Add`: the manifest is the first entry (`CampaignExporter.cs:326`), so each file is hashed first and then copied, both exactly the recorded length, streamed, opened with `FileShare.ReadWrite | FileShare.Delete` (a live log opened so in a test on 2026-12-10). Never whole in memory (campaign files are `byte[]`, `CampaignExporter.cs:35`).
  - `Check(summary)`: re-reads each `play-logs/` entry, streamed, against its size and hash.
  - `Remove(sessions)` and `PutBack(summary)`, each path joined with `ArchivePaths.Combine` (`ArchivePaths.cs:84`).
- `src/Dmc.Cli/Campaign/CampaignExporter.cs:111-161, 314-350`: `Export` gains `withLogs`, true from `Backup` (`:63`) and `ClosingBackup` (`:79`) only; `Write` adds the logs after the campaign entries. `dmc campaign export` carries none.
- `src/Dmc.Cli/Calendar/CalendarApply.cs:74, 196`: passes `withLogs: false`. Its backup is taken before a calendar change and its new closing pair is for a campaign already closed, whose logs are in its first closing backup. Its whole-file `ReadAllBytes` hash (`:203`) is unchanged, since its ZIPs stay small.
- `src/Dmc.Cli/Campaign/ExportSummary.cs`: `ReadManifest` (`:320-324`) checks each `PlayLogs` entry with `IsSane`; `CheckPaths` (`:383`) runs `ArchivePaths.Refusal` on each and gives logs their own cap (16 GiB), apart from the campaign's 1 GiB (`:51`); `CheckEntries` (`:441`) also expects `play-logs/` + each path. `ReadCampaign` (`:125`) is unchanged: it reads `Manifest.Files` only, so `verify`, `compare`, restore's plan and `sequel` (`SequelDigest.cs:151`) never load logs, and `ExtractCampaign` (`CampaignImporter.cs:114`) never writes one into a campaign.
- `src/Dmc.Cli/Campaign/CampaignBackup.cs:39-40`: `PlayLogs.Check` after `ReadCampaign`; a failure removes the backup as now (`:44-48`). Pruning (`:51-62`) unchanged.
- `src/Dmc.Cli/Campaign/CampaignCloser.cs:107-108`: `check backup` also runs `PlayLogs.Check`. The `exports/` copy needs no log check: its whole-file hash equals the checked backup's (`:118`). The removal runs after the `try` (`:101-144`), so its failure never undoes the close, and is not in `Steps` (`:25`), so `CloseFailureTests` keep their steps. `ClosePlan` gains `Logs` and `Removed`.
- `src/Dmc.Cli/Campaign/CampaignRestorer.cs:62, 164-166`: `PutBack` after the rename into place; a failure is a line, not a failed restore.
- Lines (`CampaignCommand.cs:293, 349-350`, `CampaignRestorer.cs:62`): `backed up X: N files and L play logs to ...`; `would close X: ... and L play logs (R removed from Claude Code's folder)`; `closed X: ...; removed R play logs`, or `...; could not remove K play logs: they stay in Claude Code's folder`; `restored X ...; put back P play logs`. All still start `backed up` / `closed`, and the backup's file name stays in the line `dmc-migrate-campaign` reads (`SKILL.md:46`), so `dmc-close-campaign/SKILL.md:52-54` takes a failed removal as `closed ...`. Logs left after it are not removed later.

## The simpler way considered

Logs in a folder beside `backups/`, topped up: smaller, but the maintainer chose the ZIP (#353). Writes-only matching: misses the two resumes that wrote nothing; the fallback is about 15 lines, kept.

## Cost (Development 1)

0 bytes in `kit/dm-rules.md` and every kit skill; no kit file changes; about 6 tokens more in a line read once a migration or close. `dmc size` unchanged. Measured 2026-12-10 on the maintainer's log folder (409 files, 1,056 MB): ZIP 555 MB, written in 15 s, entries re-hashed in 3 s, whole-file hash 0.5 s; the issue's 30% was for the largest logs alone. Within the Bash tool's 2 minute default (unverified for players' settings). Disk: up to 3 counted backups (`BackupFolder.cs:36`) and a closing pair, about 2.8 GB for such a campaign. Pruning unchanged.

## Migration (Development 2)

None: campaign files do not change, backups gain an optional section.

## Install (Development 3)

No new step or dependency.

## Tests and documents

`BackupTests`, `ClosingBackupTests`, `CampaignCloseTests`, `RestoreTests`, `ExportBackupsTests`, `CampaignRoundTripTests`, calendar tests (no logs), new `PlayLogsTests` (writes, two campaigns, reads fallback, both separators, `/d/` form, relative paths, subagents, a growing file, a crafted path).

Documents: `.docs/campaign-files.md`, `.docs/dmc-reference.md`, `.docs/user-guide.md`, `.docs/decisions.md`, `.docs/roadmap.md`; `.claude/skills/review-transcript/SKILL.md:19` one line: a closed campaign's logs are in its closing backup's `play-logs/`; extract and pass `dmc digest --logs`.

## Decisions taken

- Format 2 only with logs (above).
- Protect logs written in the last 10 minutes rather than look up the running session: it also covers another open session. Unverified that Claude Code exposes the session id to a Bash command. A close run outside Claude Code within 10 minutes of play keeps that log.
- File history goes with its session.
- Out of scope: sessions started from a subfolder (another `projects/` folder), and campaigns closed before this change (rorns-landing, the-silver-egg), whose logs stay in Claude Code's folder and `D:\Claude\log-archive`.

## Left for the maintainer

1. The read fallback (20 reads, 5 times the next). Recommend keep.
2. An older `dmc` cannot open a backup with logs. Recommend accept: `dmc update` is one step.
3. About 2.8 GB of backups for a long campaign. Recommend accept, pruning unchanged.
