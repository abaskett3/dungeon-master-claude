# Implementation Plan: The steps that write lines with no source

**Branch**: `claude/project-thread-l7hjqc` | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

Word changes only, in five kit skill files and one clause cut from `kit/dm-rules.md`, each replacing or extending the sentence that let a step write a line with
no source (spec § Background). No `dmc` code: #263 already refuses an unsaid quotation and keeps source marks out of the
budget. One toolkit test per requirement.

## Technical context

- Files: `kit/skills/dmc-character-sheet-update/SKILL.md` and `records-format.md`, `kit/skills/dmc-campaign-full-save/SKILL.md`,
  `kit/skills/dmc-update-game-state/SKILL.md`, `kit/skills/dmc-migrate-campaign/SKILL.md`; tests in
  `tests/Dmc.Tests/Toolkit/SourcedWritesTests.cs`.
- Cause kinds (#266): the setup default rule contradicts `kit/dm-rules.md` (kind 1); the others are kind 1 gaps in a
  step's instructions that let it write kind 3 lines. A kind 1 fix that adds words is tried with the slip test first
  (`review-feedback` § 6): this PR stays a draft until SC-003 is run.

## Constitution check

- **Core, low context use (Development 1):** `kit/dm-rules.md` −20 bytes (the `(also: …)` clause, FR-011). Skills: character-sheet update +758 bytes,
  `records-format.md` +189, full save +593, update game state +526, migrate campaign +389 (+2,455 in all, about 980
  tokens). A skill loads once in a session when it is used; none is read on an ordinary play turn that does not call it.
- **No change breaks a campaign (Development 2):** no template or file shape changes; no migration.
- **Plans grounded in the code (Development 4):** each row of the spec's table cites the line it changes.
- **Each rule has one home:** FR-001 states the sheet skill's rule in the terms of `kit/dm-rules.md` § Accuracy 4, which
  stays the rule's home; the sequel section still names the sheet skill and does not restate it
  (`SequelPromptTests.TheCarriedCharactersRuleLivesInTheSheetSkill`).

## Slip test (SC-003)

Proposed, to fix on #262 before any run: fork points are typed player messages asking for a full save, in story
sessions of Rorn's Landing; both arms in fresh mode from the same copy; per run, the count of existing sheet or record
lines whose text the save changed without a scene or ruling of that session behind it, and of orders past their time
left in `game-state.md`. Runs, seed and pass line in the local prompt's step 4, for the maintainer's approval.
