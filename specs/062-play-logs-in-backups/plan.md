# Plan 062: backups in exports/, with play logs (issue #353)

## Goal and done line

**Goal.** A campaign's backups leave its folder for `exports/backups/<campaign>/`, so `adventures/` holds only campaign files. The closing backup is written once, there. A backup holds the campaign's Claude Code play logs when asked (`--play-logs`); the closing backup always does, and `close` then removes the originals. `restore` puts back the logs a backup holds.

**Done when** (tests in `tests/Dmc.Tests/`, fake `CLAUDE_CONFIG_DIR`):

1. Backups, companions (`.accounting.tsv`, `.verified.tsv`, `.migrating`, drafts) and calendar drafts are written and read in `exports/backups/<campaign>/`.
2. Any `dmc` command run in a DMC folder first moves every `adventures/*/backups/` there, open or closed, with one line; an IO failure stops the command.
3. `close --yes` writes one closing backup. A sequel, `verify` and `compare` find a closing backup in the new folder, under another campaign's name there (`import --as`), or in `exports/` (before this change).
4. `backup --play-logs` holds, under `play-logs/`, each session of the campaign (`projects/<s>.jsonl`, `projects/<s>/**`, `file-history/<s>/**`) with sizes and SHA-256; without it, none. A and B played in turns: A's holds A's only.
5. `close --yes` checks the logs, writes the mark, then removes the originals, except a session that also wrote to another open campaign or has any file written in the last 10 minutes. A failed removal leaves it closed and says how many stay.
6. `restore --yes` writes each `.jsonl` that is missing or shorter on disk and each other log file that is missing; it removes none.
7. `import`, `verify`, `compare`, `sequel --start`, `recall` give the same results with logs as without; format 1 backups read.

## The changes

**Where backups live.**
- `BackupFolder.cs:71`: `Of(campaignFolder)` becomes `<DMC folder>/exports/backups/<campaign>`. Its 16 callers (`git grep "BackupFolder.Of("`) follow, except restore: `Apply` drops the backups move and its `backups-moved` step (`CampaignRestorer.cs:124-137`), since backups are no longer in the campaign; `Recover` (`:218-226`) keeps the old staged path for restores interrupted before.
- `BackupFolder.MoveLegacy(root)` (new, about 25 lines): for each campaign with `backups/`, moves each file into the new folder (made first), never over an existing one, then removes the empty folder. Run once at the start of every command that resolves a DMC folder (`DmcFolder.Require`, `DmcFolder.cs:34`), so no entry point is missed (calendar, records drafts, sequel, export, import included). It is the one write a closed campaign allows: `backups/` is not a campaign file (`CampaignFiles.cs:14-21`).
- `ClosingPath` (`BackupFolder.cs:235-244`) and `SequelDigest.cs:141-144` look in `Of(campaign)`, then `exports/backups/*/<file>`, then `exports/<file>`. When none has it, `sequel` says where to put it: `<other>'s closing backup <file> is missing: copy it to exports/backups/<other>/ and run this again`.
- `CampaignCloser.cs:25, 85-125`: steps `copy` and `check copy` go; `CloseFailureTests` (looping `Steps`) lose two. `CalendarApply.cs:71, 188-203` the same.
- Every message and help text naming `backups/` (`git grep -n "backups/" -- src`) names the new folder.
- `kit/templates/adventures.gitignore:24-26`: the backup lines go.

**Play logs.**
- `Manifest.cs:53-62`: optional `PlayLogs` (`List<FileEntry>?`, not `required`, so format 1 deserialises; `:29` amended); `CurrentFormatVersion` 2 (`:35`), written only with logs, so an older `dmc` says "made by a newer dmc" (`ExportSummary.cs:353`).
- `LogFolder.cs:17-22`: split out `Config(environment)` to find `file-history/`.
- `PlayLogs.cs` (new): `Find(root, name)` reads each `*.jsonl` in `LogFolder.Default(root)` and `subagents/`, line by line. A session is the campaign's if a `Write`, `Edit`, `MultiEdit` or `NotebookEdit` `file_path` is under `<root>/adventures/<campaign>/`; one that wrote to none is the campaign it `Read` most, if 20 reads and 5 times the next. Paths normalised: both separators, case ignored on Windows, Git Bash `/d/...` (common in `cwd`), relative ones against `cwd`. `Digest/Session.cs:389` keeps base names only, so not reused. Lengths are fixed at `Find`; each file is hashed, then copied, both that length, streamed, `FileShare.ReadWrite | Delete`, since the manifest is the first entry (`CampaignExporter.cs:326`). `Check`, `Remove`, `PutBack` (`ArchivePaths.Combine`, `ArchivePaths.cs:84`).
- `CampaignExporter.cs:63, 79, 111-161, 314-350`: `withLogs` from `backup --play-logs` and `close`; `export` and `CalendarApply` pass false.
- `ExportSummary.cs`: `ReadManifest` (`:320-324`) checks each `PlayLogs` entry with `IsSane`; `CheckPaths` (`:383`) runs `ArchivePaths.Refusal` and a 16 GiB cap apart from the 1 GiB (`:51`); `CheckEntries` (`:441`) expects `play-logs/` and each path. `ReadCampaign` (`:125`) reads `Manifest.Files` only, so `verify`, `compare`, restore's plan, `sequel` (`SequelDigest.cs:151`) and `ExtractCampaign` (`CampaignImporter.cs:114`) never touch logs.
- `CampaignBackup.cs:39-40`, `CampaignCloser.cs:107-108`: `PlayLogs.Check` after `ReadCampaign`. Removal runs after the close's `try` (`:101-144`), not as a step.
- `CampaignArguments.cs`: `--play-logs` for `backup`.
- Lines: `backed up X: N files and L play logs to ...`; `would close X: ... (R play logs to remove)`; `closed X: ...; removed R play logs` or `...; could not remove K play logs: they stay in Claude Code's folder`; `restored ...; put back P play logs`; `moved X's backups to exports/backups/X/`. Each keeps its first word and the backup's file name.

**Kit.** `dmc-migrate-campaign/SKILL.md:16, 47` and `kit/migrations/012-harptos-calendar.md:47`: the new folder (about +10 bytes in all). `dmc-close-campaign/SKILL.md:9`: "with a copy in `exports/`" goes (about -24). `dmc-new-campaign/SKILL.md:51`: `` `backups/`, `` goes (about -13). No skill offers `--play-logs`: the player asks, and DMC finds it in `dmc campaign backup --help`.

## The simpler way considered

Logs beside the ZIP, topped up: the maintainer chose the ZIP (#353). A kit migration to move `backups/`: the migrate skill backs up into the folder being moved, and closed campaigns are never migrated; one `MoveLegacy` at start is smaller and reaches every command.

## Cost (Development 1)

`kit/dm-rules.md` 0 bytes; skills and migration 012 about -27 bytes in all. `dmc size` unchanged. Output lines about 6 tokens longer, read at a migration or close; the move line shows once. Measured 2026-12-10 on the maintainer's log folder (409 files, 1,056 MB): ZIP 555 MB, 15 s to write, 3 s to check. `close` scans the logs twice (plan, then `--yes`). Closing backup written once (was twice). The slip test was dropped (#343, spec 059), so none is run.

## Migration (Development 2)

No standard change: `backups/` is not a campaign file; `MoveLegacy` moves it.

## Install (Development 3)

No new step or dependency; install writes nothing under `adventures/` or `exports/`.

## Tests and documents

Changed: every test that names `backups/` (`git grep -l backups -- tests`, 28 files, prompt tests included). New: `PlayLogsTests`, `MoveLegacyTests`. Documents: `.docs/campaign-files.md`, `architecture.md`, `product-overview.md`, `dmc-reference.md`, `user-guide.md`, `roadmap.md`; `decisions.md:849` (the gitignore decision) replaced; `.claude/skills/review-transcript/SKILL.md:19` (a closed campaign's logs are in its first closing backup).

## Decisions taken

- Format 2 only with logs. The 10-minute guard is per session (unverified that Claude Code gives a Bash command its session id). File history goes with its session.
- Out of scope: sessions started from a subfolder; logs of campaigns closed before this change (rorns-landing, the-silver-egg), which stay in Claude Code's folder and `D:\Claude\log-archive`.

## Left for the maintainer

1. Accepted 2026-12-11: the closing backup leaves git (`adventures.gitignore:24`); a sequel that cannot find it says where to copy it.
2. Old `exports/<campaign>_closed_*.zip` copies stay. Recommend leave them.
3. The read fallback (20 reads, 5 times the next). Recommend keep.
