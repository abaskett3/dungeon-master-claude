# Plan 054: spec 050 back on main, with one state check at the end of the full save (#326)

Issue #326, part of #264. Line numbers are at 4079fcf unless a ref is named.

## Goal and done line

Goal: spec 050's checked `game-state.md` on `main`, with the full save's state check run once, so a save costs at
most 8% more than the control and keeps T050's (c)+(d) gain (1.23 against 2.22, #326 comment 7430858817).

Done when:
1. `main` holds spec 050's `States/` code, `dmc state`, its kit changes and its migration, numbered 014, and a campaign
   at standard 12 or 13 is not treated as checked (`dmc state check` on one says "not checked yet").
2. The full-save skill runs `dmc state check` once, in step 7, and asks for every answer in one message.
3. `dmc state check` lists every open quest.
4. The full-save skill names the `dmc` calls a save makes.
5. The slip test passes the pass line fixed on #326 before its run. No run before the player's OK there.

## Why (the cost)

T050 failed rule 5: +10.9% a run, 28.6 requests against 24.0 (7430858817). The player's notes blame the check at
the start of the save, a second run the model adds, and calls the skill does not ask for
(`D:\Claude\quick\state-check-redesign-notes.md:7-13`, from the logs). Not on #326: unverified here; posted there
from the logs, read only, before the trial.

## The changes, file by file

1. **Bring 050 back by path, not by the whole diff.** `git diff ac6573f 4079fcf | git apply -3` fails on main
   (calendar fixture) and would renumber the calendar to 013 and rewrite spec 037's record. So take from 4079fcf only
   what 050 owns: `src/Dmc.Cli/States/`, `src/Dmc.Cli/Commands/StateCommand.cs`, the 050 hunks of the other `src/`
   and `src/Dmc.SlipTest/` files in `git diff --stat ac6573f 4079fcf` (leaving out `Calendar/`,
   `CalendarCommand.cs`: whether main's date read finds 050's date line is checked at build), each path's diff
   applied with `git apply -3` (a checkout would undo plan 053), the kit files (`dmc-update-game-state/` with `state-format.md`, full-save, resume, rewind,
   new-campaign, `templates/campaign/game-state.md`, `templates/session-log.md`), 050's tests, and
   `kit/migrations/012-game-state-lines.md`. Never `kit/templates/calendar.md`, `kit/migrations/*harptos*`,
   `specs/037-*`, fixtures `012/` and `013/` (050's fixture comes by `git show 4079fcf:` into `014/`). `.docs/` by hand.
2. **Renumber to 014.** The migration file and its fixture (`Fixtures/migrations/012/` from 4079fcf → `014/`, rebuilt
   on main's 013 output). `StateFile.Standard` 12 → 14 (`StateFile.cs:23`) with its comments (`:10-11`, `:33`) and
   `StateEdit.cs:39`; `StateCommand.cs:43`; the migration's `standard: 12` (line 2); `StateRulesTests.cs:298-299`
   (writes 12); "migration 012 (2026-11-30)" at `Flags.cs:96`, `ReadSet.cs:378` ("spec 012" stays); `full-save SKILL.md:14`; and every other 050 "012" `git grep -n 012`
   finds in the files of change 1. 014's text is checked against 013's output: on main the calendar runs first,
   so 014 reads dates that already carry a year (`kit/migrations/012-harptos-calendar.md`).
3. **`kit/skills/dmc-campaign-full-save/SKILL.md`:**
   - Line 14: cut the check and its settling from step 1; say the state check is in step 7.
   - Step 7 (line 64 on), last bullet: run `dmc state check <campaign>` once; settle every line it lists in one
     message (one Edit to `## Quests` and one to each other section it names, sent together), by line 14's rules;
     then `dmc state archive <campaign>`. Once is enough: the edit hook checks each line as it is written
     (`kit/settings.json:149`). This is the one home of "once" (Development 6).
   - Under the title: a save's `dmc` calls are `state check`, `state archive`, `state show`, `size`, `records check`,
     `records show`, `recall`, `lookup`, `sheet`. `dmc campaign standard` belongs to resume, migrate and
     new-campaign (`dmc-resume-campaign/SKILL.md:14`, `dmc-migrate-campaign/SKILL.md:22`, `dmc-new-campaign/SKILL.md:14`).
     Whether T050's saves made other calls: unverified; the breakdown above shows it.
4. **`StateCheck.cs:63`**: `else if (quest.Due is null && quest.Ask is null)` becomes `else`, asking of a quest whose
   time has not come "did this session finish it or drop it?", with its time shown. The old-line questions stay
   (`StateCheck.cs:18-32`, `Earlier` at `:95`): they are the stale-line detector.

## The simpler way considered (Development 8)

- **A hook enforcing the `dmc` list:** not built; a sentence first.
- **Grouped old-line questions, or `dmc state close q3 done …`:** not built; one-message answering does the job.
- **Asking only quests this session touched:** not done. Stale quests were mostly inherited: control 62 of 68,
  treatment 38 of 40, live 20 of 22 (7430858817).

## Cost count (Development 1)

Bytes, `git show <ref>:<path> | wc -c`, main (2e5cc89) against 4079fcf:
- `kit/dm-rules.md`: 0.
- `dmc-campaign-full-save/SKILL.md`: 14,213 → 14,859 (+646; +800 against ac6573f). This plan's
  edits move text and add the list: estimated +250 more, counted at build.
- `dmc-update-game-state/SKILL.md`: 5,417 → 6,081 (+664); `state-format.md`: new, 7,930.
- `dmc-resume-campaign/SKILL.md`: 10,076 → 10,337 (+261); rewind +74; new-campaign +136 (against ac6573f).
- `templates/campaign/game-state.md`: +936 against ac6573f; a migrated state is ×0.96 to ×1.29 (7387676601).
- Change 4 adds a line per open quest to every save's check: the points hold 25 to 53 quests (7387676601). Counted
  at build by running `dmc state check` on T050's 20 treatment states (no model).

## Migration (Development 2)

014, renumbered with its standard (change 2). Install and `dmc update` gain no step (Development 3).

## Slip test

Changes play. Draft pass line, fixed on #326 before any run. No run before next weekend (ruling 2026-12-05).
- **Setup:** migrations run only on the copies in the test-campaign folder, never on the live closed campaigns
  (ruling). Each point reaches `current` in its arm (below); backups dated after the point removed in both arms
  (`BackupFolder.cs:33`); `dmc campaign standard` prints `current` in both before any run; hashed.
- **Quick test (ruling):** 5 points × 2 runs an arm, scored. Go only if (c)+(d) ratio ≤ 0.32 and cost ≥ 7.2% under
  the control: an 80% chance the full trial meets both lines (the player's target; `gate80.json`). About 98 min, 0.71 to 0.88 of a 5-hour window (`D:\Claude\quick\quick-test-sizing\results.md`,
  from T050's runs; a lower bound on window size). The thresholds assume T050's spread: unverified.
- **Full trial, after a go:** t02 to t21, 3 runs a point an arm; T050's rules 1 to 5 (comment 7387228380); about
  3.2 to 3.9 windows (T050's $332 at $85 to $104 a window, same source).
- **If it fails:** cost: stop, then the summary.md trim fix, then a hook for the `dmc` list or `dmc state close`;
  touched-quests-only is the player's call. Quality (rules 1, 2): park 050 again. Rule 3 as written.

## Tests and documents

Tests: 050's `States/` and `SlipTest/OverlayTests.cs` tests come back; `StateRulesTests` (`:321`) gains a quest
whose time has not come and a campaign at 13 not read as checked; fixture 014 runs. No new tool (Development 7). Documents:
`.docs/campaign-files.md`, `.docs/dmc-reference.md`, `.docs/roadmap.md`, `.docs/decisions.md`, the skills above.

## Decisions taken

Changes 1 and 4 and the simpler ways above, for the reasons given there.

## Decisions for the maintainer

- **Settled by the player 2026-12-05:** every open quest asked at every save, answered in one message; the quick
  test and setup folder above; no run before next weekend.
- **Open: how each point reaches `current`.** Recommendation: both arms run 009 to 013 by the migrate skill, the
  treatment then 014 (`.standard` 14); its `game-state.md` is compared with T050's hashed state for the point
  (7387676601), each difference fixed or kept and listed. Rulings the migrations ask for come from the logs and are
  listed on #326 for the player to check. Start standards read first (8 unverified past rorns-landing).
