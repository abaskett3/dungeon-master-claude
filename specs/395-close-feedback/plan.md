# Plan 395: `review-feedback` becomes `close-feedback`

Issue #398. Branch `claude/project-thread-o2vadc` (the cloud session's branch; see Decisions).

## Goal and done

Goal: the local developer skill only moves feedback entries along their statuses. Triage (preference test, cause and kind, report, issues and PRs) moves to the maintainer's Claude project, following a developer document.

Done when:
- `.claude/skills/close-feedback/SKILL.md` exists (about 3.5 KB) and `.claude/skills/review-feedback/` does not.
- The skill has no preference test, cause kinds, change report, `gh issue` or `gh pr`.
- The triage rules the skill held (today's §§ 3-7) live in `.docs/feedback-triage.md`, with their substance unchanged.
- No live file names `review-feedback`: `git grep -l review-feedback -- ':!specs' ':!.docs/decisions.md' ':!.docs/roadmap.md'` prints nothing. Records in `specs/`, past entries in `decisions.md` and the done rows of `roadmap.md` (:30,84,86,87,107,111) stay as history.
- `dotnet test --filter "FullyQualifiedName~Toolkit"` passes.

## Changes

1. **`.claude/skills/review-feedback/SKILL.md` → `.claude/skills/close-feedback/SKILL.md`** (`git mv`, then rewrite, 10,438 → 3,671 bytes). Kept: the folder lookup (:10), today's § 2 status moves word for word (:22-23), the stopgap removal (:73) and "never delete an entry file" (:74). Today's § 1 grep (:16) narrows to `^status: (filed|released|fixed in PR)`, since open entries are triage's. New § 1: record an outcome the user gives for named entries (`filed #N`, `moved to player options` with its one-line preference, `not a toolkit problem: <why>`, `held: adds words` which leaves the status `open`), as today's § 3 (:28) and § 7 (:72) write them. For `filed #N`: the merged PR from `gh api repos/{owner}/{repo}/issues/N/timeline` (the issue closed as completed, and a `cross-referenced` event whose PR has `merged_at` and says `Closes #N`; review fix), its `merge_commit_sha` from `gh api repos/{owner}/{repo}/pulls/<pr>`, and `git tag --contains` it. This replaces `gh issue list` (:20), so no skill matches `\bgh (issue|pr)\b`. The draft says what it edits: an entry's status and Worker notes, a `player-options.md` line for `moved to player options`, and a stopgap option line. New § 3: a short report of each status changed or left, with why. Removed: §§ 3-7 (:26-74) except the lines kept above.
2. **New `.docs/feedback-triage.md`** (about 7 KB), listed in `.docs/README.md`'s table (:7-16): today's checks of open entries against `git log` (:20), the reopened-entry note (:24) and §§ 3-7 (:26-74) as a procedure for whoever triages (the maintainer with Claude in a project, or a local session asked to), and the one home of the four kinds (#266), the "Held: adds words" rule (#343), the preference test and the migration rule for a fix that changes a campaign file's shape. Today's § 4 commands (`dmc feedback trace`, `dmc digest`) stay, noted as run where the DMC folder is. It ends by handing the outcome to `close-feedback` § 1.
3. **`kit/templates/feedback.md:12,53`**: `review-feedback` → `close-feedback` (the status comment; and the Worker notes comment).
4. **`kit/skills/dmc-record-feedback/SKILL.md:8`**: "A worker acts on the entries later with `review-feedback`." → "The toolkit's maintainer acts on the entries later."
5. **`.claude/skills/review-transcript/SKILL.md:3,10,104,112`**: "review-feedback does that" (:3,10) → the triage document; :104 "`review-feedback` § 2" → "`close-feedback` § 2"; :112 points at `.docs/feedback-triage.md`.
6. **`src/Dmc.Cli/Commands/FolderCommand.cs:6`** (doc comment) and **`.docs/dmc-reference.md:1307`**: name `close-feedback`.
7. **Tests.** `ToolkitTests.cs:762` (data row path), `:938` (sorted names: `build-change, close-feedback, plan-change, review-transcript`), `:1082-1092` (close-feedback: `dmc folder`, `kit/`; `--folder` stays a review-transcript check), `:1101-1113` (`ReviewFeedbackNamesTheKindOfEachCause` reads `.docs/feedback-triage.md`, renamed `TriageNamesTheKindOfEachCause`), `:1118,1125` (the template string becomes "close-feedback reads it as released", and the doc comment names close-feedback), `:1133-1137` (read from close-feedback; the grep assertion becomes `^status: (filed|released|fixed in PR)`), `:1251-1261` (`OnlyReviewFeedbackTunesDmc` → `NoSkillFilesIssuesOrPullRequests`: no exemption, doc comment and message updated; review-transcript names the triage document). `:1293`: the `review-` prefix skip in `PathsNamedInThePromptsExist` also covers `close-feedback`, the developer skill that reads a DMC folder. `MigrationPromptTests.cs:102-104` reads `.docs/feedback-triage.md`. `InstallTests.cs:193`: `.claude/skills/close-feedback`.
8. **Documents.** README.md:70,207,224; `.docs/architecture.md:12,18,30`; `.docs/development.md:18,83,165,177,178` (:83's test table: the review skills and the `gh issue` guard) (the feedback bullets point at `feedback-triage.md` as the rule's home and name the two steps); `.docs/campaign-files.md:402,406` (the trace is read first by triage); `.docs/user-guide.md:289,293` (triage with Claude in a project or a session on a clone, then `/close-feedback` on the computer that has the DMC folder); `.docs/product-overview.md:40`; `.docs/roadmap.md` (new row); `.docs/decisions.md` (new entry: decision, reason "the maintainer triages with Claude in a project", what it replaces, naming the entries it amends at :198, :398 (the tuning exception) and :939 (the four kinds)). `.claude/settings.json` is unchanged: `dmc digest *` and `dmc feedback trace *` are still used by review-transcript (:19,29,106).

## The simpler way considered

- **Keep the name and cut the steps.** The user asked for `close-feedback`; the old name says it reviews, which it no longer does.
- **Drop the triage rules with the steps.** But #266's kinds and #343's hold are standing rulings the project's Claude needs; a `.docs/` file costs play nothing.
- **A close-only mode in the old skill.** Two jobs in one skill; the user asked for one.

## Cost (Development 1)

Play: `kit/skills/dmc-record-feedback/SKILL.md` -7 bytes (the line in item 4); `kit/templates/feedback.md` -2 bytes; `kit/dm-rules.md` 0. Neither is in the resume (`dmc-resume-campaign` reads no template or other skill; unverified by `dmc size`, which the build runs to confirm). Developer skills are not loaded in play: `close-feedback` -7.3 KB against `review-feedback`; `review-transcript` about +20 bytes. `.docs/feedback-triage.md` +7 KB, read only when triaging.

## Install, state and player (Development 3, Core 1, Core 2)

No install or update step, no state file, nothing new in play.

## Migration (Development 2)

None. The template's change is in two comments; entries already written keep the old comment, which no step reads. Statuses and fields are unchanged, so every existing entry is valid. Players get the template with `dmc update`.

## Tests and documents

Tests: item 7, then the Toolkit class and `InstallTests`, after a publish. Documents: item 8 and the XML docs of the changed tests.

## Decisions taken

- Open entries are not listed by `close-feedback`: deciding what an open entry needs is triage.
- `close-feedback` keeps writing an outcome the user gives (`filed #N` and the rest), because the project's Claude cannot write to the DMC folder on the user's computer, and that is part of closing.
- Issue state is read with `gh api`, so the `gh issue`/`gh pr` guard holds for every skill with no exemption.
- Branch: the cloud session may push only `claude/project-thread-o2vadc`, so it is used in place of `395-close-feedback`; the folder keeps 395.

## Decisions for the maintainer

1. **Where the triage rules live.** Recommended: `.docs/feedback-triage.md`, so the project's Claude follows the same kinds and hold; it is not a skill, so a local session does not offer it. Alternative: drop them, leaving #266 and #343 with no home in the repository.
2. **`close-feedback` writes the triage outcome** (`filed #N`, `moved to player options` with the preference line, `not a toolkit problem`, `held: adds words`). Recommended yes: otherwise nothing writes them into the DMC folder.
