# Plan 383: an edit of the fight map is checked against the combat tracker (#381)

## Goal and done line

While `game-state.md`'s Combat tracker shows a fight, each Edit or Write of `maps/live.json` is compared with the tracker by the edit hook, `dmc records edited`; a mismatch prints one line and exits 2, so DMC fixes the files in the same turn, before its reply text. The rule exists in prose (`kit/skills/dmc-update-game-state/SKILL.md:23`; `dmc-draw-map/SKILL.md:105`). The player gains a map that shows the fight as the story tells it: turn order, Large creatures' room and positions (Core 2). Done when:
- Checks 1 to 3 below each have a unit test from a Highharvestide-shaped tracker and map, and a hook test shows exit 2 with the line on a `live.json` edit, and 0 on a matching one.
- No fight, another file, or no `live.json`: nothing read past the tracker's section, nothing printed. `Closes #381`.

Evidence: the player's feedback `2026-12-13-combat-map-drawn-without-turn-order` (s13, Wave 3 round 1: the tracker held the order, `live.json` had no `"initiative"` or `"current"`); `story/sessions/session-013.md:36-37` (map turn order recorded; spear-carriers drawn as Medium, they are Large).

## Why the edit hook, at the map edit

`dmc-draw-map/SKILL.md:105` has DMC record each cell in the tracker, then edit `live.json`. **Corrected in the build:** Highharvestide's logs show the map edited first in 111 of 233 turns that edited both, so the check runs only when the log shows a tracker edit since the player's last message (a Round or Current turn line or a table row in an edit of `game-state.md`). Claude Code shows reply text after the tool calls before it (`decisions.md:182`), so a report there comes before the narration. `dmc records edited` already runs on every Edit and Write (`kit/settings.json:131-137`) and refuses secrets and place records the same way (`RecordEdit.cs:75-83`). A report rides on the tool result: no extra model call, and no loop.

## Changes

1. New `src/Dmc.Cli/Maps/FightCheck.cs`: `string? Disagreement(string campaignFolder)`.
   - The tracker: `Measurement.SectionLines(gameState, "Combat tracker")` (`Measurement.cs:279`) outside comments (`ReadSet.OutsideComments`, `ReadSet.cs:382`). A fight is running when it has a `**Round**` line. Columns are found by header prefix (`Init`, `Combatant`, `Position`); the turn order is the Init numbers, highest first, when every matched row has one, else the table's order (review of PR #390). `**Current turn**`'s value is the text after the label up to its next colon.
   - The map: `MapChecker.LoadMap` and `Check` (`MapChecker.cs:111,253`) give tokens, footprints (`:325-341`), `initiative`, `current`, `cell_ft`. A map `Check` refuses is reported as `dmc redraw` does today, not here.
   - A row matches a token when the token's id or name is the combatant's name (a trailing `(Large)` and the like removed), or its name and id are (`Spear-carrier a`, added in the build: the template's example), or the name starts with it and a space (`Shale 61/108`). A row matching no token or several, a hidden creature, a group row ("3 cultists") is skipped.
2. The checks (the issue's 1 to 3), each only on rows and tokens that match:
   1. **Turn order:** `initiative` empty while two or more rows match; matched combatants in a different order from the table's row order; `current` not the tracker's current turn (skipped when that one is not on the map).
   2. **Size:** a Combatant cell ending `(Large)`, `(Huge)` or `(Gargantuan)` whose token's `size` is below 2, 3 or 4. Skipped on a coarse map (`MapRules.IsCoarse`, `MapModel.cs:174`), where size counts as 1. The tracker carries the size because the stat block names the real creature and the token the name the PC knows (`dm-rules.md:179`; Highharvestide: "Salamander spearman" in `dm-notes.md`, "spear-carrier" in play).
   3. **Position:** a Position cell with cell-like text (`[A-Z]+\d+`, the first of a span) outside the token's footprint (case ignored).
3. `RecordEdit.Decide` (`RecordEdit.cs:39-80`): an Edit or Write of the active campaign's `maps/live.json` runs the check; a disagreement returns `dmc records: the map and the Combat tracker disagree: <up to 3 items>. Fix whichever is wrong now.` (exit 2). The campaign is the one `Decide` already finds (`:58`). A failure inside the check passes the edit.
4. `kit/templates/campaign/game-state.md:50` (the tracker comment's table): the Combatant cell names the size of a Large or bigger creature, "Spear-carrier a (Large)" (+91 bytes, in the comment's opening paragraph, above the block DMC copies).

## Left out, and why

- **Check 4, carried HP:** the link between an Opposition row and a tracker row is prose (`session-013.md:41`, "one Wave 1 runner fled hurt"); a check would guess.
- **Line of sight:** `dmc map --measure` prints "straight line, walls ignored" (`Distances.cs:92`); no code walks a line across cells today (unverified cost). Q1.
- **A reply that never edits `live.json`:** not checked; the skill asks for that edit every combat reply.

## Simpler ways considered

- **A sentence in the prompt:** the rule is in two skills and failed (#381).
- **The Stop hook, `dmc redraw`:** sees both files done, but runs after the reply is on screen and each report costs one more call over the whole context (130k to 200k tokens, #383's measure); a false alarm would repeat every reply of the fight.
- **Checking the tracker edit too:** DMC often edits the tracker in pieces, so a check there would see a half-done update.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes; skills 0 bytes.
- Template +91 bytes in the tracker comment (the plan said ~40; corrected in the build), which a new campaign's `game-state.md` keeps and resume reads whole (`ReadSet.cs:161-164`): ≈ +36 tokens a resume for campaigns made after this.
- One line (about 60 tokens) on a map edit that leaves the files disagreeing, then DMC's fix. `kit/settings.json` unchanged; install and update unchanged (Development 3).

## Migration (Development 2)

None. No file changes shape. A campaign made earlier keeps its old tracker comment, so check 2 reaches it only where DMC writes the size anyway; checks 1 and 3 work at once.

## Tests and documents

- `FightCheckTests`: each check's hit and miss; a Large token's other cells accepted; a coarse map; ambiguous, hidden and group rows skipped; no fight; no map; no Position column; a hex map's footprint.
- `RecordsEditedContract` tests (as `PlaceRecordsTests` and `SecretsTests` test their branches): exit 2 with the line on a `live.json` edit; another file passes; no fight passes; a check failure passes.
- Docs: `.docs/dmc-reference.md` § records edited; `.docs/campaign-files.md:367` (the map kept in step with the tracker); `.docs/architecture.md` (the edit hook); `.docs/decisions.md` (new entry); `.docs/roadmap.md`. `dm-rules.md:181` and `dmc-draw-map:105` need no change: they describe the redraw, which is unchanged. XML docs on every new and changed member.

## Decisions taken

- Checks 1 to 3 are built; 4 and line of sight are not.
- The check runs at the map edit, not at Stop (above), with no new hook.
- Matching skips anything unclear: a check that cries wolf teaches DMC to ignore it.

## Open questions for the maintainer

1. **Line of sight in `--measure`** (the issue asks): recommended as its own small issue, so this PR stays one change.
