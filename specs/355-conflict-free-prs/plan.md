# Plan 355: PRs that do not conflict with each other (issue #355)

Numbered by the rule proposed here. The current rule (`.claude/skills/plan-change/SKILL.md:12`) gives 338 today, because the stale branch `337-calendar-generalization` (`git ls-remote --heads origin`) matches `NNN-*`.

## Goal and done line

Two PRs planned and built from the same `main` merge in either order with no hand-resolved conflict in `specs/`, the `kit/dm-rules.md` byte cap or the decision log. For the roadmap, a conflict is resolved by a plain `git merge origin/main` with no hand edits.

Done when:
1. `/plan-change N` names its folder and branch `<N>-<short-name>`, with no search for a free number.
2. No PR edits a shared constant to change the byte cap. The test checks the file's size against a baseline plus the per-change budget files.
3. A new decision goes in its own file under `.docs/decisions/`.
4. Checked during the build: two scratch branches from one `main`, each adding a plan folder, a budget file, a decision file and a roadmap row, merge in both orders. `git merge-tree` reports no conflict, and the roadmap is resolved through union.

Limit: GitHub's merge check ignores `merge=union` ([discussion](https://github.com/orgs/community/discussions/9288)), so a roadmap clash still shows on GitHub until a `git merge origin/main` is pushed (maintainer question 2).

## Evidence

I replayed the 214 merges on `main` since 2026-10-01 with `git merge-tree --write-tree --name-only` on each merge's parents. Conflicted files: `.docs/roadmap.md` 23, `.docs/decisions.md` 23, `.docs/architecture.md` 4, `ToolkitTests.cs` 3, and every other file 2 or fewer.

The roadmap conflicts are two rows appended at the same place in § Status by area (for example, the merge `b9d7d59`: the 058 row against the 062 row).

## Changes, file by file

1. **Plan number = issue number.**
   - `.claude/skills/plan-change/SKILL.md:12` step 2: the folder and branch are `<N>-<short-name>`, where N is the issue number. The search across main, PRs and branches goes.
   - If the same issue is planned again (after a revert, say), the plan reuses its folder and says what changed.
   - `.docs/development.md:165` holds the rule (Development 6), and the skill points to it.
   - Branches stay named by plan, so the flow kept when #346 was reverted by #347 does not change.
   - No collision with the record: the existing folders are `specs/001`–`062` (`ls specs`), and every open issue is #182 or higher (`gh api .../issues?state=open`).
2. **The byte cap as a baseline plus per-change budgets.**
   - In `tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1396-1414`, `DmRulesBytesAllowed` (31,282) becomes `DmRulesBytesBaseline`, frozen. Its doc comment keeps the history up to now and says it is closed.
   - The test asserts that the bytes equal the baseline plus the sum of every `specs/*/dm-rules-budget` file. Each file holds one signed integer and nothing else, and a malformed file fails the test, naming it. Equality, not `<=` (`:1427`), so a shrink must be counted too.
   - The file has no extension, so `.github/ci/needs-tests.sh` (the `*)` case) runs the tests for a PR that changes only a budget.
   - The reason for a budget goes in the change's decision file, not in the budget file.
   - A change with no plan (feedback tuning, `.docs/development.md:167`) still has an issue, because the kit changes only on its own issue (`.claude/skills/review-feedback/SKILL.md:58`). It puts its budget in `specs/<issue>-<name>/dm-rules-budget`, a folder with no `plan.md`.
   - `DmRulesLines` (210, `:1394`) stays a constant: only spec 055 changed it.
3. **One file per change in `.docs/decisions/`.**
   - The file is `.docs/decisions/<issue>-<short-name>.md`, holding the change's `##` entries in the existing format: Date, Decision, Reason, Source, and Cost, Migration or Limits where they apply (`.docs/decisions.md:1440-1447`).
   - A change with no issue (a documentation correction, `:168`) records no decision, since it changes no rule.
   - `.docs/decisions.md:3` says the log ends at this change and later decisions are in the folder. Old entries stay where they are, because code cites them by title (`src/Dmc.Cli/Size/Budgets.cs:9`).
   - Pointers to update: `CLAUDE.md:14`; `.docs/development.md:144,171`; `.docs/README.md:15`; the skills `plan-change:11` (read the folder too), `build-change:12`, `review-transcript:161`; `.docs/constitution.md:152` (question 3).
   - `PathsNamedInThePromptsExist` (`ToolkitTests.cs:1251-1276`) will need the folder, which this PR's own decision file creates.
4. **The roadmap merges by union.**
   - `.gitattributes` gets `.docs/roadmap.md merge=union`, with a comment saying why.
   - `.docs/roadmap.md:3` drops "Status is as of 2026-12-10". Union would keep both of two edits to it (16 so far, `git log -L3,3`).
   - `.docs/development.md` § Git and pull requests gets a note: GitHub ignores union, and after a merge you check the table for a duplicate row. Union keeps both versions of a row edited on one side next to a row appended on the other, such as "In review" flipping to "Done".

## The simpler way considered (Development 8)

- **`merge=union` on `decisions.md` as well, with nothing else.** This is one line, but GitHub still reports the conflict, and union cannot fix the cap or plan numbers.
- **The budget written in `plan.md` and read with a pattern.** This ties a test to a free-text record that is written before the size is measured.
- **A number taken at merge.** This needs a rename after review, which is what we are removing.

## Cost (Development 1)

0 bytes, no kit file changes; `dmc size` is unaffected.

Developer files:
- `CLAUDE.md:14`, loaded in every developer session: about +20 bytes ("`.docs/decisions/`" for "`.docs/decisions.md`").
- `plan-change`: about −100 bytes (3,034 now).
- `build-change`: about +100 bytes (2,273 now).
- `review-transcript`: about +10 bytes.

All under the 4 KB skill test (`ToolkitTests.cs:984`).

## Migration and install (Development 2, 3)

None: no campaign, template or kit file changes, and nothing ships in `dmc`.

## Tests and documents

- **Tests.** The cap test is rewritten as above. A new test covers the budget parser on a string: a bad value fails with its path.
- **Documents:** the pointers in change 3, `.docs/development.md` (§ Planning a change, § Git and pull requests, and § Writing prompts on the budget file), `.docs/roadmap.md` (line 3, and a row), `.gitattributes`, and `.docs/decisions/355-conflict-free-prs.md`.

## Decisions taken

- **Issue numbers.** They are unique on GitHub, and `/plan-change` already takes one as input.
- **Old decisions stay in `decisions.md`.** Moving 1,447 lines would break every citation by title.
- **`architecture.md` (4 conflicts) is left alone.** Its conflicts are edits to shared lines.
- **The migration numbers in `kit/migrations/` are left as they are.** They are a separate rule (`.docs/development.md` § Changing a campaign-file standard).

## For the maintainer

1. **Open PRs when this merges.**
   - #354 adds a `decisions.md` entry and a roadmap row (`gh api .../pulls/354/files`). It should move the entry to `.docs/decisions/256-<name>.md` in its next merge of main.
   - Any PR open then has no union attribute on its side, so its first merge of main can still conflict on the roadmap once (checked in a scratch repo).
   - Recommendation: accept this one-time cost. The build lists the affected PRs.
2. **The roadmap on GitHub.** Union fixes local merges only. To stop GitHub flagging roadmap conflicts too, the "In review" rows would have to stop being written by PRs. For example, a change's row could be added only by a documentation correction after it merges. Recommendation: union now, and decide the row rule separately, since it changes what the roadmap tracks.
3. **Constitution, Governance (`.docs/constitution.md:152`).** It says `.docs/decisions.md` records an amendment. Recommendation: a PATCH to 6.0.1 that says "the decision log (`.docs/decisions.md`, then `.docs/decisions/`)". An amendment needs your word, so this PR applies it only if you say yes here.
