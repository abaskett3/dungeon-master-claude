# Plan 060: stop running the label check in play

Issue #345. Closes #258. Part of the Slips wind-down (#238).

## Goal and done line

- **Goal.** No kit hook runs `dmc labels check`, and the check's code, which nothing else will call, is removed.
- **Done when.** `kit/settings.json` has no `PreToolUse` hook; `dmc labels` is no longer a command (`dmc labels` fails as an unknown command, like any other); no document outside `specs/` and history describes the check as running; the build, tests and CI are green; the PR says `Closes #345` and `Closes #258`.

## The changes, file by file

1. `kit/settings.json:131-142`: remove the whole `PreToolUse` key, its only hook being `dmc labels check --shadow >/dev/null 2>&1 || true` (line 137). No other hook changes.
2. `src/Dmc.Cli/Commands/LabelsCommand.cs` (3,680 bytes): delete. `src/Dmc.Cli/CommandTable.cs:25`: remove `new LabelsCommand(),`.
3. `src/Dmc.Cli/Labels/` (`LabelCheck.cs`, `LabelSet.cs`, `MetWords.cs`, 37,841 bytes): delete. `grep -rn "LabelSet\|LabelCheck\|MetWords" src tests` finds them used only by `LabelsCommand`, by `src/Dmc.SlipTest/LabelBacktest.cs` and by the tests below. The helpers outside `Labels/` they call keep other callers: `RecordIndex.Earlier` (`src/Dmc.Cli/PersonRecords/RecordRules.cs:332`), `IsPc(` (`ReadSet.cs:214`), `CanonReminder.ActiveCampaign` (`RowsReminder.cs:51`, `RecordEdit.cs:43`), each found with `grep -rn`.
4. `tests/Dmc.Tests/Labels/LabelFixtures.cs`, `LabelSetTests.cs`, `LabelsCheckContract.cs`: delete.
5. **Left to #343** (it removes the runner): `src/Dmc.SlipTest/LabelBacktest.cs`, `tests/Dmc.Tests/Labels/LabelBacktestTests.cs` (it uses `LabelFixtures`), `src/Dmc.Cli/Dmc.Cli.csproj:50-51` (`InternalsVisibleTo` for `slip-test`), `src/Dmc.SlipTest/Dmc.SlipTest.csproj:17-18`, `src/Dmc.SlipTest/Program.cs` (its `labels` commands), the label trial paragraph `.docs/development.md:123-130`, the closing clause of `.docs/architecture.md:79` ("`slip-test labels` also runs it on past play"), `.docs/roadmap.md:77` (spec 043, `slip-test` only) and the decision "The label trial reads the campaigns from an audited copy" (`.docs/decisions.md:1269`). #343's issue body gives it `slip-test labels`; the rest was agreed with the session planning #343 on 2026-12-10, not yet on that issue. Order: this PR is stacked on #343's PR (#348) and is retargeted to `main` once #348 merges, so `LabelBacktest.cs` is gone before `Labels/` goes. If #348 changed to keep one of these, this PR removes what is left.

## The simpler way considered

Remove only the hook line and keep `dmc labels` as an unused command (the issue's other option). Rejected: an unused 41 KB of code (`Labels/` and `LabelsCommand.cs`) and 28 KB of tests (the three test files of change 4) still costs build and test time and documentation upkeep, and the maintainer asked for the Slips tooling removed, not kept as an option (#343). Git history and `specs/039`, `043`, `046` keep it if it is ever wanted again. Removing the code is also the smaller diff to reason about: no command that documents a hook that no longer exists.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes; no skill or template changes. `kit/settings.json`: 272 bytes removed.
- In play: one `dmc` start fewer before every Edit, Write and MultiEdit. The model's context does not change: the hook printed nothing (`>/dev/null 2>&1 || true`).
- `dmc` binary smaller by the three `Labels/` files; `dmc size` is unchanged (no resume file changes).

## Migration and slip test

- **Migration: none.** No campaign file's shape changes. `kit/settings.json` is a generated file (`src/Dmc.Cli/Kit/GeneratedFiles.cs:30`), so `dmc update` rewrites `.claude/settings.json` without the hook. An old `.claude/settings.json` with the new binary stays harmless: `dmc labels` fails, and the hook discards its output and exits 0. A player's `.dmc/labels-shadow.tsv` is left alone: `dmc` does not delete files it no longer writes, and the file is inert.
- **Slip test: none.** #343 drops the rule. If this PR merged first: the hook printed nothing and exited 0 on every edit, so the model's input is the same with and without it, and a fork has nothing to compare (the same reason as spec 046's decision).

## Tests and documents

- Tests: the deleted test files go with their code. `ToolkitTests.EveryDmcCommandInThePromptsIsARealSubcommand…` (`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:130`) catches any document or prompt that still names `dmc labels`, in `kit/`, `CLAUDE.md`, `README.md` and `.claude/skills` (`PromptFiles()`, `ToolkitTests.cs:51-58`). It does not read `.docs/`, so the converge step greps `.docs/` for `dmc labels`, `labels-shadow` and `label check`. No new test: the hook's absence is a deletion, and `HooksAreCommands` (line 255) still checks the remaining hooks.
- `.docs/dmc-reference.md:878-886` § labels: delete the section (`grep -n labels` finds no other line there).
- `.docs/architecture.md:79`: delete the shadow-mode paragraph of step 6 of "A turn of play" (what #343 leaves of it), and the clause "and the label check in shadow mode before each edit" at the end of line 15's row for settings and hooks.
- `.docs/decisions.md`: a new entry "The label check is removed" (date, decision, reason: the trial's 4 of 26, Slips cancelled, nothing else calls it; cost; source #345, #258, #238), and a "Superseded" line on the two entries of the check itself ("The label check is built before its trial and wired only after it", line 1255; "The label check counts what the player has seen, and runs in shadow mode", line 1281).
- `.docs/roadmap.md:74, 76`: status to "Removed by PR #<n> (#345)"; a new row for this change. Status date bumped.
- `.docs/development.md:21` (the `src/Dmc.SlipTest/` row naming the label trial): #343 rewrites or removes it; checked at converge.
- XML doc comments: no type or member is added or changed, only removed. `CommandTable.cs`'s comments checked for a mention of `labels`.

## The other principles

- **Core 1, 2 (consistency, fun):** the player sees nothing new and loses nothing; the check never refused an edit in play. **Core 3:** one fewer `dmc` start per edit, no context change.
- **Development 2:** no migration (above). **Development 3:** install and `dmc update` gain no step. **Development 6 (one home per rule):** the rule "Say only what the listener could know" stays in `kit/dm-rules.md`; only its unused enforcement goes. **Development 7 (skip locally, fail on CI):** no test changes how it skips.
- **Dungeon Master and Documentation principles:** no play rule changes; the documents above are updated in the same PR.

## Decisions taken

- **Remove `dmc labels` and its code, not just the hook.** Reason above (Development 8, and the maintainer's ask in #343 to remove Slips tooling).
- **Leave `.dmc/labels-shadow.tsv` in players' folders.** Deleting a file in the player's folder for no gain is a risk with no benefit.
- **Build after #343 merges**, with the split in change 5, so the two PRs edit no line in common: both touch `.docs/roadmap.md`, `.docs/decisions.md` and `.docs/architecture.md`, on different lines.
- **The PR closes #258 with its result**: the trial failed (4 of 26), the shadow run was stopped before a fresh-play score, as #258's own text says ("If it fails, this issue closes with the result").

## Left for the maintainer

None. The one choice the issue left open (keep or remove the command) is taken above; say so on the issue if you want the command kept.
