# Dungeon Master Claude

> **Development has moved.** DMC's successor is being built in another repository that is not public yet; it will be linked here when it is. What is released here keeps working, and you can keep playing with it. No new features are planned in this repository.

Play solo D&D 5e campaigns with Claude as your Dungeon Master. Claude (called **DMC** here) runs the game in your terminal and keeps the whole campaign in files on your computer (plain Markdown, and a small record per person of who calls whom what), so the story and your character stay consistent across sessions that may be weeks apart.

This repository is the source of DMC. You play in a **DMC folder** that `dmc install` writes for you, not here: the Dungeon Master rules, the skills and the settings are written into that folder, beside your own `adventures/`, `feedback/`, `modules/` and `rules/`, and `dmc` keeps them up to date without ever touching your files.

## What you need

- [Claude Code](https://claude.com/claude-code), signed in.
- Windows (x64 or Arm) or Linux (x64 or Arm, with glibc 2.34 or later, as in Ubuntu 22.04). macOS is not supported.
- `dmc`, the toolkit's small program: the dice roller, the maps, PDF reading, the break reminder, the session review, and the installer that writes your DMC folder. DMC needs it to play: if `dmc` goes missing, DMC tells you how to reinstall it and plays nothing until it runs again.

Install `dmc` with one line, in a terminal. It downloads the latest release, checks it, installs it and writes your DMC folder (it asks where; Enter takes `~/dmc`):

```
Windows (PowerShell):  irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1 | iex
Linux:                 curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh
```

To choose the folder in the line: `& ([scriptblock]::Create((irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1))) -Path D:\Games\dmc` or `curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh -s -- --path ~/games/dmc`. Open a new terminal afterwards, so that `dmc` is found by name. Later, `dmc update` replaces `dmc` with the latest release and brings your DMC folders up to date; it installs a release only if its checksums carry a valid signature from the DMC release key built into `dmc`.

To build `dmc` from source instead, or to work on the toolkit, see [development.md](.docs/development.md).

No rulebook text is included. DMC works from its knowledge of the 5e rules; for anything it is unsure of it will look the rule up or make a ruling and record it. For better accuracy, add a local rules reference (below).

### Optional: add a local rules reference

Giving DMC the rules to read makes its rulings, spells and monster stats more reliable than memory alone. The System Reference Document (SRD) is free and covers the core rules.

1. Download the SRD 5.1 PDF (the 2014 rules, released by Wizards of the Coast under CC-BY-4.0): <https://media.wizards.com/2023/downloads/dnd/SRD_CC_v5.1.pdf>. Other versions, including the 5.2 SRD for the 2024 rules, are linked from <https://www.dndbeyond.com/srd>.
2. Save it in the `rules/` folder of your DMC folder.
3. Start DMC (see Quick start) and type `/dmc-setup-rules`. DMC builds a page index so it can open the right pages quickly. This is a one-time step.

A Markdown or text copy of the SRD works too, and is faster to search. The SRD does not contain everything in the published rulebooks (most subclasses and some spells and monsters are missing); for those DMC falls back to a web lookup or a ruling.

## Quick start

1. In a terminal, run `dmc play`. It brings your DMC folder up to date if it needs it, then starts Claude Code there on Sonnet at `high` effort. (`dmc folder` prints where your DMC folder is.)
2. Type `/dmc-new-campaign`. DMC asks how you like to play, helps you build a character and sets up the campaign files.
3. Play. Say what your character does in plain language.
4. When the conversation gets long, DMC offers a break at a natural pause. Say yes, and when it confirms the save, type `/clear` and then `/dmc-resume-campaign`. You carry on from where you were.
5. When you want to stop, type `/dmc-campaign-full-save`.
6. Next time, run `dmc play` again and type `/dmc-resume-campaign`.

Plain `claude` started in your DMC folder also works: the same rules, skills and hooks load. It starts on your account's default model, and `dmc` must be on your `PATH`.

## Commands

| Command | What it does |
|---|---|
| `/dmc-new-campaign` | Create a campaign and run session zero |
| `/dmc-resume-campaign` | Load a campaign and get a recap. Add a campaign name to switch campaigns |
| `/dmc-campaign-full-save` | Save everything and check the files agree with each other |
| `/dmc-update-game-state` | Sync HP, resources, location and the combat tracker to disk |
| `/dmc-character-sheet-update` | Create or update a character or NPC sheet |
| `/dmc-draw-map` | Show a map of where you are, in your browser |
| `/dmc-ingest-module` | Read a published module so DMC can run it |
| `/dmc-setup-rules` | Index a rules reference you have put in `rules/` |
| `/dmc-rewind-campaign` | Go back to an earlier moment and undo what came after it |
| `/dmc-record-feedback` | Record feedback about how DMC itself runs the game, outside the campaign |
| `/dmc-migrate-campaign` | Bring a campaign's files up to date after an update, with a backup and a check that nothing was lost |
| `/dmc-check-campaign` | Ask DMC to check itself when the game feels off: is the story moving, are the slips up, are the characters and files right; it proposes fixes and makes them on your word |
| `/dmc-update-place` | Write down a place that matters (where it is, what is there and what is not), so towns, homes and lairs stay where play put them; DMC uses it whenever a place gains something |
| `/dmc-plan-encounter` | Pick an encounter's type and objective (an ambush, a horde, a boss battle in phases; stop the ritual, a daring escape, an arrest) so it tells a story; DMC uses it before each encounter |
| `/dmc-close-campaign` | Close a finished campaign for good: a last save, a permanent backup and a copy of it, then a sequel can continue the story |
| `/dmc-generate-image-prompt` | Write a prompt for an image model of a moment in your game, true to the story and free of spoilers, in a style you choose or saved |

DMC uses these on its own as you play. You only need to type the first three, plus Claude Code's own `/clear` when you take a break.

Two more skills, `/review-transcript` and `/close-feedback`, are for working on the toolkit and are in this repository, not in your DMC folder: start Claude Code in a clone of this repository to use them. `/review-transcript` reviews recorded play sessions and records the problems found as feedback; `/close-feedback` writes the outcome of triage into the entries and marks them released and fixed. Both take a DMC folder (by default the one `dmc folder` prints).

## Talking to DMC

- **In character**: just say what you do or say.
- **Out of character**: start with `ooc:` or ask a plain question ("what are my odds?", "what can I do on my turn?", "remind me who that was"). DMC steps out of the story, answers frankly and steps back in. Asking about an option does not commit your character to it.
- **Changing how the game runs**: tell DMC ("hide the dice math", "make combat harder", "shorter descriptions"). It records the change in your player options.

DMC drives the story and you steer it. Between your choices it moves the campaign toward its next beat: antagonists act on their own schedule, the next scene goes somewhere, and short cutaways move your companions' and allies' own stories when your PC is elsewhere. Your choices always win, and the plan changes to follow them. Before every reply it checks the people, places, items, numbers and rules it uses against your files and the rules reference.

DMC will not act for your character or end your turn without asking.

### Dice

By default you roll for your own character and for party checks, and DMC rolls for NPCs, monsters and the world. DMC asks in dice notation with your modifiers and the target included, and asks for rolls that go together in one message to keep combat quick: "Roll 1d20+6 to hit (AC 13), then roll 1d4+1 for damage." Then it waits. Answer with your final totals ("18 and 4") or show your working ("12+6=18 and 3+1=4"). Say "roll it for me" any time you would rather it rolled. DMC's own rolls come from a real dice roller, not from the model's imagination, and the roller refuses a roll of your character's dice that you did not ask for. If you also roll for a companion, name them on the `The player also rolls for` line of your player options.

### Maps

When positions matter (a fight, a complicated room, or whenever you ask), DMC opens a map in your web browser: a grid with walls, terrain and a token for everyone in the scene. Keep that tab beside the terminal. It redraws itself within a couple of seconds whenever someone moves, with no reloading. Squares are named like a chessboard (`E4`), so you can say "I move to F4", and hovering over a token shows who it is.

The map is a local file (`adventures/<campaign>/maps/live.html`); nothing is uploaded. `dmc` draws it, so it needs nothing else. If you would rather have plain text maps in the terminal, tell DMC.

### Your player options

- `adventures/player-options.md` holds your preferences for every campaign: who rolls, how results are shown, how you like to talk with DMC, narration style. It is created the first time you play.
- `adventures/<campaign>/player-options.md` holds one campaign's settings (edition, lethality, tone, house rules) and can override the general file for that campaign.

Edit either by hand or just tell DMC what you want.

## How it remembers

Each campaign is a folder under `adventures/` in your DMC folder:

```
adventures/player-options.md   your preferences for every campaign

adventures/<campaign>/
  player-options.md      this campaign's settings and overrides
  game-state.md          right now: location, time, HP, resources, combat, quests
  character-sheets/      full sheets for you, companions and recurring NPCs
  story/
    summary.md           the story so far, compressed
    canon.md             every established fact: names, places, prices, rulings
    canon-archive.md     facts moved out by older versions, searched when needed
    dm-notes.md          DMC's secret plans  (SPOILERS - do not read)
    dm-notes-archive.md  DMC's closed threads  (SPOILERS)
    sessions/            scene-by-scene record of each session
  maps/                  saved maps of places you may return to, and the live map
  module-progress.md     only for published modules: your place in the book  (SPOILERS)
```

DMC writes to these files as you play, not only when you save, so closing the terminal by accident costs you very little. `/dmc-campaign-full-save` additionally rewrites the summary and cross-checks the files.

These are ordinary text files. You can read and edit your character sheet or the options by hand. Stay out of `story/dm-notes.md`, `story/dm-notes-archive.md` and the NPC sheets if you want to be surprised.

### Back up, copy or move a campaign

`dmc campaign` puts a whole campaign into one checked ZIP file and brings it back:

```
dmc campaign export the-silver-egg
dmc campaign show exports/the-silver-egg-<date and time>.zip
dmc campaign import exports/the-silver-egg-<date and time>.zip --as silver-egg-copy
```

`export` writes to `exports/` in your DMC folder, `import` never replaces a campaign, and `show` writes nothing. The export holds spoilers (`story/dm-notes.md`), so do not send it to someone who will play the campaign. All options and messages are in [dmc-reference.md](.docs/dmc-reference.md#campaign), and the guide has [the same, and how to move campaigns from a repository checkout](.docs/user-guide.md#moving-campaigns-from-a-repository-checkout).

### How big your files are

`dmc size` shows what DMC reads when a session starts, file by file, in estimated tokens, with the largest sections and anything to trim. It changes nothing; the next full save trims what it flags. DMC runs `dmc size --check` itself at every resume and full save, which prints nothing when all is well. See [dmc-reference.md](.docs/dmc-reference.md#size).

```
dmc size the-silver-egg
```

### Printable character sheets

Ask DMC to show you your character's sheet, or the party's, and it runs `dmc sheet`, which writes a page from your campaign files with every box in the same place each time: all eighteen skills, attacks, spells, gear and what you have left right now. Open it in your browser and print it, or save it as a PDF. It holds only what your character could know, so a companion's secrets stay secret. If a sheet is out of shape, DMC fixes it first. See [dmc-reference.md](.docs/dmc-reference.md#sheet).

```
dmc sheet --party --open
```

### Finding something in your files

DMC looks facts up with two commands of its own, so it reads only what it needs. `dmc recall` finds the lines that best match some words across a campaign, the campaign it continues and their modules, best first. `dmc lookup` prints one section, such as a monster's stat block or a page of canon, by its heading. Neither changes anything, and you never need to run them: DMC does, and falls back to searching the files itself if they fail. See [dmc-reference.md](.docs/dmc-reference.md#recall).

```
dmc recall my-sequel ferry price
dmc lookup my-module goblin boss
```
### Long sessions

Every message re-reads the whole conversation, so a long one uses more of your usage limit with each message, and details blur as it grows. DMC therefore keeps sessions short and reloads from the files, which are always up to date.

In a DMC folder, DMC is told before each of your messages how full the conversation is. Past a point it offers a break at the next natural pause: the end of a scene, the end of a fight, or the start of a combat round with nothing waiting on you. Say yes and it saves everything and checks the files; then type `/clear` and `/dmc-resume-campaign`. DMC restates where you are without a full recap, and a fight resumes on the same round with everyone where they stood. Say no and it asks again later.

Claude Code can still compact a conversation on its own. That loses nothing either: state is saved as you play, and after a compaction DMC reloads from the files.

## Playing a published module

DMC can run a published adventure from your own copy instead of an original story.

1. Type `/dmc-ingest-module` and give the path to the file. PDF (including scanned books), Markdown, text, HTML and EPUB work. For content that only exists in an app or on a website, export or paste it into a file first.
2. For a PDF, DMC first runs `dmc pdf`, which writes the text of every page and a picture of every page next to your file, so it can read books of any size and study the maps and illustrations as well as the words. Password-protected PDFs cannot be read; print-restricted ones can. On Linux, an encrypted PDF also needs the system's OpenSSL library (`libssl`), which most distributions have.
3. DMC reads the book and writes an index, a DM digest of each chapter and reference lists into `modules/<module>/`, keeping page references back to your original. A long book takes a while and is best done in its own session; the opening chapters are enough to start, and the rest can be ingested later.
4. Type `/dmc-new-campaign` and say you want to play that module.

During play DMC runs from the digest and the original pages, not from memory, and keeps `module-progress.md` in your campaign folder: where you are, which areas are cleared, what you found and where you left the script. You are free to leave the script; DMC improvises from the module and records what changed. The module's world is the edge: if you head out of it, something in the story turns you back safely, and when the module ends DMC asks whether to go on in that world or take your characters somewhere else. Encounters are scaled for a solo character, since modules assume a party of four or five.

`modules/` is full of spoilers. Use your own purchased copy of a book and do not share that folder.

## Tuning the game

Set in your player options, or just ask DMC:

- **Lethality** (per campaign): `story` (no death without your say-so), `balanced` (default: real danger, but bad luck alone will not end the campaign) or `gritty` (the dice decide).
- **Combat difficulty** (per campaign): `easy`, `medium` (default) or `hard`. DMC sizes every fight for the party actually present, whatever a module or its own earlier notes say.
- **Talking in character**: free by default, so speech and instructions to companions never cost an action. Set it to `strict` for a by-the-book game.
- **Dice**: who rolls what, whether you report the die or the total, whether DCs are announced, and how DMC's rolls are shown.
- **Edition** (per campaign): 2014 rules by default, or 2024.
- Tone, narration length, hints, suggested actions, how much rules explanation you want, content to avoid.

## Choosing a model

`dmc play` starts DMC on Sonnet at `high` effort. Sonnet is a good default: fast, and reliable at keeping the files up to date. Opus gives richer narration and longer-range plotting at higher usage, and `dmc play` always asks for Sonnet. To play on Opus, start Claude Code yourself in your DMC folder with the same effort: `claude --model opus --effort high` (the rules, skills and settings load because the folder is a Claude Code project, and `dmc` must be on your `PATH`). Haiku is not recommended as the DM.

Choose the model before your first message and keep it for the whole session. Switching with `/model` partway through makes Claude Code send the whole conversation to the new model again, which takes a large bite of your usage at once, and changes the DM in the middle of a scene.

DMC runs at `high` effort. Its reasoning fills the conversation faster than the game does, but less reasoning is the biggest risk to keeping facts and numbers straight.

## Improving DMC from your own sessions

There are two kinds of feedback. How *you* like to play ("show my HP all the time") is a player option: tell DMC and it goes in your `player-options.md`. How *DMC* operates (a mistake, a fact that drifted, too much context used, a fight run against the rules, a quest that never ends) is feedback, which has exactly one route. Tell DMC, or start your message with "feedback:", and it records it with `/dmc-record-feedback` as one file in `feedback/` (with the `dmc` version in it), outside your campaign, without leaving the game.

Claude Code also keeps a log of every session on your machine. `/review-transcript` (in this repository) reads the logs for a campaign and records where DMC let the game down (context and token use, facts or numbers that drifted, fights that were sized wrongly, DMC acting for your character, slow stretches, wasteful bookkeeping) as more entries in `feedback/`. It changes nothing.

Feedback is triaged in one place, [.docs/feedback-triage.md](.docs/feedback-triage.md): the maintainer works through the open entries with Claude, finds the cause in `kit/` (the source of the rules, skills, settings and templates that `dmc` writes into a DMC folder), and proposes changes, which become issues or changes once they say which entries to act on. `/close-feedback` then records each outcome in the entry. Triage holds a fix that would only add words until the maintainer approves it on its own issue. Your own preferences stay in your player options; they are not written into the toolkit.

`dmc` condenses the logs, so it needs nothing else. The condensed transcripts it works from are written to `adventures/.transcript-review/` in your DMC folder, and nothing leaves your machine. The entries quote you and can contain spoilers.

## Folder layout

The repository:

```
CLAUDE.md            instructions for working on the toolkit (not the Dungeon Master rules)
README.md            this file
.docs/               product documents: guide, architecture, dmc reference, decisions, roadmap (start at .docs/README.md)
kit/                 the source of everything dmc writes into a DMC folder, embedded in dmc:
  dm-rules.md          the Dungeon Master rules (become CLAUDE.md there)
  settings.json        permissions and hooks (become .claude/settings.json there)
  skills/dmc-*/        the player skills (become .claude/skills/dmc-*/ there)
  templates/           blank campaign files and character sheets (become templates/ there)
.claude/skills/      close-feedback, review-transcript, plan-change and build-change (toolkit work only)
.claude/settings.json  permissions for toolkit work
specs/               one plan per change (plan.md), and the specs of earlier changes (toolkit work only)
tools/               install.ps1 and install.sh: the install line, attached to every release
src/Dmc.Cli/         dmc's source code (C#, .NET 10)
tests/Dmc.Tests/     checks that dmc, the skills and the settings still work
```

A DMC folder, written by `dmc install`:

```
CLAUDE.md, .claude/, templates/   written and kept up to date by dmc (do not edit; a refresh puts them back and keeps your edit under .dmc/replaced/)
.dmc/                             dmc's manifest: which files it wrote
adventures/                       your campaigns
exports/                          campaign exports made by dmc campaign export, one ZIP each, and printable sheets (exports/sheets/)
feedback/                         feedback about DMC, one file per entry, outside any campaign
modules/                          ingested published modules
rules/                            optional local rules reference
```

Your campaigns, modules, rules files and feedback are yours: `dmc install`, `dmc refresh` and `dmc play` never write, replace or remove anything in them. Back up a campaign with `dmc campaign export <name>` (see [the user guide](.docs/user-guide.md#back-up-copy-or-move-a-campaign)), and keep the copy outside `adventures/`: DMC searches that folder, and an old copy can feed it stale facts.

### Working on the toolkit

Playing needs none of the repository. Building `dmc`, running the tests, trying a change to `kit/` in a scratch DMC folder and publishing a release are in [development.md](.docs/development.md) and [releases.md](.docs/releases.md).

## Tips

- If DMC ever gets a fact wrong, tell it. It will check the files and correct course.
- You can run several campaigns; each is independent.

## One player, for now

The toolkit is built for a single player. Character sheets and game state are kept per character, so a companion or a second player's character fits the files already, but DMC's instructions (turn handling, who rolls, out-of-character talk) assume one person at the keyboard.
