# Plan 061: local work in worktrees, with one scratch root (issue #351)

## Goal and done line

**Goal.** Every change worked on a computer that keeps a checkout (the maintainer's) lives in one git worktree inside the main checkout, and whatever must live outside a checkout lives in one scratch root, under the same name. Both are removed when the branch is done.

**Done when**:

1. `CLAUDE.md` § Git and GitHub has a **Where work happens** bullet that names the worktree path, the scratch path, the naming and the clean-up.
2. `.docs/development.md` § Git and pull requests summarises it, and § Building and § Changing a campaign-file standard use its paths for "scratch DMC folder".
3. `git check-ignore .claude/worktrees/x/file` prints the path (`.gitignore` has `.claude/worktrees/`).
4. `/plan-change` step 2 first removes finished worktrees, then makes the branch as a worktree and works in its path; `/build-change` step 1 does the same removal and works in the plan's worktree.
5. `.docs/decisions.md` has the entry, `.docs/roadmap.md` the row.

## The convention

- **Scope.** A computer with a lasting checkout, such as the maintainer's. A cloud session's clone is thrown away with the session, so there it works on its session branch in that clone, keeps scratch under the system's temporary folder, and the rest of this section does not apply.
- **Worktree.** `<main checkout>/.claude/worktrees/<branch>/`, made with `git fetch origin main` then `git worktree add .claude/worktrees/<branch> -b <branch> origin/main`. `<branch>` is the branch name the rules already give (`NNN-<short-name>` for a planned change). The main checkout stays on `main` and is only pulled and used to add worktrees. Each worktree publishes to its own `artifacts/bin/`, already ignored (`.gitignore`, `artifacts/`).
- **Scratch.** Anything that cannot sit in a checkout goes in `<parent of main checkout>/dmc-scratch/<branch>/`: a scratch DMC folder, a copy of a campaign, logs, traces, a test run's output. It cannot sit in the worktree, because `dmc install` refuses a folder with `kit/dm-rules.md` in it or above it (`src/Dmc.Cli/Commands/InstallCommand.cs:164-176`). Work that has no branch (a one-off check) uses `dmc-scratch/<yyyy-mm-dd>-<what>/`.
- **The player's own DMC folder is never a test bench.** A test that needs a real campaign copies it into the scratch folder first (`dmc campaign export`, or a plain copy) and works on the copy.
- **Clean-up, and its trigger.** No session is alive at the merge. Instead, before adding a new worktree, a session checks each one `git worktree list` shows: it is finished when its branch's pull request is merged or closed (`gh api "repos/{owner}/{repo}/pulls?head=abaskett3:<branch>&state=closed"`; `git branch --merged` cannot tell, since PRs are squash-merged and `delete_branch_on_merge` is off, `gh api repos/{owner}/{repo} --jq .delete_branch_on_merge`). A finished worktree with a clean `git status` is removed with its scratch folder; any other is listed to the maintainer. The check lives in `CLAUDE.md` only, since `gh pr` style calls are kept out of the skills. The removal is: `git worktree remove .claude/worktrees/<branch>`, delete the local branch (already a rule, `CLAUDE.md:9`), and delete `dmc-scratch/<branch>/`. A session never deletes a folder it did not make without the maintainer's word.

## The changes, file by file

- `CLAUDE.md:9` (**Branches**): unchanged; a new bullet after it, **Where work happens**, holds the convention above in about 5 lines. It is the rule's one home (constitution Development 6, one home per rule).
- `.docs/development.md:129`: one summary line under § Git and pull requests pointing at the `CLAUDE.md` bullet; `:45-50` and `:207`, `:211`: "a scratch DMC folder" becomes `dmc-scratch/<branch>/<name>`, pointing at the reason already given at `:53` rather than repeating it; `:164-165` (§ Planning a change): the plan is written in the branch's worktree, and finished worktrees are removed before a new one is made.
- `.gitignore`: add `.claude/worktrees/` with a comment, beside `.claude/settings.local.json`.
- `.claude/skills/plan-change/SKILL.md:12`: "Make the branch ... from an up-to-date `origin/main`" becomes "remove finished worktrees, then make the branch as a worktree, as `CLAUDE.md` § Where work happens says, and work in its path: every read, edit and command there, not in the main checkout".
- `.claude/skills/build-change/SKILL.md:11`: "Check out the plan's branch" becomes "remove finished worktrees, then work in the plan's worktree (add it from the pushed branch if it is missing)". The skills point at `CLAUDE.md` for the check and name no `gh pr` or `gh issue` (`ToolkitTests.cs:1238-1240`) and no `dmc` command `.claude/settings.json` does not allow (`ToolkitTests.cs:165-171`).
- `.docs/decisions.md`: one entry, "Local work lives in worktrees under `.claude/worktrees/` and one scratch root" with the reasons below.
- `.docs/roadmap.md`: one bullet in the list after issue #3 (`:122-`), Done (PR #n).

No code, no kit file, no test changes.

## The simpler way considered

- **Only say "use worktrees".** Leaves the paths to each session, which is how the folders piled up.
- **Worktrees beside the checkout (`../dungeon-master-claude-061/`).** They need their own folder approvals. Under `.claude/worktrees/` they sit inside the already approved checkout, it is the place Claude Code itself uses for `claude --worktree` and `EnterWorktree` (https://code.claude.com/docs/en/worktrees), and its isolation checks and clean-up prompts apply there.
- **Scratch inside the worktree.** `dmc install` refuses it (above).
- **A script that makes and removes both** (`tools/worktree.ps1`). Two git commands do not need one (Development 8); revisit if the rule is not followed.

## Cost (Development 1)

0 bytes, no kit file changes: nothing a play session loads changes. The developer `CLAUDE.md` (3,117 bytes, `wc -c`) grows by 1,076 bytes to 4,193 (`wc -c` after the build; the plan first said about 700), about 270 tokens per developer turn at 4 bytes a token (an estimate). The two planning skills (2,840 and 2,081 bytes) grow by about 300 bytes each, under the 4 KB each `ToolkitTests.cs:983` allows, and load only when run.

Other principles: install and update gain no step (Development 3); no campaign state or player-facing behaviour changes (Core 1, 2, Dungeon Master 1-4).

## Migration

None: no template or campaign-file rule changes (Development 2).

## Tests and documents

- No new test. The toolkit tests read `CLAUDE.md` and `.claude/skills/` as prompts (`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:53-55`), so CI checks the new text names no unknown `dmc` command or skill. The path check's pattern (`ToolkitTests.cs:1253`) matches `templates/`, `tools/`, `.claude/skills/` and `.docs/` only, so `.claude/worktrees/` and `dmc-scratch/` are not checked. Tests run inside a worktree find its own `dmc.sln` first (`tests/Dmc.Tests/Support/TestEnv.cs:105-113`).
- By hand: `git check-ignore -v .claude/worktrees/x/y`; `git worktree add` and `remove` as written, in a clone.
- Documents: `CLAUDE.md`, `.docs/development.md`, the two skills, `.docs/decisions.md`, `.docs/roadmap.md`.

## Decisions taken

- Worktrees under `.claude/worktrees/<branch>/`: Claude Code's own default, inside the approved checkout.
- Folder name = branch name, so a worktree, its scratch folder and its PR are found by one name.
- Clean-up runs before a new worktree is made, since no session is alive at the merge.
- Tidying the folders already under `D:\Claude\` is not part of this PR.

## Left for the maintainer

1. **Where the scratch root is.** Recommended: `dmc-scratch/` beside the main checkout (`D:\Repositories\dmc-scratch\`): the rule can name it without a machine-specific path, and it is one folder to approve once. The alternative, `D:\Claude\scratch\`, cannot be written as a general rule.
2. **The existing folders.** Recommended: after this merges, one pass that lists each folder under `D:\Claude\` with what it holds and deletes only those the maintainer ticks.
