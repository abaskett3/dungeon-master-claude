# Plan 382: `dmc roll` refuses a roll of the player's dice (#265)

## Goal and done line

`dmc roll` refuses a labelled roll whose roller is a character the player rolls for, unless DMC says the player asked. The player gains: no more voided rolls and "I roll for shale bro" (Core 2). Done when:
- `dmc roll "Shale, Dex save:1d20+4@DC13"` in a campaign whose PC is Shalefire Stoutheart prints a refusal line and rolls nothing for it; the other arguments still roll; exit 1.
- The same with `--asked` rolls it. "Sir Aldric, Wis save", "Private Holt, attack", "Kibil's breath, spear-carrier Dex save", "Ogre rock at Shale", a bare expression, or no active campaign roll as today.
- A companion named on the new player-options line is refused the same way.
- The PR says `Part of #265`. After 5 sessions a comment counts every conduct `Slip:` about the player's dice: a roll that went through, a result narrated with no roll, and `--asked` with no request in the log. The issue closes with that count.

Evidence: Highharvestide s13.1 and s16 (`Slip:` lines, #265's reopening comment); the rule is in the prompt (`kit/dm-rules.md:127`) and did not hold inside a batch of DMC's rolls. **Unverified:** that the voided rolls' labels started with the roller. The logs give no labels (`session-016.md:53`); the build step reads them in the player's transcripts first, and if they put the roller after a comma ("Fire Burst, Shale Dex save"), the rule below widens to any comma segment. **Verified in the build:** the closing backup's play logs hold 173 `dmc roll` calls; each roll of Shale's or Kibil's starts its label with the roller ("Shale, DEX save"), and others' rolls name them after the comma.

## Changes

1. **Who is guarded** (new `src/Dmc.Cli/Dice/RollGuard.cs`), for the active open campaign (`CanonReminder.ActiveCampaign`, `CanonReminder.cs:138`; `ClosedCampaign.IsClosed`, `ClosedCampaign.cs:40`), from its own `records/` only (`RecordFiles.Read`; not the continued campaigns `RecordIndex.Build` adds, `RecordIndex.cs:56-66`):
   - the PC: the record whose `sheet` is `pc-*` (`RecordSheet.IsPc`, `RecordSheet.cs:31`), unless the player options' `**Player's character and party checks**` value starts "DMC rolls" (`kit/templates/player-options.md:7`);
   - each person on a new line `- **The player also rolls for**:` (none by default), resolved to a record the same way as a label.
   Options: the campaign's file, then `adventures/player-options.md` (precedence: `dm-rules.md:48`). If the campaign's `## Overrides for this campaign` has a free-text line giving DMC everything (`kit/templates/campaign/player-options.md:37-39`: "DMC rolls everything in this one"), there is no guard. (Corrected in the build: "roll" alone matched Highharvestide's "Shale's attack rolls" override.) No records, no guard (a Markdown-sheet campaign is offered migration at resume).
2. **Whose roll it is:** the label's text before its first comma (the whole label without one), the shape the rules teach (`dm-rules.md:134`). Guarded when it starts with a guarded person's full name or one of their `name` rows ("Shale", from anyone), as whole words, case kept, not followed by `'s`. Usage rows ("sir", "Private", "son") never count. The label is split by one helper in `DiceRoller` (`:150-160` today), so the guard and the roll agree.
3. **The refusal** (`RollCommand.cs:53-58`): one line in place of the roll: `<label>: not rolled: <Person>'s dice are the player's. Ask them; if they asked you, roll that one alone with --asked. A roll of someone else's that names <Person> starts its label with its roller.` Exit 1, as a bad expression is (`:59`). `--asked` turns the guard off for that call; with no dice it prints the usage line.
4. **Never in the way:** any failure to read the folder, options or records means no guard; the guard is built only when an argument has a label. `RollCommand` takes the DMC folder as a constructor parameter (as `RedrawCommand` does), `DmcFolder.Find` (`DmcFolder.cs:30`) when null, so tests do not depend on a `dmc.json` beside the binary.
5. `DiceRoller.Help` (`DiceRoller.cs:29-47`), `DiceRoller.Usage` (`:26`) and `RollCommand.Summary` (`RollCommand.cs:18`) name the guard and `--asked`.
6. `kit/templates/player-options.md` (after `:7`) gains `- **The player also rolls for**: none <!-- companions whose dice the player rolls, by name -->`.
7. **One reader of a player option:** `src/Dmc.Cli/Campaign/PlayerOptions.cs`, `Value(dmcFolder, campaign, label)`, a `- **Label**:` line outside comments. `CampaignLinks` reads only its three Continuity labels (`CampaignLinks.cs:656-658`); its comment pattern (`:678`) is reused. Plan 380 (#384) needs the same reader; whichever builds first adds it.

## Simpler ways considered

- **Another sentence in `dm-rules.md`:** the rule is there and failed twice in one campaign; `dm-rules.md` is at its byte cap (`ToolkitTests.cs:1450`, 32,037 = today's size).
- **Records as the home of "who rolls"** (the issue's first idea): `dm-rules.md:121` puts who rolls in the player options; a second home would drift (Development 6).
- **A `PreToolUse` hook on Bash:** a second process on every call; `dmc roll` is the kit's own command (the issue says so).
- **Refusing the whole call:** loses the enemies' rolls in the batch, which are DMC's.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes; skills 0 bytes.
- Template line 95 bytes, ≈ 38 tokens (`Measurement.cs:148`) at every resume of a DMC folder installed after this (the general file is read whole, `ReadSet.cs:157`); an existing player's file is unchanged until the line is added.
- A refusal: one line (~60 tokens) and one more call. That includes every "roll it for me" (`dm-rules.md:127` does not mention `--asked`, and dm-rules is at its cap), and any of DMC's own rolls that start with the PC's name; the issue's "some of the 28" are not identified (the labels are on the player's machine).
- Install and update unchanged (Development 3).

## Migration (Development 2)

None. `adventures/player-options.md` is the player's own general file, not a campaign file; a missing line means none, and the PC is guarded without it. The Kibil exception is prose in that file, so Kibil is guarded only once the line is written (Q1).

## Tests and documents

- `RollTests` with a temp DMC folder passed in: the PC by full name and by a name row; a listed companion by a name row; the DMC-rolls value; a campaign Overrides line about rolls; `--asked`; a closed campaign; a continued campaign's PC (not guarded); no active campaign; a bare expression; "Sir X", "Private X", "Farmer's son", "Kibil's breath, …" and a name after the comma (all rolled); a batch with one refusal; unreadable records (rolled).
- `OutputBytesTests`: the refusal is one line.
- `PlayerOptions` tests: campaign over general, label case, comments, absent line.
- Docs: `.docs/dmc-reference.md` § roll (`:64`); `.docs/decisions.md` (new entry; amends `:117`'s label entry); `.docs/roadmap.md`; `.docs/user-guide.md`; `README.md:84`. XML docs on every new and changed member.

## Decisions taken

(PR #389's review changed the matching: the longest name of anyone decides; `Name's` with no comma is the person's; `--asked` takes one roll. See decisions.md.)

- The roller is the label's first segment, matched by full name and name rows only, so a title or a kin word never refuses an NPC's roll; a false refusal would teach DMC to add `--asked`.
- `--asked` is per call; the refusal says to roll an asked roll alone (`dm-rules.md:127`: "roll that one").
- Anything the guard cannot tell rolls: it is a backstop, not a gate.
- Who rolls stays in the player options, not records.

## Open questions for the maintainer

1. **Kibil.** The guard needs `- **The player also rolls for**: Kibil` in your general player options. Recommended: I give you the line with the PR; a migration cannot read the prose exception safely.
2. **The issue's trial** (forks with #249) cannot run: the slip test was dropped (`decisions.md:1410`). Recommended: the play count in the done line instead.
