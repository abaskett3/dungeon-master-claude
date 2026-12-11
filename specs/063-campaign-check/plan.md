# Plan 063: the campaign check (#358)

## Goal and done

**Goal.** The player asks DMC to check itself ("something feels off", or `/dmc-check-campaign`). A tokenless `dmc` count shows whether the story moves; DMC reports in a few out-of-character lines, proposes fixes (arc, clock, characters, stale lines) and writes them on the player's word. The full save offers it on drift. Never silent, never an encounter to fill a quota.

**Done when:**
- D1. `dmc campaign check NAME` prints per-session counts and one verdict line, `check: steady` or `check: drifting (<reasons>)`, from the files alone, with no model call. The output is at most 1,000 bytes.
- D2. In fixtures, a stretch of 3 sessions with no beat moved is drifting. A stretch that moves beats with no encounter is steady. Pre-change logs are skipped.
- D3. `/dmc-check-campaign` exists, the README lists it, and the toolkit tests pass.
- D4. The full save's Mix step counts encounters, not fights, and sets no quota. The full save offers the check when the verdict is drifting.
- D5. "Encounter" is defined once, in `kit/dm-rules.md`.

## Changes

1. **`kit/templates/session-log.md:12-23` (the scene block comment).** Add two lines, each written only when true:
   - `Beat: <the Arc plan beat this scene moved>`
   - `Encounter: <kind>, <objective>, <how it ended>`

   #359 fixes the kind and objective words. Only new state; it lives in the logs (Core 1). Its rule's home: `kit/dm-rules.md:72` gains "with a Beat or Encounter line when true" (as Slip has :95; Development 6).
2. **`src/Dmc.Cli/Campaign/CampaignCheck.cs`** (new). A `check` subcommand of `CampaignCommand.cs`, beside `verify` and `compare` (`.docs/dmc-reference.md:311-326`). It reads the last 6 logs in `story/sessions/` outside comments (`ReadSet.OutsideComments`) and counts:
   - scenes (`^### Scene [0-9]+:`, as `kit/skills/dmc-resume-campaign/SKILL.md:27` does);
   - `Beat:`, `Encounter:` and `Slip:` lines (the Slip shape is at `kit/templates/session-log.md:22`);
   - sessions since the last Beat and Encounter;
   - the slip average of the last 3 sessions against the earlier logs' average.

   A log whose template comment has no `Beat:` is pre-change and skipped by the beat rule; in a post-change log a missing Beat line is a stall, so a DM that stops writing them is caught.

   **Drifting** means either of:
   - no Beat line in the last 3 post-change sessions;
   - slips of at least 1 a session, and at least twice the earlier average.

   Encounters are context, never a reason alone. No plan content is printed.
3. **`kit/skills/dmc-check-campaign/SKILL.md`** (new, about 2.5 KB, loaded only when used). The skill:
   - runs `dmc campaign check NAME`;
   - tells the player in at most 4 out-of-character lines what the counts say, never what the plan holds (the rule at `kit/skills/dmc-campaign-full-save/SKILL.md:52`);
   - proposes fixes, each pointing at its home:
     - the arc: run `dmc size NAME --arc` privately and fix its lines (full save :52), plus Revise, Pace and Clocks (:45-47), so that the next scene goes to an unplayed beat (`kit/dm-rules.md` § Running the story);
     - the characters: each party member's level against the PC's, using the Progression milestone line (:49) and `dmc-character-sheet-update`; and anyone in recent Present lines with no sheet, record or minor-NPC row gets one;
     - the files: `dmc size NAME --check`, and loose ends the player agrees to close;
   - writes fixes only on the player's word, then plays on.
4. **`kit/skills/dmc-campaign-full-save/SKILL.md:48` (Mix).** The step changes in three ways:
   - A kind of play missing from recent scenes means the next beat may use it when it fits the story. It never means adding one.
   - "Combat" becomes "encounter".
   - The Last played example becomes `encounter sA.B, beat sC.D, check sE.F`.

   After the `--arc` loop (:52), the full save runs `dmc campaign check NAME`. When it says drifting, the save's report offers the check in one line. The template's Mix line (`kit/templates/campaign/story/dm-notes.md:17`) is #359's.
5. **`kit/dm-rules.md:66`.** The word list gains: "An **encounter** is a scene with stakes and an obstacle: a fight, a chase, a negotiation, a puzzle, a hazard; **combat** is initiative and turns."
6. **README.md:51-63.** List `/dmc-check-campaign`.

## Simpler ways considered

- **Count loose ends carried forward.** Rejected. A local scripted pass over Rorn's Landing's logs (unverified here: not in the repo) found loose ends carried 10 to 18 sessions inside the healthy stretch, sessions 14 to 28. The count cannot tell drift from normal debts.
- **Count fights, or in-world time.** Counting fights sets the quota the player rejected. In-world time does not separate the stretches: sessions 14 to 28 and 29 to 39 each cover about three in-world days (the same unverified pass).
- **Arc flags and people without records in the count.** Arc flags are spoilers; the full save loops on them and the skill runs them privately. A name with no record cannot be found by `RecordIndex`, which returns only people who have records (`src/Dmc.Cli/PersonRecords/RecordIndex.cs:56`). That check goes to the skill as a step instead.
- **A model-run audit (`review-transcript`).** Tokens every run (Core 3).

## Cost (Development 1)

- **`kit/dm-rules.md`:** about +190 bytes: the definition (+130) and the pointer at :72 (+55).
- **Full save:** about +250 bytes.
- **The new skill:** about 2.5 KB, paid only when it runs.
- **`session-log.md`:** +170 bytes in every new log's comment. The resume reads a log whole when it has fewer than 3 scenes or the last save does not cover it (`src/Dmc.Cli/Size/ReadSet.cs:532-535`). About +70 tokens there, plus a line per beat or encounter scene; the build reports `dmc size` before and after on a fixture.

## Migration (Development 2)

None: the new lines are optional and pre-change logs are skipped; Last played is rewritten each save; the check is read-only (closed campaigns too). Install and `dmc update` gain no step (Development 3).

## Tests and documents

- **`tests/Dmc.Tests/Campaign/CampaignCheckTests.cs`.** Built on invented fixtures (CLAUDE.md, What goes in):
  D2's stretches, pre-change and mixed windows, a post-change stall, the comment's sample lines not counted, the slip rule, the 1,000-byte cap.
- **Toolkit tests:** the skill's name, the README, and the commands in prompts (`.docs/development.md:83`). The cap test at `ToolkitTests.cs:1415` gets a history line.
- **Documents:** `.docs/dmc-reference.md` § campaign, `campaign-files.md` (Beat, Encounter), `user-guide.md`, `development.md` test table, `roadmap.md`, `decisions.md` ("The campaign check measures beats, not fights"); `CampaignCommand.cs` summary and usage (:10, :23).

## Decisions taken

- **Beat lines are the main measure**: only they separated the two stretches.
- **Encounters never trigger**: "I don't want fighting for the sake of fighting" (the player).
- **Companion levels and people without records are steps in the skill, not counts.** Levels have no common field (the dragons grew by stat block), and the record index cannot find a name it lacks.
- **#359 owns** encounter kinds, objectives and the template's Mix line.
- **The branch is `claude/project-thread-4lg9xf`,** the only branch this session can push.

## Open for the maintainer

1. **Scope change.** #358 asks for the check to flag Rorn's Landing's sessions 29 to 39 and the dragons left at level 7. Those logs have no Beat lines, so D2 is tested on invented fixtures instead. The dragons become a step in the skill, not a count. Recommended: accept; it keeps play text out of the repo.
2. **The thresholds:** 3 sessions without a beat, and slips at least 1 a session and twice the earlier average. Recommended: ship them and tune from the next campaign.
3. **The names** `dmc campaign check` and `/dmc-check-campaign`. Recommended: keep.
4. **About 190 bytes over the `dm-rules.md` cap.** Recommended: raise the cap, as plans 058 and 062 did (`ToolkitTests.cs:1405-1413`). No cut found changes no instruction.
5. **Beat lines are reported by DMC itself, so their honesty is unverified.** Recommended: ship as is, and check them against transcripts in the first sessions played.
