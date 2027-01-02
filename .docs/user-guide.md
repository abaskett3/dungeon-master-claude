# User guide

This guide is for the player: how to start DMC, play, save, take breaks and fix the problems that can come up. It assumes no programming knowledge.

## Getting started

### What you need

- [Claude Code](https://claude.com/claude-code), installed and signed in.
- `dmc`, the toolkit's helper program. It rolls DMC's dice, draws maps, reads PDFs, reminds DMC to take breaks, and writes and updates your **DMC folder**, the folder you play in. `dmc install` puts it on your computer and writes the folder.
- One of these systems:

| System | Supported |
|---|---|
| Windows | x64 or Arm |
| Linux | x64 or Arm, with glibc 2.34 or later (Ubuntu 22.04 or newer) |

macOS is not supported: `dmc` is no longer built for it.

Install `dmc` with one line, in a terminal:

```
Windows (PowerShell):  irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1 | iex
Linux:                 curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh
```

Nothing else needs installing. To build `dmc` from source instead, see [development.md](development.md); it needs the .NET 10 SDK.

### Installing

The install line downloads the latest release of `dmc` and runs `dmc install` for you; it checks the download against the checksums the release lists and against the digest GitHub reports for it before it unpacks anything (if GitHub's limit for requests without sign-in has been reached, it checks the list alone and says so in one line). You can give the folder in the line: in PowerShell `& ([scriptblock]::Create((irm https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.ps1))) -Path D:\Games\dmc`, on Linux `curl -fsSL https://github.com/abaskett3/dungeon-master-claude/releases/latest/download/install.sh | sh -s -- --path ~/games/dmc`. On Windows, use the PowerShell line (`install.sh` refuses there). You can also run `dmc install` yourself (from a local build: `artifacts/bin/dmc install --force`). It asks where to put your DMC folder:

```
DMC folder [C:\Users\you\dmc]:
```

Press Enter for the default, or type a folder (`~` means your home folder). `dmc install --path <folder>` answers for you. It then:

1. copies `dmc` to your user folder and makes it reachable by name (Windows: `%LOCALAPPDATA%\Programs\dmc`, added to your `Path`; Linux: `~/.local/share/dmc`, linked as `~/.local/bin/dmc`). Open a new terminal afterwards. A development build is copied only with `--force`;
2. writes the DMC folder: `CLAUDE.md` (DMC's rules), `.claude/` (its settings and skills), `templates/`, and `.dmc/`, which records which files `dmc` wrote;
3. makes empty `adventures/`, `feedback/`, `modules/` and `rules/` folders, if you have none. It writes nothing in them.

`dmc install` refuses a folder inside the toolkit's source repository, and a folder where a file it would write already exists (it names the file: move it, or choose another folder). It refuses to run inside a Claude Code session; run it in a terminal.

### Updating

Run `dmc update` in a terminal. It replaces `dmc` with the latest release, then rewrites the rules, skills, settings and templates of every DMC folder you installed: the same refresh `dmc play` does, with the same promise (nothing of yours is touched; a file you edited by hand is kept under `.dmc/replaced/`). It installs a release only if the release's checksum list carries a valid signature from the DMC release key built into your `dmc` and the download matches that list and GitHub's own digest; otherwise it changes nothing and says why in one line. It says `dmc X.Y.Z is already the latest` when there is nothing newer, and it refuses inside a Claude Code session and for a development build.

Changes made to the toolkit's repository never reach you before a release, and you choose when to update: `dmc play` refreshes your folder from the `dmc` you have, and never downloads anything.

An update can change what DMC keeps in a campaign's files. When it does, `dmc update` (or `dmc refresh`) says how many of your campaigns are behind the new rules, and the next time you resume one DMC offers, in one line, to bring its files up to date. See [Bringing a campaign up to date](#bringing-a-campaign-up-to-date).

### Starting a session

Run `dmc play` in a terminal, from any folder. It does these things:

1. If your DMC folder's rules, skills, settings or templates are not what this `dmc` writes (after you installed a newer `dmc`, say, or if a file was deleted or changed), it rewrites them first and prints a line saying how many. A file you edited by hand is put back, and your edited copy is kept under `.dmc/replaced/<date and time>/`. It never touches your adventures, feedback, modules, rules or exports.
2. It starts Claude Code in the DMC folder on Sonnet at `high` effort. The folder's settings (`.claude/settings.json`) switch off connectors and tools a game does not use, block shell deletes (`rm`, `Remove-Item` and their aliases) and the usual shell writes (`sed -i`, scripts, `Set-Content`), so DMC changes your files in a way you can see, stop DMC editing its own rules, add the break reminder and redraw the map after each reply.
3. Anything you type after `dmc play` goes on to Claude Code, so `dmc play --continue` works.

`dmc play` plays in the current folder if it is a DMC folder, and otherwise in the first one `dmc install` recorded. `dmc folder` prints the folder it would use.

DMC never deletes or moves your campaign files unless you ask for that file to go. When you do, it cannot run the delete or move itself in a play session (`rm`, `mv`, `Remove-Item`, `Move-Item`, `git clean` and `find -delete` are blocked): it tells you the command to run in your own terminal. The block is not complete (see [decisions.md](decisions.md)), so the rule in `CLAUDE.md` is the first line of defence. DMC also cannot edit `CLAUDE.md`, `.claude/`, `templates/` or `.dmc/`, or run `dmc install`, `dmc refresh` or `dmc update`.

Starting plain `claude` in the DMC folder also works: the same rules, skills and hooks load. It starts on your account's default model, and `dmc` must be on your `PATH`. If `dmc` is not found or will not start, Claude Code shows DMC a one-line notice at the start of the session and DMC tells you to reinstall, and plays nothing until `dmc` runs again.

### Your first campaign

Type `/dmc-new-campaign`. DMC then:

1. asks for a title (or offers a few) and creates the campaign folder under `adventures/`;
2. asks whether this is an original adventure or a published module (see [Published modules](#published-modules));
3. runs a short session zero: how you like dice handled, what you enjoy, narration length, the rules edition (2014 by default, or 2024), starting level, tone and lethality, and which other campaigns it is linked to (see [Starting a sequel](#starting-a-sequel) for a campaign that continues a closed one);
4. builds your character with you, following the edition's rules. You make every choice; DMC explains options and does the arithmetic;
5. writes its own notes for the world behind the curtain, and opens the first scene.

To carry on a campaign you played somewhere else, say so and give DMC the chat export or transcript. It imports it into a new campaign folder in pieces, without reading the whole export into the conversation, and asks you about anything the export contradicts.

### Starting a sequel

To go on with the characters of a campaign you have closed, type `/dmc-new-campaign` and say it continues that
campaign. Before the first scene, DMC:

1. checks the earlier campaign is closed (and offers to close it if not), and asks which characters carry over; if
   its closing backup is not where `dmc` looks (`exports/backups/`), DMC asks you where the file is and copies it in;
2. imports it part by part, each part read by a helper with a fresh context so the conversation stays small. Into the
   new campaign's own files go what play needs at once: open threads, house rules and your standing requests, rulings,
   prices, debts and promises still open (one with no end, such as a standing vow, goes in a list DMC is reminded of
   when someone it concerns is in the scene), the record of each place that matters, copied as it stands so every town
   keeps its place on the map, the whole sheet of each character who carries over (an elf who lost her resistance to
   charms keeps it lost), and what still matters about the places you kept coming back to and the people you knew there:
   who runs the bakery, who is whose neighbour, what was promised. Everything else goes into a digest in the new campaign's
   `digests/` folder, which DMC searches when a subject comes back but never reads at the start of a session. Each
   helper only says where each line goes; `dmc` copies the lines word for word from the closing backup;
3. checks that no line of the earlier campaign was lost (`dmc` compares the digest with the closing backup) and that
   no place or person the story often came back to is missing from the new campaign's own files, and tests it: a helper that has seen only the digest answers questions about 20 facts and 5 people, and DMC compares the
   answers with the earlier campaign's files. A miss is fixed and tested again with a new draw.

Only then does the first scene open. The import can take a while on a long campaign; if it is interrupted, ask DMC to
continue it, and it picks up where it stopped (`import/progress.md`). The earlier campaign is never changed.

**Older history.** A character's dated history from more than 10 sessions before the new campaign goes to an archive DMC
searches but does not read at each resume. If DMC seems to forget old things and you want it all back on the sheets, run
`dmc campaign sequel <campaign> --history all`, at any time; `--history 10` moves it out again. Nothing is lost either way.

**Bringing an older sequel up to date.** The update to standard 20 (see [below](#bringing-a-campaign-up-to-date))
fills in what a sequel you are already playing left behind. On a story of hundreds of sessions DMC reads a lot once for it.

### Resuming

Start DMC the same way (`dmc play`) and type `/dmc-resume-campaign`. DMC reads the campaign files, checks that they agree with each other, and gives a short recap: where you are, what just happened, your condition and open quests. It reads every character's sheet and record whole, the campaign's canon whole and each place's record, because a person or fact read only when it comes up is the one DMC gets wrong; it keeps the rest small: only the last few scenes of the latest session log (the whole log if the last session ended without a full save) and DMC's plans down to its secrets. Older logs and archives are looked up when they come up. To switch campaigns, add the campaign's name: `/dmc-resume-campaign <name>`.

If the files disagree (HP on the sheet differs from the game state, say), DMC tells you what it found, proposes the likely truth and fixes the files once you confirm.

A campaign you have closed (see [Closing a campaign](#closing-a-campaign)) is not resumed: DMC says it is closed, opens no scene, and offers to start a sequel.

## Everyday play

### Talking to DMC

- **In character**: just say what your character does or says.
- **Out of character**: start with `ooc:` or put it in (( double brackets )), or simply ask a question your character could not ask ("what are my odds?", "remind me who that was"). DMC answers frankly and steps back into the story. Asking about an option never commits your character to it.
- **Changing how the game runs**: tell DMC ("hide the dice math", "shorter descriptions", "make fights harder"). It writes the change into your player options.

DMC will not act or speak for your character, end your turn, or spend a limited resource without asking. Talking in character, to companions or to a pet costs no action by default.

Each person's record in your campaign gives their pronouns. When DMC finishes a reply, `dmc` checks the reply's he and she, and the names its characters use for each other, against the records; if a line plainly gets one wrong (an NPC called "he" who is she/her), DMC is told at once and gives you the corrected line straight after its reply. A right line gets no word. When DMC brings an older campaign's files up to date, it may ask you once for the pronouns of anyone the files do not settle.

When you try something bold, DMC lets it happen and often adds something you can use. When the world rules an idea out, DMC turns it aside inside the story and offers a way toward what you wanted; it never tells you the story does not allow it. If your idea rests on something DMC knows is wrong (where something is, or what you carry), it tells you out of character first. The first time your party attacks someone the main story needs, that person stops the attack and no one dies; after that, the fight is real. In an original campaign it is real at once if you have tracked a villain to their lair. When your character says what they want, DMC works it into the main story. These rules are in `CLAUDE.md` § Fun first.

When a scene has done what it was for and nothing is left hanging, DMC may offer to skip ahead in one line ("Skip to the morning?"). Say no and play goes on where it is; DMC asks again only after the next scene. In an original campaign the jump can be of days or weeks, to the next thing about to happen. Behind the scenes, DMC plans each original campaign's story in stages with a beginning, a turning point, a hard choice for you, a climax and an ending, and changes the plan when your choices overtake it. Each danger has a date in the story, set by what its villain has to do first, with ordinary life in between. Those dates bind the villain, not you: follow a lead early and you get in early, find things unready, and may strike first. If you win your way past a fight, that win stands, and DMC plans something else further ahead.

### Dice

By default you roll for your own character and for party checks, and DMC rolls for everyone else. DMC asks in dice notation with your modifiers already in it and the target stated, and asks for rolls that go together in one message:

> Roll 1d20+6 to hit (AC 13), then roll 1d4+1 for damage.

Answer with the totals ("18 and 4"), or show your working ("12+6=18 and 3+1=4"). DMC reads natural 20s and 1s from your working, or from a total that equals 20 or 1 plus the modifier. Say "roll it for me" when you would rather DMC rolled one.

DMC's dice roller refuses a roll of your character's dice that you did not ask for, so DMC cannot slip one into a batch of its own rolls; it asks you instead. If you roll for a companion too, add them to your player options (`adventures/player-options.md`, under `## Dice`), for example:

```
- **The player also rolls for**: Kibil
```

DMC's own rolls come from `dmc roll`. With the default options, each is shown on its own line, exactly as `dmc` printed it, with a label, the dice, the total, the target and the result:

```
Goblin, shortbow: 1d20+4: [11] +4 = 15 vs AC 14, hit
```

Against an armor class, a natural 20 hits and a natural 1 misses whatever the total, and the line says so (`hit (natural 20)`). Checks and saves have no such rule. If a house rule of your campaign changes a result, DMC shows the line as rolled and states the ruling after it.

### Fights and plans

- At the start of a fight DMC writes each enemy's numbers into the combat tracker and keeps them fixed. When you ask what an enemy can do, the answer comes from that list, ranged and thrown attacks included.
- "Wait for X", "hold until X" or "when X, do Y" is a readied action, not a pass. DMC says it back in a line and mentions any rule that would stop it before you confirm.
- When you agree a plan with your companions, DMC checks it once against the map and the turn order, raises only what would make it fail outright, and writes it down. Companions then carry out their part without being asked again.
- If something you based a decision on turns out to be wrong (a range, a position), DMC stops and tells you before resolving what follows.

### Maps

When positions matter, DMC opens a map in your web browser: a grid with walls, terrain and a token for everyone in the scene. Keep the tab beside the terminal; it checks for changes every two seconds and redraws itself, with no reloading.

- Squares are named by column letter and row number, as printed along the edges: `E4` is the fifth column of the fourth row, counting rows from the top. You can answer the same way: "I move to F4".
- In a fight DMC changes `maps/live.json` and finishes its reply, and the map redraws after the reply (the first map of a fight is opened in your browser the same way, after the text), so the picture normally changes only after the text that describes it. This is done by a hook in the play settings (`dmc redraw`), so it needs a session in your DMC folder (`dmc play`) and a `dmc` of release 0.1.4 or later, and it does not apply to text maps. The same hook checks the map against the combat tracker in `game-state.md` (the turn order, a Large creature's size, where each creature stands) and has DMC fix whichever is wrong straight away, with a line to you if that moves someone it described. If a move ever shows before you have read about it, or the map does not change, tell DMC.
- Hovering over a token shows who it is.
- In a fight, a "Turn order" list beside the grid shows who acts when, numbered, with whose turn it is highlighted, so you can plan ahead.
- When the list beside the grid (turn order, who is on the map, the key) is longer than the window, it scrolls on its own, and the map stays full size. Your place in the list is kept when the map redraws.
- Every map is to scale. Fights use 5 ft squares, or 30 ft squares for very large places; overland maps use 1, 6 or 60 miles a square.
- Fights can use hexes instead of squares: tell DMC "use hexes for maps" and it sets `Map grid: hex` in your player options (for every campaign, or just this one). New places are then drawn in hexes, with the same cell names, and distances are counted in hexes. Places already drawn keep their grid. Squares are the default because most rooms and corridors are built on right angles.
- The map shows only what your character has seen.
- The map page shows the key on the left of the map and the creatures on its right, in turn order during a fight. Once DMC has finished its first reply after the map appears, the party's cards appear in a row under the map (scroll it sideways), with everyone's HP (a bar, temporary HP in blue), AC, hit dice, spell slots and class resources as dots, and conditions, and the selected character's combat sheet under the cards: HP, AC, initiative, speed, saves, every attack with what to roll, cantrips and spells by level with the slots left as squares, and each ability under the moment you use it (action, bonus action, reaction). Every sheet has the same layout, and only what matters in a fight. Click a creature on the map, its row in the list or anywhere on a card to select it everywhere; the row of cards scrolls to show the whole card. A **Sheets** tab at the top shows every party member's sheet, one at a time. If a sheet says "The rest is being written", DMC has been told and writes it by itself. Everything updates by itself as play changes it, and nothing secret appears. For the whole character, story and gear included, ask DMC for a printable sheet. A campaign begun before these sheets gets them when you accept DMC's offer to bring its files up to date; after that first update, refresh a map page that was already open once.
- The map is a local file, `adventures/<campaign>/maps/live.html`. Nothing is uploaded.

If you prefer text maps in the terminal, tell DMC. If you play away from the computer's screen (so you cannot keep the browser tab open), tell DMC that too: it sends you the picture, `live.png`, before its reply text instead. For that case the hook does not help (a hook cannot send a file), so the order depends on DMC writing the text first.

### Image prompts

DMC can write a prompt for an image-generation model of a moment in your game, for you to paste into the image model you use (DMC makes no pictures itself). Type `/dmc-generate-image-prompt`, or just ask: "give me an image prompt of this", "an image prompt of the reunion at the Landing", "Shale and Kibil at the gate, close up".

- **What is in it.** Unless you say otherwise, the current scene: everyone present, in a wide shot. A past moment you name is taken from its session log. Everyone is described from their sheet: species, looks, gear and injuries, with each figure's size compared with someone else in the picture ("chest-high to the humans"), so sizes stay the same from picture to picture, and animals are named by kind.
- **No spoilers.** A prompt shows only what your character has perceived: no enemy you have not spotted (not even a shadow or eyes), no disguised being's true form, no secret and nothing from the module ahead. If you ask for something your character has not seen, DMC says so in a line and leaves it out.
- **Nothing made up.** A detail the files do not hold (a hair colour, say) is left out, and DMC names it after the prompt. Tell DMC the detail and it goes on that character's sheet, so every later picture has it.
- **Nothing changes in the game.** No time passes and no roll is made.

**Styles.** Each prompt is labelled with its style.

- **The default.** With no style saved, DMC uses its built-in Storybook style, a high-fantasy storybook illustration. Once you have saved styles, a prompt that names none gets the saved style you used last.
- **Saving and switching.** Describe any style in the request ("as a charcoal sketch") and that is used, unsaved. When you like a look, say "save that as Woodcut"; it is kept in `adventures/player-options.md` under Image styles, for every campaign. Switch with "in Woodcut". Ask DMC to list, rename, change or delete your styles at any time.
- **Varying.** "The same style, but more abstract" changes that picture only; DMC tells you the saved style is unchanged and saves the change into it if you say so.
- **Surprise me.** Ask for something different without describing it, and DMC picks a style unlike the ones you have just seen, marked unsaved, for you to save if you like it.

## Saving and breaks

DMC saves as it goes: every change to HP, resources, inventory, location or time is written before the next beat, every new fact goes into the canon file at once, and each scene is appended to the session log when it ends. Closing the terminal by accident costs at most the current exchange.

Type `/dmc-campaign-full-save` when you stop. It also rewrites the story summary, prunes the canon, and rereads the files to check they agree with each other. Run it too before Claude Code's `/compact` or `/clear`.

### Breaks

Every message you send re-reads the whole conversation, so a long conversation uses more of your usage limit with each message, and details blur as it grows. DMC therefore offers breaks.

In a DMC folder, DMC is told before each of your messages how large the conversation is. When it is large, DMC offers a break at the next natural pause: the end of a scene, the end of a fight, or the top of a combat round with nothing waiting on you. Never while a roll or decision is pending.

"Large" is measured from where the conversation settled after DMC loaded your campaign. The first offer comes when the conversation has grown by 150,000 tokens beyond that point. So a campaign that loads a lot is not offered a break one round in, and only what you played counts.

To change that, set this line under `## Talking with DMC` in `adventures/player-options.md`, or in a campaign's own `player-options.md`, which wins for that campaign:

```
- **Break offer**: 100k
```

A size such as `100k` or `300k` moves the first offer, and `off` turns the offers off. Any other value, or no line, means 150k. A folder made before this setting has no such line: add it. When DMC offers a break, you can also just tell it, and it changes the line for you. On a model with a 200k context window, use a smaller size, such as `50k`, or Claude Code compacts the conversation before the first offer.

- Say **yes**: DMC runs a full save and checks it, then tells you it is safe. Type `/clear` and then `/dmc-resume-campaign`. DMC restates where you are without a full recap; a fight resumes on the same round with everyone where they stood.
- Say **no**, or simply play on: DMC asks again when the conversation has grown by another 50,000 tokens.

A fresh session starts at the size of the resume (see Resuming; `dmc size` shows it), so a break gives back everything played since.

Claude Code may still compact a long conversation on its own. That loses nothing: state is saved as you play, and after a compaction DMC reloads from the files before narrating.

## Rewinds

To undo only the last exchange, just say so; DMC corrects the state and carries on.

To go further back, type `/dmc-rewind-campaign` (or ask to rewind). DMC finds the moment in the session logs, says it back in one line and waits for your confirmation. It then rewrites every campaign file to that moment: HP and resources, inventory, enemies, facts, maps and notes. The session log keeps one line saying a rewind happened. Your character has not seen what lay ahead, so DMC may change things the party had not yet discovered; anything established before the rewind point stays as it was.

A rewind can leave files behind: maps of places the party has now never seen. DMC does not delete files, so it lists them, asks you to confirm they should go, and gives you the command to run yourself. Until you have, it notes them as "do not load or draw" and does not use them.

## Player options

Two files say how you want the game run. Both are plain text; edit them by hand or just tell DMC.

| File | Holds |
|---|---|
| `adventures/player-options.md` | Your preferences for every campaign: who rolls, how rolls are shown, how you talk with DMC, narration style, maps, and your saved image styles. Created from `templates/player-options.md` in your DMC folder the first time you play. |
| `adventures/<campaign>/player-options.md` | One campaign's settings: edition, starting level, leveling, lethality, combat difficulty, tone, house rules, its links to other campaigns (see [Linked campaigns](#linked-campaigns)), and any overrides of the general file. |

The campaign file wins over the general file, which wins over DMC's defaults. When you ask for a change that could belong in either, DMC asks whether it is for this campaign or all of them.

Settings you can change:

| Setting | Choices (default first) |
|---|---|
| Lethality, per campaign | `balanced` (real danger, but bad luck alone will not end the campaign, except in a boss battle DMC warns you of), `story` (no death without your agreement), `gritty` (the dice decide) |
| Combat difficulty, per campaign | `medium`, `easy`, `hard` |
| Edition, per campaign | 5e 2014, 5e 2024 |
| Who rolls | you roll for your character and party checks, or DMC rolls everything |
| How DMC's rolls are shown | dice, modifier, total and target; total only; narrated with no numbers |
| Talking in character | free; or `strict`, where long speech in a fight costs what the rules say |
| Maps | a picture in the browser (`browser`), ASCII in the terminal (`text`), or a picture sent to you (`remote`) |
| Story timeline, per campaign | none (DMC gives the story an end date of its own), or when the story ends in its own calendar (`by Midwinter`). It is the last date, not the pace. DMC tells you before play if what you asked for does not fit |
| Also | DCs announced or not, secret rolls hidden or shown, suggested actions, rules explanations, recap length, narration length, content to avoid |

## Published modules

DMC can run a published adventure from your own copy.

1. Type `/dmc-ingest-module` and give the path to the file. PDF (including scanned books), Markdown, text, HTML and EPUB work. For content that only exists in an app or on a website, export or paste it into a file first.
2. For a PDF, DMC runs `dmc pdf`, which writes the text of every page and a picture of every page next to the file, so it can read books of any size and look at the maps and art.
3. DMC writes an index, a digest of each chapter and reference lists into `modules/<module>/`, with page references back to your copy. A long book takes a while and is best done in its own session; the first chapter or two are enough to start.
4. Type `/dmc-new-campaign` and say you want to play that module.

During play DMC runs from the digest and the original pages, keeps `module-progress.md` in the campaign folder (where you are, what is cleared, what you found, where you left the script), and scales encounters for a solo character. You are free to leave the script, but not the module's world: if you head out of it, something in the story turns you back safely (a fog, a bridge that is out). When the module ends, DMC asks whether to go on in that world with a story it plans, or take your characters to another setting as a sequel. At each resume DMC reads the module's index and only the area you are in; it looks other areas, NPCs and stat blocks up as they come up, so even a long book costs little.

The ingest finishes with `dmc module check`, which makes sure every area and stat block can be looked up on its own. A module ingested before that check may fail it, most often because a reference file such as `monsters.md` has grown too large to read in one go. The full save then names it, out of character, once per save; nothing breaks meanwhile. To fix it, ask DMC between sessions to split the file the check names (for example into `monsters-a-m.md` and `monsters-n-z.md`) and run the check again. You never need to ingest the book again.

Password-protected PDFs cannot be read; print-restricted ones can. `modules/` is full of spoilers, and git ignores it because the books are copyrighted: do not share that folder.

## The rules reference

DMC knows the 5e rules, but reading them is more reliable than remembering them. To give DMC a local copy:

1. Download the free System Reference Document. The SRD 5.1 covers the 2014 rules: <https://media.wizards.com/2023/downloads/dnd/SRD_CC_v5.1.pdf>. Other versions, including the 5.2 SRD for the 2024 rules, are linked from <https://www.dndbeyond.com/srd>.
2. Save it in the `rules/` folder.
3. Type `/dmc-setup-rules`. DMC builds a page index once, checks five entries against it, and tells you which edition it covers.

A Markdown or text copy works too and is faster to search. The SRD lacks most subclasses and some spells and monsters; for those DMC falls back to a web lookup or a ruling, which it records so it is applied the same way next time.

## When the story stalls

If the game starts to feel adrift (you are the one driving the story, nothing the story needs happens, and DMC slips more than usual), ask DMC to check the campaign: say `/dmc-check-campaign`, or "check the campaign". DMC runs `dmc campaign check`, tells you in a few lines out of character what it found, without spoilers, and then reviews three things: whether the story plan still fits what you have played and where it goes next, whether the characters are right (companions levelled with you, a sheet for everyone who has been in recent scenes), and whether the files are tidy. It proposes each change and writes only what you agree to, then play goes on.

DMC also runs the measure at every full save. When it says the story has drifted, the save report ends with one line offering the check; DMC never runs it without your word. A stretch with no fight is not drift: DMC adds an encounter (a fight, a chase, a tense talk, a puzzle or a hazard) only where the story leads to one.

## Giving feedback about DMC

There are two kinds of input, and they go to different places.

- **Player options**: a preference about your own game that you want changed ("show my HP all the time", "shorter replies", "harder fights"). Tell DMC and it writes a one-line preference in the campaign's `player-options.md`, or in `adventures/player-options.md` if it is for every campaign (it asks which if it is unclear).
- **Feedback**: something is wrong with *DMC* and it should change. A mistake, a fact or number that drifted, too much context used, a fight run against the rules, a quest or a conversation that never ends. The test: would the same behaviour have been wrong for a different player with different preferences? If yes, it is DMC feedback.

To give DMC feedback, say it in play, in your own words or after "feedback:". DMC records it with the `dmc-record-feedback` skill as one file in `feedback/`, `feedback/YYYY-MM-DD-<slug>.md`, with the version of `dmc` in its `dmc:` key, and answers with one line out of character. Nothing is written into the campaign, and DMC does not change the toolkit mid-game. If you raise the same problem again, DMC adds a line to the same file instead of starting a new one, which also shows how much it matters.

Entries quote you and can contain spoilers, so `feedback/` is not in git. Each one makes sense without the adventure. Next to each entry, `dmc` saves a trace in `feedback/traces/`: which session it happened in, what DMC had read at that moment, and a short excerpt of the game. It is for whoever fixes the problem, and it keeps the entry useful after Claude Code deletes old session logs (after 30 days, unless you change that).

To act on the entries, work on the toolkit (not in a game). Triage comes first: the toolkit's maintainer goes through the open entries with Claude, finds the cause in `kit/` (the source of the rules, skills, settings and templates `dmc` writes into a DMC folder), and decides what to change, as the repository's `.docs/feedback-triage.md` says. Only a wrong instruction is fixed with more words, and only once the maintainer approves it. Then start Claude Code in a clone of the toolkit's repository and ask for `/close-feedback`, naming your DMC folder (by default it uses the one `dmc folder` prints), with the outcome for each entry. It marks each entry `filed #N` (or moves a preference to your player options), then `released in X.Y.Z` once a release holds the fix, and `fixed` only once 300 play turns on that release show no case of it; an entry whose problem comes back is open again. It never deletes an entry. Players get a change through a newer `dmc`.

## Reviewing your sessions

`/review-transcript` (also run from a clone of the toolkit's repository, on your DMC folder) reads Claude Code's logs of a campaign's sessions and looks for where DMC let the game down: context use, facts or numbers that drifted, badly sized fights, DMC acting for your character, slow stretches. It records each problem as an entry in `feedback/`, new or added to an existing one, the same as feedback you give in play, and changes nothing else. Acting on the entries is the maintainer's triage, and `/close-feedback` records the outcome. It reads DMC's side of the game, so entries can contain spoilers. Nothing leaves your machine.

## Choosing a model

`dmc play` starts DMC on Sonnet at `high` effort, a good default: fast and reliable at keeping the files up to date. Opus gives richer narration at higher usage, and `dmc play` always asks for Sonnet. To play on Opus, start Claude Code yourself in your DMC folder with the same effort:

```
claude --model opus --effort high
```

The rules, skills, settings and break reminder load because the folder is a Claude Code project. `dmc` must be on your `PATH` (it is, after `dmc install` and a new terminal). Haiku is not recommended. Choose before your first message and keep it for the session: switching with `/model` partway sends the whole conversation to the new model again.

## Your files

Your DMC folder holds two kinds of file, and `dmc` keeps them apart:

| Path | Whose | What happens to it |
|---|---|---|
| `CLAUDE.md`, `.claude/settings.json`, `.claude/skills/dmc-*/`, `templates/` | `dmc` | Written by `dmc install`, `dmc refresh` and `dmc play`. Do not edit them: a refresh puts them back and keeps your edit under `.dmc/replaced/`. |
| `.dmc/manifest.json` | `dmc` | The list of files `dmc` wrote, with their hashes. It is what makes the folder a DMC folder. |
| `adventures/`, `feedback/`, `modules/`, `rules/`, `exports/` | you | Never written, replaced or removed by `dmc install`, `dmc refresh` or `dmc play`. DMC writes `adventures/` and `feedback/` during play, as you ask, and `dmc sheet` writes printable sheets to `exports/sheets/`. |
| anything else (your own `.claude/settings.local.json`, your own skill in `.claude/skills/`, notes) | you | Never touched. |

Campaigns are ordinary text files under `adventures/`. You can read and edit your character sheet and the options by hand. To keep surprises, stay out of `story/dm-notes.md`, `story/dm-notes-archive.md`, `module-progress.md` and the NPC sheets. [campaign-files.md](campaign-files.md) describes every file.

**How big your campaign's files are.** The longer a campaign runs, the more DMC reads when a session starts, and past a point it starts losing track. `dmc size` shows what a resume reads, file by file, in tokens (an estimate within a few percent of what Claude counts), the largest sections, and anything to trim (a file close to what DMC can read in one go, a file over its budget, leftovers such as finished fights). Run it in a terminal in your DMC folder (`dmc size`, or `dmc size <campaign>`), or ask DMC "are your files too big?". It changes nothing: the next full save trims what it flags, and says what it kept and why. [campaign-files.md](campaign-files.md#how-big-the-files-may-be) lists the budgets.

**The calendar.** Each campaign keeps the calendar you choose when it starts, and a sequel keeps its predecessor's. DMC offers Harptos, the Forgotten Realms' calendar (the default: twelve months of 30 days, five festival days and Shieldmeet every fourth year, years in DR, and no weekdays), Greyhawk's (twelve months of 28 days and four six-day festivals, years in CY, and seven-day weeks, Starday to Freeday), or any calendar you make up: tell DMC its months, festivals, leap day and week, and it writes them into the campaign's `calendar.json`. You can also keep a kit calendar with a week of your own, such as Harptos with seven-day weeks. DMC writes each date with its year, and when the calendar has a week, `dmc` works out its weekday, so DMC never counts one. `dmc calendar today <campaign>` prints today's in-world date in full, and `dmc calendar day <campaign> "Highharvestide, 1493 DR"` any other date. A campaign begun before the calendar was settled is converted by migration 012, on a list of every date it would change that you approve first; campaigns begun before you could choose keep Harptos with seven-day weeks (migration 015).

**Printable character sheets.** Ask DMC for your character's sheet ("show me my sheet", "sheets for the party") and it writes a page you can open in your browser and print: the same boxes in the same order every time, all eighteen skills, attacks, spells, gear, and what you have left right now (HP, slots, gold). It is in `exports/sheets/<campaign>/` in your DMC folder, and a new one replaces the old. If you play away from the computer, DMC sends you the file. It holds only what your character could know, never a companion's secrets or motives. If a sheet is out of shape (a missing line, a line in the wrong place), DMC fixes the sheet first and then writes the page. You can run it yourself too: `dmc sheet`, `dmc sheet --party --open`, `dmc sheet "<name>"`.

**Naming someone.** When your message names a person in the campaign's canon, DMC is reminded of a few lines canon holds about them before it answers, once a session. You need do nothing. It works from the People lines of canon, which start with the person's name and the other names you may use for them.

**Finding a fact in your files.** When a character, place or promise from long ago comes back, DMC recalls it with `dmc recall`, which searches the campaign, the campaigns linked to it and their modules and returns only the best-matching lines; for a module's area, a stat block or a rules entry it uses `dmc lookup`, which prints that one section. You need do nothing. Both only read, and if either fails DMC searches the files itself, so the game goes on. You can run them in a terminal too: `dmc recall <campaign> <words>`, `dmc lookup <campaign, module or rules> <heading>`.

Feedback about DMC is under `feedback/` in the DMC folder, outside every campaign. To back up a campaign, restore one or move to another computer, see [Back up, copy or move a campaign](#back-up-copy-or-move-a-campaign). Keep a backup outside `adventures/`: DMC searches that folder, and an old copy can feed it stale facts.

### Back up, copy or move a campaign

`dmc campaign` puts a whole campaign into one file and brings it back:

```
dmc campaign export the-silver-egg
dmc campaign show exports/the-silver-egg-202610220605.zip
dmc campaign import exports/the-silver-egg-202610220605.zip --as silver-egg-copy
```

- **Back up.** `export` writes `exports/<campaign>-<date and time>.zip` in the DMC folder and changes nothing in `adventures/`. Keep a copy somewhere else too. A second export in the same minute is numbered `-2`.
- **Backups are left out.** A campaign's backups are kept in `exports/backups/<campaign>/` (below), and none is put in an export. An export made by an older `dmc` may hold the campaign's old `backups/` folder; `import` leaves it out and says so.
- **Your play logs, in a backup.** Claude Code keeps every session you play in its own folder (`~/.claude/projects/`), all campaigns mixed, and deletes a session after `cleanupPeriodDays` (30 days unless you set it longer). `dmc campaign backup <campaign> --play-logs` puts the campaign's own sessions in the backup with the campaign, and a campaign's closing backup always holds them (see [Closing a campaign](#closing-a-campaign)). `dmc campaign restore` puts back any that are missing. Nothing else reads them: they are there for you.
- **Restore, or make a copy.** `import` creates `adventures/<name>` from an export. It never replaces a campaign: if the name is taken, it says so, and you choose another with `--as`. It checks every file against the checksums in the file first, so a damaged export is refused and nothing is left half done. It never touches your general `adventures/player-options.md` (it writes one only if you have none) and never changes which campaign is active: start a session and ask DMC to resume the new name.
- **Move to another computer.** Copy the `.zip` across (the file name does not matter), install `dmc` and a DMC folder there, and import it. If the export was made before an update, `import` says the campaign is behind and DMC offers to bring it up to date when you resume it; if it was made by a newer `dmc`, update `dmc` first. A published module is not in the export, because it is your own copy of a book: if the campaign runs one, `import` and `show` say so, and you ingest it again from your PDF with `/dmc-ingest-module`.
- **Look first.** `show` says what a file holds (campaign, date, files, size, module) and writes nothing.
- **Check a copy against the campaign.** `dmc campaign compare <campaign>` says whether every file still matches the latest backup in `exports/backups/<campaign>/` (a closed campaign: its closing backup), or names each file changed, added or missing since. `--with <file>` names any export instead, such as the file a copy was imported from. A change of line endings alone, as git makes, is no change. It writes nothing.
- **Run it inside your DMC folder.** `dmc campaign` finds `adventures/` in the DMC folder (the current folder if it is one, else the first recorded), and fails with `no DMC folder: run dmc install` when there is none.

An export holds everything in the campaign, including `story/dm-notes.md`, so do not open it before you have played the story, and do not send it to anyone who will play it. To bring in a campaign played elsewhere (a chat export or transcript), use `/dmc-new-campaign` instead. Every message and option is in [dmc-reference.md](dmc-reference.md#campaign).

### Keeping your campaigns in git

Git is a free program that keeps every saved version of a folder, so you can see what changed between two sessions, go back to an older one, and keep a copy on another computer or a site such as GitHub. It is optional: DMC never runs it, and play is the same with or without it. You run git yourself, in a terminal, and one repository holds the whole `adventures/` folder: every campaign and your general options.

**Setting it up, once.** Install git from [git-scm.com](https://git-scm.com/) if you do not have it. If you have never used it, tell it your name and email first (they go into each saved version):

```
git config --global user.name "Your name"
git config --global user.email "you@example.com"
```

Then, in a terminal in your DMC folder, copy DMC's two rules files into `adventures/` and make the first saved version (a *commit*). In PowerShell:

```
Copy-Item templates\adventures.gitignore adventures\.gitignore
Copy-Item templates\adventures.gitattributes adventures\.gitattributes
cd adventures
git init
git add -A
git commit -m "My campaigns"
```

In bash (Linux, or Git Bash on Windows):

```
cp templates/adventures.gitignore adventures/.gitignore
cp templates/adventures.gitattributes adventures/.gitattributes
cd adventures
git init
git add -A
git commit -m "My campaigns"
```

**What is left out, and why.** `.gitignore` keeps out what git does not need: the map page files `maps/live.html`, `live-data.js`, `live.png`, `live-source.txt` and `live-party.js` (DMC draws them again after its first reply; if your `.gitignore` was copied before `live-party.js` existed, add the line `/*/maps/live-party.js` to it, or copy the template again), `.active-campaign`, `.reviewed-sessions` and `.transcript-review/` (they describe this computer's play), and the folders a running `dmc campaign import` or `restore` leaves, and a `.standard.partial-` or `.closed.partial-` file a cut-off `dmc` command can leave. Backups are not in `adventures/` at all: they are in `exports/backups/`, outside the repository, so keep a copy of a closed campaign's closing backup somewhere else, because a sequel needs it. Nothing is deleted: the left-out files stay on disk. Do not add a campaign file to `.gitignore`, to `.git/info/exclude` or to a global excludes file: DMC's searches skip what git ignores, so it would stop finding that file in play.

`.gitattributes` makes git store every text file with the same line endings on every computer. When you add a file, git may warn `CRLF will be replaced by LF the next time Git touches it`: that is expected and harmless, and `dmc` treats the two as the same file.

**Keep it private.** The repository holds every spoiler of your campaigns (`story/dm-notes.md`, the archives, the NPC sheets) and, for a published module, text from your book. If you put it on GitHub or another site, make it a *private* repository, and push to it:

```
git remote add origin <the address the site gives you>
git branch -M main
git push -u origin main
```

**When to commit.** After a full save, when every file is up to date, and both before and after DMC brings a campaign up to date (the migration offered at resume). Never commit in the middle of a migration: its backup and the mark that says it is under way stay out of git, so a copy made from that commit would not know the migration was unfinished. In `adventures/`:

```
git add -A
git commit -m "Rorn's Landing, session 12"
git push
```

**Moving to a new computer.** Install `dmc` and make a DMC folder there first (Installing, above). Then, in a terminal in the new DMC folder, before any campaign is made, clone the repository into `adventures/`:

```
git clone <the address of your repository> adventures
```

Start a session and DMC asks which campaign to play, since `.active-campaign` is not in git. The map page is drawn again after DMC's first reply. Published modules and the rules reference are not in the repository: ingest them again the way you did the first time (`/dmc-ingest-module`, `/dmc-setup-rules`). The migration backups are not there either; they matter only to undo a migration you just made.

**Play from one computer.** Use the repository as the copy of the computer you play on. Playing the same campaign on two computers in turn is not supported: if you forget to pull before a session, the two computers' saves can clash, in files DMC treats as its memory.

**After an update.** When a release changes the two rules files, its notes say so: copy them into `adventures/` again, then commit.

### Bringing a campaign up to date

When an update changes what DMC keeps in a campaign's files (for example, finished fights now leave the DM notes for an
archive), an older campaign keeps its old shape until it is brought up to date. Resume tells you in one line when a
campaign is behind; say yes, or ask DMC at any time to "bring my campaign files up to date". You can say no: nothing
changes, and the offer comes back next time. DMC does not start in the middle of a fight or with a roll pending.

What happens, in order:

1. **DMC tells you what will change**, including anything it may remove and why (a session-by-session log that one line
   replaces, say), and waits for your yes.
2. **A backup is taken**: the whole campaign, checked, in `exports/backups/<campaign>/`. DMC asks whether it should hold
   your play logs too. When you already keep three, DMC asks whether the oldest may go (or, with more, all but the
   latest two); a no keeps them all.
3. **DMC rewrites the files**, following the steps for each change in order, and asks you about anything it is unsure of
   (whether a fight is really over, say). A file it does not recognise, because you edited it by hand, is left as it is
   and named to you.
4. **`dmc` checks that nothing was lost.** Every line of the backup must be in the new files, or be one DMC says it
   reworded (and the new wording must be there), or be one it removed under a heading of what it told you it may
   remove; and each change's new shape must be in place. If anything is unaccounted for, the campaign is not marked up
   to date, the backup is untouched, and DMC offers to put the files back.
5. **When it passes**, DMC tells you where the backup is, and mentions anything the next full save will trim.

What the check proves: no line was lost verbatim or without a stated reason. It cannot prove a reworded line kept its
meaning; that is why removals are limited to what you were told and doubtful content is kept and shown to you.

**Going back.** `dmc campaign restore <campaign>` shows what would change (and warns if you have played since the
migration, because that play would be lost); `dmc campaign restore <campaign> --yes` puts the files back as the backup
holds them, keeping the backups. DMC can run it for you.

**If a session ends part way** through a migration, the next resume says a migration was interrupted, and play waits
until DMC finishes it (against the same backup) or you restore.

**A sequel whose earlier campaign is still open.** The update that moves a sequel's link to its earlier campaign into the
new Continuity section (see [Linked campaigns](#linked-campaigns)) first checks that campaign. If it is still open,
DMC says so, explains that playing it on would make its story and the sequel's disagree, and asks once whether to close
it now (closing is permanent). On yes it closes the earlier campaign as [Closing a campaign](#closing-a-campaign)
describes, then goes on. On no it asks whether you are sure: yes goes on and keeps the link as it is; no stops with
`Migration stopped until the previous campaign is closed. You can close it by running: /dmc-close-campaign <its name>`.
All of this happens before the backup, so a stop changes nothing and the sequel stays playable; the update is offered
again next time.

### Closing a campaign

When a story is over, you can close its campaign for good: ask DMC to "close the campaign". DMC may suggest it once
when the main story ends, and once more when the last open thread is resolved; it never closes a campaign on its own.

1. **DMC checks it can be closed.** A campaign whose files are behind the current rules is brought up to date first.
2. **DMC asks once.** Closing is permanent: the campaign can never be played or changed again, and the only way back
   to its story is a sequel. Anything but a clear yes closes nothing.
3. **A last full save** that keeps everything a sequel will need: how the story ended and where everyone is, what
   became of every secret (revealed, never revealed or abandoned), and every loose end written down as a fact.
4. **`dmc` closes it**: it writes one checked closing backup in `exports/backups/<campaign>/` (never removed when
   old backups are cleared), with the campaign's play logs, then marks the campaign closed last. If any step fails or
   is cut short, the campaign is still open; ask again. Once it is closed, `dmc` removes those play logs from Claude
   Code's folder, since the closing backup now holds them; a session still running, or one that also played another
   open campaign, is left there.

Keep a further copy of the closing backup somewhere outside the DMC folder. A closed campaign still opens for
reading (`dmc recall`, `dmc lookup`, `dmc campaign show` and `export`), but nothing changes it; `dmc campaign verify
<campaign>` (or `compare`) says whether any file differs from its closing backup, found in `exports/backups/`, or in
`exports/` for a campaign closed before this change. To go on with its characters, start a sequel (see
[Starting a sequel](#starting-a-sequel)): DMC imports the closed campaign into the new one, and never writes to it.

### How long a campaign can last

A campaign's files grow with every session, and DMC reads them all when you sit down: everyone's sheet and history, the
canon, every place. Nothing is left out to save room, because what DMC does not read is what it gets wrong. What it reads
has to fit one conversation. A busy campaign, played for hundreds of sessions, gets near that size in the end: the full
save tells you when DMC reads 500,000 tokens at each start, which leaves some dozens of sessions to bring the story to its
end. Then close the campaign and [start a sequel](#starting-a-sequel): the same world and people, with a small start.

### Linked campaigns

A campaign can be linked to others in its `player-options.md`, under `## Continuity`. DMC asks about them when you
start a campaign, and you can edit them yourself:

- **Continues**: the closed campaign a sequel carries on. Only a closed campaign can be continued; DMC offers to close
  an open one first.
- **Side campaign of**: the main campaign this one is played alongside, in the same world, with other characters.
- **Shares a world with**: any other campaigns set in the same world, separated by commas.

A link works both ways: a main campaign is linked to its side campaigns without naming them. When a subject comes up,
`dmc recall` searches every linked campaign and their modules, and each line it finds from another campaign says how
that campaign is linked. A fact from a campaign you continue is known to the characters who were there; a fact from a
side campaign or another campaign of the world is a fact of the world, which this campaign's characters know only if
its own files say they learned it. A link that cannot be followed (a folder that is not there, a name that is not a
folder name) is mentioned in one line when you resume. `dmc campaign links <campaign>` lists them in a terminal.

**Campaigns in one world.** When a campaign is linked to another that is still being played (a side campaign and its
main campaign, say), each full save of either writes a short `legacy.md` in its folder: what changed in the world that
the other would see or hear of, a burned bridge or a dead baron. When you next resume the other campaign, DMC reads
that one file, and its next full save puts the changes into canon as news of the world, which its characters know only
if they saw it. You need do nothing. A sequel's changes never flow back into the campaign it continues, even one you
kept open, because they come after that campaign's story; a side campaign's flow both ways. A campaign with no links,
or whose only link is the campaign it continues, writes no legacy. Play one campaign at a time: with two running at once in two terminals, a change can be missed.

### Moving campaigns from a repository checkout

Before DMC had a DMC folder, you played in a checkout of the toolkit's repository, and your campaigns, feedback, modules and rules files were in its `adventures/`, `feedback/`, `modules/` and `rules/` folders (git ignored them). To play from a DMC folder instead, move them across. **DMC never runs these commands: you run them yourself, in your own terminal.**

1. **Back up first.** Copy those of the four folders the checkout has somewhere safe, outside the checkout. Check the copy is there before you go on.
2. **Install.** Run `dmc install` (or `dmc install --path <folder>`) and note the folder it prints.
3. **Move the files.** Set the two folders at the top and run the commands for your shell. They move everything in `adventures/`, `modules/` and `rules/`, and everything in `feedback/`. They leave behind any `.gitkeep` or `.ignore` placeholder an older checkout still has, and skip a folder the checkout does not have.

   PowerShell:

   ```powershell
   $checkout = "D:\Claude\dungeon-master-claude"   # your old checkout
   $dmc = "$HOME\dmc"                               # the DMC folder dmc install printed
   foreach ($name in "adventures", "feedback", "modules", "rules") {
       if (Test-Path "$checkout\$name") {
           Get-ChildItem -Force "$checkout\$name" | Where-Object { $_.Name -notin ".gitkeep", ".ignore" } | Move-Item -Destination "$dmc\$name"
       }
   }
   ```

   bash (Linux, Git Bash):

   ```bash
   checkout=~/dungeon-master-claude     # your old checkout
   dmc=~/dmc                            # the DMC folder dmc install printed
   for name in adventures feedback modules rules; do
     [ -d "$checkout/$name" ] || continue
     find "$checkout/$name" -mindepth 1 -maxdepth 1 ! -name .gitkeep ! -name .ignore -exec mv {} "$dmc/$name/" \;
   done
   ```

   If you also have a `exports/` folder in the checkout, move it the same way.
4. **Play.** Run `dmc play` and type `/dmc-resume-campaign`. The recap should match what you remember. If anything is missing, the backup from step 1 still has it.

Your old session logs stay where Claude Code put them: under the checkout's Claude Code project folder (`~/.claude/projects/<the checkout's path with every other character turned into "-">`), not the DMC folder's. They are not lost: `dmc digest list --logs <that folder>` reads them, and `/review-transcript` works on them the same way.

## Troubleshooting

| What you see | What it means and what to do |
|---|---|
| `dmc: unknown command "install"` (or `folder`, `refresh`) | Your `dmc` is older than the one that writes DMC folders. Install a newer one (see [Installing](#installing)). |
| `dmc <command>: no DMC folder: run dmc install` | `dmc` found no DMC folder: you are not in one, and none was recorded. Run `dmc install`, or `cd` into your DMC folder. |
| `dmc install: cannot run inside a Claude Code session: run it in a terminal` (also `refresh`) | These commands change your DMC folder, so they refuse to run from inside a game. Open a terminal and run them there. |
| `dmc install: <file> already exists and was not written by dmc: move it, or choose another folder` | The folder you chose already holds a file `dmc` would write, and it did not write it. Move the file, or choose another folder. Nothing was written. |
| `dmc install: <folder> is inside the DMC source repository: choose another folder` | You chose a folder in a checkout of the toolkit's repository. Choose another. |
| `dmc install: could not add <folder> to your PATH: ...` | The DMC folder was written, but your `Path` could not be changed. Add the folder shown to your `Path` yourself. |
| `dmc refresh: <folder>: <n> edited files kept in .dmc/replaced/<stamp>/` | You (or a tool) had changed a file `dmc` writes. It was put back, and your copy is in the folder named. Move anything you want to keep into a file of your own. |
| `dmc: unknown command "campaign" (try roll, ...)` | Your `dmc` is older than 0.1.4, which added `campaign`. Install a newer one. |
| DMC says `dmc` is not found or will not start | The start-of-session check found no working `dmc` on the `PATH`. Reinstall: run `dmc install` again, or the install line from the [README](../README.md) (at <https://github.com/abaskett3/dungeon-master-claude>). DMC does not play until `dmc` runs again. |
| `dmc play: Claude Code (claude) is not on the PATH: ...` | Install Claude Code, or open a new terminal after installing it. `dmc play` exits with code 127 in this case. |
| `dmc play: only ...claude.cmd was found, ...` (Windows) | Only npm's command shim was found, without its PowerShell script. Install Claude Code's own `claude.exe`. |
| The map tab did not open, or stopped updating | Open `adventures/<campaign>/maps/live.html` in your browser yourself. It refreshes itself while DMC redraws. |
| `This PDF is password-protected. ...` | Give DMC an unlocked copy. |
| `This PDF is encrypted, and reading it needs OpenSSL (libssl), ...` (Linux) | Install your distribution's OpenSSL library. |
| DMC got a fact wrong | Tell it. It checks the files before agreeing, and corrects course. |

[dmc-reference.md](dmc-reference.md) lists every message `dmc` can print by command.
