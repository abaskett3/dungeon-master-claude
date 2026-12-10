# Plan 057: delete workflow artifacts older than 7 days, nightly (#340)

## Goal and done line

The goal is that no workflow artifact of this repository is kept more than about 7 days, so stored artifacts stay at about one week of runs instead of 90 days of them. On 2026-12-10 the account's Actions storage was full and PR #339's release builds failed. What the sweep guarantees is the age bound, not that storage never fills: the artifacts of the last 7 days total 1,606,130,176 bytes (sum of `size_in_bytes` over the listing), and the account's quota is unverified (`gh api users/abaskett3` is refused here; the repository is private, `gh api repos/abaskett3/dungeon-master-claude --jq .visibility`). Done when:

1. `.github/workflows/clean-artifacts.yml` exists and runs on a nightly `schedule` and on `workflow_dispatch`.
2. A run deletes every unexpired artifact created more than 7 days (168 hours) before the run starts, and none newer, and logs how many it deleted and their total size in bytes.
3. The workflow's token has `actions: write` and no other permission.
4. `.docs/development.md`, `.docs/releases.md`, `.docs/roadmap.md` and `.docs/decisions.md` name the workflow.

## Where the artifacts come from

Only `release.yml` uploads artifacts: `actions/upload-artifact` at `.github/workflows/release.yml:290` (`dmc-<rid>`, one per platform, four in all) and `:324` (`dry-run-release`). Neither sets `retention-days`, so the repository default applies: every artifact listed by `gh api repos/abaskett3/dungeon-master-claude/actions/artifacts` on 2026-12-10 has `expires_at` 90 days after `created_at`. A run uploads about 21-22 MB per archive and 87 MB for the dry-run bundle, about 170 MB a run. `tests.yml`, `claude.yml` and `claude-code-review.yml` upload nothing (`grep -n upload-artifact .github/workflows/*.yml` finds only the two lines above).

## Changes

**A. New `.github/workflows/clean-artifacts.yml`**, with a header comment:
- `on: schedule: - cron: "17 3 * * *"` (03:17 UTC, off the busy hour) and `workflow_dispatch:`.
- `permissions: actions: write` at the top level, nothing else, so `contents` and the rest are `none`.
- One job on `ubuntu-latest`, `timeout-minutes: 15`, no checkout. One `run` step with `GH_TOKEN: ${{ github.token }}`, using the `gh` that is on the runner image:
  1. Work out the cutoff: `cutoff=$(date -u -d '7 days ago' +%s)`. `gh --jq` takes no `--arg`, so the shell puts the number into a double-quoted filter.
  2. List first, then delete: `gh api --paginate "repos/$GITHUB_REPOSITORY/actions/artifacts?per_page=100" --jq` selecting `.expired | not` and `(.created_at | fromdateiso8601) < cutoff`, printing `id size name` lines to a temporary file. Listing everything before the first delete keeps the pages from shifting under the loop; the listing is not in `created_at` order, so paging while deleting would skip artifacts.
  3. `gh api -X DELETE "repos/$GITHUB_REPOSITORY/actions/artifacts/$id" </dev/null` for each, then one line: `Deleted N artifacts, B bytes. Already gone: G. Failed: F.`
  - `set -euo pipefail`: a failed list fails the run; a failed delete is logged, the loop goes on, and the run fails at the end, so a broken run is visible in the Actions tab without one bad artifact blocking the rest (changed in the build, after review). Counters are written `n=$((n + 1))`, not `((n++))`, which exits under `-e` when n is 0. A 404 (expired or deleted since the listing) counts as already gone.

**B. Documents**
- `.docs/development.md:23` (the `.github/workflows/` row): add `clean-artifacts.yml` (deletes artifacts older than 7 days, nightly).
- `.docs/releases.md:91` (dry run artifacts), `:84` (approve the environment) and `:114` (signing by hand, which downloads the run's `dmc-*` artifacts): download, approve or sign within a week of the run. This goes beyond the issue's done line, because of the window under Limits.
- The rule's one home is the workflow (Development 6), with its reason in `decisions.md`. `releases.md` and `development.md` say artifacts are deleted "after a week, by `clean-artifacts.yml`" and link to the decision entry rather than restate the rule.
- `.docs/roadmap.md`: a row for #340.
- `.docs/decisions.md`: an entry, "Workflow artifacts are deleted after 7 days", with the reason and the numbers above.

## The simpler way considered (Development 8)

`retention-days: 7` on the two `upload-artifact` steps (`release.yml:290`, `:324`) is three lines and needs no new workflow; so is lowering the repository's retention setting in Settings > Actions. Both only change artifacts uploaded after the change: the ones already stored keep their 90 days. The maintainer asked for the nightly sweep, which covers every workflow and everything already stored, so this plan builds that. It adds one file of about 40 lines, no script under `.github/ci/` (the step is a single list-and-delete with nothing to unit test), and no input such as a dry-run switch or a configurable age.

## Cost (Development 1)

0 bytes, no kit file changes. Nothing reaches a DMC folder or the `dmc` binary; `dmc size` is unchanged. Each nightly run costs about one Actions minute against the private repository's allowance (unverified; GitHub bills a Linux job by the minute, rounded up).

## Migration and slip test

No migration: no template or campaign file changes (Development 2). No slip test: the change is a CI workflow that play does not call (`CLAUDE.md` § Slip test).

## Tests

- No toolkit test: no test reads a workflow's schedule or permissions (`ToolkitTests.cs:753` reads `tests.yml` for its paths and steps, `:1365` reads `release.yml` only for old script names); the workflow is checked by running it.
- Before the PR: run the list step's `gh api ... --jq` locally against this repository and check the ids and the total it prints against the full listing (list only; nothing is deleted from here). Check the YAML with `actionlint` if it can be installed, or with a YAML parser otherwise.
- `tests.yml` runs its full build and tests on the PR, because `.github/ci/needs-tests.sh` treats a `.yml` file as code (`.github/ci/needs-tests.sh:21`, `*) code=true`); the change cannot break them.
- A scheduled or manual workflow runs only from the default branch, so the first real run is after the merge: the maintainer starts it once from the Actions tab (`Clean old artifacts` > Run workflow) and checks the log line and that the listing then holds nothing older than 7 days.

## Decisions taken

- **7 days, measured from `created_at`.** The issue's number; `updated_at` would let an artifact live on if something touched it.
- **Every artifact, from every workflow and branch, including a release tag's.** A published release holds its files as release assets (`.docs/releases.md`), so its build artifacts are not needed after the run. Nothing is kept by name.
- **Expired artifacts are skipped**; a failed delete other than 404 fails the run at the end, and the next night retries.

## Limits

- A tag's `publish` job downloads the `dmc-*` artifacts its `build` jobs uploaded (`release.yml:350-354`) after the maintainer approves the environment `release`. An approval left for more than 7 days would find them deleted; the run would fail, and the fix is to re-run the whole workflow. The by-hand signing in `.docs/releases.md:114` has the same 7-day window. Both are documented (B); neither is guarded in code.
- The account's storage figure is recalculated by GitHub some hours after deletion (unverified: GitHub's docs say storage use is updated every 6 to 12 hours), so a run frees space for the next day, not the next minute.

## Decisions left for the maintainer

- **Also set `retention-days: 7` in `release.yml`?** Recommendation: no, not in this change. It gives the same 7-day bound the sweep gives, so it would not lower the peak (about 1.6 GB on 2026-12-10), and changing `release.yml` starts a release dry run on the PR (`release.yml` lists itself under its `pull_request` paths, `.github/workflows/release.yml:32`), which uploads another 170 MB. If storage is still tight after a week, the lever is a shorter age (for example 3 days) or smaller dry-run uploads, not retention-days.
