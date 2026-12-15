# Plan 381: the resume reads every person and all of canon whole (#383)

## Goal and done line

The resume reads every person and all of `story/canon.md` whole, instead of play cards, sheets "down to their history", the party-and-scene choice and `dmc recall --scene`. The player gains fewer slips (Core 2).

Done when:
- Resume steps 5 and 7 read exactly that, and `dmc size` measures it.
- `dmc size highharvestide --check` on the copy below prints no near-cap line.
- `ContextCheckTests.cs:403` still passes.
- Slips per KB for the first 5 sessions of the player's next campaign are posted on #383. Highharvestide is closed (`dmc campaign standard`). Compare with Highharvestide s10-15 (slim read, 0.63) and s17-19 (full read, 0.15). The PR says `Part of #383`, and that comment closes it.

Before spec 013 the resume also read only the party's and the scene's sheets (d4523c6).

## Measured

`dmc` built from `origin/main` 51a3118, run on a copy of Highharvestide at its last save (2026-12-15).

- **Today:** 63.5k in 16 calls. People take 14.5k (Shale to his history 7.1k, five cards 0.7k to 1.7k). Canon takes 16.0k (Rulings 11.5k plus the scene read).
- **The rows call:** `SKILL.md:26`'s last sentence prints those six people whole again: 103,661 characters, or 41.5k. `dmc size` does not count it.
  - In the player's s15 trace, Bash cut it, and DMC read only the saved output from line 116 (player's `feedback/traces/2026-12-11-slips-need-checks-outside-the-writer-not-more-rules/aa49582b-0565-4e9d-b121-1cf0570f4522.md:21-24`).
- **The full read:**
  - 8 person `records/*.json`: 167,131 characters, 66.9k (largest 13.7k).
  - `minor-npcs.json`: 2.9k.
  - Canon: 29.4k, in 2 reads, since it is over the 25k Read cap (`Budgets.cs:75`).
  - Total at 160 a call (`Measurement.cs:139`): **about 132.6k**. That is +69k, or +27k if DMC had read the whole rows call.
- **Context after the resume:** s16's slim resume ended near 131k, since the break line fired at 171k = `max(150k, baseline+40k)` (`BreakReminder.cs:26`). The full read therefore ends near 200k, as the player's feedback entry says (unverified here).
  - Opus 5.5 and Sonnet 5.5 have 1M windows (claude-api model table); what each plan gives is unverified.

## Changes

1. **Step 5** (`kit/skills/dmc-resume-campaign/SKILL.md:26`): Read every file in `character-sheets/` and `records/` whole, except `*-history` archives.
   - This covers a standard-10 campaign, where records hold only rows and the Markdown sheets remain (migration 011, `RecordText.cs:14-40`). It also covers the minor table.
   - The card, history, selection and rows-call rules go.
   - A Read of a record already counts for the hook's sheet lines (`SheetReminder.cs:414`).
2. **Step 7** (`:32`): canon is read whole, in two reads by line range if it is too large. `:36` adds the `-history` archives to what is not read.
3. **`ReadSet.Sheets`** (`src/Dmc.Cli/Size/ReadSet.cs:258-323`): one part per file of step 5.
   - The Present-line choice (`:313-315`) and the "could not be told" part (`:319-321`) go.
   - The companion match (`:298-311`) stays, for the card's budget and the `NoPlayCard` flag.
4. **Part measurement:**
   - A part keeps today's lines (the span `SheetPart` reads, `:467-486`), so budgets, long-line flags and sections are unchanged.
   - A new `Part.ReadCharacters` puts the whole file in the cost, in place of `ExtraCharacters` (`Measurement.cs:90`).
   - `BudgetTokens` (`:103`) uses the lines.
   - A non-party sheet now meets its existing budget at every save.
5. **Canon** (`ReadSet.cs:561-582`) is measured whole. These go: `PartKind.ByScene` and `AlwaysReadSections` (`Measurement.cs:37,40`; `Flags.cs:114`; `SizeReport.cs:136`), and `ReadSet.AlwaysReadSections` (`:587`).
6. **`Markers`** (`ReadSet.cs:78-80`, checked at `ToolkitTests.cs:1748`): the words step 2 loses are dropped (history headings, `NotInParty`, `PlayCardHeading`, `SceneOption`, `Rulings`, `Prices`, `AlwaysRead`), and `-history` is added.
7. **`dmc recall --scene` goes** (Q1):
   - `RetrievalArguments.cs:12,26,55,94-98`, `RecallCommand.cs:59-66` and `SceneRead.cs` are removed.
   - `Units` moves into `CanonReminder`, its one caller (`:75`).
   - `Budgets.SceneReadBytes` and `CanonWholeBelow` (`Budgets.cs:53,60`) go (Q3).
8. **`kit/dm-rules.md:89`:** the Present-line sentence and "read the rest of the sheet" go (−292 bytes). The resume now reads everyone whole once per session part, which is what spec 022 asked of it (`decisions.md:874`).
9. **"Resume reads only…" clauses** are cut, and each rule stays in its home:
   `kit/skills/dmc-campaign-full-save/SKILL.md:24,32`, `dmc-character-sheet-update/SKILL.md:17`, `dmc-update-game-state/SKILL.md:21`, `templates/npc-sheet.md:11,68`, `pc-sheet.md:11,96`, `campaign/game-state.md:20,38`.

   Cards stay, because `dmc sheet` reads them (`decisions.md:983`).
10. **Unchanged:**
    - `BreakReminder`: its baseline is the end of the resume turn (`TranscriptReader.cs:15-29`).
    - Near-cap: canon is exempt (`Flags.cs:166-168`), and the largest file is 13.7k of 18k.

## Simpler or cheaper ways considered

- **`dmc records show <slug>` per person:** 53.3k, 13.6k less. But Shale's print is 26,301 characters, near Bash's cut, which third-party write-ups put at 30,000 (unverified). It needs a new flag and a `SheetReminder` change, and the model rarely reads a saved file (`decisions.md:1049`).
- **One show for everyone:** 133 KB, which Bash cuts.
- **Skill only:** `dmc size` would keep measuring cards.

## Cost (Development 1)

- `kit/dm-rules.md`: −292 bytes.
- Resume skill: about −1.6k (step 5: 1,576 to about 550; step 7: 800 to about 150).
- Full save about −170, sheet update −25, update game state −50, templates about −250.
- `dmc size` on Highharvestide: 63.5k to about 132.6k, held each turn.
- Core 3 yields to Core 1 on the measured slips (comment on #383). Spec 051 named a rise in slips "the sign to revert step 7" (`decisions.md:1452`).
- Install and update unchanged (Development 3).

## Migration (Development 2)

None. No file changes shape, and budgets and archives keep their spans. Old template comments in a campaign are guidance only, as with spec 051's Prices comment.

## Tests and documents

- **`SizeLibraryTests`:** every person file whole, budget on its span; a standard-10 fixture; the minor table; no `-history`; canon whole at any size.
- **`ToolkitTests`:** rewrite `:1470-1481` (spec 022), `:1681-1693` (step 7) and `:1807-1808` (budgets), and check the markers.
- **Removed:** `RecallSceneContract.cs`, `SceneReadTests.cs` and `SceneTimingTests`' `Run` test. `SceneTimingTests.cs:89` stays.
- **`.docs/decisions.md`:** a new entry, and amendments at `:698`, `:708`, `:718`, `:874` and `:1452`.
- **Other docs:** `roadmap.md`, `dmc-reference.md`, `campaign-files.md`, `architecture.md` and `user-guide.md`.
- XML docs on every changed member.

## Decisions taken

- **Records are read as JSON.** Bash's cut does not apply, and near-cap already guards the Read cap.
- **`-history` archives are not read** (Highharvestide has none). They hold history older than the current stretch (full save `SKILL.md:24`) and are searched, like `canon-archive.md` (`:36`).
- **Budgets keep their spans**, so no migration.

## Open questions for the maintainer

1. **Default or option?** Recommended: the full read as the only behaviour, with `--scene` removed. s16-19 measured it; an option is a layer to keep (Development 8). A player on a 200k window could not resume Highharvestide; a light read could return as an option for them.
2. **Long campaigns.** Rorn's Landing's 19 sheets are about 122k (`wc -m`, player's folder). Recommended: no cap now; `dmc size` shows the total at every save.
3. **Hook canon lines.** FR-015 has the hook remind only from lines the resume did not read whole, which would leave only the archive. Recommended: remind from canon outside Rulings at any size, and drop the 4,800 mark (`CanonReminder.cs:73-75`). s16 to s19 ran with these reminders.
4. **Places.** `places/*.json` (5 files, 14,054 characters, about 5.6k) is outside the issue, but canon's places point there. Recommended: read them too (+5.6k, 5 calls).
