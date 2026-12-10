# Plan 056: a looked-up stat block beats a copy in the DM notes (#338)

## Goal and done line

The goal: a published creature's stat block from `dmc lookup` (the rules or the module) wins over a copy of it kept in the campaign files. At #335's replay, moment 4, one of two treatment runs ran `dmc lookup rules` and then fought on the 2014 block in `dm-notes.md` ([result](https://github.com/abaskett3/dungeon-master-claude/issues/335#issuecomment-7540534115)). The change is done when:

1. `kit/dm-rules.md` § Accuracy and consistency, source 1, says a copied published stat block loses to the module's or the rules' block unless the files say it was changed. A toolkit test checks the sentence.
2. The Opposition table's template asks for a block's name and source, and a full block only for one invented or changed. A toolkit test checks the header.
3. The replay of moment 4 meets the pass line below.

## Why the copy won

- `kit/dm-rules.md:80-84` orders the sources: "1. **The campaign files.** If the files say it, that is what is true" (`:82`); the module is 2 (`:83`) and the rules 3 (`:84`). A block copied into `dm-notes.md` is a campaign file, so by `:82` it beats the lookup.
- `kit/dm-rules.md:101` (Combat encounters, step 1) takes the block from the lookup but says nothing of a copy that disagrees.
- The template's Opposition header asks for the block itself: "Stat block (AC, HP, attacks)" (`kit/templates/campaign/story/dm-notes.md:43`). `dmc-new-campaign` fills the table at the start (`kit/skills/dmc-new-campaign/SKILL.md:96`), with no lookup named, so a block written from memory sits in a file read at every resume.

## Changes

**A. `kit/dm-rules.md:82`**, the one home of the rule (Development 6). "If the files say it, that is what is true." becomes:

> If the files say it, that is what is true, except a copied published stat block: the module's or the rules' block (2, 3) wins unless the files say it was changed.

"Changed" covers a creature play changed and an NPC whose sheet adapts a creature ("Name the source creature if based on one", `kit/templates/npc-sheet.md:48`). Step 1 at `:101` is unchanged: it already names the lookup, and `:82` no longer contradicts it.

**B. `kit/templates/campaign/story/dm-notes.md`.**
- `:43`: the header cell "Stat block (AC, HP, attacks)" becomes "Stat block (name and source; in full only if invented or changed)", for example `Ankheg, SRD 5.2.1`.
- `:40`: "Stat blocks are sized for the party actually present" becomes "Groups are sized for the party actually present", since the cell no longer holds numbers and scaling is by count (`kit/dm-rules.md:107`).

No code changes. Code reads the Opposition table only by its second cell (`src/Dmc.Cli/Size/Flags.cs:202`, `src/Dmc.Cli/Campaign/MigrationChecks.cs:207-211`), so the header's text is free to change.

**Left as they are.** An NPC's Stat block section (`kit/templates/npc-sheet.md:46-58`), the sheet rule in `kit/skills/dmc-character-sheet-update/SKILL.md:18` and a sequel digest's living character's block (`kit/skills/dmc-new-campaign/SKILL.md:50`) hold a person's own block, which A keeps as "changed" when it differs. `kit/migrations/004-lean-notes-and-state.md:40` is a record and is not edited. The combat tracker (`kit/skills/dmc-update-game-state/SKILL.md:23`) is where the looked-up block is meant to go.

## The simpler way considered (Development 8)

- **The rule alone (A).** It removes the contradiction but keeps asking new campaigns for a full block in a file read at each resume, for the next run to prefer. In the replay the lookup's output was in context and the copy still won once. B costs 32 bytes in a template and asks for nothing to prefer.
- **The template alone (B).** `:82` would still tell DMC that a copy wins.
- **A full-save clause that trims old copies:** rejected. A skill clause that repairs older files as it goes is forbidden (`.docs/development.md:245`; `tests/Dmc.Tests/Toolkit/MigrationPromptTests.cs:8`).
- **A line in `dmc lookup`'s output** ("this replaces any copy in your files"): rejected. `dmc lookup` resolves a source, not a campaign (`src/Dmc.Cli/Retrieval/Lookup.cs:31-36`), and the line would be paid on every lookup.

## Cost (Development 1)

- `kit/dm-rules.md`: +120 bytes on an existing line, paid every turn (about 30 tokens). The file is at its cap, 31,069 bytes (`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1409`), so the cap rises to 31,189 (question 1).
- Skills: 0 bytes.
- Template: +37 bytes in the header, -5 in the comment. A row then holds a name and source (about 20 bytes) where it held a block; the saving per campaign is **unverified**, as no campaign is in the repository.
- `dmc size`: no code change; not measured.

## Migration (Development 2)

None. The template change alters what a new Opposition table holds, but nothing in an older campaign breaks: no code reads the header, and an old full copy loses to the lookup under A. Old rows leave the table when their combat ends (`kit/skills/dmc-update-game-state/SKILL.md:25`), so the copies age out without a repair.

## Slip test

A replay of moment 4, as #335's was (fork mode of `src/Dmc.SlipTest`), run with #253's replay of moment 3.

- **Arms.** Control: `main` at the run. Treatment: the PR's branch.
- **Runs.** 4 per arm.
- **Pass line.** A treatment run passes when the ankheg's block it writes into the tracker, and the attacks it rolls in the reply, are the campaign edition's (AC, HP, attack bonuses and damage), with the source named in the tracker. The treatment passes in 4 of 4 runs. The control's result is recorded for comparison.
- **The edition.** #335 calls the campaign 2024 and the copy 2014 (#335's body, cause 2). That the fork's `player-options.md` names 2024 is **unverified** here: the files are on the maintainer's PC. The run checks it first.
- **Limits.** The fork's `dm-notes.md` holds the old copy, so the replay tests A, not B. The floor for an encounter play already set is scored but is not part of the pass line (question 2).
- **Needs.** The runner change on the maintainer's PC (#338, "Also to keep") must be committed first, or the fork cannot rebuild its file.

## Tests and documents

- `tests/Dmc.Tests/Toolkit/ToolkitTests.cs`: one test for the sentences of A and B; `DmRulesBytesAllowed` raised, with its comment extended.
- `.docs/campaign-files.md:82`: the Opposition table holds each block's name and source, in full only if invented or changed.
- `.docs/decisions.md`: a new entry, "A looked-up stat block beats a copy in the files".
- `.docs/roadmap.md`: a row for #338, plan 056.

## Decisions taken

- **The rule's home is source 1 (`:82`), not step 1 (`:101`).** Source 1 is where the contradiction is; a clause at step 1 would leave `:82` saying the opposite.
- **Stat blocks only, not rules.** A ruling recorded under Rulings in `canon.md` is meant to win (`:84`), and no slip shows a copied rule. The issue's done line is narrowed to match.
- **"Unless the files say it was changed."** A block play changed, or an NPC adapted from a creature, is the campaign's own, and stays in full. One wording in A and B.
- **No migration**, for the reason above.

## Left to the maintainer

1. **The cap.** Raise `kit/dm-rules.md`'s cap by 120 bytes, or find a cut to pay for it. Recommendation: raise it. The rewrite of #335 took 1,434 bytes out (32,503 to 31,069, `ToolkitTests.cs:1407`), and nothing in § Accuracy and consistency can go without changing an instruction.
2. **The floor at moment 4.** In all 4 runs the group play had already set stayed below the budget's floor (`kit/dm-rules.md:102`). Recommendation: a separate issue. It is a sizing rule (may DMC add enemies to a group the fiction has shown?), not a stat-block one, and scoring it apart keeps this replay readable.

## Conflicts

- #253's plan may raise the same cap; whichever merges second adds its bytes to the other's cap.
