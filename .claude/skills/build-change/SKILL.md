---
name: build-change
description: Build one toolkit change from the plan the maintainer approved on its issue, test it, check it against the plan, and open the pull request. Run only after the maintainer's OK.
disable-model-invocation: true
---

# Build a change

Toolkit work, not play. Input: an issue number whose plan (`specs/NNN-<short-name>/plan.md`, on branch `NNN-<short-name>`) the maintainer approved on the issue. If you cannot find the maintainer's OK in the issue's comments, stop and say so. The rules are `.docs/development.md` § Planning a change and `CLAUDE.md` § Git and GitHub.

1. **Read.** The plan, the issue and its comments; the maintainer's answers there override the plan's recommendations. Work in the plan's worktree, as `CLAUDE.md` § Git and GitHub ("Where work happens") says: remove finished worktrees, add the plan's from its pushed branch if it is missing, and read, write and run everything there. Merge `origin/main` into the branch; never rebase it, since it is pushed.
2. **Implement** what the plan lists, with its tests and documents: XML doc comments, script headers, `.docs/` pages, `.docs/roadmap.md`, and a `.docs/decisions.md` entry for each decision taken and each of the maintainer's rulings. Nothing the plan does not list; if the code shows the plan is wrong, fix the plan in the same commit and say so in the pull request.
3. **Test.** Publish, then test, as `.docs/development.md` § Tests says (the black-box tests need a fresh `artifacts/bin/dmc`). Fix and rerun only what failed, at most three rounds; then stop and report what still fails.
4. **Converge.** Compare the diff with the plan and the documents: every planned change made, nothing unplanned, every document current. Close the gaps; at most two rounds.
5. **Pull request.** Push and open it with a full description as `CLAUDE.md` § Pull requests says, `Closes #N`, and a "Decisions taken" list. Check the body is there, as that section says.
6. **Review** once, as `CLAUDE.md` § Review says. Check each finding against the code; fix the real ones and list them in the description; reply to the rest with what you traced.
7. **Review again after a merge.** If you merge `origin/main` or fix a conflict and that changes the PR's code (not only its documents), review the PR again as step 6 says. No review runs in CI, so nothing else sees that code.
8. **Stop** when CI passes. Tell the maintainer the pull request is ready. The maintainer merges.
