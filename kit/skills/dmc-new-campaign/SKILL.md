---
name: dmc-new-campaign
description: Create a new solo D&D campaign folder from the templates and run session zero (player preferences, character creation, opening premise). Use when the player wants to start a new adventure, to carry on a campaign played elsewhere (a chat export or transcript) or to continue a closed campaign as a sequel, or when no campaign exists yet.
---

# New campaign

Set up a campaign so that every file a future session needs exists and is filled in before play begins.

## 1. Name and folder

Ask for a campaign title if one was not given (offer two or three ideas if the player has none). Turn it into a folder name: lowercase, words joined by hyphens, no other punctuation. If `adventures/<folder>/` already exists, stop and ask whether to resume it or pick another name.

Copy everything in `templates/campaign/` to `adventures/<folder>/`, run `dmc campaign standard <folder> --init` to record that its files follow the current rules, then, with the Write tool, write the folder name as the only line of `adventures/.active-campaign`.

## 1a. Homebrew or published module

Ask whether this is an original adventure or a published module.

For a module:

- Look in `modules/` for it. If it is not there, ask for the file and follow the `dmc-ingest-module` skill. The survey and the opening chapter must be ingested before play; the rest can follow later.
- Copy `templates/module-progress.md` to `adventures/<folder>/module-progress.md` and fill in the header and the starting position from the module's `index.md`.
- In session zero, take the edition, starting level and setting from the module, and tell the player those without spoiling the plot. Offer the module's own character hooks or backgrounds if it has them.
- In step 4, the conflict, antagonists and secrets in `dm-notes.md` come from the module's `index.md`. Use that file for how this player's character ties in and for anything you add.
- Modules expect four or five characters. Agree how to handle that: allies run by DMC, a higher starting level, scaled encounters, or a mix. Record the choice in `module-progress.md`.

## 1b. A campaign played elsewhere

If the player wants to carry on a campaign played somewhere else (a chat export, a transcript, a handoff note), import it first. Put the files in `adventures/<folder>/import/` and leave them there as the record.

Never read the export into this conversation. Whatever is read stays in context for the rest of the session, so reading a long export in parts still fills it. Give each part its own fresh context instead:

1. Cut the export into parts of about 100 KB, at session or scene breaks, and note each part's line range.
2. For each part in order, start a subagent with the Agent tool. Run them one after another, never at the same time: they write the same files. Tell each one: the campaign folder and its part's line range; to read the part with the Read tool's offset and limit, in pieces small enough for one read; to read the campaign files as earlier parts left them before adding to them; and to write, before it ends, everything its part establishes: canon lines (one per fact, with the session), character sheets from `templates/pc-sheet.md` and `templates/npc-sheet.md`, one session log per original session from `templates/session-log.md`, with its Beat and Encounter lines, and DM plans, enemy numbers and anything the player has not seen in `story/dm-notes.md`. Only the last part writes `game-state.md`, as the present moment. Where the export contradicts itself, it adds the contradiction and a proposed reading under "Known inconsistencies" in `canon.md` instead of choosing silently. It replies with a short note only: where it stopped (line and in-world moment) and what it could not settle.
3. If subagents are not available, do one part per session instead: write the files, record where you stopped in `import/progress.md`, and ask the player to type `/clear` and then ask you to continue the import.

When every part is done, read the campaign files as `dmc-resume-campaign` does, run the consistency check from `dmc-campaign-full-save` (step 7), and settle the known inconsistencies with the player. Then go through steps 2 to 4 below only for what the export did not cover, such as the player options.

## 1c. A sequel

If the player wants to continue a closed campaign, import it before the first scene. Nothing is ever written to the closed campaign: everything goes into the new one, and `dmc` does the exact parts.

1. Check that `dmc campaign standard <closed>` says `closed`; if not, offer to close it first with `dmc-close-campaign`. Write it on this campaign's Continues line (step 2's Continuity), and ask which characters carry over.
2. Run `dmc campaign sequel <folder> --start --carry "<name>; <name>"`, the names as the closed campaign's sheets title them. On `ask:`, ask the player where that file is and run it again with `--backup <their path>`. It writes `digests/<closed>/` with its index and scene spine, copies the digests the closed campaign holds, its place records (into `places/`), its secrets and the carried characters' records, whole, and prints the parts. History older than the last 10 sessions goes to each person's archive; `dmc campaign sequel <folder> --history all` puts it back if the player wants it. If it copied places, run `dmc records check <folder>`, settle each `way-` finding with the player, and change a place's record only for what happened there since.
3. For each part in order, start a subagent as § 1b does, one after another. Tell each one its part's files and line ranges, and to read the closed campaign only through them. It writes no digest file: it writes `import/part-<N>.tsv` (the format: `dmc campaign --help`) and runs `dmc campaign sequel <folder> --place import/part-<N>.tsv`, fixing each `refused:` line until it passes. A subject an earlier part placed keeps its heading: find it with `dmc lookup <folder> <heading>` or a search of the digest's headings, never reading a whole digest file. Part 1 writes the brief into this campaign's own files: open and deferred threads into the Arc plan of `story/dm-notes.md`, house rules and standing requests into `player-options.md`, and places the DM notes' secrets under kind `secrets` (and writes them into this campaign's DM notes where they can still come up, and takes out of `story/secrets.json` those that cannot). Every other part places lines in the digest:
   - one heading per subject of kind `people`, `places`, `factions`, `items` or `world` (`Rulings`, `Prices, debts and promises`, `Lore`, `How it ended`, `Module`), a person's heading being the title of their sheet (a record that names a `"sheet"` is that person's sheet, one fact or entry a line);
   - for each person given a heading who is not carried and has no record or row here, a row in this campaign's `records/minor-npcs.json` (name, role, pronouns, where, met, source with the closed campaign's name), and `pronouns` on each row `--start` copied there;
   - each line placed under one subject, keeping its `sN` or `sN.M`; a fact that lives only in a session log, or a merged or cut line, placed as `text` with its `sN.M`;
   - **in this campaign's own files too**, what must be known when they come up, because no resume reads a digest: kind `here` for a place seen in 3 or more sessions (at most 5 lines: what it is, who runs it or lives there; a shop or a house has its own record, in a town with one too), `met` for a person with a row (1 or 2 lines, up to 5 for someone with a long sheet: who they are to the party, what happened between them), `knows` for a carried character (what someone with a row is to them); only what is still true, never a secret;
   - secrets under kind `secrets`, each with its outcome (`revealed sN`, `never revealed`, `abandoned`), a sheet's own `## Secrets` lines under the character's name;
   - a living character's stat block under their heading; a dead one's left out;
   - nothing of plans the story overtook, scene or combat state, dice bookkeeping in the logs, maps, `import/`, `exports/`, module text, or whatever the closing save named as not canon; `module-progress.md`'s deviations and module NPCs' statuses go to `world.md` § Module.

   The part that holds canon also copies its Rulings into this campaign's `story/canon.md`, and sorts its Prices, debts and promises: prices and what is coming due as short lines there, each promise with no end into the `story/promises.json` that `--start` filled (unless there already), with a `<closed> sN.M` source; paid, kept or settled lines, events and lore stay in the digest only; the part that holds the summary writes this campaign's premise and earlier arcs into its `story/summary.md`; on `carry by hand:`, the part that holds that character's sheet writes their sheet here by following `dmc-character-sheet-update`. Every line of the brief, whichever part writes it, keeps its `sN` or `sN.M` and names the campaign it came from, so it is never read as this campaign's session.

   Without subagents, do one part per session yourself, as § 1b says, recording each in `import/progress.md`: in that session, read only that part's files and ranges.
4. Run `dmc campaign sequel <folder> --list`, and account each line it prints in `digests/<closed>/accounting.tsv`: `<id>`, a tab, `merged`, a tab and words of the digest line it went into; or `<id>`, a tab, `dropped:<class>`, a tab and the reason, the class one of `superseded` (name the line that replaced it), `not-canon`, `structure`, `bookkeeping` or `stat-block` (name the sheet). A line lost by mistake is copied, not dropped. Then run `--check` and fix what it names until it passes; for `left behind:`, `--gaps --text` prints the first places, people and pairs with the digest lines that say something of them, whole: read them all, place the lines that still matter as step 3 says, and give one the world no longer needs a line in `digests/settled.tsv` (`<kind>`, a tab, the name or names as listed, a tab, the reason), then run it again for the next; a `too large:` file of one subject is cut by merging or dropping its superseded lines, never split.
5. Run `--sample`. Give one fresh subagent only the digest folder's path and the items, and ask it for each fact's who, what, when, where, why and how, and for each person who they are, what happened to them and where they stand. Without subagents, answer them yourself in a new session (after `/clear`), reading only the digest, and record the answers in `import/progress.md`; compare them in the session after. Compare the answers yourself with the closed campaign's files. Here and in step 4, never read a whole file of the closed campaign or of the digest into this conversation: find the lines with `dmc recall <folder> <words>` or a search, and read only those lines. A miss is a question the closed campaign answers that the answer gets wrong or leaves out: add a missing line with `--place` (a misplaced or wrong one is fixed by hand), run `--check` again and draw again with `--round <next>`. The sample passes with no miss.
6. Keep `import/progress.md` up to date as you go (the last part done, the check, the round), so an interrupted import carries on where it stopped.
7. Ask when this campaign starts. If that is later than the closed one ended, list each carried debt, promise and errand in a plain sentence with what ordinarily became of it in between, for the player to approve at once. Replace each settled line in canon, or delete its entry in `story/promises.json`, with one canon line of what happened.

Then go through steps 2 to 4 below only for what the brief does not cover. Open the first scene only after the sample passes.

## 2. Session zero

Have a short out-of-character conversation. Ask a few questions at a time, not a form.

**General preferences.** If `adventures/player-options.md` does not exist, this is the player's first campaign: create it from `templates/player-options.md` and ask about what it covers:

- **Dice**: the default is that the player rolls for their own character and party checks and DMC rolls for everything else. Confirm, or change it.
- **What they enjoy**: combat, intrigue, exploration, puzzles, roleplay; any content to avoid.
- **Pacing and narration length**, and whether they want suggested actions offered.

If the file already exists, read it, tell the player in a line or two what it says, and ask only whether anything should be different for this campaign. Differences go in the campaign file's Overrides section.

**This campaign.** Write these into the campaign's `player-options.md`:

- **Rules edition**: 2014 (default) or 2024 5e. Starting level.
- **Tone**: heroic, grim, comic.
- **Lethality**: story, balanced or gritty. Explain each in a sentence.
- **Setting and premise**: their idea, or pitch three short hooks and let them choose.
- **Continuity**: its links to other campaigns, one name or `none` on each line. **Continues**: for a sequel, the folder in `adventures/` of the campaign it carries on, which must be closed: if `dmc campaign standard <it>` does not say `closed`, say so and offer to close it first with `dmc-close-campaign`. **Side campaign of**: the main campaign this one is played alongside, in its world. **Shares a world with**: any other campaigns in the same world, separated by commas. Then run `dmc campaign links <folder>` and tell the player any `notice:` line in a sentence. `dmc recall` searches every linked campaign with this one.

Leave defaults where the player has no preference.

## 3. The player character

Build the character together, following the rules for the chosen edition. The player makes every choice; you explain options and do the arithmetic. If they want rolled stats, the player rolls them unless the player options say DMC rolls.

Write the character's record, `records/<name>.json`, with its sheet as facts and lists (`"sheet": "pc-<name>.md"`, the labels and sections of `templates/pc-sheet.md`), as the `records-format.md` of `dmc-character-sheet-update` says, and fill in every field. Double-check derived numbers (modifiers, proficiency bonus, AC, HP, save DCs, attack bonuses) before saving. Ask for a few lines of backstory, a goal and a tie to the setting.

If the player wants a companion or an ally, create it the same way from `templates/npc-sheet.md`.

## 4. The world behind the curtain

Before the first scene, write down enough that you will stay consistent later:

- `story/dm-notes.md`: the central conflict, the main antagonist and what they want, two or three secrets, a few possible directions. Keep it loose; this is a plan, not a script. For a homebrew campaign, fill in the Arc plan for the first arc as step 4a and the template's comment lay out, checking the party's gaps against the threats you plan. Fill in the Opposition table for whatever stands between the character and the first goal, sized for the party as described under "Combat encounters" in `CLAUDE.md`, and check that the party has some way to rest or heal along the way.
- `story/secrets.json`: an entry for each secret, and each backstory fact (the brief's included) that not everyone in play knows, with who knows it, as `records-format.md` § Secrets of `dmc-character-sheet-update` says.
- `story/canon.md`: the facts the player already knows (setting name, starting town, anyone they know).
- `places/`: a record for the starting place, unless § 1c copied one, as the `dmc-update-place` skill says.
- `records/`: a record with a sheet (`npc-<name>.md`, from `templates/npc-sheet.md`) for each NPC who will matter in the first session.
- `calendar.json`: the campaign's calendar (`templates/calendar.md`). A sequel copies its Continues campaign's `calendar.json` lines `calendar`, `week` and `weekday` as they are, so the calendar and the weeks run on; a `weekday` with no `calendar` gets the two lines migration 015 adds. Otherwise use the module's or setting's calendar if the kit has it, else ask the player: Harptos (the default), Greyhawk, or one they make up, which you write out as that template says. Write `{ "calendar": "<name>" }`, and a `weekday` line when its week runs through the year: ask the player the first day's weekday.
- `game-state.md`: starting location, the full in-world date (in its calendar, with its year, no weekday) and time, the PC's current HP and resources, the opening quest hook if there is one.
- `story/summary.md`: a two or three sentence premise.
- `story/sessions/session-001.md` from `templates/session-log.md`.

## 4a. Designing the arc

A homebrew arc draws on three kinds of framework. A **narrative framework** gives the arc its shape: name it on the Arc plan's first line. **Campaign frameworks** shape what drives the arc: who wants what, what the player can learn, and what the opposition does next. **Dungeon frameworks** shape the sites and journeys inside it. Pick one narrative framework for each arc, and use the others where they fit. The full save reads this step when it plans the next arc or revises one.

### Narrative frameworks

**The Five Commandments** (Shawn Coyne, *The Story Grid*), the default. One stage per beat, except progressive complication, which may take one to three stages, each costing more than the last:

- **Inciting incident**: an event, someone's choice or pure chance, that upsets the balance of the character's world for good or ill, and that they cannot ignore.
- **Progressive complication**: each step to restore the balance makes things harder. It ends in a turning point, an action or a revelation, that forces the crisis.
- **Crisis**: a real choice between options that cannot both be had: the best of bad choices, or two goods. Plan the dilemma, never the answer: the player chooses.
- **Climax**: the player's answer to the crisis, played out; usually the arc's largest scene.
- **Resolution**: what follows from that choice, for the world, its people and the character.

**The Hero's Journey** (Joseph Campbell; Christopher Vogler's twelve stages), for an arc that is the character's own change: the ordinary world, the call, the refusal, the mentor, the threshold; tests, allies and enemies, the approach, the ordeal, the reward; the road back, the resurrection, the return with the elixir. Group them into five to seven stages, each naming the journey stages it covers. Its stages also suit a character arc inside a Five Commandments arc.

**The three-act structure** (Syd Field, *Screenplay*, 1979), for a short arc of three stages:

- **Act one, setup**: the people, places and wants the arc turns on. An inciting incident late in the act leads to a first turning point that ends it and asks the arc's question, usually as a call to act.
- **Act two, confrontation**: the longest stage. Each attempt to answer the question makes things worse, and the character needs new skills or allies, until a crisis, the lowest point.
- **Act three, resolution**: the climax answers the question, and the arc's threads close.

The acts map onto the Five Commandments: setup and inciting incident; progressive complication to the crisis; climax and resolution.

### Campaign frameworks

**A brief's structure is the plan.** When the player's brief gives a structure or a scripted arc, its acts are the Arc plan's stages and their required beats are each stage's beat, in the Shape line. **Otherwise, plan situations, not plots.** Each stage says what changes and who wants what, never how the party gets there. Put each character arc's test on a turning point or the crisis, so the main plot forces it. The five beats also shape a good scene (something upsets it, things get harder, a choice, its answer, what follows): use them to make scenes turn, not to script them.

**Three clues** (Justin Alexander's Three Clue Rule). For each conclusion the main plot needs the player to reach, plant at least three clues, in different places or people, and list them under Secrets. A clue can be missed, misread or never looked for; three give a plan and two backups. A clever way to learn something that no planned clue covers still works. When the player stalls, bring a clue to them: someone arrives, something happens. For an investigation, give each place, person or event leads to more than one other in its stage, so the player can take them in any order and none is a dead end. A lead out of the stage says when the next danger comes or what it still needs, so finding it early buys time to prepare. Who the main antagonist is comes out by the middle; where they can be beaten comes last, from the crisis, and until then the people asked honestly do not know, and tell what they do. A party that finds it by its own wits gets in.

**Fronts** (Dungeon World). Under Antagonists, give each antagonist an impulse (the drive behind it), the next three to five things it will do if nobody stops it, in order (its grim portents), and the impending doom when the last one lands. Its next move is the next portent not yet passed, on an in-world date like any next move. When the last lands, the doom happens in the world: revise the plan as Revising says. Leave the party openings to push a front and its dates back: one that moves too fast leaves the player always behind.

**Threat by tier.** Fit the arc's threat to the party's level: levels 1 to 4, local trouble; 5 to 10, the realm; 11 to 16, the realm's masters; 17 to 20, the world.

### Dungeon frameworks

Write a site or route you design this way under Ideas for what comes next, and keep it there until the party is done with the place.

**The five-room dungeon** (Johnn Four). Build a site the arc needs from five beats, which may be rooms, scenes or encounters: an entrance and guardian that explains why the place is untouched; a puzzle or roleplaying challenge that steel cannot solve; a trick or setback that puts success in doubt; the climax, the big combat or conflict; and the reward, a revelation or a twist that hooks the next stage. The rooms need not sit in a line: a fork or a loop lets the player skip or reorder them.

**Many ways through** (Justin Alexander's Xandering). Give a dungeon at least one loop and a second way in, a far area that is hard to reach, and a few landmarks the player can steer by. Not every path connects: too many links make the choice meaningless.

**Points and paths** (Chris Kutalik's pointcrawl). For travel and cities, keep a short list of places and the routes between them, each with its travel time. On each trip, the player picks a route, you check for an encounter, and they arrive.

### Running the plan

**Dates and budgets.** Give each stage the in-world date its danger comes (`due: the 14th of Nightal`), set by what the antagonist must do first. Write that beside it as why not sooner: a fact the party can find out (four nights' digging, a ship not yet in), never a shut door. A party that comes early is let in and finds it unready: the rite half drawn, the guard thin. Dates in the player's brief stand: fit the antagonist to them. Give each stage a rough number of sessions too, from how long this player's have run (About this player). The player's timeline is the last date, not the pace; with none, set one yourself. Count the days: a danger in the first stage, unless the brief's act one has none; days of ordinary life between dangers, or hours in an arc of a few days (one night is one danger); the main antagonist met, and known as the enemy, by the middle; a setback after that and before the climax. If the timeline has no room for this and what the player wants, say so before play, without spoilers, and offer an earlier start to the trouble, fewer stages or a later end.

**Milestones.** Write each as an achievement and the level it gives, "or a victory of the same weight", and place it at a turning point or the climax, not at a place the party must visit.

**Encounters.** For each encounter a stage plans, pick its type and objectives with `dmc-plan-encounter` and write them on that stage's Mix line in the shape it gives.

**Revising.** When play makes a stage still ahead untrue or thin (the full save's Revise says when), revise; never restart. Keep every stage, thread, secret, foreshadowing line and character arc that play did not contradict, word for word. Grow anything new from what has happened and the threads already planted: a new antagonist or stage comes out of established events. Keep the arc's stakes and theme, through a resolution: the arc still escalates and still ends. Date the stages ahead again, inside the end date, and re-anchor each milestone not yet awarded in them. A revision changes what the world does next, never what the player chose or what is canon.

**After a module.** When a module is finished and no arc follows it yet, ask the player once, out of character, whether to go on in its world with an arc you plan, or to take the characters to another setting (`dmc-close-campaign`, then a sequel, § 1c). Grow an arc in its world from what the module and play left there: its people, places and open threads. Keep the world's character: a few newcomers fit, a world overrun by them does not.

## 5. Begin

Confirm the player is ready, then open the first scene.
