# Releases

This document is for the maintainer who cuts a `dmc` release, and for anyone who needs to know how players get `dmc`, how a release is trusted, and what to do when a release goes wrong.

## How `dmc` reaches players

Players never build `dmc`. A release is published on GitHub from a tag, and players get it two ways:

- **The install line** (first install). The README gives one line per system, which downloads `tools/install.ps1` or `tools/install.sh` from the latest release. The script picks the archive for the computer, downloads it and the release's `SHA256SUMS.txt`, checks the archive against both that list and the `digest` GitHub's releases API reports for it, unpacks it into a temporary folder, checks that the new `dmc` runs, and hands over to `dmc install`, which installs the program and writes the player's DMC folder.
- **`dmc update`** (every later change). It reads the latest release, checks the signature of `SHA256SUMS.txt` against the public keys built into `dmc`, checks the archive against the signed list and the API's digest, swaps the program in place, and has the new program rewrite the generated files of every DMC folder.

```
tag dmc-vX.Y.Z on main -> release.yml builds, installs and checks every archive
                       -> you approve the environment "release" -> the list is signed, the draft is made and published
                       -> players: the install line, or dmc update
```

The generated files (the rules, skills, settings and templates) are inside `dmc`, so a change to `kit/` reaches players only with a release, and a refresh of their DMC folder (`dmc update`, or the refresh `dmc play` does before it starts).

## Platforms

| Runtime identifier | Built on | Archive |
|---|---|---|
| `win-x64` | `windows-latest` | `dmc-vX.Y.Z-win-x64.zip` |
| `win-arm64` | `windows-11-arm` | `dmc-vX.Y.Z-win-arm64.zip` |
| `linux-x64` | `ubuntu-22.04` | `dmc-vX.Y.Z-linux-x64.tar.gz` |
| `linux-arm64` | `ubuntu-22.04-arm` | `dmc-vX.Y.Z-linux-arm64.tar.gz` |

Each is built with Native AOT on its own platform's runner, since AOT does not cross-compile between operating systems. Linux is built on Ubuntu 22.04, the oldest Ubuntu runner GitHub offers, because an AOT binary runs only on the same or a newer Linux than it was built on, and building on a newer system could raise the glibc it needs. Ubuntu 22.04 ships glibc 2.35, but the floor for players is glibc 2.34: the newest glibc symbol version that `dmc` and its native libraries actually use, as measured in issue #3's Phase 0 spike. macOS is not built: releases up to `dmc-v0.1.4` have an `osx-arm64` archive, and it stays on those releases, but no later release has one. Each archive holds four files at the top level and no folder: `dmc` (`dmc.exe`) and the native libraries for SkiaSharp, HarfBuzzSharp and PDFium.

A release carries eight files: the four archives, `SHA256SUMS.txt` (the SHA-256 of each archive), `SHA256SUMS.txt.sig` (its signature) and the install scripts `install.ps1` and `install.sh`.

## How a release is trusted

Two measures are layered (research R16 of `specs/003-separate-player-install/`, and [decisions.md](decisions.md)):

1. **Immutable releases, published only after you approve.** The publish job runs in the GitHub environment `release`, which waits for you. It creates the release as a draft, attaches every file, checks the draft holds exactly the eight files, and only then publishes it, so the release locks (its files and tag cannot be changed) with everything in place. Every download is checked against the SHA-256 GitHub reports for it and against `SHA256SUMS.txt`.
2. **A signed checksum list.** `SHA256SUMS.txt` is signed with the project's private key, which exists only as the secret `DMC_RELEASE_SIGNING_KEY` of that environment. `dmc update` verifies the signature with two public keys built into `dmc` and installs nothing otherwise, so a whole new bad release published with a stolen token or account is refused, as long as the private key is not taken too. An old release served as the latest is refused too: `dmc update` only moves forward.

The install line cannot check the signature (it comes from the same release as everything it would check, and a `dmc` it downloaded cannot vouch for itself). The first install rests on HTTPS, immutable releases and the two hash checks, as almost every scripted installer does.

## Release keys

The keys are two ECDSA P-256 key pairs, the active one and a backup. Make them once, on your own machine (the commands are the same for the backup, with its own name):

```
openssl ecparam -name prime256v1 -genkey -noout -out active.pem
openssl ec -in active.pem -pubout -out active.pub.pem
openssl ecparam -name prime256v1 -genkey -noout -out backup.pem
openssl ec -in backup.pem -pubout -out backup.pub.pem
```

- **The public keys** (`active.pub.pem`, `backup.pub.pem`) go into `src/Dmc.Cli/Install/ReleaseKeys.cs`, in the constants `ActivePublicKey` and `BackupPublicKey`: the whole PEM, header and footer lines included, every line indented as far as the closing quotes. They are public; they are part of the source. `ReleaseKeysTests` fails unless both are real, distinct P-256 keys.
- **The active private key** (`active.pem`) goes into the environment `release` as the secret `DMC_RELEASE_SIGNING_KEY` (the whole file, as text) and nowhere else. Then delete the local copy, or keep it only where you keep secrets.
- **The backup private key** (`backup.pem`) is kept offline, by you, and never uploaded anywhere. It exists only for the recovery below.

Never paste a private key into a chat, an issue, a pull request or a commit. The publish job checks that the key in the secret is one of the two public keys written in `ReleaseKeys.cs` before it publishes anything, so a mismatched secret fails the job, not the players.

## Once per repository

These settings are the maintainer's alone; the workflow cannot make them.

1. **The environment `release`.** Settings → Environments → New environment, named `release`. Add yourself as a required reviewer, and add the secret `DMC_RELEASE_SIGNING_KEY` (the active private key). Without the environment's protection the publish job would run unattended: check that the job waits for you the first time.
2. **Immutable releases.** Settings → General → Releases → "Enable release immutability". The publish job reports whether the release it published is immutable, and warns when it is not.
3. **Rulesets.** Settings → Rules → Rulesets: one that protects `main` (changes through a pull request, no force pushes, no deletion), and one that protects the tags `dmc-v*` (only you may create them; no updates, no deletion).
4. **Two-factor sign-in** on your GitHub account.

## Cutting a release

1. **Merge what the release should contain** into `main`, with CI green. Nothing in the repository holds the version; the project file stays at `0.0.0-dev`.
2. **Tag a commit of `main` and push the tag:**

   ```
   git fetch origin
   git tag dmc-vX.Y.Z origin/main
   git push origin dmc-vX.Y.Z
   ```

   The tag must be `dmc-v` followed by three numbers, on a commit that is on `main`. Pushing a tag is the only thing that publishes a release, and it is the maintainer's call.
3. **The workflow runs** (`.github/workflows/release.yml`):
   - `prepare` checks the tag's form and that it is on `main`, and takes the version from the tag.
   - `build`, once per platform: publishes with `-p:PublishAot=true -p:Version=X.Y.Z`, packs the four files (failing if there are not exactly four), writes the archive's SHA-256, then installs that archive with the install line from local assets (`DMC_INSTALL_TEST_ASSETS`) into a temporary DMC folder and home folder: `install.sh` and `install.ps1` under PowerShell 7 on Linux, `install.ps1` under PowerShell 7 and Windows PowerShell 5.1 on Windows. It checks the DMC folder (the generated files, a manifest naming `X.Y.Z`, empty `adventures/`, `feedback/`, `modules/` and `rules/`, nothing else), the installed program (`--version` prints `dmc X.Y.Z`; on Windows its folder is on the user's `Path`; on Linux `~/.local/bin/dmc` is a link), that a refresh straight after the install has nothing to do, and that the installed `dmc` runs `roll`, `map --png` and `pdf render` (so the native libraries came along). It checks that a corrupted archive is refused with no DMC folder made, and that `dmc update`, run on the build, refuses a newer release signed by a throwaway key and one with no signature.
   - `publish` (tags only) waits for your approval of the environment `release`; then signs the checksum list with `.github/release/sign.sh`, creates the draft release, attaches the eight files, checks the draft, publishes it and says whether it is immutable.
4. **Approve the environment.** GitHub emails you; open the run, review the deployment to `release`, and approve it within a week: `publish` downloads the build jobs' artifacts, which `clean-artifacts.yml` deletes after a week. If they are gone, re-run the whole workflow.
5. **Check the release page:** four archives, `SHA256SUMS.txt`, `SHA256SUMS.txt.sig`, `install.ps1`, `install.sh`, marked immutable. Try the install line on a clean folder, and `dmc update` from the previous release.

A prompt change that needs the new `dmc` (a new subcommand, say) should merge only together with its release: merge the change, tag, and approve the release straight away. Until players run `dmc update`, they run the previous release, and a session never runs on rules from another version: `dmc play` refreshes the DMC folder before it starts Claude Code.

### Dry runs

A pull request that changes the release files, `kit/` (what `dmc install` writes, which the build job checks) or the build settings every release build uses (`Directory.Build.props`, `Directory.Packages.props`, `global.json`, `Dmc.Cli.csproj`), or a manual run from the Actions tab (`workflow_dispatch`), runs the same workflow as a dry run with version `0.0.0`: it builds, packs, hashes, installs and checks every archive, and the `dry-run` job signs the checksum list with `sign.sh` using a throwaway key made in the run (never the project's, and the secret is not used). It uploads the archives, the list, the signature and the install scripts as workflow artifacts, but publishes no release. `clean-artifacts.yml` deletes artifacts after a week (see [decisions.md](decisions.md#workflow-artifacts-are-deleted-after-7-days)), so download a dry run's files within a week of the run.

## How the install line and `dmc update` verify

`tools/install.sh` (POSIX `sh`, for `curl ... | sh`; it refuses on macOS, and on Windows tells the player to use the PowerShell line) and `tools/install.ps1` (Windows PowerShell 5.1 or PowerShell 7; under `iex` it never ends the player's session) do the same:

1. **Pick the archive for this computer** (`uname -s` and `-m`, or the machine type from the Windows registry, not from the process).
2. **Download** `SHA256SUMS.txt` from the latest release, find this computer's archive in it, and read that archive's `digest` from `https://api.github.com/repos/abaskett3/dungeon-master-claude/releases/latest`. Then download the archive: HTTPS only, 10 to 15 seconds to connect, no data for 30 seconds ends it, 10 minutes at most.
3. **Check the SHA-256** of the archive against both, before unpacking or running anything. If GitHub's API refuses the request because of its limit for requests without sign-in (60 an hour per address), only the list is checked and one line on stderr says so.
4. **Unpack and run** the new `dmc --version` in a temporary folder, then run its `dmc install` attached to the terminal (with `--path` if given). The temporary folder is removed afterwards.

`dmc update` does the same and more: it refuses a development build and a release that is not newer; it verifies the signature of `SHA256SUMS.txt` with the built-in keys (a missing signature and an invalid one are different errors); it unpacks beside the program (`.update-<random>/`), runs the new `dmc --version`, renames each old file to `*.old` (a running `dmc.exe` can be renamed, not deleted) and moves the new ones in, moving back if anything fails; then it runs the new `dmc refresh --all`. `*.old` and `.update-*` are removed by the next `dmc update`, `install` or `play`. The checks cannot be switched off: no environment variable or setting changes the keys or skips a hash check (the one seam, `DMC_UPDATE_TEST_ASSETS`, changes where a release comes from, not what is checked). The contract is `specs/003-separate-player-install/contracts/dmc-update.md`.

## If the active key is lost or exposed

Existing installations trust the two keys built into the `dmc` they run, so the next release must be signed by a key they trust: the backup key. Do this:

1. **Stop using the active key.** Delete the secret `DMC_RELEASE_SIGNING_KEY` from the environment `release`.
2. **Make a new key pair** with the commands above (call it `new`).
3. **Ship the new keys.** In a pull request, change `ReleaseKeys.cs`: `ActivePublicKey` becomes `new.pub.pem`, `BackupPublicKey` stays `backup.pub.pem` (or becomes a second new pair once the release is out, in a later release signed by `new`). Merge it, and tag the release as usual. The build jobs run; the `publish` job waits for your approval: **reject** it, so that nothing is signed with a missing or wrong secret.
4. **Sign that one release by hand with the backup key**, on the machine that holds it, doing what the `publish` job does, within a week of the tag (`clean-artifacts.yml` deletes the run's artifacts after a week):

   ```
   gh run download <run id> --pattern 'dmc-*' --dir artifacts-run
   mkdir release-files
   cp artifacts-run/*/* release-files/
   bash .github/release/sign.sh release-files /path/to/backup.pem src/Dmc.Cli/Install/ReleaseKeys.cs
   gh release create dmc-vX.Y.Z release-files/*.zip release-files/*.tar.gz release-files/SHA256SUMS.txt release-files/SHA256SUMS.txt.sig tools/install.ps1 tools/install.sh --draft --verify-tag --title "dmc X.Y.Z" --notes "..."
   gh release edit dmc-vX.Y.Z --draft=false --latest
   ```

   Existing installations verify it (they trust the backup key), and they now carry `new` as well.
5. **Go back to normal.** Put `new.pem` in the secret `DMC_RELEASE_SIGNING_KEY`, keep `backup.pem` offline, and sign later releases through the workflow.

If the backup key is lost too, installations that have no key in common with a new release cannot update by `dmc update`: they reinstall with the install line.

## When a release fails

| What failed | What to do |
|---|---|
| `prepare`: the tag is not `dmc-vX.Y.Z`, or not on `main` | Nothing was built or published. Push a correct tag on a commit of `main`. |
| `build` on one platform | Nothing is published unless every build passes. If it was a runner fault, use **Re-run failed jobs**. If the code needs fixing, fix it on `main` through a pull request and release under the next version number rather than moving a pushed tag. |
| `publish`: "The secret DMC_RELEASE_SIGNING_KEY is not set", or `sign:` says the signing key is not one built into dmc | Nothing was published. Fix the secret (the key must be `active.pem`, whose public half is in `ReleaseKeys.cs`) or the keys in `ReleaseKeys.cs`, then **Re-run failed jobs** (a fixed `ReleaseKeys.cs` needs a new tag and a new version number). |
| `publish`: the draft does not hold the eight files | Nothing was published. Use **Re-run all jobs**: the job removes the draft an earlier attempt left and makes a whole one. |
| `publish` failed after the release was published | A published release is immutable and is kept as it is: a re-run does nothing. If it is wrong, release the next version number. |
| `publish` says the release is not immutable | The release is published but not locked: turn on immutable releases (once per repository, above); the next release is locked. |
| `dmc update` says a release "is not signed by the DMC release key" | The list was signed with a key that is not in the `dmc` the player runs. See the recovery above, and do not publish more releases signed with it. |
| Players report `does not match the release's SHA-256 checksums` from the install line, or `does not match the signed checksums` from `dmc update` | Nothing was installed. Check the release's files against `SHA256SUMS.txt`; a release published by the workflow cannot differ, so suspect the download (try again) or a tampered release (see the recovery). |

## History

Releases up to 0.1.4 were pinned by a pull request in `tools/dmc-release.json` and installed by `get-dmc` into a repository's `bin/`; both are gone (issue #67). The install line and `dmc update` take a release from the latest published one, checked by hash and signature.

| Release | Tag on | Published (UTC) | Pinned by | What it contained |
|---|---|---|---|---|
| 0.1.0 | `9e0e007`, the merge of PR #15 | 2026-10-16 | PR #17, merged 2026-10-17 | The first release: `roll`, `context-check`, `map`, `pdf`, `digest list` and `digest digest`, and `play`, from phases 1 to 5 of issue #3. Pinning it was what allowed PR #16 (the switch-over, which deleted the Python scripts) to merge. |
| 0.1.1 | `3ef8280`, the merge of PR #18 | 2026-10-17 | PR #21, merged 2026-10-17 | `dmc digest digest` renamed to `dmc digest show` (PR #18), which the `review-transcript` skill already called; developer builds report `0.0.0-dev` and the toolkit root is found from `artifacts/bin` (PR #20); the stale-binary warning names the `get-dmc` forms that work under any execution policy, and the digest recognises `dmc roll` as a dice roll (PR #16). |
| 0.1.2 | `e312f80`, the merge of PR #25 | 2026-10-17 | PR #26, merged 2026-10-17 | Issue #6 Phase 2: `dmc roll "label:expr@target"` prints a line ready to paste, with hit or miss against an AC (a natural 20 hits, a natural 1 misses) and success or fail against a DC, plus `dmc roll --help`; `live.json` takes `initiative` and `current` and `dmc map` draws the turn order (PR #25). Also the code documentation and its build checks (PR #24). |
| 0.1.3 | `4f00c36`, the merge of PR #37 | 2026-10-17 | PR #41, merged 2026-10-17 | The map is redrawn after each reply by a Stop hook, `dmc redraw` (PR #37); the break alert starts relative to the resume (PR #39); `dmc pdf` output is all or nothing (PR #33); `dmc digest` refuses a log with a bad token count in one error (PR #32). |
| 0.1.4 | `c2f6040`, the merge of PR #154 | 2026-10-23 | PR #155, merged 2026-10-23 | `dmc campaign` export, import and show (PR #120); the Stop hook opens the first map of a fight (PR #69). The last release pinned by a pull request. |
| 0.2.0 | `85909af`, the merge of PR #164 | 2026-10-25 | not pinned | `dmc update` and signed releases with the install line (PR #164); the kit in `kit/` and the DMC folder written by `dmc install`, `refresh`, `folder` and `play` (PR #163); macOS no longer built (PR #159). |
| 0.2.1 | `61a63f2`, the merge of PR #170 | 2026-11-07 | not pinned | The switch-over to the DMC folder (PR #165); knowledge boundaries and arc planning (PR #170). |
| 0.2.2 | `9e668ae`, the merge of PR #173 | 2026-11-10 | not pinned | Declared actions, beat boundaries and lean DM notes (PR #173). |
| 0.3.0 | `36296ff`, the merge of PR #177 | never published | not pinned | Its tag workflow failed on all four platforms, a re-run included; see below. Its changes shipped as 0.3.1. |
| 0.3.1 | `4a58c46`, the merge of PR #184 | 2026-11-10 | not pinned | `dmc size` (PR #175) and the campaign migrations (PR #176), the changes 0.3.0 was to ship. |
| 0.4.0 | `adb0e07`, the merge of PR #220 | 2026-11-15 | not pinned | Image prompts (PRs #185, #186); closing a campaign (PR #190); retrieval over markdown, issue #179, Phases A to D: `dmc lookup` and `dmc recall` (PRs #187, #188), linked campaigns, the sequel import and legacy files (PRs #195 to #197, #199, #200), how `recall` ranks a digest's spine (PR #203) and the fix for issue #202, that a legacy never flows back from a later campaign (PR #204), large modules (PRs #209 to #211), and a slimmer resume with migration 006 (PRs #213, #220). |
| 0.4.1 | `079e059`, the merge of PR #223 | 2026-11-16 | not pinned | "Yes, and" and "no, but" with migration 007 (PR #221); spec 013's gate rolls canon back to a whole read under its 19,000-token limit (PR #223). |
| 0.4.2 | `42d4d0a`, the merge of PR #229 | 2026-11-17 | not pinned | Arcs on a story structure, with migration 008 (PR #228, with its convergence tasks in PR #229). |
| 0.4.3 | `2159a84`, the merge of PR #230 | 2026-11-17 | not pinned | The feedback round of #181, spec 016: the sheet lines of everyone present and an out-of-character line from `dmc context-check`, the Arc plan's flags from `dmc size --arc`, a token's `aura` and a map's `view` in `dmc map`, and clauses in the kit (PR #230). |
| 0.5.0 | `a4b803a`, the merge of PR #322 | 2026-11-30 | not pinned | Per-person records in `records/` (issue #263): who calls whom what and limits (PRs #296, #298, #299), the rest of a sheet as sourced facts and lists (PRs #304, #305) and the pronoun and ordinal fix (PR #321), with migrations 010 and 011; a wardrobe and keepsakes section with migration 009 (PR #287); `dmc sheet` (PRs #288, #292); `dmc campaign compare` (PR #293); git-friendly campaigns (PR #234); real tokens in `dmc size` (PR #277); the break baseline after a typed resume (PR #271); slips counted every session (PR #276); the DM-label check in shadow mode (PRs #309, #319); and kit rules: `dmc` is required (PRs #233, #235), how far a sheet is read (PR #273), shell writes denied (PR #272), an inference is not a fact (PR #306), a module campaign keeps its world (PR #295), and the feedback statuses (PR #282). A minor version, not 0.4.4, for its three migrations and new commands. PR #324 merged after the tag and shipped in 0.5.1. |
| 0.5.1 | `7183d56`, the merge of PR #324 | 2026-11-30 | not pinned | The hook's sheet lines count a sheet read from a record, so a resume on a campaign migrated to records is not shown the sheet lines it has just read again (spec 049, issue #323, PR #324). |
| 0.6.0 | `53f379f`, the merge of PR #330 | 2026-12-05 | not pinned | The Harptos calendar, with a year in DR on every date, `calendar.json` with a weekday reference and `dmc calendar`, and migration 012, which moves a campaign kept in another calendar to Harptos on a change list the player approves (spec 037, PR #330). Its auto-generated notes listed spec 050 (PR #327), which is not in it; the notes were corrected by hand. |
| 0.6.1 | `2e5cc89`, the merge of PR #334 | 2026-12-05 | not pinned | Arc design as narrative, campaign and dungeon frameworks: fronts with grim portents, three clues per secret, the five-room dungeon, with migration 013 (plan 053, PR #334); Spec Kit replaced by `/plan-change` and `/build-change` for toolkit work (PR #333, developer only). |
| 0.7.0 | `e2d24e6`, the merge of PR #354 | 2026-12-11 | not pinned | A DM that drives the story and checks every reply, with the party's words and migration 014 (plan 055, PR #336); a campaign's calendar chosen when it starts (Harptos, Greyhawk or the player's own), with migration 015 (spec 056, PR #339); who knows each secret, `story/secrets.json` and the hook's "does not know" line, with migration 016 (plan 058 phase A, PR #342); a looked-up stat block beats a copy in the DM notes (plan 062, PR #350); a smaller resume (spec 051, PR #354); the label check and `dmc labels` removed (plan 060, PR #349). A minor version, not 0.6.2, for its three migrations, a new campaign file and a removed command. Developer-only changes in the same range: the slip test dropped (PR #348), nightly artifact cleanup (PR #341), local worktrees (PR #352). |
| 0.8.0 | `4f6f7e9`, the merge of PR #361 | 2026-12-11 | not pinned | `dmc campaign check` and the `/dmc-check-campaign` skill, with `Beat:` and `Encounter:` lines in the session log and an encounter defined in `kit/dm-rules.md` (plan 063, PR #363); encounter types and objectives in the new skill `dmc-plan-encounter`, with boss phases, hordes drawn as a zone and encounters tagged on the Arc plan's Mix line (plan 064, PR #366); no first-attack "no, but" in a boss battle or a module's climax (plan 067, PR #368); a feedback entry's trace, written by the `records edited` hook and by `dmc feedback trace` (plan 356, PR #360); the hook's word lines printed once per log part (plan 065, PR #361). A minor version, not 0.7.1, for its two new commands and two new skills; no migration. Developer-only changes in the same range: the test suite cleaned up (PR #365), 0.6.0 to 0.7.0 recorded here (PR #356). |
| 0.9.0 | `d59d516`, the merge of PR #374 | 2026-12-12 | not pinned | Place records in `places/`, with migration 017 (phase A of issue #182, PR #374); hex maps, opt-in beside squares (plan 070, PR #376); an encounter sized for the members who fight (plan 068, PR #372); a sample line about a third person names its listener (plan 069, PR #375). |
| 0.10.0 | `ed08d86`, the merge of PR #380 | 2026-12-13 | not pinned | Backups move to `exports/backups/` and can keep the campaign's play logs (plan 062, PR #362); the map page's side column scrolls on its own (plan 379, PR #380). No migration. |
| 0.11.0 | `fe681c5`, the merge of PR #393 | 2026-12-16 | not pinned | The Stop hook checks DMC's reply for names and pronouns, and returning people get rows, with migration 018 (plan 384, PR #391); the fight map checked against the Combat tracker (plan 383, PR #390); `dmc roll` refuses the player's dice (plan 382, PR #389); the break offer counts growth since the resume (plan 380, PR #388); the resume reads every person and all of canon (plan 381, PR #386); `dmc` copies a sequel's lines (plan 357, PR #378). |
| 0.12.0 | `1336eae`, the merge of PR #399 | 2026-12-18 | not pinned | Promises with no end move to a ledger, with migration 019 (plan 393, PR #394); Party and Sheets tabs on the map page (plan 394, PR #396); fleeing is no longer a lethality tool (PR #397); `review-feedback` becomes `close-feedback` (plan 395, PR #399). |
| 0.13.0 | `facc517`, the merge of PR #402 | 2026-12-20 | not pinned | The map page redesigned: the key and the creatures beside a cropped map, the party in a strip under it (plan 396, PR #402). No migration. |
| 0.14.0 | `423226b`, the merge of PR #407 | 2026-12-22 | not pinned | The old world travels into each sequel, and a long campaign splits by its size, with migration 020 (plan 399, PR #407; the split is taken out again in 0.15.0); `dmc map --measure` names the walls on the line (plan 398, PR #403); directions between places are checked, and places carry into a sequel (phase B of issue #182, plan 397, PR #404). |
| 0.15.0 | `35edd6a`, the merge of PR #414 | 2026-12-24 | not pinned | A homebrew arc has a calendar: dangers and antagonists' moves come on in-world dates, with migration 022 (plan 403, PR #414); nothing leaves the resume to save room, and the split of 0.14.0 is gone, with migration 021 (plan 402, PRs #410 and #412). |

Every published release was built, installed and checked on all platforms by its tag's workflow first (`release.yml`, [How `dmc` reaches players](#how-dmc-reaches-players)). `dmc-v0.3.0` failed it twice, a re-run included, and was never published (below).

**0.3.0 was never published.** The tag `dmc-v0.3.0` (on `36296ff`, the merge of PR #177) failed in `build` on all four platforms, and a re-run failed the same way: PR #176 added `migrations/` to the DMC folder, and the workflow's check of the installed folder still listed the folder without it. `dmc` itself was right; the check was stale. PR #176 had no dry run of the release workflow, because a change under `kit/` did not start one; it does now. The fix is on `main` and the changes shipped as 0.3.1, as [When a release fails](#when-a-release-fails) says: the tag `dmc-v0.3.1` (on `4a58c46`, the merge of PR #184) was published 2026-11-10 at 23:47 UTC, with `dmc size` (PR #175) and the campaign migrations (PR #176).
