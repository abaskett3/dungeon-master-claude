---
name: dmc-campaign-full-save
description: Write the complete current state of the campaign to disk and verify it, so a new session could resume with no other context. Use when the player asks to save, when stopping play, before /compact or /clear, and at natural breaks in a long session.
---

# Campaign full save

The test for this save: a new DMC with none of this conversation, reading only the files, could continue the game and the player would notice no difference.

The campaign folder is `adventures/<name>/`, where `<name>` is in `adventures/.active-campaign`, or is the campaign the skill that called this one names.

## 1. Game state

Follow the `dmc-update-game-state` skill so `game-state.md` matches this exact moment, including a combat in progress. This file is read whole at every resume: after the update, keep it within the budget `dmc size` checks in step 7, one fact per line, with anything that is history (it belongs in the session log) cut. Keep a Legacies folded line.

## 2. Character sheets

For each party member and NPC who appeared since the last full save, follow the `dmc-character-sheet-update` skill. Check for anything gained, lost, learned or changed: items, clothes, gold, XP or level, spells, relationships, attitudes, goals, injuries, what each NPC now knows. Where a History entry from this session overturns a standing line or the stat block (a trait lost, an item given away, a new home), fix that line too. Anyone under "With the party, not in it" whom the player directed in combat this session is in the party, an ally: move their block into Party status.

Add an entry to `records/minor-npcs.json` for any named bit-part character met (`records-format.md` of the `dmc-character-sheet-update` skill). Promote anyone who has become recurring to their own sheet, moving their entry into their record.

For each place the session went to or fixed something about, follow the `dmc-update-place` skill: give a place that now earns a record its record, and move into it its lines from `story/canon.md` § Places and from its parent's `here`.

Keep each ally's or companion's play card current and within its budget, write one where `dmc size` says a sheet has none, and keep each of its numbers on the card only. Keep every sheet's history (`## History`, or the older `## Notes` / `## History with the PC`) as its last section. Split any line that has grown into a paragraph, and keep each sheet within the budget `dmc size` checks in step 7. Move dated history older than the current stretch of the story into the person's archive, `records/<name>-history.json` (create it if missing, as `records-format.md` says; resume does not read it): each entry keeps its text and source, its list the section it came from; remove it from the record. Leave the sheet with what is true now.

## 3. Session log

Append any scenes not yet written to the current `story/sessions/session-NNN.md`. If the session is ending, fill in its closing section.

## 4. Canon

Go back over the session for facts you established and did not log: names, places, distances, prices, dates, lore, promises made by or to the PC, rulings. Add each to `story/canon.md` under the right heading. One line per fact, with the session number; a new person's People line starts with their bold name, then `(also: …)` with any other names and role words the player may use for them alone. A fact that must hold in every scene (a standing ruling, an immunity, a house rule) goes under Rulings, on a play card or under Pending; do not move existing lines to do it.

Then prune. Merge lines that say the same thing, replace a superseded fact instead of keeping both versions, and delete anything struck through or marked void. Every line left should be true now.

Then split. Keep each line to one fact in a sentence or two. A line that has grown into a paragraph is split into one line per fact, or its detail goes on the sheet it belongs to, so that a search finds the one fact it is after.

Then archive, every full save, not only when it seems worth it. Move lines in bulk: append the whole block to `canon-archive.md` in one Edit and remove it from `canon.md` in one Edit, never one Edit per line. Run `dmc size <campaign> --check` now. If the output says canon is over its limit, move the lines whose subject can no longer come up (a person dead and done with, a place left for good) to `story/canon-archive.md`, under the same headings; create it if missing. The line says how much to move to reach the archive mark: move at least that much in one go, then run the check again, so the next session's additions do not push canon straight back over. Split by whether the subject is still live, not by age: anyone or anything that can still come up stays. A Timeline line about a combat may move like any other: when its people come up, the archive is searched (CLAUDE.md § Accuracy). Never move lines out of **Rulings** or **Prices, debts and promises** to the archive: settle those by pruning (a debt paid or a promise kept is deleted, or reduced to a clause on the person's line if it still matters). From Prices, debts and promises, move a promise with no end to `story/promises.json` and an event or lore to its section; bring a ledger promise that is coming due back as a line. If nothing more can be moved because every remaining subject is live, leave the file as it is: a long canon is legitimate. Say so in the step 8 report.

## 5. DM notes

Update `story/dm-notes.md`: threads opened, advanced or closed; what offscreen factions and antagonists have done in the meantime; what you plan to pay off later; what you learned about what this player enjoys.

Then check the arc, in a few lines of `dm-notes.md` and not out loud:

- **Arc plan.** If the campaign is homebrew, or its module is finished, and `dm-notes.md` has no Arc plan or the arc's last stage is done, plan the next one now in that section (add it from `templates/campaign/story/dm-notes.md` if missing), following `dmc-new-campaign` step 4a (read only that step). Where the plan lacks what the template's comment asks for (the structure, each stage's beat and budget, the current stage's start, milestones as achievements, and, in Antagonists, each antagonist's next move, impulse, grim portents and impending doom; in Secrets, three clues for each secret the main plot needs), add it from what the files say. Never delete a template comment.
- **Revise.** In those campaigns, if a stage still ahead is untrue, whenever play made it so (an antagonist dead, the arc's goal changed, a stage put off: the player said later or turned its hook down, or its budget ran out before it began), revise the stages still ahead as step 4a says. If nothing is untrue, change nothing.
- **Pace.** In those campaigns, compare the sessions since the current stage began with its budget. Over it, write in the stage how its next scenes tighten toward the next one, or revise. Never cut an open exchange or a choice short for it.
- **Clocks.** In every campaign (in a module campaign, the next move comes from the module), each antagonist's next move names the session by which it happens (`by s14`); restate one timed only by an in-world date. When its session has come, the move happens in the world: on their line, write what changed and `Show next session:` the sign of it where the party is (news, a consequence, a changed place, an NPC's reaction), and give them a next move (in a homebrew campaign, their next grim portent). Delete a sign once it has been shown.
- **Mix.** Look over this session's scenes as you logged them in step 3, and the previous log's Session end. If they held no encounter, no check that mattered or no exploration, or one party member's strengths never came up, let the next beat use it where it fits the story, as `CLAUDE.md` § Running the story steers play; never add an encounter only to fill the gap. Record the check as one line at the end of the Arc plan, overwritten each save (`Last played (as of s12): encounter s10.3, beat s12.2, check s12.1, puzzle s9.2`), never as a log of sessions; it is not the stages' planned mix.
- **Progression.** Under milestone leveling, if a milestone's achievement, or a victory of the same weight, was reached and not yet awarded, add a Pending line in `game-state.md` (`Milestone: level N at the next rest`) and mark it awarded in the Arc plan; the level-up follows `dmc-character-sheet-update` at that rest. If the party has had no way to earn money this arc, put one in the next stage.
- **Promises.** Every Foreshadowing line has a consequence and roughly when it comes due; give one to any that lacks it.

Then run `dmc size <campaign> --arc` and fix each line it prints in `dm-notes.md` by the check it names; run it again until it prints nothing. A dead person who still acts (a ghost) stays, with `dead` and why on the line that names them. Never mention these lines to the player, in play or in the report.

Then run `dmc campaign check <campaign>`. If its last line says drifting, end the step 8 report with one out-of-character line offering `/dmc-check-campaign` ("The story has stalled lately: want me to run a campaign check?"); never run it unasked.

Bring the Opposition table up to date (who is dead, who has moved, what the party now knows), and check that no other file gives a different count. Move the rows of any group a finished combat ended to `story/dm-notes-archive.md`, as `dmc-update-game-state` does when a combat ends: the table holds only enemies the party may still meet. Resume reads it down to its secrets and recall searches the rest, so it should hold what is still ahead, not what has happened. Delete plans the story has overtaken and anything voided by a rewind, including any section you added for a stretch of play that is now over; keep what is still true in it as a canon line or a secret first. In the Arc plan, a finished stage is cut to one line marked done (what changed), so the check below can tell when the arc is over, and finished beats of the current stage are deleted. Move threads that are closed to `story/dm-notes-archive.md` (create it if missing), which resume does not read. Never move the Opposition table's live rows, the Arc plan, secrets, open threads, foreshadowing or the notes about this player. Keep the notes about this player as lasting statements, not a diary: merge dated lines that say the same thing, delete what `player-options.md` already says, and keep the section within its budget. Split long lines, and keep the whole file within the budget `dmc size` checks in step 7.

## 5a. Module progress

Only if `module-progress.md` exists. Bring it fully up to date: current chapter and area, the digest section to read next, every area entered or cleared, each encounter with the scaling used and its outcome, module NPCs' status, treasure and clues found or missed, scripted events fired, and any deviation from the text with what it changes later. Check that the next chapter the party is likely to reach has been ingested; if not, tell the player it needs ingesting before then.

## 6. Summary

Rewrite `story/summary.md` to include this session. Keep it within the budget `dmc size` checks in step 7: recent events in some detail, older arcs compressed to a few sentences each. It should read as a briefing for someone taking over as DM. Do not drop anything that is still an open thread.

## 7. Consistency check

Check the facts this save changed against each other with targeted reads: Grep each changed file for the values you are comparing (HP, slots, items, gold, location, time, the names you added) in one message of parallel calls, and Read only the lines or sections the Grep points at. Re-read a whole file only if an edit to it failed or you rewrote it. Do not check from memory: the point of this step is to catch what you think you wrote but did not. Confirm:

- HP, resources, inventory and gold agree between `game-state.md` and the sheets of the party members (an ally's or companion's on its play card).
- Location and time agree between `game-state.md` and the end of the session log.
- Every quest in `game-state.md` appears in the summary or session log, and none is marked both active and complete.
- No name is spelled two ways. No new canon line contradicts an older one (search for the subject).
- Records: run `dmc records check <campaign>` and fix each finding (a `sheet-and-record` finding: the Markdown sheet's lines go into the record, then the sheet goes; a `place-in-canon` finding: the canon line goes into the place's record) as the `records-format.md` of the `dmc-character-sheet-update` skill says, or ask the player when only they can settle it (who says a word, a sample line they wrote).
- `canon.md` is under its limit (step 4's check, after both the split and the archive), or every subject left in it is live and you have said so in the step 8 report.
- Sizes: run `dmc size <campaign> --check`. First, fold each `legacy:` line's file into canon as world knowledge unless the characters saw it, adding the record the line gives to `game-state.md`'s `- **Legacies folded**:` line; on `legacy due:`, update `legacy.md` as `templates/legacy.md` says. On `split due:`, trim nothing for it: do what the line says in the step 8 report, in a sentence or two (the offer: `dmc-close-campaign` § A split). A line ending `(not the full save's to trim)` names a file the save never trims (a session log): leave it. For each other line, trim dead text from the file it names, as steps 1 to 6 say (history out of `game-state.md`, finished combats and plans out of `dm-notes.md`, paid debts and kept promises out of canon, long lines split), and run it again. The save is complete when it prints no other line, or when the step 8 report names each one still printed and why it stays: every subject left in the file is live, or the flagged text is still needed (an enemy that fled and may return).

Fix what you find. If two sources disagree and you cannot tell which is right, ask the player.

## 8. Stamp and report

Set the "Last full save" line in `game-state.md` to the real-world date and time, the session number and the last scene of the session log this save covers, for example `2026-10-17 18:40, session 8, through scene 33`. Resume uses the scene to tell whether the log has scenes that were never saved.

If this save is a planned break (the player accepted a break offer and will start a fresh session), also add this line under Pending in `game-state.md`: `Planned break: restate the immediate situation only.`

Tell the player, briefly and out of character, that the save is complete and what it covers: session number, where the story stands in one sentence (in the names the character knows, never a label from `dm-notes.md`), and any discrepancy you corrected. Name any line `dmc size` still prints and why it stays (step 7). Do not list every file. For a planned break, end by telling them it is safe to type `/clear` and then `/dmc-resume-campaign`.
