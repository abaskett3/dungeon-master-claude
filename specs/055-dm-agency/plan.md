# Plan 055: a DM that drives the story, checks every reply, and keeps no rule against a brief (#335)

## Goal and done line

The goal is to fix #335's three causes: a passive DM, checks that depend on confidence, and contradictions. The change is done when these hold:

1. `kit/dm-rules.md` has a § Running the story. The file ends smaller than 32,509 bytes and at most 212 lines. Toolkit tests hold both caps (`tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1390`), and the caps are lowered to the new size.
2. `grep -niE "confident|if you are not" kit/dm-rules.md` finds nothing. Today it finds `:73`.
3. `dmc-new-campaign` 4a says that a brief's structure is the plan. A toolkit test checks that sentence.
4. The hook prints a minor NPC's row when the Present line names them. A unit test covers this.
5. The PR lists every sentence it removes, with the slip it was added for.
6. When the build ends, the player-side symptom is checked on attempt 1's failed moments (below). This is a check, not a trial.

## Changes

**A. `kit/dm-rules.md`**
- **New § Running the story**, after `:5-10`. One home for steering in play. The full save's Mix check (`kit/skills/dmc-campaign-full-save/SKILL.md:48`) will point to it, not repeat it. Today nothing checks the Arc plan during play (`:44,48` run at the full save only). The section says:
  - The world moves toward the current stage's unplayed beats. NPCs, companions and antagonists act on their wants without being prompted.
  - At a scene's end, the next scene goes toward an unplayed beat.
  - Cut away to a scene without the PC when the beat belongs to others.
  - Play an arc's in-between beats as you go.
  - Summarise errands and fights that serve no beat.
  - The player's choices can change or drop a beat. The plan is then revised as 4a's Revising says (`kit/skills/dmc-new-campaign/SKILL.md`, § Running the plan). This keeps Dungeon Master 4 and `:115` ("Do not railroad").
  - In a module campaign, this applies to Character arcs only. The module drives the rest (Dungeon Master 3).
- **One standing check.** `:69` becomes its one home: "Before every reply, check what it uses (people, places, items, numbers, rules) against these sources, in this order:". Hook lines first, then `dmc recall` or `dmc lookup rules`. `:71`'s "Check them instead of trusting your recollection…" goes. `:73`'s confidence clause goes. `:78`'s "recall it first" becomes part of the standing check, which has one home at `:69`. A published monster's block comes from `dmc lookup rules <name>`, with its source written in the tracker (`:91`). Whether the local reference matches the campaign's edition is **unverified**, because `dmc lookup` takes no edition argument (`src/Dmc.Cli/Commands/LookupCommand.cs`). Without a reference, the edition's SRD by web search is used, as `:73` already says.
- **§ Sizing fights rewritten** (`:89-100`) on the SRD's encounter budget, as a floor and a ceiling. The text is in #335's cut-list comment.
- **Cuts and rewordings the maintainer chose line by line**: listed with reasons in #335's cut-list comment, their one home. The working vocabulary (party, companion, ally, NPC, combat…) and its knock-ons (a `game-state.md` sub-heading, the map's `ally` kind, campaign names out of the kit) are in #335's vocabulary comment; they need a migration (Development 2).
- **Restraints cut.** Process guards go from § The player decides (`:150-157`), § Out of character (`:175-179`) and § Narration (`:195`). These are the asks, waits and confirms that only patch a past slip. What stays is any rule the constitution needs, or that states the player's own preference:
  - dice (`:121-144`)
  - never acting for the PC (`:148`)
  - OOC and sarcasm are not actions (`:180`)
  - "yes, and" and "no, but" (`:166`, Dungeon Master 4)
  - lethality and plot NPCs (`:167-169`, Dungeon Master 2)
- **Kept as two rules: `:85` and `:87`.** They do conflict. But #252 tested one merged procedure, and it failed: a one-reply rate of 0.476 against 0.524, and 8 false concessions against 1 (#252, Result). The hook repeats `:87` on every OOC message (`src/Dmc.Cli/ContextCheck/OocReminder.cs:13-15`). The PR states that both were kept, and why.

**B. `dmc-new-campaign` 4a** (`:130`). A brief that gives a structure or a scripted arc is the plan. Its acts are the Arc plan's stages, and their required beats are each stage's beat, in the Shape line's existing fields (template `:16`). "Plan situations, not plots" applies where no brief gives a structure. `:150`'s "never a reason to rush the player" goes.

**C. Minor rows in the hook.** Today `SheetReminder.Present` skips `minor-npcs.md` (`src/Dmc.Cli/Retrieval/SheetReminder.cs:120-124`). It will also match names on the Present line (read from `game-state.md`, `:105`) against the records' minor table (`src/Dmc.Cli/PersonRecords/RecordArchives.cs:132`). It prints each match's `role`, `trait` and `attitude` under the cap (`:21`). A row has no pronoun field (`RecordArchives.cs:33,79`). Hess's pronoun was in `role`; D keeps it there.

**D. The sequel's minor rows.** `dmc campaign sequel --start` (`src/Dmc.Cli/Campaign/SequelDigest.cs:50-54`) also copies the closed campaign's minor table rows into the sequel's `records/minor-npcs.json`, keeping `met` and `source`. Today `--start` writes only under `digests/` (`:54`); the scope widens by one file.

## The simpler way considered

A Stop hook that recalls every name DMC writes would be a new layer. Instead, C and D reuse the Present-line sheet part and the existing minor table, and A takes out more text than it adds.

## Cost (Development 1, Core 3)

- `kit/dm-rules.md`: about +1,600 bytes added, paid for by larger cuts. The net is negative in both bytes and lines (done line 1). The exact figures are **unverified** until the build.
- `dmc-new-campaign`: about +250 bytes, minus `:150`'s clause. Full save: about -100 bytes.
- The hook: one line for each minor person present, at each refresh (`SheetReminder.cs:24`), inside the cap of 10,000 bytes.
- The standing check: each `dmc recall` prints up to 6,000 bytes (`src/Dmc.Cli/Retrieval/Recall.cs:19`). The cost per turn is **unverified**. It is measured on the replays: recall calls and bytes per reply, against attempt 1's logs.
- `dmc size`: no resume read changes.

## Migration (Development 2), install (Development 3)

Development 2: no new field or section. A brief's acts fill the Shape line's existing stages and beats (template `:16`), and the full save already adds what a plan lacks (`dmc-campaign-full-save:44`). D adds rows only to new sequels. Whether `.docs/development.md` § Changing a campaign-file standard counts B as a standard is **unverified**: open question 3. Development 3: install and update gain no step.

## Slip test

The maintainer stopped the Slips trials (thread, 2026-12-07). The PR says the slip test was not run, and why, as `CLAUDE.md` § Slip test allows. As a check, not a trial, it replays attempt 1's failed moments: s1 and s2 Hess, s3 Kibil, the s4 ankheg block, and the end of Day 1. It uses the slip-test runner on the current release and this build, 2 runs each, about 20 runs. The cost is **unverified**, roughly $50 at quick-check rates (`slips/quick-check.md`). It runs only on the maintainer's OK. `CLAUDE.md` does not change in this PR.

## Tests and documents

- Tests: `SheetReminder` prints a Present minor row and skips an absent one. `--start` writes the rows, and an existing `minor-npcs.json` is left alone. The toolkit caps are lowered. The prompt tests (commands named are real) pass.
- Documents: `.docs/decisions.md` (agency over restraint, check always, `:85`/`:87` kept), `.docs/roadmap.md`, and the README's play section where it describes conduct.

## For the maintainer

1. **Which restraints from your feedback stay?** I recommend keeping your stated preferences (listed above) and cutting process guards. You see every cut in the PR before merge.
2. **Should `--start` write `records/minor-npcs.json`?** I recommend yes. A row from `dmc` is exact; a hand copy is model work.
3. **Is B a campaign-file standard change?** I recommend no, because it adds no field.
4. **Should #260 and #256 wait for this?** I recommend yes, because all three rewrite `dm-rules.md` and the resume.
