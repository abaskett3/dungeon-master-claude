---
name: dmc-check-campaign
description: Check the campaign for drift and fix it with the player. Use when the player runs it, asks DMC to check itself, or says the game feels off (lots of slips, the story going nowhere, nothing happening), and when the full save's report offered it and the player said yes.
---

# Check the campaign

The campaign folder is `adventures/<name>/`, where `<name>` is in `adventures/.active-campaign`. This is a pause in play, out of character, at the player's request. Nothing in it is shown as story.

## 1. Measure

Run `dmc campaign check <campaign>`. It counts, from the session logs alone, each recent session's scenes, Beat, Encounter and Slip lines, and ends with `check: steady` or `check: drifting (...)`. Then run `dmc size <campaign> --arc` and read its lines yourself. They are spoilers: never show or paraphrase them (`dmc-campaign-full-save` step 5).

## 2. Tell the player

In at most four out-of-character lines, say what the counts show in plain words ("no story beat has moved in 3 sessions", "more slips than usual", "no encounter in 5 sessions, which is fine while the story moves"). Never name a plan, a beat to come, an antagonist's move or anything the PC has not met (`CLAUDE.md` § Accuracy and consistency, "Say only what the listener could know").

## 3. Review and propose

Check each part. For each, propose what you would change, in one line the player can follow, without spoilers ("I'll give the north a move soon", "Kibil and Hala are behind the party's level"):

- **The arc.** Fix each `--arc` line as the full save's step 5 says (Revise, Pace, Clocks). Make sure every living antagonist has a next move with a session, and that the next scene goes toward an unplayed beat (`CLAUDE.md` § Running the story). Where play has changed the story, revise the plan to fit play, never steer play back.
- **The characters.** Compare each party member's level with the PC's and with the Progression and milestone lines (full save step 5). A companion the player asked to level with the PC and who is behind is levelled with `dmc-character-sheet-update`. Anyone named on the Present lines of the last three logs with no sheet, record or row in `records/minor-npcs.json` gets one, from canon and the logs.
- **The files.** Run `dmc size <campaign> --check` and trim what it names, as the full save's step 7 says. List the loose ends carried for many sessions and ask which to close.

## 4. Write on the player's word

Make only the changes the player agrees to, then run `dmc campaign check <campaign>` and `dmc size <campaign> --arc` again. Say in one line what changed, and go back to the game where it stopped. A change the player declines is left as it is.
