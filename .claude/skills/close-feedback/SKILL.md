---
name: close-feedback
description: Move the feedback entries in a DMC folder's feedback/ along their closing statuses (filed, released, fixed), and record an outcome the user gives for an entry. It reviews nothing, finds no causes and files no issues. Use when the user asks to close feedback, update feedback statuses, or mark entries filed, released or fixed.
---

# Close feedback

This is toolkit work, not play: drop the DM role. Spoilers in entries are fine here.

The entries are in `feedback/` of a DMC folder, not of this repository. Take the folder's path from the user's request; without one, run `dmc folder`, which prints the DMC folder on this computer (if it fails, ask the user where it is). The entries' template is `kit/templates/feedback.md`.

This skill edits only an entry's status and Worker notes, a line in a `player-options.md` the user names, and a stopgap option line. Deciding what an open entry needs (its cause, the change, the issue) is triage, done outside this skill as `.docs/feedback-triage.md` says.

## 1. Record the outcomes the user gives

When the user names entries and their outcome (`filed #N`, `moved to player options`, `not a toolkit problem: <why>`, `held: adds words`), write it. Set the status line to the outcome, except `held: adds words`, which stays `open`. Under Worker notes write one short line: the cause's kind if the user gave it, and what was decided, with the issue or PR number; never the diff or the wording. For `moved to player options`, write the preference the user agreed as one line (never the incident) in the `player-options.md` they name.

## 2. Move the closing statuses

Grep `^status: (filed|released|fixed in PR)` in `feedback/` and read each file. "Fixed" means the slip stopped, not that a change was made (issue #267):

- `filed #N` stays until its PR has merged and a release holds the change. Find the PR: N itself when N is a pull request; otherwise the issue must be closed as completed (`gh api repos/{owner}/{repo}/issues/N`, `state` and `state_reason`), and the PR is the merged one in its timeline (`gh api "repos/{owner}/{repo}/issues/N/timeline?per_page=100"`, a `cross-referenced` event whose `source.issue.pull_request.merged_at` is set) whose body says `Closes #N`. A PR that only mentions #N, says `Part of #N` or reverts it does not count. Take its `merge_commit_sha` from `gh api repos/{owner}/{repo}/pulls/<pr>`, then `git fetch --tags origin` and `git tag --contains <sha>`. Then set `released in X.Y.Z`, the first such release.
- `released in X.Y.Z` (or an older `fixed in PR #N`, read as released in the first release after that PR) becomes `fixed in X.Y.Z: no case in N play turns` when the story sessions played on that release or later have at least 300 play turns, as `review-transcript` § 7 counts them, and none of them has a case of the entry's fault. A session counts by the `dmc` version on its § 7 line, or by its date after the release's when the version is not recorded. Zero cases in 300 turns puts the fault below 1 in 100 turns with 95% confidence (3 ÷ 300). With fewer turns, or the turns not yet counted, it stays released: say how many turns there are.
- An entry whose fault came back is `open` again; `dmc-record-feedback` and `review-transcript` set that, not this skill.

Remove any stopgap option line that an older entry names under Done in play once its fix has shipped (`dmc-record-feedback` no longer writes them).

## 3. Report

One line per entry changed: its file, the old status and the new. Then the entries left as they were, each with why (no release yet, N of 300 turns). Never delete an entry file: a closed status is the record.
