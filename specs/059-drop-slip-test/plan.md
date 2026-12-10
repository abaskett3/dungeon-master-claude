# Plan 059: drop the slip test (issue #343)

Part of the Slips wind-down (#238, cancelled 2026-12-10).

## Goal and done line

**Goal.** No rule requires a slip test, and the slip-test runner is gone from the codebase.

**Done when:**

1. `grep -n -i 'slip.test' CLAUDE.md .docs/constitution.md .docs/development.md .claude/skills/*/SKILL.md` finds only history (a spec or issue cited), never a rule or a step.
2. `src/Dmc.SlipTest/` and `tests/Dmc.Tests/SlipTest/` do not exist, and no project, solution or workflow names them. `grep -rIn 'SlipTest\|slip-test' --exclude-dir=specs --exclude-dir=.git .` hits only history (`.docs/decisions.md`, roadmap rows marked removed, `RowsAtSlipPointsCheck.cs:10`) and #345's files (`LabelCheck.cs:24`, `MetWords.cs:78-93`, roadmap `:74` and `:76`, the rest of `architecture.md:79`), which that PR deletes or rewrites (agreed with its thread).
3. `dotnet build dmc.sln` and the full test run pass locally; both `dotnet` checks and `claude-review` pass on the PR.

## The changes

**Code (removed).**
- `src/Dmc.SlipTest/`: all 21 files (20 `.cs` files of 4,325 lines, and the `.csproj`), `LabelBacktest.cs` included.
- `tests/Dmc.Tests/SlipTest/`: all 13 files; and `tests/Dmc.Tests/Labels/LabelBacktestTests.cs`, which calls `Dmc.SlipTest.Program.Run` (`LabelBacktestTests.cs:53`). 127 test methods go.
- `dmc.sln:14-15` (the project), `:50-61` (its 12 configuration lines) and `:69` (its folder line).
- `tests/Dmc.Tests/Dmc.Tests.csproj:30-31`, the project reference and its comment.
- `src/Dmc.Cli/Dmc.Cli.csproj:50-51`, `InternalsVisibleTo Include="slip-test"` and its comment.

**Rules.**
- `CLAUDE.md:13`, the **Slip test** bullet, goes.
- `.docs/constitution.md:146-147`, the Development Workflow bullet that points at it, goes. Version 5.2.1 to 6.0.0, Last Amended the build day (`:161`).
- `.claude/skills/plan-change/SKILL.md:18`: "The slip test's pass line, or why none (`CLAUDE.md` § Slip test)." goes.
- `.claude/skills/build-change/SKILL.md:14`: step 4 **Slip test** goes; steps 5 to 8 become 4 to 7; step 6's "(the slip-test result, or why none)" goes.
- `.claude/skills/review-feedback/SKILL.md`: `:22` drops "the PR states its slip-test result or why it has none (a PR merged before 2026-11-26 needs neither),"; `:46` "an issue in the form of a trial of the slip plan (#241)" becomes "an issue for the mechanism" (#241 is closed); `:58` and `:64`, a kind-1 fix that lengthens a file, as open question 1 decides.

**Documents.**
- `.docs/development.md`: § Repository layout row `:21` goes; § The slip test (`:106-130`), the label trial with it, goes; § Git and pull requests bullet `:160` goes; § Planning a change `:191` loses its slip-test sentence, `:192` "the migration and the slip test, or why none" becomes "the migration, or why none", `:193` loses "runs the slip test when the plan says the change affects play (a paid run waits for the maintainer's OK)", and `:198` adds a sentence for 6.0.0; § Writing prompts `:207` follows open question 1.
- `.docs/architecture.md:23`, the slip-test row, goes; `:79` loses "`slip-test labels` also runs it on past play".
- `README.md:204`, `.docs/user-guide.md:261`, `.docs/product-overview.md:38`: their sentence on `review-feedback` and the slip test follows open question 1. README's "Until the slip test (issue #249) is ready, or until 2026-12-31" is already stale and goes.
- `.docs/roadmap.md`: a row for #343; the runner rows `:56-62` and `:77` get "removed by #343"; `:87` (#268's rule) gets "withdrawn by #343"; `:83` and `:85` (the hold and spec 027) get the outcome of question 1; `:43` (the constitution's versions) adds 6.0.0; one row records the slip plan #238 as cancelled on 2026-12-10, with its kept and closed issues as #238's last comment lists them.
- `.docs/decisions.md`: a new entry, "The slip test is dropped (issue #343, constitution 6.0.0)"; the entries at `:890` (spec 024), `:944` (#268) and the label trial's audited copy (spec 043, `:1269`) get a "Superseded" line pointing at it, and those whose rule this changes get one too: `:881` (#248's hold) and `:926` (spec 027) by question 1, `:935` (spec 028, the condition for `released`) in part. Older entries stay as history.
- `tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1086,1098`: the summary and the assertion `"is proposed as a slip-test trial"` change to the sentence open question 1 gives.

**Left as they are (history, not a rule).** `specs/` (the issue says so); `src/Dmc.Cli/ContextCheck/SheetRequestReminder.cs:8` and `.docs/dmc-reference.md:1024`, which say why a hook line exists ("the slip test of #191 found"); `tests/Dmc.Tests/ContextCheck/RowsAtSlipPointsCheck.cs` and `SheetRequestReminderContract.cs`, which test `dmc`'s hook, not the runner, and use no runner code. `review-transcript` § 7, the slip count, measures play and stays.

**Branch.** This plan lives on `claude/project-thread-ywf73t`, the branch this cloud session may push, not `059-drop-slip-test` as `plan-change` step 2 says; the number 059 is reserved with #345's thread (060).

**Split with #345** (agreed with that thread): #343 removes everything of the runner's, `slip-test labels` included, the two `slip-test` lines of `Dmc.Cli.csproj`, roadmap row `:77` and decisions `:1269` (spec 043). #345 removes the hook in `kit/settings.json`, `dmc labels`, `src/Dmc.Cli/Labels/` and their tests and docs, and branches after this PR merges.

## The simpler way considered

Drop only the rule and keep the runner as an optional tool (one line in `CLAUDE.md`, one in the constitution). Rejected: the maintainer asked for the runner's removal (#343, Why), and 127 tests would run on every CI pass for a tool nobody runs.

## Cost (Development 1)

`kit/dm-rules.md` 0 bytes; no kit file changes, so no play session pays anything. Developer files only, all shorter: `CLAUDE.md` about -580 bytes; `plan-change` about -90; `build-change` about -330; `review-feedback` about -150 (it depends on question 1). Exact bytes are counted in the PR against the text the maintainer chooses; the recommended wording may make `review-feedback` net zero or slightly longer. No resume changes, so no `dmc size`.

## Migration and slip test

No migration: no template or campaign-file rule changes (Development 2). No slip test: this removes it, and no play file changes.

## Tests and documents

Publish `dmc`, then `dotnet test`: 127 fewer tests, nothing else fails. The done line's greps. `ToolkitTests.ReviewFeedbackNamesTheKindOfEachCause` checks the new sentence. No XML comment is added or changed.

## Decisions taken

- **Constitution 6.0.0, a MAJOR bump.** § Governance lists MAJOR for a principle removed, MINOR for one added, PATCH for clarifications, and nothing for removing a workflow bullet. 5.1.0 added this bullet as MINOR; removing a requirement every play PR had to meet is the removal kind, so it takes MAJOR, and no reader of 5.x thinks the rule still holds. This goes beyond § Governance's wording (1.0.1 added a pointer as PATCH, roadmap `:43`); a MINOR 5.3.0 is the alternative if the maintainer prefers.
- **Old specs, decisions and roadmap rows stay** as history, marked superseded or removed.
- **The hook line of #191 and its tests stay**: they test `dmc`.

## Open question for the maintainer

1. **A kind-1 feedback fix that makes a file longer** was "proposed as a slip-test trial ... and changes the kit only if it passes" (`review-feedback/SKILL.md:58`). With no slip test, what happens to it? #238's last comment keeps "the hold on fixes that only add words (#248)". This goes against a past ruling: #248's entry rejected "a hold with no end date" (`decisions.md:886`). **Recommendation:** keep the hold with no end date anyway: `review-feedback` lists such a fix under "Held: adds words" with its byte cost, and it changes the kit only on the maintainer's word on its own issue. Reason: it keeps what #238 kept; #248 rejected an endless hold because the slip test would end it, and nothing will now; across the trials no added sentence showed a measured gain. Entries noted `held until the slip test` (`:64`) are held under the same rule.
