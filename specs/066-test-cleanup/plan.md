# Plan 066: clean up the test suite (issue #364)

## Goal and done line

**Goal.** Remove from `tests/Dmc.Tests` the slip-test leftover, the tests that assert little or nothing, and the duplicates the 2026-12-11 audit found, without losing a check of `dmc` or the kit that no other test holds, except the help-summary wording pins named below.

**Done when**:

1. `tests/Dmc.Tests/ContextCheck/RowsAtSlipPointsCheck.cs` is gone, and no test is `Inconclusive` on CI except for a missing tool or another platform.
2. `PdfLibraryTests.OpenSslIsFoundOnThisMachineOrNotWithoutCrashing` is gone, and `ToolkitTests.TheLaunchersAreGone` no longer repeats `PlayTests`.
3. No test body ends with a discarded `_ = ReadFiles(...)`.
4. One test checks that every command of `CommandTable.All` is listed in `dmc --help` with its summary; the six per-command copies are gone.
5. Each of the two duplicated sentences is pinned by one test.
6. No test comment calls a case a slip-test fork point.
7. `.docs/development.md`, `.docs/decisions.md` and `.docs/roadmap.md` match; CI is green.

## The changes, file by file

- **`tests/Dmc.Tests/ContextCheck/RowsAtSlipPointsCheck.cs`: delete.** It reads three `DMC_ROWS_CHECK_*` variables and is `Inconclusive` without them (`:34-40`), so it never runs on CI. It was built to run over "every fork point of a slip-test trial" (`:10`), whose runner #343 removed. The behaviour it checked on real play is checked on fixtures by `RowsReminderCapTests.EverySpeakersSaysLineIsPrintedBeforeTheRestOfAnyBlock` (`RowsReminderContract.cs:196`, class at `:132`) and `APersonIsPresentByAnyWordThatMeansOnlyThemAndABracketedNoteNamesNoOne` (`:152`), the tests spec 032 T055 added with the fix (`specs/032-who-calls-whom/tasks.md:154`). Its other check, the whole output within `ContextCheckCommand.OutputCapBytes` (`RowsAtSlipPointsCheck.cs:62`), is held on a fixture by `SheetReminderContract.cs:197`.
- **`tests/Dmc.Tests/Pdf/PdfLibraryTests.cs:283-288`: delete** `OpenSslIsFoundOnThisMachineOrNotWithoutCrashing`. Its body is `_ = PdfFile.HasLibssl();`; it asserts nothing. The probe's use is tested through `PdfFile`'s `libsslAvailable` seam (`src/Dmc.Cli/Pdf/PdfFile.cs:24`).
- **`tests/Dmc.Tests/Campaign/InterruptedMigrationTests.cs:70`**: `_ = ReadFiles(root.Campaign());` is computed and thrown away. What it was meant to compare is unverified; the pattern the suite uses for "restored from the backup" is `RestoreTests.cs:160-175`: extract the backup to a folder and compare every file of the restored campaign, `backups/` aside, with it. Do that here, which also covers the `dm-notes.md` half of `HalfDone()` (`:22`) that line 67's canon check does not.
- **`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1384`** (`TheLaunchersAreGone`): drop the `FixedArguments` line, which repeats `Distribution/PlayTests.cs:83`. The two file-absence checks (`:1382-1383`) stay: they are the only check that the launchers are not back at the root, and the plan keeps removal guards (below).
- **General help.** Delete `TheCommandIsListedInTheGeneralHelp` from `Campaign/CampaignCommandContract.cs:165-171`, `Retrieval/LookupCommandContract.cs:102-107`, `Retrieval/RecallCommandContract.cs:166-171`, `Modules/ModuleCommandContract.cs:137-143`, `Size/SizeCommandContract.cs:384-390` and `Sheets/SheetCommandContract.cs:298-304`. Each runs in-process twice, binary subclass included (`DmcRunner.InProcess`). Add one test to `ToolkitTests`, next to `EveryDmcCommandInThePromptsIsARealSubcommand…` (`:130`): `EveryCommandIsListedInTheGeneralHelpWithItsSummary`, which runs `dmc --help` in-process and asserts each `CommandTable.All` entry has the line `$"  {c.Name,-14}{c.Summary}"` and a non-empty summary (the format of `src/Dmc.Cli/CommandLine.cs:43`). It covers the 14 of `CommandTable.cs:14-33`'s 20 commands (`feedback` since #357) that had no such test. It checks the help loop against the table, not the summaries' words: each old test pinned a phrase of its own command's summary (e.g. "dmc module check NAME", `ModuleCommandContract.cs:142`), and those pins go. A summary is one line of help text; its wording is not behaviour, and a test per command for it is the sentence-pin kind the audit set aside.
- **`ToolkitTests.cs:1524`** (`AnInferenceIsAGuessNotAFact`): the pin starts with the stat-block sentence that `ALookedUpStatBlockBeatsACopyInTheFiles` (`:1507`) owns since spec 062. Trim it to spec 038's own sentence: "A line marked `(inference)` is a guess: never narrate it as settled or build on it; ask, or keep it vague."
- **`ToolkitTests.cs:1182-1183`** (`SheetsEndWithTheirHistoryAndResumeReadsThemDownToIt`): drop the two resume pins, "A party member's sheet with a `## Play card` section" and "Read any other sheet down to its history, not through it"; `ThePresentLineReadsASheetAsTheResumeDoes` (`:1445-1446`) pins both in resume step 2.5 with their reason (spec 022 FR-003). Rename it `SheetsEndWithTheirHistoryAndTheFullSaveReadsByTarget`; its summary (`:1173`) follows.
- **`tests/Dmc.Tests/ContextCheck/SheetRequestReminderContract.cs:8` and `:25`**: the comments say the cases include "the slip test's plain request" and "fork points A and B of the slip test". Reword to say what they are: requests seen in play. No assertion changes.

## The simpler way considered

Leave everything: the suite passes. But an always-`Inconclusive` test looks covered on CI and is not (Development 7's reason), and a no-op test and six one-command copies guard nothing one loop does not.

## Cost (Development 1) and the other principles

0 bytes, no kit file changes. Play is unchanged; `dmc size` is unchanged. No install or update step changes (Development 3). Core 1 and 2 and the Dungeon Master principles do not apply: nothing a player sees changes. Development 7 is served: the one test that was Inconclusive on CI for no missing tool goes.

## Migration

None: no template or campaign-file rule changes (Development 2).

## Tests and documents

- Publish, then the full `dotnet test`. Expected: the total falls by 13 runs (RowsAtSlipPoints 1, OpenSsl 1, help 6 × 2 = 12, plus 1 added), and nothing is `Inconclusive` but tool or platform skips.
- `.docs/development.md:93`: remove the `RowsAtSlipPointsCheck` paragraph under § Skip locally, fail on CI.
- `.docs/decisions.md`: a new entry, "The test suite's slip-test leftover, no-ops and duplicates are removed (issue #364)". It overrides one clause of "The slip test is dropped" (`:1416`, "`RowsAtSlipPointsCheck` stay[s], since [it tests] `dmc`"); that entry gets a "Partly superseded" line, as older entries do (`:8`, `:74`). The entry at `:1105-1115` names the check as history of spec 032 (`:1111`, `:1115`) and stays as it is, as plan 059 left history in place.
- `.docs/roadmap.md`: one row after "Local work in worktrees" (`:109`), Done (PR #n).
- XML comments: the new test gets a `<summary>`, and the renamed sheets test's summary is rewritten.

## Decisions taken

- `RowsAtSlipPointsCheck` goes, although plan 059 kept it (`specs/059-drop-slip-test/plan.md:39`, decisions.md:1416): it never runs on CI, its input came from slip trials, and the fixture tests above hold its behaviour. The maintainer asked for the cleanup in the project thread after reading the audit, which recommended removing it.
- The help test lives in `ToolkitTests`, beside the test that checks commands against `CommandTable.All`.
- Removal guards (`TheLaunchersAreGone`'s file checks, `SpecKitStaysRemoved`, `NothingStillPointsAtTheOldScripts`, `NoKitFileNamesTheOldInstall`, `DmcRequiredTests`) stay: cheap, and they catch an old branch bringing a name back.
- `AMistakeIsOneLineAndExitTwo` (links, sequel) and the two `FortyLinesThenACountUnlessAll` stay: they pin exit code 2, or test two commands.

## Out of scope

The ~35 prompt tests that mainly pin sentences (a separate decision), and `review-transcript` § 7's slip count with `ThePlayLineGivesTheDenominatorOfASlipCount`.

## Left for the maintainer

None: the maintainer chose this scope in the project thread, 2026-12-11.

## Review

One reviewer, against the constitution and the code: nothing blocking; its three major and seven minor findings are fixed above.
