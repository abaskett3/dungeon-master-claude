# Plan 402: one campaign keeps going, and nothing leaves its resume

Issue #409. Lines are of `main` at 423226b. The maintainer approved the direction and the build on 2026-12-22.

## Goal

A campaign goes on as long as its story does (Core 2), and no fact leaves the resume to save room (Core 1). Done: the issue's boxes.

## Measured (scripts, 2026-12-22, copies of the maintainer's four linked campaigns, private)

- **A split:** the new part would open with 874 of the old canon's 30.3k tokens; about half of the rest is in no section the import copies (`dmc-new-campaign/SKILL.md:55`).
- **Canon's limit:** one line it moved out at session 9 was the right fact of a slip in session 18.
- **Moving old history out,** which the maintainer had approved with a check, does not pay. Campaign 4 has 128 entries older than 10 sessions, 23k of a 192k resume:

| An old entry leaves when | leave |
|---|---|
| its names and quoted phrases stand elsewhere | 39 (5.2k); a character's family history among them, because it names nobody |
| every word of 3 or more characters stands elsewhere | 20 (2.6k); the resume shrinks by 1.4k, since older entries come back |
| each sentence has three quarters of its words in one line elsewhere | 6 (0.6k) |

  Of the entries the second rule lets go, 17 of 19 have a sentence with under three quarters of its words in any one line, so facts go with them. In the longest campaign, 11 of the 17 slips that cite a scene cite one 11 or more sessions older.
- **How long a campaign lasts:** campaign 4's resume grows about 3.4k a session with everything kept: 1.4k history, 1.0k canon, 1.1k other records, places and minor rows. It passes 300k in about 30 sessions and 500k in about 90. At 650k (unverified: 1M less the kit and a long session of play) it is full, in about 130. The second rule adds about 6 sessions.

So nothing leaves. The question is in front of the maintainer on a card, with the other two rules as options.

## Changes

1. **`kit/skills/dmc-campaign-full-save/SKILL.md`.** `:24`: the sentence that moves dated history to the archive becomes: history stays on the sheet, an old entry may be the only place a fact stands. `:38`, canon's archive step, goes; its rules for promises and settled debts join the pruning step. `:77` goes, and the split in `:78`.
2. **`src/Dmc.Cli/Size/`: canon has no limit.** `Budgets.cs:46-50`, `Flags.cs:11-12,99-102` and `SizeReport.cs:128` go. Canon is read in parts at any size already (`ReadSet.cs:583-601`).
3. **`src/Dmc.Cli/Size/`: a record has no Read cap to be trimmed under.** The largest record is at 17.9k of the 18k mark (`Budgets.cs:77`), and its flag asks for a trim. Records are read in parts as canon and the minor table are (`Flags.cs:184`, `ReadSet.cs:311`); `dmc-resume-campaign:26` says so for each record.
4. **`split due:` at 300k becomes `resume large:` at 500k** (`Budgets.cs:58-66`, `Flags.cs:8-9,78-90`, `SizeReport.cs:87`). Nothing is trimmed for it: the save's report tells the player that this story should come to an end within some 40 sessions, and that a sequel starts small.
5. **The split goes:** `SequelCarry.State` and what only it uses, `SceneLinks.Unplayed`, `--split` in `SequelDigest.Start`, `CampaignArguments` and `CampaignCommand`; `dmc-close-campaign` description and § A split; `dmc-new-campaign:44,45,51`. A sequel to a finished story keeps `--carry`, `--history` and `--gaps` as they are: its story is new, and its import places what still matters.
6. **`dmc-close-campaign:33,35`** lose the exceptions that are now the rule. **`dmc-resume-campaign:36`** and **`records-format.md:133`** say what the archives hold.
7. **`kit/templates/campaign/story/canon.md:5`** says the full save moves lines out. It now says no line leaves for the file's size.
8. **Migration 021** (`story/canon.md`, `story/canon-archive.md`, `records/`), for the campaigns that carry that sentence and have archives:
   - canon's opening paragraph becomes the template's;
   - `dmc campaign sequel <campaign> --history all` puts archived history back on the sheets;
   - each line of `canon-archive.md` about someone or something that can come up again, and that no later line has changed, goes back under its heading. The rest stays there, searchable.
   - Check `canon-stays-whole`: the paragraph.

## Simpler ways considered (Development 8)

- **This is the simplest:** it removes more than it adds. The first draft of this plan had a check in `dmc`, a rotating list and a step at each save, for 6 sessions.
- **No migration:** every open campaign would keep a rule in canon that the skill contradicts (Development 2), and a skill may not repair old files (`.docs/development.md` § Changing a campaign-file standard).
- **A database or a second model:** ruled out by the maintainer.

## Cost

- `kit/dm-rules.md`: 0 bytes. Full save: about 1,900 bytes less. Close: about 1,600 less. New campaign: about 900 less. Resume: about 0.
- Resume of campaign 4: about 1k more for its 5 archived entries, and up to 13k for its canon archive, once. Then about 1.0k a session where the limit held canon.

## Tests

- **Unit and black box:** canon of any size and a record past the mark are not flagged and count their extra Read calls; `resume large:` at the mark and not under it; `--split` refused; the check of migration 021 and its golden fixture (an archived history entry, an archived canon line that returns, one that a later line changed and stays).
- **Script on a copy of campaign 4:** `--history all` returns every archived entry with its text; `dmc size` before and after.
- **One live run** of migration 021 on its small fixture, as `.docs/development.md` asks. No play trial.

**Documents:** `dmc-reference.md`, `campaign-files.md`, `architecture.md`, `user-guide.md`, `decisions.md` (this, and the entries of plans 399 and 13 it amends), `roadmap.md`, `dmc campaign --help`, `dmc size --help`.

## Decisions taken

- **History stays,** for the reason in the table; it replaces the checked move the maintainer approved, and waits for the answer on the card.
- **Lines canon's limit archived come back once,** read by DMC, because the archive is where one slip's fact was. The maintainer can strike that step.
- **500k for the notice:** about 40 sessions before campaign 4 would be full.

## Limits

- The resume grows with every session, and a very long story ends at the size of one conversation. A module of 320 sessions still needs a sequel at the end of one of its arcs.
- This does nothing for slips about facts DMC had read.

## Review

One reviewer, 2026-12-22, on the first draft: 2 blocking, 5 major, 9 minor. Both blocking findings are changes 3 and 8. The major ones showed that the move gains 6 sessions and still loses facts, so it was dropped, and most of the rest with it. No second review: the plan only lost parts.
