# Implementation Plan: Say what an inference is, and that it is not a fact

**Branch**: `claude/project-thread-vcxomv` (spec 038) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

Two sentences go into `kit/dm-rules.md` § Accuracy and consistency, item 1 (line 71), after "If the files say it,
that is what is true.": a line marked `(inference)` is a guess, never narrated as settled or built on (ask, or keep it
vague); and what DMC infers and play never settled is written only so marked, or not at all. That item is the one
home; `dmc-update-game-state` step 5 points at it. The 216 bytes are paid for by 192 bytes of cuts that change no
instruction and 24 of the 31 bytes the cap left.

## Where each rule lives (Development 6)

| Rule | Home |
|---|---|
| A marked line is a guess, not a fact | `kit/dm-rules.md` § Accuracy and consistency, item 1 |
| Mark an inference, or leave it out | The same item; `dmc-update-game-state` step 5 points at it |
| How a record writes the mark | Unchanged: `records-format.md` § Sources, source `inference` |
| The design rule | `.docs/architecture.md` § Design rules, "The files are the truth" |

## Cuts that pay for it

| Line | Cut | Bytes |
|---|---|---|
| 18 | "(those are the toolkit's own staging folders)": a reason, not a rule | −46 |
| 55 | "not later" in "when they happen, not later": says the same twice | −11 |
| 113 | "Never trust your memory of a published adventure.": the bullet's own heading says it | −50 |
| 139 | "`dmc` also draws the maps and reads PDFs.": a fact about `dmc`, not a rule | −42 |
| 200 | "That is why saving as you go is mandatory.": a reason; § Saving as you go is the rule | −43 |

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. A guess no longer becomes a fact by being read back |
| Core 2 Fun | Pass. A detail that matters is asked, not imposed |
| Core 3, Development 1 Cost | Pass. `kit/dm-rules.md` +24 bytes (32,479 → 32,503, 212 lines), about 6 tokens in every exchange; the new sentences are about 54 tokens, the cuts about 48. `dmc-update-game-state` +45 bytes, paid when the skill is read |
| Development 2 Migration | Pass. None: no template or file shape changes; an unmarked inference cannot be found without the player |
| Development 3 One step | Pass. Install and update unchanged |
| Development 4 Grounded | Pass. Lines cited above; the print's mark checked in `RecordSheet.Mark` |
| Development 6 One home | Pass. See the table above |
| Development 7 | Pass. The test reads files only |
| Documentation 4 | Done: architecture, campaign files, decisions, roadmap |

## Slip test

Not run; spec SC-003 says why. Not under the hold of #248: the change removes a conflict between two rules.
