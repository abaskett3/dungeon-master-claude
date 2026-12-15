# Plan 392: no code review in CI; the build workflow reviews again after a merge (#392)

## Goal and done line

Remove the Claude code review that runs on every pull request, and keep the one review the workflow already runs, adding a second one when a merge changes the code. Done when the issue's "Done when" list holds and CI's two `dotnet` checks pass.

## Measured

- The CI review is `.github/workflows/claude-code-review.yml` (job `claude-review`), run on `opened`, `synchronize`, `ready_for_review` and `reopened` (`:8-9`).
- The workflow's review: `CLAUDE.md:16` (once, on the finished PR) and `.claude/skills/build-change/SKILL.md:16` (step 6, which also checks the CI review's findings).
- `/build-change` merges `origin/main` and never rebases a pushed branch (`SKILL.md:12`), so code changes after the review come from a merge or a conflict fix.
- `ToolkitTests.CiReviewCitesItsClaims` (`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:799`) reads the workflow and fails without it.
- The `main` ruleset requires `claude-review` (`gh api repos/abaskett3/dungeon-master-claude/rulesets/25800996`). A required check that never reports blocks the merge (`.docs/development.md` § CI, Required checks).

## Changes

1. Delete `.github/workflows/claude-code-review.yml`.
2. Delete `ToolkitTests.CiReviewCitesItsClaims`.
3. `CLAUDE.md` § Review: review again if a merge of `origin/main` or a conflict fix changes the PR's code; no review runs in CI.
4. `/build-change`: step 6 drops "the CI review's"; a new step 7 reviews again after such a merge; Stop becomes step 8.
5. `.docs/development.md`: § CI drops `claude-review` from the required checks and replaces the workflow's paragraph with one line saying it was removed; § Git and pull requests and § Planning a change say the same as `CLAUDE.md`.
6. `.docs/roadmap.md`: a row for this change; the Copilot row is dropped; the spec 034 row notes the removal. `.docs/decisions.md`: an entry, and a superseded line on the Copilot entry.

Not in the PR: the maintainer removes `claude-review` from the `main` ruleset's required checks, before merging.

## Simpler way considered

Keep the CI review and skip the workflow's own: rejected, since the workflow's review is run where the fixes are made and checked, and the CI review cost tokens on every push. Leaving the workflow file but disabling its trigger: rejected, it leaves a dead file and still needs the ruleset change.

## Cost

`kit/dm-rules.md` 0 bytes; no kit file. `CLAUDE.md` +122 bytes (toolkit sessions only). Migration: none.

## Tests

The toolkit tests (`ToolkitTests`) on the changed `CLAUDE.md` and skill; the full suite in CI.

## Decisions

Taken: the trigger is a merge or conflict fix that changes code, not documents only, since the review is of code. Left for the maintainer: the ruleset change.
