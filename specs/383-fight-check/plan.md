# Plan 383: the fight map is checked against the combat tracker (#381)

## Goal and done line

While `game-state.md`'s Combat tracker shows a fight, `maps/live.json` is compared with the tracker; a mismatch prints one line and exits 2, so DMC fixes the files at once. The rule exists in prose (`kit/skills/dmc-update-game-state/SKILL.md:23`; `dmc-draw-map/SKILL.md:105`). The player gains a map that shows the fight as the story tells it: turn order, Large creatures' room and positions (Core 2). Done when:
- Checks 1 to 3 below each have a unit test from a Highharvestide-shaped tracker and map, and a hook test shows exit 2 with the line, and 0 on a matching map.
- No fight or no `live.json`: nothing read past the tracker's section, nothing printed. `Closes #381`.

Evidence: the player's feedback `2026-12-13-combat-map-drawn-without-turn-order` (s13, Wave 3 round 1: the tracker held the order, `live.json` had no `"initiative"` or `"current"`); `story/sessions/session-013.md:36-37` (spear-carriers drawn as Medium, they are Large).

## Where it runs (corrected in the build)

The plan put it in the edit hook, `dmc records edited`, at each edit of `live.json`, on the claim that `dmc-draw-map/SKILL.md:105` has DMC write the tracker first. Highharvestide's logs disprove it: of 233 turns that edited both files, 111 edited the map first, and 110 of 218 map edits after the tracker's were followed by more map edits in the turn. At the map edit the check sees half-done files. So it runs in the Stop hook, `dmc redraw` (`RedrawCommand.cs`), when the reply is finished, after any drawing: a disagreement is one line and exit 2, as for a refused map (`RedrawCommand.cs:80-86`); `stop_hook_active` stops a loop. Replayed on the campaign's 289 recorded end-of-reply fight states, it names only the one fight whose map had no `initiative`. The move was put to the maintainer on a decision card.

## Changes

1. New `src/Dmc.Cli/Maps/FightCheck.cs`: `string? Disagreement(string campaignFolder)`.
   - The tracker: `Measurement.SectionLines(gameState, "Combat tracker")` (`Measurement.cs:279`) outside comments (`ReadSet.OutsideComments`, `ReadSet.cs:382`), its first table. A fight is running when it has a `**Round**` line. Columns by header prefix (`Init`, `Combatant`, `Position`); the turn order is the Init numbers, highest first, when every matched row has one, else the table's order; an order started at another creature agrees.
   - The map: `MapChecker.LoadMap` and `Check` (`MapChecker.cs:111,253`). A map `Check` refuses is reported by the redraw already.
   - A row matches a token by its id, its name, its name and id (`Spear-carrier a`), or the start of its name and a space (`Shale 61/108`), ignoring case and bold. A row matching no token or several, a hidden or out-of-sight creature, a group row ("3 cultists", "Wolf (x2)") is skipped.
2. The checks (the issue's 1 to 3), each only on rows and tokens that match:
   1. **Turn order:** `initiative` empty while two or more rows match; another order; a creature on the map, not down, left out of it; `current` not the tracker's current turn (only when that creature's own row matches).
   2. **Size:** a Combatant cell with a `(Large)`, `(Huge)` or `(Gargantuan)` bracket whose token's `size` is below 2, 3 or 4. Skipped on a coarse map (`MapRules.IsCoarse`, `MapModel.cs:174`). The tracker carries the size because the token has the name the PC knows (`dm-rules.md:179`).
   3. **Position:** a Position cell none of whose cells outside brackets is in the token's footprint.
3. `RedrawCommand.Run`: after any drawing, the active campaign's check (`MapRedraw.CampaignFolder`, split from `Pending`); a disagreement prints `dmc redraw: the map and the Combat tracker disagree: <up to 3 items>. Fix whichever is wrong now; if that moves someone you narrated, say so in a line.` (exit 2). A failure inside the check is silent.
4. `kit/templates/campaign/game-state.md:45` (the tracker comment's opening paragraph, above the block DMC copies): a Large or bigger creature's Combatant cell ends with its size, "Spear-carrier a (Large)" (+91 bytes).

## Left out, and why

- **Check 4, carried HP:** the link between an Opposition row and a tracker row is prose (`session-013.md:41`); a check would guess.
- **Line of sight:** its own issue, #385 (the maintainer's ruling).

## Simpler ways considered

- **A sentence in the prompt:** the rule is in two skills and failed (#381).
- **The edit hook at the map edit** (the plan's first choice): half-done files, above; reading the log to wait for the tracker's edit still saw maps edited in pieces.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes; skills 0 bytes.
- Template +91 bytes (the plan said ~40), which a new campaign's `game-state.md` keeps and resume reads whole (`ReadSet.cs:161-164`): ≈ +36 tokens a resume for campaigns made after this.
- A report is one more model call over the context, only when the files disagree (10 of 289 Highharvestide fight replies, all one fight). `kit/settings.json` unchanged (Development 3).

## Migration (Development 2)

None. No file changes shape. An older campaign's tracker comment lacks the size line, so check 2 reaches it only where DMC writes the size anyway.

## Tests and documents

- `FightCheckTests`: each check's hit and miss; a Large token's other cells; a coarse map; a hex footprint; unclear rows skipped; no fight; no map; no Position column; the recorded Highharvestide tracker.
- `RedrawTests` and `ToolkitTests` (the published binary): exit 2 with the line; silent with `stop_hook_active`, no fight, or agreeing files.
- Docs: `.docs/dmc-reference.md` § redraw; `.docs/campaign-files.md:367`; `.docs/architecture.md`; `.docs/user-guide.md`; `.docs/decisions.md`; `.docs/roadmap.md`. `dm-rules.md:181` already has DMC correct what the redraw reports. XML docs on every new and changed member.

## Decisions taken

- Checks 1 to 3 are built; 4 and line of sight are not.
- The check runs when the reply ends (above).
- Matching skips anything unclear: a check that cries wolf teaches DMC to ignore it.
