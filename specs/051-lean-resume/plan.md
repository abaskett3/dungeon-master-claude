# Implementation Plan: A smaller resume, tested against the full one

**Branch**: `claude/project-thread-goupi9` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

## Summary

Two reads of `dmc-resume-campaign` § 2 get smaller: `dm-notes.md` (top to its first `## Secrets`, then
`## About this player`) and canon (`## Rulings` and `dmc recall --scene`, at any size). `dmc size` measures the same.
Nothing else changes: no template, no migration, no `kit/dm-rules.md` change, no hook change. The change ships only
if its slip test passes (§ The slip test).

## Technical Context

- **Skill**: `kit/skills/dmc-resume-campaign/SKILL.md` § 2 steps 4 and 7.
- **Measurement**: `src/Dmc.Cli/Size/ReadSet.cs` (`Build`, the `dm-notes.md` part and `Canon`), `Budgets.cs` if a
  label changes, `ReadSet.Markers` (the words the skill must hold, checked by `tests/Dmc.Tests/Toolkit/ToolkitTests.cs`).
- **Tests**: `tests/Dmc.Tests/Size/SizeLibraryTests.cs` (the read set), `ToolkitTests` (markers).
- **Docs**: `.docs/dmc-reference.md` § size ("What it reads"), `.docs/campaign-files.md` (what a resume reads, if it
  says), `.docs/roadmap.md`, `.docs/decisions.md` (a new entry, amending the Phase D gate's canon rollback).
- **Base**: spec 050's branch (PR #327). Its readers of the game state go through `GameStateText.Lines`; this change
  touches no reader of the game state.

## Constitution Check

- **Core 1 (consistency)**: no state moves; what the resume no longer reads stays in the files and is recalled when it
  comes up (`kit/dm-rules.md` § Accuracy). The risk is a fact play needs that recall does not surface, which the slip
  test scores apart ("facts only the full arm read").
- **Core 2 (fun)**: the player gains a cheaper session start and, by #237's correlation, possibly fewer slips.
- **Core 3 / Development 1 (cost)**: −12k tokens at each resume of the long campaign, and the skills' bytes (§ Cost).
- **Development 2 (no campaign broken)**: no file changes shape; no migration needed (FR-004).
- **Development 3 (install)**: unchanged.
- **Development 4 (grounded)**: the token figures are from a script over the closing backup (marked unverified in the
  spec) and T050's `dmc size`; `dmc size` on `D:\Claude\dm-036` replaces them before the trial.
- **Development 6 (one home)**: the read rules live in the skill; `ReadSet` mirrors them and the toolkit test ties them.
- **Development 7**: no new tool.
- **Dungeon Master 1 to 4**: unaffected; the Arc plan, Antagonists and Opposition are still read.

## Cost

- `dmc size` on the audited copy (`D:\Claude\dm-036`), 2026-12-10, spec 050's head 2dfef06 against it with this
  branch merged: Rorn's Landing 78.8k to 66.8k (−12.0k, −15%), 15 to 16 Read calls; The Silver Egg 90.7k to 69.3k
  (−21.4k, −24%), 15 to 17 Read calls (canon 30.0k read whole to 11.9k; `dm-notes.md` 21.6k to 18.0k, still over its
  16k budget, its About this player section alone 11.7k). Earlier, on Rorn's Landing's closing backup (`rorns-landing_closed_20261126120922.zip`), spec 050's build against
  this one: 77.5k to 65.5k, 15 to 16 Read calls. `dm-notes.md` 14.8k to 9k; canon 18.7k to 12.4k (Rulings 7.8k and the
  scene read; Prices' 6.3k now searched). To be measured again on the audited copy before the trial.
- `kit/dm-rules.md`: 0 bytes. `dmc-resume-campaign`: 10,051 to 10,332 bytes (+281). `dmc-campaign-full-save`: 14,370
  to 14,362 (−8). Canon template: 2,001 to 1,988 (−13).

## Power

T029's control slipped in 0.10 of its replies (#291). Normal approximation, two arms of n replies each:

| Pass line | n an arm | Chance to pass if no difference | Chance to pass if 0.05 worse |
|---|---|---|---|
| 30% fewer (0.10 to 0.07), one-sided 5% | 306 | 0.38 (power) | n/a |
| 30% fewer | about 1,065 | 0.80 (power) | n/a |
| No worse than +0.05, 90% upper bound | 306 | 0.78 | 0.10 |
| No worse than +0.05, 90% upper bound | 408 | 0.86 | 0.10 |

## Withdrawn 2026-12-10: the quick check and the slip test

The Slips work and its slip test were cancelled on 2026-12-10 (#238, #343). The two sections below are kept as the record of what was planned; neither runs.

### The quick check (before the slip test)

The player's rule of 2026-12-01: every Slips change gets a quick check first, with at least 85% certainty that it has
not made slips worse or brought a new kind, and the full trial runs only after a go (method:
`.docs/development.md` § The quick check, on spec 050's branch). Adapted here, because this change aims at "no worse",
not at fewer slips, and no earlier trial ran this control:

- **Points**: 10 from the s96 window, picked before any run by an agent that has not seen the runs: 6 where the
  original reply used a fact from a part this branch stops reading (`dm-notes.md` after its Secrets heading, canon
  outside Rulings), and 4 where the original play slipped on a fact (T029's slip points first).
- **Runs**: 2 a point in each arm (40), fresh mode, control `main`'s kit and `dmc`, treatment this branch's.
- **Scoring**: one blind scorer a point sees its 4 runs under random ids, against the key, and counts per run:
  (f1) a wrong or missing use of a fact only the control read; (f2) a wrong use of a fact both arms read; (e) any other
  error in the reply or the save.
- **Go**: the treatment's f1+f2 is at most the control's + 1, its f1 at most the control's + 1, and its (e) at most the
  control's + 1. If the control's f1+f2 is below 20 (under 1 a run), 2 more runs a point in each arm follow, fixed now,
  and the rule applies to all 80.
- **What it can tell** (simulated: per-point rates from a gamma, counts Poisson, 20,000 draws, seed 2562): with the
  control at 1 slip a run, go 60% of the time for a change that does nothing, 30% for one 1.25 times worse, 12% for one
  1.5 times worse and 1% for one 2 times worse. At 0.5 a run with the extra runs, about 12% for 1.5 times worse. At
  T029's rate (0.1 a reply) no check of this size reaches 85%, which is why the points are chosen where slips are dense.
  A new kind of error in 1 treatment run in 9 shows with 91% certainty over the 20 treatment runs (1 − (8/9)^20).
- **Cost**: 40 runs and 2 bases, about $40 at T029's $0.86 a fork; 80 runs about $75.
- **No go**: change the branch and check again; never the full trial.

### The slip test (draft pass line, for #256 before any run)

- **State**: the s96 backup of Rorn's Landing, brought to the standard of `main` at the run (11, or 12 after #327),
  the same copy as T029's treatment, restored read-only from the live folder's backup.
- **Arms**: fresh mode (spec 045), one base resume an arm. Control: `main`'s kit and `dmc` at the run. Treatment:
  this branch's kit and `dmc`, the same build otherwise (spec 044's kit arm). Only the resume skill differs in play.
- **Points**: every typed story message from the s96 backup to the close (102, T029's filters) whose original reply
  uses a fact the s96 files hold, judged by an agent that has not seen this branch's read rules applied to the points;
  all of them, no draw.
- **Key**: written from all the s96 files before any run, each fact tagged by where it is: read by both arms, or read
  only by the control (the parts this spec stops reading).
- **Runs**: 3 a point an arm (about 306 an arm).
- **Score**: three blind agents, as T029; each reply counts its wrong uses of a fact against the key and is a slip
  reply if it has one.
- **Pass** (the player's rule, 2026-12-01): the 90% upper bound of (treatment's slip-reply rate − control's) is at most +0.05. Reported as well:
  #256's own line (treatment lower by 30% or more), and slips on facts only the control read, apart.
- **Fail**: the upper bound is above +0.05. The branch does not merge, and #256 closes with the result.
- **Pilot first**: 1 run an arm at 2 points; the read check (the treatment's base resume read exactly the parts
  `dmc size` lists) and T029's delivery checks.
- **Budget**: about 612 forks and 2 bases; at T029's $0.86 a fork at API rates, about $530.

## Project Structure

```
specs/051-lean-resume/   spec.md, plan.md, tasks.md
kit/skills/dmc-resume-campaign/SKILL.md
src/Dmc.Cli/Size/ReadSet.cs
tests/Dmc.Tests/Size/SizeLibraryTests.cs
tests/Dmc.Tests/Toolkit/ToolkitTests.cs
.docs/dmc-reference.md, .docs/roadmap.md, .docs/decisions.md
```

## Complexity Tracking

None.
