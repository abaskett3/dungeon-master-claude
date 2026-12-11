---
name: plan-change
description: Plan one toolkit change from its GitHub issue, have the plan reviewed against the constitution, and post it on the issue for the maintainer's OK. Writes no code.
disable-model-invocation: true
---

# Plan a change

Toolkit work, not play. Input: an issue number. The rule this follows is `.docs/development.md` § Planning a change; the git rules are `CLAUDE.md` § Git and GitHub. Write no code, and change nothing outside the plan's branch.

1. **Read.** The issue and its comments (`gh api repos/{owner}/{repo}/issues/N` and `.../comments`), the issues it links, `.docs/constitution.md`, and the `.docs/decisions.md` entries it touches. Read the code it concerns. Do not delegate the reading.
2. **Number and branch.** NNN is one more than the highest number under `specs/` on `origin/main`, on every open pull request's branch, and in the name of any `NNN-*` branch on `origin` (`git ls-remote --heads origin`). Make the branch `NNN-<short-name>` from an up-to-date `origin/main` as a worktree, as `CLAUDE.md` § Git and GitHub ("Where work happens") says, removing finished worktrees first; then read, write and run everything in the worktree's path, not the main checkout.
3. **Write `specs/NNN-<short-name>/plan.md`**, at most 8 KB, in this order:
   - Goal and done line, from the issue, each testable.
   - The changes, file by file, each claim with a path:line.
   - The simpler way considered, and why this one (Development 8).
   - The cost count Development 1 asks for: bytes added to or removed from `kit/dm-rules.md` and each skill, and `dmc size` where a resume changes. "0 bytes, no kit file changes" when true.
   - The migration, or why none (Development 2).
   - Tests and documents.
   - Decisions taken, each with its reason. Decisions left for the maintainer: only those that change what the player sees or what campaign files hold, go against a past ruling, change scope, cost money, or that the review could not settle.
4. **Review.** Launch one reviewer subagent. Give it the plan's path, the issue number, and this rule: read `.docs/constitution.md` whole, and check the plan against every principle, Development 4 above all (every claim rests on the code: a path:line or a command, or "unverified"); check every path:line in the plan against the code; look for over-building and under-counted cost. It returns findings ranked blocking, major, minor, each with evidence. Do not give it your conclusions.
5. **Revise.** Fix each finding in the plan, or say in the plan why not. Run the review again only if a blocking finding needed a redesign; never more than twice.
6. **Publish.** Commit the plan and push the branch; open no pull request. Comment on the issue: a summary of a few lines, a link to the plan, the decisions taken, and each decision left for the maintainer as an open question with a recommendation and its reason, not a menu.
7. **Stop.** Tell the maintainer the plan is on the issue. Building waits for the maintainer's OK there; then `/build-change N`.
