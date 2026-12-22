# Campaign files

This document is for anyone who reads or edits a campaign's files by hand, changes the templates, or needs to know which file holds which fact. The rules for when DMC writes each file are in [kit/dm-rules.md](../kit/dm-rules.md) (a DMC folder's `CLAUDE.md`) § Campaign files and § Saving as you go, and in the skills (`kit/skills/`); this document describes the files.

## Layout

Everything below is in a **DMC folder**, the folder a player plays in (written by `dmc install`). Next to the player's folders it holds the files `dmc` writes and keeps up to date: `CLAUDE.md`, `.claude/settings.json`, `.claude/skills/dmc-*/`, `templates/` and `migrations/` (their source is `kit/` in the repository; `migrations/` holds the numbered files DMC follows to bring an older campaign's files up to date, see [Bringing a campaign up to date](#bringing-a-campaign-up-to-date)), and `.dmc/manifest.json`, which lists them with their hashes and makes the folder a DMC folder. `dmc install`, `dmc refresh` and `dmc play` write only those, and never anything under `adventures/`, `feedback/`, `modules/`, `rules/` or `exports/`; a generated file the player edited is kept under `.dmc/replaced/<yyyyMMdd-HHmmss>/` before it is replaced. The player's own files (their `.claude/settings.local.json`, their own skills) are never touched.

`feedback/` sits in the DMC folder, beside `adventures/`. It is not part of any campaign: feedback about how DMC itself runs the game is kept there (see [Feedback entries](#feedback-entries)), never in a campaign folder.

`exports/` sits in the DMC folder too. `dmc campaign export` writes its ZIP files there, one per export (`<campaign>-<YYYYMMDDHHmm>.zip`), and every campaign's backups, its closing backup included, are in `exports/backups/<campaign>/` (spec 062, issue #353; before it they were in the campaign's own `backups/`, which any `dmc campaign`, `calendar` or `records` command now moves here, and a close also put a copy of the closing backup in `exports/`, which stays where it is). Each file holds a whole campaign, `story/dm-notes.md` and other spoilers included, and is not part of any campaign; keep copies outside `adventures/`, where DMC would search them. `dmc sheet` writes printable character sheets to `exports/sheets/<campaign>/` (`<sheet>.html`, `party.html` or `sheets.html`, each replaced by the next export of the same name); these hold only what the player character could know, so they are safe to share with the player.

```
exports/                     one ZIP per dmc campaign export, in the DMC folder (whole campaigns, spoilers included)
  backups/<campaign>/        the campaign's backups (dmc campaign backup, close); never exported
    <campaign>_backup_<yyyyMMddHHmmss>.zip   a whole campaign export, checked when written; with its play logs after backup --play-logs
    <campaign>_closed_<yyyyMMddHHmmss>.zip   only for a closed campaign: the closing backup, with its play logs, never counted, pruned or removed
    <backup>.zip.migrating                   a migration from this backup is under way (only when one was pending)
    <backup>.zip.accounting.tsv              what the migration reworded or dropped, written by DMC
    <backup>.zip.verified.tsv                the migrated campaign's files and hashes, written by a passing verify
    <backup>.zip.records-draft.json, .sheets-draft.json   what dmc records draft proposes for migrations 010 and 011
    <campaign>.calendar-draft.md, <campaign>.calendar.json   dmc calendar draft's change list and calendar (migration 012)
  sheets/<campaign>/         printable character sheets dmc sheet writes (no spoilers)
adventures/
  .gitignore, .gitattributes  only when the player keeps adventures/ in git: their copies of templates/adventures.gitignore and templates/adventures.gitattributes
  .git/                      only then: git's own folder, which no dmc command reads or writes
  player-options.md          the player's preferences for every campaign
  .active-campaign           the folder name of the campaign being played (one line)
  .reviewed-sessions         session ids already reviewed by /review-transcript
  .transcript-review/        output of dmc digest show, one folder for all campaigns (rewritten on each review)
  .dmc-import-<id>/          staging folder of a running dmc campaign import (deleted when it ends; a leftover is safe to delete)
  .restore-<campaign>-<id>/  staging folder of a running dmc campaign restore (a later restore cleans up a leftover)
  .replaced-<campaign>-<id>/ the campaign renamed aside during a restore (a later restore puts it back if the restore was interrupted)
  <campaign>/
    .standard                the campaign's standard: one whole number (no file means 1); written by dmc campaign verify and standard --init
    .closed                  only in a closed campaign: when it was closed and its closing backup; written by dmc campaign close --yes, never removed
    calendar.json            the campaign's calendar, its own week, the weekday reference, and in a converted campaign its old calendar and spans (specs 037, 056); see The calendar
    player-options.md        this campaign's settings and overrides
    game-state.md            the present moment
    character-sheets/
      pc-<name>.md           a player character
      npc-<name>.md          a companion or recurring NPC
      minor-npcs.md          one line per named minor NPC
    records/
      <name>.json            one person: who calls them what, and by whom; their relationships; what they cannot do (standard 10);
                             from standard 11, the rest of their sheet as facts and lists
    places/
      <name>.json            one place that matters: where it sits, its kind, neighbours, what is and is not there (standard 17)
    story/
      summary.md             the story so far, compressed
      canon.md               every established fact that can still come up
      canon-archive.md       facts whose subject can no longer come up
      dm-notes.md            DMC's plans, the Arc plan, secrets and the Opposition table (spoilers)
      dm-notes-archive.md    closed threads (spoilers)
      sessions/
        session-NNN.md       scene-by-scene record of each play session
    maps/
      <place>.json           a saved place: layout, no creatures
      <place>.md             longer notes about a place, beside its map
      live.json              the scene on the player's screen: a place plus who stands where
      live.html, live-data.js, live.png   written by dmc map (derived: drawn again from live.json, left out of git, and not compared by verify or restore)
      live-source.txt        what the page was last drawn from (the map file and its base place), written by dmc map; dmc redraw reads it
      live-party.js          the page's party cards, sheet and Sheets tab, built by dmc redraw from game-state.md and the party's sheets (derived, left out of git, not compared)
    module-progress.md       only for a published module (spoilers)
    import/                  only for a campaign imported from elsewhere (the export, kept as the record) or a sequel: progress.md, where an import stands
    digests/<campaign>/      only in a sequel: a closed campaign's facts by subject (spoilers); searched, never read at resume
    legacy.md                only when linked to an open campaign: what changed in the shared world, for the linked campaigns
```

`adventures/` is the player's, and `dmc` never writes it outside the `dmc campaign` commands. A DMC folder is not a git checkout, but a player may keep `adventures/` in a git repository of their own (user guide § Keeping your campaigns in git), with the rules from `templates/adventures.gitignore` and `templates/adventures.gitattributes`: they leave out the migration backups (a closing backup is kept), the map page files, `.active-campaign`, `.reviewed-sessions`, `.transcript-review/`, the staging folders and the `.partial-` leftovers of a cut-off write, and store text with LF. Every file a resume reads or DMC searches is kept, because the Grep tool skips what git ignores. A toolkit test checks every file the resume reads (`ReadSet`), and a fixed list of every kind of campaign file, the ones DMC searches (archives, session logs, digests) among them. `dmc` runs no git command, and treats a text file whose only change is its line endings, and the map page files, as unchanged when it compares a campaign with a backup. A new campaign is a copy of `templates/campaign/` (generated from `kit/templates/campaign/`); the archives, `import/` and the map outputs are created when first needed.

## What each file holds

| File | Holds | Written | Template | Read at resume |
|---|---|---|---|---|
| `adventures/player-options.md` | Dice (who rolls, with the companions whose dice the player also rolls, which `dmc roll` refuses to roll unasked; how rolls are asked for and shown, secret rolls), how to talk with DMC (with the Break offer line: how far the conversation grows past the resume before DMC offers a break, or off; `dmc context-check` reads it, see [dmc-reference.md](dmc-reference.md#context-check)), narration style, maps; Image styles (optional: the saved looks for image prompts and the last one used, written by `dmc-generate-image-prompt` when the player saves, changes or uses a saved style) | When the player asks for a change, and by `dmc-generate-image-prompt` | `templates/player-options.md` | Yes |
| `player-options.md` | Edition, starting level, leveling, HP on level-up, what is tracked, house rules, the campaign's links to other campaigns (§ Continuity, see [Linked campaigns](#linked-campaigns)), lethality, combat difficulty, puzzle hints, tone, overrides of the general file | When the player asks for a change | `templates/campaign/player-options.md` | Yes |
| `game-state.md` | Campaign, session number, last full save (date, session and the last scene saved); the scene (location, date and time, conditions, who is present, what is happening, what the player was about to do); party status per party member (the PC, companions and allies: anyone travelling with the party as one of its own, or directed by the player in combat; spec 016, worded by spec 055), plus a "With the party, not in it" block ("With the party, not companions" before standard 14) for rescued NPCs, prisoners and guests (HP, hit dice, slots, resources, conditions, concentration, exhaustion, death saves, inspiration, gold, consumables); the combat tracker; plan and standing orders for where the party is now (orders not in play go to canon); quests; clocks; pending; in a linked campaign only, the Legacies folded line (see [Legacy files](#legacy-files)) | Whenever any of it changes, before the next beat is narrated; in combat, the tracker block once per reply, in one edit | `templates/campaign/game-state.md` | Yes, first after the options |
| `character-sheets/pc-<name>.md` | Abilities (all eighteen skills with their bonus: the proficient ones under Skills, the rest under Other skills), combat numbers and attacks, features, spellcasting, inventory, story, relationships, the wardrobe and keepsakes (what they own and are not wearing or carrying now: where each is kept and when it is worn), notes | On level-up, new items, a change of clothes, relationships or goals | `templates/pc-sheet.md` | Yes, every PC. `dmc sheet` prints it, and refuses a sheet off its template |
| `character-sheets/npc-<name>.md` | A companion's play card first (`## Play card`: who they are, looks, voice, the names they use for places and things, their attitude and what they want, AC, max HP, speed, saves, senses, attacks, recharge abilities, standing traits, the items they use; the only copy of each number on it); how to play them (voice note, with whom a sample line addresses), what they know, secrets, relationships, history with the PC, stat block with every attack's reach or range, the wardrobe and keepsakes (as a PC's); Looks on the card is what they wear now | When an NPC is introduced, recurs or changes (a change of clothes among them); the card when a character joins the party, and whenever what it holds changes | `templates/npc-sheet.md`; the `character-sheet-update` skill gives a companion the full `templates/pc-sheet.md`, which has the card too | Yes, every one, whole (plan 381) |
| `character-sheets/minor-npcs.md` | Before standard 11: one line each: name, role, place, a trait, attitude to the PC | When a named minor NPC appears | none (the template is `records/minor-npcs.json` from standard 11) | Yes, whole (plan 381) |
| `records/minor-npcs.json` | From standard 11 (spec 036 T042), in place of `minor-npcs.md`: one entry a minor NPC (`name`, `role`, `where`, `trait`, `attitude`, `met`, a `source`; from standard 18, their `pronouns`), and `notes` printed above the table. `dmc records show <campaign> --minor` prints it as `minor-npcs.md`; recall searches the print; the check refuses an entry for a person whose record holds their sheet. The prompt hook prints the row of one the Present line names (spec 055), and a sequel's `dmc campaign sequel --start` copies the closed campaign's table, naming it in each scene source, when the sequel's has no rows; from standard 18 the import adds a short row for each person the closed campaign gave a digest heading who is not carried and has none (plan 384) | When a named minor NPC appears | `templates/campaign/records/minor-npcs.json` | Yes, whole, as JSON (plan 381) |
| `records/<name>.json` | One person (spec 032, standard 10): each word someone uses for them (`usage` from a person or a group, `name` from anyone), with who never says it and when it is used; each relationship that names them (stored once, shown from both sides); their limits, what they cannot do. Every row and limit has a source: a scene in the session logs, a scene of a campaign this one continues, the player's words quoted, `setup` or `inference`. A person of a closed earlier campaign has theirs here, with `"of"`. From standard 18 (plan 384), `"pronouns"` (`she/her`, `he/him`, `they/them`, or the person's own), which the Stop hook checks DMC's replies against. From standard 11 (spec 036), the rest of the person's sheet too: `"sheet"` names the sheet file it replaces (`npc-<name>.md`, `pc-<name>.md`), `facts` hold one value a key (a status, an AC, a score) and `lists` one fact an entry (looks, what they know, history), each with a `section` of the sheet, `"card": true` for the play card, and a source; a date in any of them is a full in-world date (its month, and its year when `game-state.md`'s in-world date has one). `dmc` prints it as the sheet, in the template's shape, and the Markdown sheet is gone; the `-history.md` files and `minor-npcs.md` stay Markdown. JSON, because `dmc` checks it: the `PostToolUse` hook refuses a bad edit in one line | When play settles a word, a relationship or a limit; with Edit, a new person with Write (`records-format.md` of the `character-sheet-update` skill) | none (`dmc` writes no record) | Yes, every one, whole, as JSON (plan 381); the prompt hook also prints the rows of the people present or named |
| `story/secrets.json` | From standard 16 (plan 058): each secret or backstory fact not everyone in play knows, once: `text`, `about` (people, places or things; optional), `knownBy` (who knows it; only grows) and a `source`. The hook's rows part prints what each person in the scene does not know | When someone learns one, or one is set down | `templates/campaign/story/secrets.json` | No |
| `story/promises.json` | From standard 19 (plan 393): each promise or debt with no end, once: `text`, `about` (the people, places or things whose presence brings it up, never only the PC; at least one) and a `source` (`<closed campaign> sN.M` for one carried from a closed campaign). The hook's rows part prints an entry once per session part when a non-PC person, or a place or thing, of its `about` is in the scene; recall searches it as canon; `dmc campaign sequel --start` copies a closed campaign's into the sequel | When a promise with no end is made; an entry moves to canon when it comes due, and is removed when kept | `templates/campaign/story/promises.json` | No |
| `places/<name>.json` | From standard 17 (plan 182): one place that matters, a settlement or larger or a site the party returns to: `name`, `aliases`, `parent` (the place it is inside), `kind` (size, peoples), `neighbours` (`place`, `direction`, `travel`; a way is written on one of the two records only), `here` (what play fixed there), `notHere` (only what play asked for there and was refused, or lore rules out) and `map`, each fact with a `source`. A smaller place is a `here` line on its parent's record. The edit hook refuses one that does not read, and an edit that puts places where they cannot all be, writes a way on both records or moves a place without noting the old direction (plan 397); a sequel starts with a copy of the closed campaign's; the prompt hook prints the record of a place the Scene's Location or the message names, once per session part, with the ways other records give to it; `dmc recall` and the sequel digest read its print; the `dmc-update-place` skill writes it | When a place gains a fixed fact; the full save promotes a place that has earned one and moves its canon lines | `templates/campaign/places/` (empty) | Yes, each whole, after canon (plan 381) |
| `story/summary.md` | Premise, earlier arcs, recent events, where things stand; within its budget (below) | At every full save | `templates/campaign/story/summary.md` | Yes |
| `story/canon.md` | Rulings, people (each entry starting with the person's bold name; who calls them what is in `records/`), places, factions, lore, items, prices and the debts and promises coming due (those with no end are in `story/promises.json`), standing orders not in play, timeline (with one line per finished fight: what the characters did or said): one line per fact, with the session | The moment a fact is established; pruned at full saves | `templates/campaign/story/canon.md` | Whole, at any size (plan 381), in two reads by line range when the Read tool says it is too large |
| `story/canon-archive.md` | Facts moved out of `canon.md` once their subject can no longer come up (rulings never move) | At every full save where `dmc size` finds canon over its limit, until it is under the archive mark (below) | none | No; searched when a subject returns, and by the prompt hook for a person the player names |
| `story/dm-notes.md` | The central conflict, the Arc plan (built on a narrative framework, the Five Commandments, the Hero's Journey or the three-act structure, as `dmc-new-campaign` step 4a lays out: stages each naming its beat, with a rough budget in sessions and the session the current one began, finished ones cut to a line; revised at the full save when play makes a stage untrue; a "Last played" line overwritten at each save; each stage's Mix on its own line, with its planned encounters as `<beat>: <type>, <objective>` (`dmc-plan-encounter`, plan 064); character arcs, side quests, party gaps, milestones as achievements "or a victory of the same weight", and money; in a module campaign, only the character arcs until the module ends. Every campaign has it (migration 007 adds it to older ones, and migration 008 brings its guidance up to date), and its character arcs hold what each character wants and how the main plot meets it), antagonists (each with an impulse, a next move and the session by which it happens, the grim portents after it and an impending doom; migration 013 brings the guidance up to date), the Opposition table (only enemies the party may still meet, each published stat block by its name and source, in full only if invented or changed; a finished fight's rows move to the archive), secrets (each the main plot needs with at least three clues and where they are planted), open threads, foreshadowing, ideas (sites and routes designed but not yet reached), notes about what this player enjoys | When plans or threads change | `templates/campaign/story/dm-notes.md` | Yes |
| `story/dm-notes-archive.md` | Closed threads, and the Opposition rows and stat blocks of finished fights (a rewind restores them) | At a full save | none | No; searched when a subject returns |
| `character-sheets/<name>-history.md` | Dated history moved off a sheet by the full save once it is older than the current stretch of the story. Resume does not read it | When the full save trims a sheet | |
| `records/<name>-history.json` | From standard 11 (spec 036 T041), in place of the `-history.md` file: the person, the `archive` file it prints as, and one list entry a moved line (its list the section it came from, a source). A sequel's start moves a carried character's history older than 10 sessions here too (plan 399). `dmc records show <campaign> <name> --history` prints it; recall searches it; resume never reads it | When the full save trims a sheet | `records-format.md` | No |
| `story/sessions/session-NNN.md` | Each scene of a session (title, location, in-world time, a `- Present:` line of who was there for the "who could know" check, beats with any reply that matters to a relationship quoted, a `Beat:` line when the scene moved an Arc plan beat, an `Encounter:` line (kind, objective, how it ended) when it held a scene with stakes and an obstacle, which `dmc campaign check` counts, and a `Slip:` line for each slip: a contradiction of the files, or a roll, action or choice that was the player's (`conduct`); `review-transcript` § 7 counts them per story session, and § 8 counts issue #179's gate without `conduct`) and a closing section. Every resume starts a new session, so one log is one sitting; scenes number from 1 in each, cited `sN.M` | At the end of every scene | `templates/session-log.md` | The last three scenes of the most recent one, or all of it after an unsaved session |
| `maps/*.json` | See [The map files](#the-map-files) | When a reusable map is drawn; `live.json` whenever anyone moves | none | The map of the current location |
| `module-progress.md` | Current position and the digest section to read next, chapter status, areas, encounters with the scaling used, module NPCs, treasure and clues, scripted events, deviations from the module | Whenever the party's position or the module's state changes | `templates/module-progress.md` | Yes, if present |
| `legacy.md` | Only in a campaign linked to an open campaign: what changed in the shared world, one line per change with its `sN.M`, oldest first; see [Legacy files](#legacy-files) | At every full save, the closing save included | `templates/legacy.md` | Not by its own resume; once by each linked campaign's resume while it is news |

### How big the files may be

Every file the resume reads that the full save trims has a size budget, in tokens of its text (estimated at 2 for 5 characters, within a few percent of what Claude Code counts); canon, read whole at any size since plan 381, has a limit over which the full save archives it. A sheet's budget counts the span named below, though the resume reads the whole file. `dmc size` measures them (see [dmc-reference.md](dmc-reference.md#size)); the resume runs `dmc size <campaign> --check` once before it reads, and the full save's consistency check runs it and is not complete until it prints nothing or its report says why each line stays. The numbers are set in one place, `src/Dmc.Cli/Size/Budgets.cs`, and a toolkit test keeps this table equal to it; the reasons are in [decisions.md](decisions.md), "Size rules are measured in tokens by `dmc size`".

| What | Budget (tokens) |
|---|---|
| `game-state.md` | 6,400 |
| `story/dm-notes.md` | 16,000 |
| its About this player section | 3,200 |
| its Arc plan section | 2,400 |
| `story/summary.md` | 4,800 |
| a PC's sheet, down to its history | 9,600 |
| any other sheet, down to its history | 6,400 |
| a companion's sheet, through its play card | 1,600 |
| `story/canon.md`: a full save archives above | 30,400 |
| `story/canon.md`: a full save archives down to | 25,600 |
| `legacy.md` | 4,800 |

The resume as a whole has one mark, 300,000 tokens (plan 399), and it is an offer, not a budget: nothing is trimmed or hidden for it. At the mark `dmc size --check` says `split due:` and the full save offers to close the campaign and go on in a new one ([a split](#a-split)).

The Arc plan section's budget counts its content only: its template comment is left out, so a full save never deletes the guidance to fit (spec 015); the comment still counts in `story/dm-notes.md`'s total. `legacy.md` is measured and flagged like the files above, but its own resume never reads it, so it is outside the resume total. The player options, the session log and the module files have no budget: the full save does not trim them. Any file the resume reads is flagged when it reaches 18,000 tokens of Read cost or 1,600 lines, near what the Read tool returns in one call (Read cost is the text's tokens and 160 for the call); canon within its limit is left out, since the resume reads it in two reads when it must, and so is `records/minor-npcs.json`, which it reads in parts, one row a line. `dmc size` also flags a companion whose sheet has no play card, and what the templates say should not stay in a file read whole: more than one Last played line or a per-session Mix tracker, Opposition rows with none left alive, DONE or RESOLVED lines outside the Arc plan, a Prices, debts and promises section over 4,800, and lines over 400 characters.

Spoilers: the player can read and edit any file, but `story/dm-notes.md`, `story/dm-notes-archive.md`, `module-progress.md`, NPC sheets (their secrets) and anything under `modules/` give away what is ahead.

## Bringing a campaign up to date

When the toolkit changes what campaign files should hold, the change ships a **migration**: a numbered file in
`migrations/` of the DMC folder (`002-sheet-history-last.md`, and so on) that DMC follows to move an older campaign's
files to the new shape. A campaign's **standard** is the number in its `.standard` file (1 when there is none); the
kit's is the highest migration number. `dmc campaign standard NAME` says `current`, `behind` (with the pending
migrations), `ahead` (the files were written by a newer `dmc`) or `unfinished` (a migration was started and not
verified or restored), or `closed: <time>` for a closed campaign, which is never migrated (see [Closing a campaign](#closing-a-campaign)). The resume says one line when a campaign is not current, and offers the migration.

| File | What reads and writes it |
|---|---|
| `.standard` | Written only by `dmc campaign verify` on a pass and by `dmc campaign standard NAME --init` (the new-campaign skill); restored with a backup. Read by `standard`, `verify`, `import`, `refresh` and `update`. DMC never edits it. |
| `exports/backups/<campaign>/<campaign>_backup_<stamp>.zip` | Written by `dmc campaign backup`, a campaign export checked whole; with `--play-logs` it holds the campaign's play logs too (see [Play logs in a backup](#play-logs-in-a-backup)). Removed only by `backup --prune`, on the player's yes to the question `dmc campaign backups` prints when three or more are kept. Read by `verify`, `restore` and `compare`. Never part of an export or of another backup; an import of an export made by an older `dmc` that holds one leaves it out. Ordered by the UTC time in its manifest. `compare` checks the campaign against the latest one, or the one `--with` names, and writes nothing. |
| `<backup>.zip.migrating` | Written by `backup` when the campaign is behind the kit; every mark of the campaign is removed by a passing `verify` or by any `restore`. While it exists the migration is unfinished: `backup` refuses, and `verify` and `restore` use that backup. |
| `<backup>.zip.accounting.tsv` | Written by DMC during a migration, one tab-separated line per unit the migration did not keep verbatim: `<id>`, `reworded` or `dropped:<class>`, and an anchor or a reason; `skipped`, a file and a reason for a file left unmigrated. `verify` reads it. |
| `<backup>.zip.verified.tsv` | Written by a passing `verify`: each campaign file's path and SHA-256. `restore` reads it to warn about play since the migration. |

A backup's companion files sit beside it and go with it when it is pruned. Verification compares the campaign's files
without `.standard` (and without a `backups/` folder of before spec 062, should one still be there). The procedure is the `dmc-migrate-campaign` skill; the commands are in
[dmc-reference.md](dmc-reference.md#migrations), and the user guide says what the player sees.

## Closing a campaign

A finished campaign can be closed for good (spec 010, issue #180), when the player asks. The `dmc-close-campaign` skill
asks once, then makes a last full save with these differences, so a sequel finds every fact where it looks first:

| Record | Where |
|---|---|
| The ending: how the story ended, the in-world date, each PC's and companion's final level, condition and place, each recurring NPC's place, and what in the folder is not canon (a test fight, an import) | `story/summary.md` § How it ended, in place of § Where things stand |
| Every secret, gathered back from `story/dm-notes-archive.md`, each line ending `revealed sN`, `never revealed` or `abandoned` | `story/dm-notes.md` § Secrets |
| Each loose end, as a fact in the character's terms; promises and debts under **Prices, debts and promises**, or in `story/promises.json` when they have no end | `story/canon.md`, `story/promises.json` |
| The reason and the means of each fact, where the sessions established them | `story/canon.md`, on the fact's line |

The closing save moves nothing to `story/canon-archive.md` or to a sheet's `-history.md` file, trims nothing for size
and adds no planned break: a closed campaign is never resumed into play. There is no template change, so open campaigns
need no migration.

`dmc campaign close <campaign> --yes` then writes the closing backup, with the campaign's play logs, checks it, and
writes the mark last, so a failure, or the close being stopped part-way, leaves the campaign open; a failure removes what
the run wrote. Only then does it remove the play logs it holds from Claude Code's folder (see
[Play logs in a backup](#play-logs-in-a-backup)); a removal that fails leaves the campaign closed and is reported.

| File | What reads and writes it |
|---|---|
| `.closed` | One line, `<UTC time> <closing backup file name>`. Written only by `close --yes`; nothing removes it. Its presence closes the campaign: every `dmc` command that writes under the folder refuses, `standard` prints `closed: <time>`, resume says the campaign is closed and offers a sequel, and DMC is told never to change its files (`CLAUDE.md` § Accuracy) and is denied edits to the mark. Travels with every export, so an import of a closing backup is closed too. |
| `exports/backups/<campaign>/<campaign>_closed_<stamp>.zip` | The closing backup: an export of the campaign with its mark and its play logs, checked whole. It is outside `adventures/`, so the campaign survives losing its folder, and outside git; keep a further copy somewhere else. Its name is outside the counted backups' pattern, so no prune ever removes it. `verify`, `compare` and `sequel` compare the campaign with it, byte for byte, and write nothing; when it is not in the campaign's own folder (an import under another name) they look in every campaign's folder under `exports/backups/`, then in `exports/`, where a close before spec 062 put a copy. A sequel that finds it nowhere asks the player where it is (`sequel --start --backup FILE`) and copies it in. |

A sequel is a new campaign whose `player-options.md` Continues line names the closed one. It starts by importing the
closed campaign into a brief, folded into its own files, and a digest ([A digest](#a-digest)); `dmc recall` searches
the digest first and the closed campaign's own files last, and nothing writes to them.

## The calendar

Every campaign keeps one calendar, chosen when it starts, and writes each date with its year and no weekday (`the
30th of Eleint, 1493 DR`, `Highharvestide, 1493 DR`) (spec 037, issue #302; spec 056, issue #337;
`templates/calendar.md`). `calendar.json`, at the top of the campaign folder, names it in `calendar`: a calendar the kit
ships (`harptos`, Harptos as written with no weekdays, the default; or `greyhawk`, whose seven-day weeks start again
each month), or a calendar of the campaign's own written out in the shape of `templates/calendars/*.json`. A `week`
next to it gives the calendar a week of its own, and a week that runs through the year needs the **weekday
reference**, one date whose weekday is known (`"weekday": { "date": "the 1st of Hammer, 1494 DR", "is": "Tuesday" }`);
`dmc` counts every other weekday and gives it to each date it returns. A campaign with no `calendar.json`, or one that
names no calendar, keeps Harptos as written. Campaigns from before spec 056 kept Harptos with seven-day weeks: migration
015 writes `"calendar": "harptos"` and the week Monday to Sunday into their file. `dmc-new-campaign` writes it, a sequel
copying its Continues campaign's `calendar`, `week` and `weekday` so the calendar and the weeks run on. Migration 012
writes it into an older campaign.

A campaign that kept another calendar also holds, after migration 012, the `old` calendar, its `spans` with their
anchors, the `lines` rules and the `holidays` it was converted by, as a record of the player's rulings
(`templates/calendar.md` § Converting another calendar). The conversion is `dmc calendar draft` and `apply`
([dmc-reference.md](dmc-reference.md#calendar)): a change list in `exports/backups/<campaign>/<campaign>.calendar-draft.md` that the
player approves, then the run.

| File | What reads and writes it |
|---|---|
| `calendar.json` | Written by `dmc-new-campaign`, by migrations 012 and 015, or by `dmc calendar apply` from the draft's `--calendar` file. Read by `dmc calendar` (which refuses a file that does not read), `records show`, `recall`, `lookup` and the record checks (which read such a file as Harptos with no weekdays), and by the checks `calendar-in-place` and `calendar-named`. |
| `exports/backups/<campaign>/<campaign>.calendar-draft.md` | Written by `dmc calendar draft`; DMC writes the player's rulings and approval into it. Read by `apply`. Outside what `verify` compares. |
| `exports/backups/<campaign>/<campaign>.calendar.json` | Written by `draft --calendar`; `apply` installs it as `calendar.json`. |

**The closed-campaign exception.** The player, the creator of the project and lone player of the two closed campaigns,
granted on 2026-11-28 that their calendar may be converted after they closed. Only `dmc calendar apply`, on the
player's word, writes in a closed campaign: it checks the campaign against its closing backup first, backs it up,
writes the approved changes and `calendar.json`, and closes it again with a new closing backup in `exports/backups/<campaign>/` and the mark naming it. The old closing
backups stay, and the first one keeps the play logs. The campaign keeps its standard.

## Play logs in a backup

Claude Code keeps every session of a DMC folder in one folder of its own, `~/.claude/projects/<the DMC folder's path,
each character other than a letter or digit made ->/` (or under `CLAUDE_CONFIG_DIR`): `<session>.jsonl`, the session's
own folder (its subagents' logs) beside it, and `~/.claude/file-history/<session>/`, the copies of files the session
changed. Every campaign's sessions are mixed there, and Claude Code removes a session after `cleanupPeriodDays` (30 by
default). Spec 062 (issue #353) keeps a campaign's sessions in its backups:

- **Which sessions are the campaign's.** A session belongs to each campaign it wrote a file in (`Write`, `Edit`,
  `MultiEdit` or `NotebookEdit` on a path under `adventures/<campaign>/`, its subagents' logs included); one that wrote
  to none belongs to the campaign it read at least 20 times and five times more than any other; else to none. Paths are
  compared after slashes, Git Bash's `/d/...`, a relative path against the session's `cwd` and (on Windows) case are
  made alike. A session started in a subfolder of the DMC folder is not found.
- **What a backup holds.** `dmc campaign backup --play-logs` and every closing backup hold each of the campaign's
  sessions under `play-logs/`: `projects/<session>.jsonl`, `projects/<session>/...` and `file-history/<session>/...`,
  each listed in the manifest's `playLogs` with its size and SHA-256 (format 2; a backup without them stays format 1).
  Each file is taken at the length it had when found, so a running session's log cannot make the two disagree; the
  backup is checked against the list before it counts as written.
- **Close removes them.** Once the campaign is closed, the close removes the originals of the sessions its closing
  backup holds, and their emptied folders, except a session written in the last 10 minutes (it may still be running),
  one whose files changed after the close found them (looked at again just before removal), and one that also belongs
  to another campaign still open (that campaign's own close takes it).
- **Restore puts them back.** `restore` writes a session log that is missing or shorter in Claude Code's folder, and any
  other file that is missing, from the backup; it never removes or shortens one.
- **Nothing else reads them.** Import, export, verify, compare, sequel and recall leave them alone.

A campaign closed before spec 062 has no play logs in its closing backup: its sessions stay in Claude Code's folder.

## Linked campaigns

A campaign's `player-options.md` holds its links to other campaigns in a `## Continuity` section, after `## Rules`
(migration 005 moved the older single Predecessor line there):

| Line | Value |
|---|---|
| **Continues** | `none`, or the folder of the closed campaign this sequel carries on. `dmc-new-campaign` writes only a closed one. |
| **Side campaign of** | `none`, or the folder of the main campaign this one is played alongside, in its world. |
| **Shares a world with** | `none`, or the folders of other campaigns in the same world, separated by commas. |

`dmc` follows links both ways: a campaign is linked to every campaign it names and to every campaign that names it,
and its **linked set** is every campaign reachable through links from it, each once, with its distance in steps and
how it was reached: `continues` (an earlier campaign of the chain), `sequel` (a later one), `side` (one Side campaign
of step) or `world` (anything else). A closed campaign that still has a Predecessor line keeps its link: `dmc` reads
the line as Continues wherever a file has no Continuity section. A line inside an HTML comment is not read. `dmc
campaign links NAME` lists the set; the resume hears of a link that cannot be followed (a missing folder, a value that
is not a folder name, a link to itself, a second name for a one-name line) through the `dmc size --check` it already
runs, for the lines of campaigns that are not closed: a closed campaign's file can no longer be changed.

`dmc recall` searches the whole linked set and each campaign's module once, and labels a hit from another campaign
with its link; a fact from a `side` or `world` campaign is a fact of the world, not something this campaign's
characters know unless its own files say they learned it, and a fact from a `sequel` (recalled in an earlier campaign
kept open) has not happened yet.

A sequel holds, at its top level, `digests/<campaign>/`: a closed campaign's facts copied word for word and
reorganised by subject, with its scene spine and its secrets (see [A digest](#a-digest) below). `dmc recall` and `dmc lookup` search a digest like the campaign's own
files, except that recall leaves out its `index.md`, which holds no facts, and ranks its `spine.md` at the weight of the session logs it copies, a last resort's, so its short scene lines never crowd out a fact; the resume never reads one, so `dmc size` leaves it out of the
resume total; and a digest's secrets and its `## Module` section (a copy of `module-progress.md`) are marked DM-only in
recall. A campaign whose digest a campaign nearer the start holds (a `digests/<campaign>/` folder with a `.md` file in
it other than `index.md` and `spine.md`) is the last resort: its own folder is still searched, but the digest's line ranks first, and recall prints a line
the two share once.

### Legacy files

Two campaigns still in play in one world (a main campaign and a side campaign, say) pass what changed in the world to
each other through `legacy.md`, at the top of each one's folder. A campaign alone, or one whose only link is Continues
to a closed campaign, has none and pays nothing for it.

```markdown
# Legacy of side-quest

- **Written**: session 14, 2026-11-20

## What changed in the world

- The ford bridge on the east road is burned down (s13.2).
- The baron of Hollin is dead (s14.1).
```

- **Who writes it.** At every full save, the closing save included, `dmc size --check` prints `legacy due: at the full save, update this campaign's legacy.md for open
  linked campaigns <names>: add this save's changes and drop the lines from session N and earlier` while the
  campaign's linked set holds an open campaign; N is the lowest session of this campaign's legacy that every open
  linked campaign has folded, so the lines dropped are ones they all have, and the line says `keep every line the budget allows` while
  any has folded none. The save adds its changes at the end, stamps the Written line and drops what it is told. Past its
  budget the oldest lines go; the writer's canon still holds them, and recall reaches it.
- **Who reads it.** At resume, `dmc size --check` prints `legacy: read adventures/<campaign>/legacy.md (written
  session N; record <campaign> sN)` for each linked campaign whose legacy was written in a later session than the one
  this campaign last folded, or never folded; not for a campaign whose digest this one, or a campaign nearer it in the set, holds (a sequel's
  predecessor), which the digest already carries; never for a campaign that comes after this one's
  story: a campaign whose chain of Continues lines (or old Predecessor
  lines) leads back to this one or a campaign played alongside it, however else it is linked, and any campaign reached only through
  such a campaign: its sequel and beyond, and, for a side campaign, the sequel of the campaign it is played alongside. This campaign's canon is what that sequel's digest copies; and nothing at all for a closed campaign. In the same
  way a campaign is no reader on the `legacy due:` line of one that comes after its story. A side or shared-world
  campaign played alongside flows both ways (issue #202). The resume reads that file and no other
  file of that campaign.
- **The fold.** The next full save sees the same line at its own check, puts the changes into canon as world knowledge
  (unless the characters saw them), and records `<campaign> sN` on `game-state.md`'s `- **Legacies folded**:` line,
  which the save keeps: it is a record, not history. The line is not in the template; the first fold adds it.

Session numbers order legacies, not dates or times, which DMC does not write reliably. One campaign is played at a time,
in one terminal: two linked campaigns played at once are not supported.

### A digest

`dmc-new-campaign` § 1c writes a sequel's digest when it starts the sequel, with subagents, part by part: each part
says where its lines go, and `dmc campaign sequel --place` copies them. `dmc campaign sequel` does the exact parts ([dmc-reference.md](dmc-reference.md#a-sequels-import)). Everything is
written in the sequel; nothing is ever written to the closed campaign. In `digests/<closed>/`:

| File | Holds | Written by |
|---|---|---|
| `index.md` | Format, Campaign, Closing backup (its file name and SHA-256), Chain (the digests copied with it, nearest first), Carried (the characters the sequel carried over), Files. No facts. | `sequel --start`; Carried by DMC |
| `people.md`, `places.md`, `factions.md`, `items.md` | One `## ` heading per subject, then its lines (`- <line>`; a heading copied with its lines `### <heading>`). A living character's stat block goes under their heading. A kind near the Read cap mark (18,000 tokens of Read cost) goes on in `people-2.md` and so on, each part holding whole subjects. | `sequel --place`, from DMC's placements |
| `world.md` | `## Rulings`, `## Prices, debts and promises`, `## Lore`, `## How it ended`, `## Module` (the deviations and module NPCs' statuses of `module-progress.md`, DM-only in recall) and any other subject of the world. | `sequel --place`, from DMC's placements |
| `spine.md` | Per session log, in session order, `## <its # title> (session-NNN.md)`, then `- sN.M <the text after "Scene M: ">` for each scene heading, word for word; a log with no scene headings has its line alone. | `sequel --start` |
| `secrets.md` | The closed campaign's secrets, one `## ` heading per subject, each line ending ` Outcome: <outcome>` (`revealed sN`, `never revealed`, `abandoned`); a sheet's own `## Secrets` lines under the character's name. Near the cap it goes on in `secrets-2.md`, DM-only too. DM-only in recall. A digest written before `--place` may end a line with its outcome in other words. | `sequel --place`, from DMC's placements |
| `accounting.tsv` | One line per line of the closed campaign not copied word for word: `<id>`, a tab, `merged`, a tab and words of the line it went into; or `<id>`, a tab, `dropped:<class>`, a tab and the reason. The classes are `superseded`, `not-canon`, `structure`, `bookkeeping` and `stat-block`. | DMC |

Every line copied keeps its `sN` or `sN.M`, and a fact that lived only in a session log is added under its subject
with its `sN.M`. Plans the story overtook, scene and combat state, a dead character's stat block, dice bookkeeping in
the logs, maps, `import/`, `exports/`, the module's own text and whatever the closing save named as not
canon are left out. Every line of the brief keeps its `sN` or `sN.M` and names the campaign it came from. A part
edits no digest file: it writes `import/part-<N>.tsv`, a placement a line (a source line or range of the closing backup,
or `text`; then its kind and subject, and for `text` the line DMC wrote), and `sequel --place` copies the lines word for word under
their subjects, skips a line its subject already holds, and moves whole subjects to the kind's last or a new file to
keep each under the Read cap mark ([dmc-reference.md](dmc-reference.md#a-sequels-import) has the format). A subject
over the mark alone gets a file of its own, which `sequel --check` names `too large:` for DMC to trim. Without subagents, the
import does one part per session, and the sample is answered in a session that reads only the digest. The lines that
must be accounted for are those of `story/canon.md`, `story/canon-archive.md`,
`module-progress.md` and every file in `character-sheets/`, with § Secrets of `story/dm-notes.md` and § How it ended of
`story/summary.md`, all read from the closing backup; `sequel --check` proves each one is copied, merged or dropped
with a reason, that the copied digests match the closing backup's byte for byte, that no file is over the Read cap mark and
that no subject has two headings. A sample of 20 facts and 5 people, answered by a fresh subagent from the digest
alone, then has to pass with no miss.

**What goes into the sequel's own files as well** (plan 399, standard 20). No resume reads a digest, so what must be known when a place or person comes up is copied into the files one reads, word for word and with its scene, by
`sequel --place` under the kinds `here` (a place record), `met` (a row of `records/minor-npcs.json`) and `knows` (a carried person's record). `sequel --gaps` lists what is still missing: a place seen in 3 or more
sessions with no record, a row that says only when the person was met, and two people often together whose files never name each other. What the world no longer needs is settled in
`digests/settled.tsv`, beside the digests' folders: `<kind>`, a tab, the name or names as listed, a tab, the reason; a later sequel copies it. `sequel --check` and migration 020's check `world-carried` pass only when nothing is left.
A carried character's record comes over whole; the part of its history older than the last 10 sessions of the whole story goes to `records/<name>-history.json`, and `dmc campaign sequel <campaign> --history all` puts it back.

### A split

A campaign of any kind may grow until its resume reaches the 300,000 mark. A split closes it and starts a sequel that goes on from the same moment. By size only: levels, chapters and parts differ
from module to module, and a homebrew story may have none. Beside what every sequel gets, the new campaign gets the running state: `game-state.md`, `story/dm-notes.md`, `module-progress.md`, the calendar and the map on screen, and secrets
whose outcome is `open`. Its sessions count from 1, so each clock that names a later session is restated in its own sessions.

A digest never changes once its check and its sample pass, and a later sequel copies it byte for byte. A change to
the digest's format that older digests cannot meet ships as a migration that rebuilds them from the closing backup
`index.md` names.

## Which file wins

Each kind of fact has one home, so that two files cannot disagree about it:

| Fact | Its home |
|---|---|
| Current HP, slots, resources, conditions, position in a fight | `game-state.md` (the sheet holds the maximums and the full inventory; both are updated when an item is gained or lost) |
| How many enemies there are, where, and which are dead | The Opposition table in `story/dm-notes.md`, and nowhere else |
| Where everyone stands on the map | `maps/live.json`, matched by the tracker's Position column |
| An established fact, price, distance or ruling | `story/canon.md` (or its archive) |
| How the game is run | `player-options.md` files |

When sources still disagree, this order decides, from `CLAUDE.md`:

1. **Player options:** the campaign's file, then the general file, then the defaults in `CLAUDE.md`.
2. **Facts:** what happened in play, as the campaign files say it (a stat block copied from the module or the rules loses to its source unless the copy names what changed), then the module as written (where play has not diverged from it), then the rules in the campaign's edition, then new invention, which must not contradict the others. Among the campaigns of a linked set, a campaign's own canon wins over a digest of an earlier one, a digest over that campaign's own folder, and every campaign over a module as printed; recall ranks them so.
3. **Files against memory:** the files win over DMC's recollection, over the player's recollection, and over a compacted summary of the conversation. A line marked `(inference)` is not a fact but DMC's guess: DMC asks the player or keeps it vague (issue #261).
4. **Files against each other:** when `dmc-resume-campaign` or the full save's consistency check finds two files that disagree, DMC tells the player what disagrees, proposes the most likely truth, and fixes the files only once the player confirms. It never picks one silently.

## The map files

A map is a small JSON file that `dmc map` checks, draws and measures. The full format is in [`kit/skills/dmc-draw-map/map-format.md`](../kit/skills/dmc-draw-map/map-format.md) (`.claude/skills/dmc-draw-map/map-format.md` in a DMC folder); this is a summary.

- **A place file**, `maps/<place>.json`, holds a layout and no creatures: `title`, `cell_ft`, `grid` and optional `legend`, `labels`, `notes`, `edges`, `north`, `scale_note` and `hex`.
- **The scene file**, `maps/live.json`, puts creatures on a place: `"base"` names the place file (without `.json`, in the same folder) and `"tokens"` lists the creatures. Any key the scene sets replaces the place's, except that a scene cannot change its place's scale.
- **The turn order** of a combat is two optional keys of the scene: `"initiative"`, the creatures in the order they act, and `"current"`, whose turn it is. Write each as a token's `id` (preferred; ids are unique) or the name of exactly one token; a name shared by several tokens is refused, with their ids. `current` must be in `initiative`. `dmc map` draws them as a numbered list beside the grid with the current turn marked. A scene does not inherit them from its base place, and both keys are deleted when the combat ends. DMC keeps them in step with the combat tracker in `game-state.md`. The Stop hook holds it to that: when a reply ends during a fight, a map whose turn order, Large or bigger creature's size or creature's cell disagrees with the tracker is reported in one line, which DMC fixes before the next reply (plan 383, [dmc-reference.md](dmc-reference.md#redraw)). For the size, a Large or bigger creature's Combatant cell in the tracker ends with its size: `Spear-carrier a (Large)`.
- **The grid** is a list of rows, one character per cell, every row the same length; a space is empty. Columns are lettered from the left and rows numbered from the top, so `E3` is the fifth cell of the third row. Built-in symbols: `#` wall, `.` floor, `+` door, `=` window, `~` water, `^` hazard, `>` and `<` stairs, `T` tree, `o` pillar, `_` low cover, `,` difficult terrain, `?` not yet seen. The legend renames a symbol or defines a new one.
- **The scale**, `cell_ft`, must be 5 (the default), 30, or 5280, 31680 or 316800 for overland maps (1, 6 or 60 miles a square). Anything else, including `null`, is refused.
- **The grid's shape**, `hex`: `true` draws the map in hexes (5 or 30 ft only), absent or `false` in squares. A scene cannot change its place's (plan 070).
- **A token** has an `id` of one or two characters (`@` for the PC, letters for the party, numbers for enemies) and `at`, its top-left cell; optionally `name`, `kind` (`pc`, `party`, `enemy` or `neutral`; `ally` before standard 14, which `dmc` still reads as `party`), `size` in cells, a short `note` the player can see, and `down` for a creature that is dead or unconscious. At 5 ft two tokens cannot share a cell; on larger squares several can.

`dmc map` writes `live.html`, `live-data.js`, `live-source.txt` (two lines: the file's name, and the path of its base place relative to `maps/`, so that the Stop hook's `dmc redraw` can tell from modification times alone whether anything changed) and, with `--png`, `live.png` next to the file; `dmc redraw` rewrites the first two when the file changes. While the page exists, `dmc redraw` also writes `live-party.js`, the page's party cards, the sheet under them and the Sheets tab, when `game-state.md`, a sheet or a record has changed since (plans 394 and 396): each Party status block's template fields, and each party member's sheet as `dmc sheet --party` prints it, through the same allow-list, with stat tiles read from its printed fields. The model never reads or writes it. The player can see everything in a map file, so only what the character has seen or knows goes in.

## Module folders

An ingested module lives outside the campaign, in `modules/<module>/`, so several campaigns can share it. Everything in it is a spoiler, and git ignores it.

```
modules/<module>/
  source/                  the player's original files (copied, not moved)
    extracted/             written by dmc pdf all: all-text.txt, text/page-NNN.txt, pages/page-NNN.jpg
  index.md                 title, edition, level range, page offset, DM synopsis, chapter list, flow, ingest status
  chapters/NN-title.md     a DM digest of each chapter, with keyed areas and source page references
  monsters.md              stat blocks unique to the module, and where standard creatures appear
  npcs.md                  major NPCs across the module
  items.md                 module-specific items and notable treasure
```

A campaign is a module campaign when its folder holds `module-progress.md`, which names the module and records the party's place in it. Page references in the digests are PDF page numbers, as `dmc pdf` and the Read tool use them; `index.md` records the offset to the printed numbers.

Every keyed area, NPC, stat block, item, spell, rule, player option and handout has a heading of its own, `## NAME (PDF n)`, so that `dmc lookup` prints one of them and nothing more, and no file is so large that the Read tool cuts it. `dmc module check <module>` reports what breaks this (a file at the Read cap mark, a heading over the section limit or over several stat blocks, a heading repeated under one parent; see [dmc-reference.md](dmc-reference.md#module)); the ingest runs it, and the fix is an edit to the files: split a file by heading (`monsters-a-m.md`, `monsters-n-z.md`), since lookup searches every top-level file, or give each entry its own heading. A module ingested before this check keeps working while it fails it.

`module-progress.md`'s "Digest to read before continuing" line names the chapter file and the headings a resume reads, the area the party is in and any scripted event it depends on: `chapters/05-the-hub.md § 12. The Well; § The Bell Tolls`. The resume reads the index and those sections, with `dmc lookup`, and no other part of the module. The older form, `chapters/05-the-hub.md, section The Well`, still works, so no campaign needs a migration.

## The rules folder

`rules/` holds the player's optional rules reference, normally the SRD, and is the player's. `/dmc-setup-rules` writes `rules/index.md` (which document and edition, a section table with page ranges, a finer breakdown of the long alphabetical sections, and the pages most needed in play). For a PDF it first runs `dmc pdf text`, which writes `rules/extracted/all-text.txt` and one text file per page in `rules/extracted/text/`.

## Feedback entries

`feedback/` in the DMC folder holds feedback about how DMC itself runs the game, one file per entry, `feedback/YYYY-MM-DD-<slug>.md`, from [`kit/templates/feedback.md`](../kit/templates/feedback.md) (`templates/feedback.md` in the folder). It is outside `adventures/` and every campaign, and entries quote the player and can hold spoilers, and nothing in play reads it: resume and full save never touch it, and `dmc install`, `refresh` and `play` never write it. The `dmc-record-feedback` skill writes entries in play; `review-transcript` writes them from the session logs; triage reads them ([feedback-triage.md](feedback-triage.md)), and `close-feedback` updates their status.

The frontmatter has `status` (`open`, `filed #N`, `released in X.Y.Z`, `fixed in X.Y.Z: no case in N play turns`, `not a toolkit problem: <why>` or `moved to player options`; an older entry's `fixed in PR #N` is read as released, and an entry whose fault comes back after released or fixed is `open` again), `category`, `source` (`player`, `DMC` or `transcript review`), `recorded` and `dmc`, the version number of `dmc` when the entry was recorded (`dmc: 0.2.0`, from `dmc --version` without the leading `dmc `), so a worker knows which release's prompts the entry is about. A worker finds the entries with one search of the status line (`^status: (open|filed|released|fixed)`, which the recording skills use to find a repeat); there is no index. (A DMC folder is not a git checkout, so the Grep tool, which skips git-ignored files, searches the entries without help; a player's repository at `adventures/` does not reach `feedback/`.) The sections are What happened, What the player said, What should happen instead, Right fact (the file and section that hold the fact DMC got wrong, `not in the files`, or `none` for a conduct slip; issue #357), Occurrences (a repeat adds a line, not a file), Done in play (a rewind, a ruling, or a stopgap preference line to remove once the fix ships), Context (optional pointers into a campaign) and Worker notes. An entry is written so that it makes sense if the campaign has been deleted. Entries are never deleted: a closed status is the record.

`feedback/traces/<slug>/<session-id>.md` is an entry's trace, written by `dmc`, not DMC: the `records edited` hook writes it on DMC's first write of the entry in a session, and `dmc feedback trace` for an entry written elsewhere ([dmc-reference.md](dmc-reference.md#feedback)). It says which session the slip was in, what DMC had read at it, what the reminder hook printed, whether the Right fact's file was loaded, and holds an excerpt, so the entry stays traceable after Claude Code deletes its log. Nothing in play reads it; triage reads it first.
