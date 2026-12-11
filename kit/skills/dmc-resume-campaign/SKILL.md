---
name: dmc-resume-campaign
description: Load a saved campaign from disk and recap it for the player. Use at the start of every play session, after a context compaction or /clear, or whenever DMC is unsure of the current state of the game.
---

# Resume campaign

Rebuild your picture of the campaign from the files. Do not rely on anything you think you remember.

## 1. Find the campaign

Use the campaign the player named. Otherwise read `adventures/.active-campaign`. If neither gives one, list the folders in `adventures/` whose names do not start with a dot (staging folders left by an interrupted `dmc` command) and ask. Write the chosen folder name to `adventures/.active-campaign`.

Then run `dmc campaign standard <campaign>` and say nothing if it prints `current`. Otherwise say one line, out of character: on `behind`, that the campaign's files are behind the current rules, offering to bring them up to date with `dmc-migrate-campaign` (a no changes nothing, and the offer comes back next time); on `ahead`, that `dmc` needs updating; on `unfinished`, that a migration was interrupted and play waits until the player finishes it with `dmc-migrate-campaign` or restores the backup with `dmc campaign restore <campaign>`; on `closed`, that it is closed and a sequel (`dmc-new-campaign`) continues it, then stop. If `dmc` fails, Glob `adventures/<campaign>/.closed`: if found, the same.

## 2. Read, in this order

First run `dmc size <campaign> --check` once. It prints nothing when all is well. A line that a file is near the Read cap means that file may come back cut: read it in parts if it does, and tell the player in one line, out of character, that the campaign's files have grown large and the next full save will trim them. A `notice:` line is a problem with a link to another campaign: tell the player in one sentence. For a `legacy:` line, read that file and no other of that campaign. Any other line is for the full save: do not mention it.

Open each file with the Read tool, one call per file (several calls can go in one message). Do not join files together with a shell command: output over a few thousand words is cut to a short preview, and you would resume without having read your own notes. If any read comes back shortened, read that file again in parts before going on.

1. `adventures/player-options.md` (the player's general preferences; create it from `templates/player-options.md` if missing), then the campaign's own `player-options.md`, which overrides it.
2. `game-state.md`: where things stand right now. Then run `dmc calendar today <campaign>` for the in-world date, and use any weekday it gives.
3. `story/summary.md`: the story so far.
4. `story/dm-notes.md`: your plans. Grep it for `^## ` (line numbers on). Read from the top to the line before the first heading that starts `## Secrets`, then the sections that start `## Foreshadowing` and `## About this player`. Read it whole if it has no `## Secrets` heading, or if `## Arc plan`, `## Antagonists` or `## Opposition` comes after it. Recall the rest (secrets, threads, ideas) when it comes up.
5. Sheets, and only these three kinds: every `character-sheets/pc-*.md`; the sheet of each party member other than the PC, meaning each character with their own block under `game-state.md`'s Party status (the "With the party, not in it" block is not the party); and the sheet of each NPC present in the current scene (named in the Scene block's Present line or in the combat tracker), including anyone listed under "With the party, not in it" who is present. Any other sheet, however recurring the character, is not read now. A party member's sheet with a `## Play card` section: Read from the top to the line before the next `## ` heading after the card, and the rest when play needs it (CLAUDE.md § Accuracy). Read any other sheet down to its history, not through it: Grep it for `^## ` (line numbers on); if its last section is `## History` (or the older `## Notes` / `## History with the PC`), Read from the top to the line before that heading, and read the history only when the character's past comes up. A sheet whose history is in the middle, with other sections after it, is read whole. A person whose sheet is not in `character-sheets/` but in their record (it names the sheet as `"sheet"`): run `dmc records show <campaign> <name> --card` for a party member other than the PC, `--sheet` for anyone else, in place of the Read; it prints the same sheet, each line with its source. Then run `dmc records show <campaign>` with the names of the characters whose sheets you read: who calls whom what, by whom, and what each cannot do, which their sheets no longer hold.
6. The most recent file in `story/sessions/`, for the texture of the last few scenes. Find its real scene headings with the Grep tool (pattern `^### Scene [0-9]+:`, line numbers on, `head_limit` 0; the pattern skips the template's commented example, `### Scene N:`). Then:
   - **Read the tail**: Read from the third-last scene heading to the end of the file (offset and limit). A log with fewer than three scenes is read whole.
   - **Read the whole log instead** when the previous session may have ended without a full save: the "Last full save" line in `game-state.md` ends "through scene N" and the log has scenes after N, or it names an earlier session than this log, or it does not say which scene it went through. Section 3 then rebuilds `summary.md` from the whole log.

   Either way, read the log once; do not read it again in section 3, "Check the state".
7. `story/canon.md`: run `dmc recall <campaign> --scene`. If it prints `story/canon.md is small: read it whole`, read it whole (in two reads by line range if the Read tool says it is too large). Otherwise find canon's section headings with Grep (pattern `^## `, line numbers on, `head_limit` 0) and read these sections whole, whatever the scene, because leaving one out is how a ruling gets contradicted: **Rulings**, and any other section whose comment under its heading says "Always read", except **Prices, debts and promises**, which you recall like the rest. The command's lines are the rest of canon that matters to this scene, best first: read nothing more of canon now, and recall a subject when it comes up (CLAUDE.md § Accuracy). Do not archive anything now: that belongs to the full save.
8. Any map in `maps/` for the current location, except one that Pending in `game-state.md` lists as from the undone stretch of a rewind (never load or draw it). If combat is running or the scene names a map, run `dmc map adventures/<campaign>/maps/live.json --open` so the player has it on screen again (see the `dmc-draw-map` skill), and check its positions against the combat tracker.
9. If `module-progress.md` exists, this is a published-module campaign: read it, then the module's `index.md`, then each heading it names under "Digest to read before continuing" (`chapters/NN-title.md § <heading>; § <heading>`, or an older `chapters/NN-title.md, section <heading>`), with `dmc lookup modules/<module>/chapters/NN-title.md <heading>`, and nothing else of the module; a line that starts `none` names no digest, whatever follows it. If a lookup finds no heading, read the nearest heading it lists and tell the player in one line, out of character, that the module pointer needs fixing. If that chapter has not been ingested, say so and ingest it before play. If its chapter status shows the module finished, read neither `index.md` nor the digest.

Read other NPC sheets and older session logs only when they become relevant. Do not read `story/canon-archive.md` or `story/dm-notes-archive.md`: they hold what can no longer come up, and are searched when a subject returns.

## 3. Check the state

Compare `game-state.md` against the sheets of the party members, and the end of the last session log. Look for disagreements: HP or slots that do not match, an item in one place but not the other, a location that differs, a combat the log says ended but the tracker still shows.

If you find any, tell the player out of character what disagrees, propose the most likely truth, and fix the files once they confirm. Do not silently pick one.

If the last full save was older than the last session log entry (the test is in step 6: scenes after the "through scene N" stamp, an earlier session, or no stamp to compare), the previous session ended without a full save, and you have read the whole log. Say so, and bring `summary.md` up to date from the session log before continuing.

## 4. End the last session and start a new one

Every resume ends the previous session and starts a fresh one, whatever brought you here (a clear, a new day, a compaction). Do this once, after you have read the previous log in step 2.

1. If the most recent log in `story/sessions/` has no scenes yet, use it and skip the rest: nothing happened since it was made.
2. Otherwise close the old log: if its "Session end" block is still empty, fill it in with one Edit from `game-state.md` (in-world end, where we stopped, what the player intends, loose ends).
3. Create the next `story/sessions/session-NNN.md` from `templates/session-log.md`, with the real-world date and the in-world start from `game-state.md`.
4. Set `Current session` in `game-state.md` to the new number, and nothing else about earlier sessions.

Scenes are numbered from 1 in each session. Cite a session as `sN` and a scene as `sN.M`, as the session log template says.

## 5. Recap and resume

Give the player a short recap in the style the player options ask for: where they are, what just happened, what they were about to do, and their current condition (HP, key resources). Mention open quests in a line. Build it only from what the character has seen or been told: nothing from `dm-notes.md`, nothing from `game-state.md` (the Scene block, a quest's wording) that has not appeared in play, and no name the character has not heard; say a quest in the character's words (CLAUDE.md § Accuracy). Then restate the immediate scene and ask what they do.

After a mid-session compaction, skip the recap unless the player asks; restate only the immediate situation.

After a planned break, the same: if Pending in `game-state.md` has the line `Planned break: restate the immediate situation only.`, skip the recap, restate the immediate situation (in combat: the round, whose turn it is, positions, and any plan or choice that was pending), and delete the line.
