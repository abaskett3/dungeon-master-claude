---
name: build-change
description: Build one toolkit change from the plan the maintainer approved on its issue, test it, check it against the plan, and open the pull request. Run only after the maintainer's OK.
disable-model-invocation: true
---

# Build a change

Toolkit work, not play. Input: an issue number whose plan (`specs/NNN-<short-name>/plan.md`, on branch `NNN-<short-name>`) the maintainer approved on the issue. If you cannot find the maintainer's OK in the issue's comments, stop and say so. The rules are `.docs/development.md` § Planning a change and `CLAUDE.md` § Git and GitHub.

1. **Read.** The plan, the issue and its comments; the maintainer's answers there override the plan's recommendations. Check out the plan's branch and merge `origin/main` into it; never rebase it, since it is pushed.
2. **Implement** what the plan lists, with its tests and documents: XML doc comments, script headers, `.docs/` pages, `.docs/roadmap.md`, and a `.docs/decisions.md` entry for each decision taken and each of the maintainer's rulings. Nothing the plan does not list; if the code shows the plan is wrong, fix the plan in the same commit and say so in the pull request.
3. **Test.** Publish, then test, as `.docs/development.md` § Tests says (the black-box tests need a fresh `artifacts/bin/dmc`). Fix and rerun only what failed, at most three rounds; then stop and report what still fails.
4. **Slip test.** If the plan says the change affects play, run the slip test against a control as `.docs/development.md` § The slip test says, with the pass line fixed in the issue, and keep the result for the pull request. A run that costs money waits for the maintainer's OK on the issue; ask there and stop.
5. **Converge.** Compare the diff with the plan and the documents: every planned change made, nothing unplanned, every document current. Close the gaps; at most two rounds.
6. **Pull request.** Push and open it with a full description as `CLAUDE.md` § Pull requests says (the slip-test result, or why none), `Closes #N`, and a "Decisions taken" list. Check the body is there, as that section says.
7. **Review** once, as `CLAUDE.md` § Review says. Check each finding against the code, yours and the CI review's alike; fix the real ones and list them in the description; reply to the rest with what you traced.
8. **Stop** when CI passes. Tell the maintainer the pull request is ready. The maintainer merges.
