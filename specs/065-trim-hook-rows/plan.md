# Plan 065: trim the hook's rows part (issue #344)

Numbered 061 when written; renumbered 065 at build, since 061 to 064 were taken meanwhile. Line numbers are from `a13da09`.

## Goal and done line

Goal (#344): bring the prompt hook's per-turn cost back near what it was before records.

Done when (Decision 1, agreed with the maintainer on 2026-12-10 in the project thread): the **quick check** passes. It replays 15 play logs (526 typed turns), picked with seed 344 before any run, through `dmc context-check` as play runs it, in three arms: this branch on the dm-036 copy, `main` on the same copy, and `main` on the pre-records copy. Each turn's own output is kept in the log, and the Present line is as play last wrote it. The check passes when the branch's mean tokens a turn is under #344's 1,530 and under `main`'s, no word line repeats within a log part, and no output passes the 9,500-byte cap. (The first line, at most 1.15 times the pre-records arm, came from estimates that put the hook's other parts near 1,190 tokens a turn; replayed as play runs they are about 245, so any rows part costs more than 15%. The maintainer replaced it on 2026-12-11, after the result below.) Under 30 minutes; no model. Tests and docs are updated, and CI is green. A full 123-log run is for the maintainer to ask for after a pass.

## Result (2026-12-11)

The quick check, run on the maintainer's computer (Windows, the real `dmc` binaries; 15 logs, 526 turns, 562 s):

| Arm | Mean tokens | Median | p95 | Max | Over cap | ms p50 | Repeated word lines |
|---|---|---|---|---|---|---|---|
| Branch, dm-036 copy | 313.1 | 70 | 1,564 | 3,792 | 0 | 398 | 0 |
| `main`, dm-036 copy | 360.6 | 122 | 1,600 | 3,760 | 0 | 407 | 557 |
| `main`, pre-records copy | 243.4 | 70 | 1,180 | 3,776 | 0 | 220 | 0 |

**Pass:** 313 is under 1,530 and 13% under `main` (−47.5 tokens a turn; the port said −42); no repeats; nothing over the cap; run time unchanged against `main`. Against the first line it was 1.286 (85% bound 1.336). The rows part now costs about 70 tokens a turn over the pre-records copy, as the port said.

## What #291's 2,112 measured

#291's rows mean (925 tokens) is the cost of a scene's *first* message, paid on every turn:

- The rows part prints a person's block once per scene, and reads "once" back from the log's `Called, scene` headers (`src/Dmc.Cli/Retrieval/RowsReminder.cs:62`, `Shown` at `:255`).
- #291 cut each real play log just before the message. Those logs hold the old canon and sheet output, but no rows header: the newest play log (`a6e6ae81…`) is from 2026-11-26, and records came on 2026-11-28 (backup `rorns-landing_backup_20261128164223.zip`). So every turn was a new scene for everyone present.
- A Python port of `RowsReminder.Lines` (project files `344/rows.py`, `sim.py`; not shipped) on the dm-036 records reproduces it: over 4,161 typed turns in 123 logs (#291: 4,126 of 4,144; the port drops fewer), rows mean 2,322 B, or 928 tokens by `Measurement.Tokens` (`src/Dmc.Cli/Size/Measurement.cs:144`), against #291's 925. Per turn: "says" lines 987 B, "called" lines 937 B, header 164 B, word lines 125 B, relationships 109 B. No dm-036 record has limits.
- As play runs it (`344/sim2.py`): headers fed back, and the Present line from play's last edit or read of `game-state.md` (known on 4,046 turns; 254 scene changes). Then the rows mean is **283 B, about 112 tokens** a turn; p95 is 1,917 B.

Under #291's method, no trim that keeps the "says" lines can pass. They and the header come to 1,151 B (460 tokens) a turn, over the 343 tokens left under 1,530.

Port limits: it skips the fresh-log rule (`src/Dmc.Cli/Commands/ContextCheckCommand.cs:78,83`), which biases high. It ignores the Combat tracker and reads no Present before play's first read, which biases low. It uses a fixed room of 9,300 bytes, not `left` (`:82`), and skips archives by name suffix. Its figures are estimates; the build measures the real binary.

## The changes

1. **A word line prints once per log part** (`RowsReminder.cs:121-128`). Today a message prints the line of every row word it holds, each time (spec 032's clarification, `specs/032-who-calls-whom/spec.md:239`, `research.md:74`). In play that is 125 of the 283 B a turn.
   - `Shown` (`:255`) returns a record `(Pairs, Lines)`. `Lines` holds every line starting with `"` in the part's `UserPromptSubmit` attachments.
   - `Lines` gets a new parameter `seen`, and the word loop skips a line found there by exact text. A word whose rows changed prints again, and everything prints again after a compaction.
   - The prefilter (`:262-263`) widens from the header text to `UserPromptSubmit`.
   - Port (`344/sim_words_once.py`): 283 B → 180 B (112 → 70 tokens) a turn; p95 1,917 → 1,835 B. #291's method: 0.
   - #342 rewrites `For` around the `Shown` call and adds two parameters to `Lines`. Its fourth pass is untouched, but whichever PR lands second resolves a text conflict in `For` and in the `Lines` signature.
2. Nothing else changes: not the blocks, not the passes, not `CapBytes` (`:24`), not `ContextCheckCommand`.

**What the player gains** (Core 2): the same rows. Nothing that prints today stops printing while it is still in context, and play pays about 40 tokens less a turn. A risk: an ambiguous word's line printed long ago in a long part is far back. That is the same trade spec 032 made for the blocks.

## The simpler way considered

No code change; fix only the measure (Decision 1), which the port says already passes. This is not the recommendation: the word lines are the largest repeat left, and the fix is about 20 lines. It is Decision 2's other answer.

Also considered:
- Dropping the "called" line: real play 112 → 96 tokens (`sim2.py`), 70 → 56 with change 1 (`sim_words_once.py`). `.docs/decisions.md:1107` rejected this on 2026-11-27, so it is Decision 3.
- Word lines only for words that mean two persons (7 of 121 words, `sim3.py`). This breaks #263's probes, which print a one-person word on purpose (`tests/Dmc.Tests/ContextCheck/RowsReminderContract.cs:58-60`).

## Cost count (Development 1)

`kit/dm-rules.md`, skills, templates: 0 bytes. `dmc size`: unchanged. The hook: about −42 tokens a turn in play by the port; the build gives the real figure. Run time: each `UserPromptSubmit` attachment of the part is now parsed (it was each header line); the build reports median and p95 against `main` (T050: 320/395 ms). Install and `dmc update`: no new step (Development 3).

## Migration and slip test

No migration: what the hook prints changes, not what campaign files hold (#344).

No slip test: the rule was dropped (#343, PR #348).

## Tests and documents

Tests (`RowsReminderContract`, in-process and black-box; logs written with string `content`, as play writes them, `.docs/decisions.md:720`), one each:
- A word line printed in a part does not print again in it.
- It prints again after a compaction boundary.
- It prints again when its rows change.

Existing tests stay, `:135` and #342's `ALongUnknownLineNeverKeepsOutTheRestOfABlock` included.

Measure: `Measure-HookQuickCheck.ps1` (project files `344/`; it stays out of the repository because it reads play logs, as #291's scripts did). The maintainer runs it with one command after the build, and it prints one summary table. It builds both `dmc` copies from worktrees and restores the pre-records arm from `rorns-landing_backup_20261128164223.zip`, stopping if it holds `records/`. It reads each log once and replays each typed turn: the log up to the message, play's own `UserPromptSubmit` output left out, the arm's earlier outputs put back after their messages, and the Present line set. It reports mean, median, p95, max, outputs over the cap, median run time and repeated word lines per arm. `-Also291` adds #291's method for comparison. Why 15 logs is enough: 2,000 resamples of 15 logs through the port put the rows mean between 58 and 90 tokens 85% of the time, against a margin of about 200 tokens.

Documents:
- `.docs/dmc-reference.md:1010`: once per log part.
- `.docs/decisions.md`: a new entry for the change, the measure, and why #291's figure is a first-message cost.
- `.docs/roadmap.md`: #344's row.
- XML summaries: the class (`RowsReminder.cs:11-12`), `Lines` (`:100`) and `Shown`.

## Decisions taken

- Word lines are matched by exact text, so a changed row is never hidden by an old line.
- The port and replay scripts live in the project files (`344/`), not the repository, because they read play logs.

## Decisions for the maintainer

1. **Measure as play runs it, against a pre-records arm measured the same way, with the 15-log quick check.** Agreed 2026-12-10. #291's method charges a scene's first message on every turn; under it only cutting the "says" lines could pass.
2. **Word lines once per log part** (reverses spec 032's "each time"). Recommended: it is the largest per-turn repeat left, for a small change. The other answer is no code change.
3. **Keep the "called" line** (`.docs/decisions.md:1107`). Recommended: 14 tokens a turn in play is not worth reopening that ruling.
