---
standard: 16
title: A ledger of who knows each secret
shipped: plan 058
touches: [story/secrets.json]
drops: []
checks: [secrets-ledger-in-place]
---

# Who knows each secret

## What changes

The campaign gains `story/secrets.json`: each secret, and each backstory fact that not everyone in play knows, set down once with who knows it. Each scene, the hook tells you what each person there does not know about the others there, so a character never uses a fact they never learned. Nothing already written moves or changes.

## Steps

Read `templates/campaign/story/secrets.json` and `.claude/skills/dmc-character-sheet-update/records-format.md` § Secrets before you write anything.

1. **Skip if done.** If `story/secrets.json` exists and reads, leave it and go to step 4.
2. **Gather.** Read, for secrets and backstory facts that someone in play does not know:
   - the player's brief, wherever the campaign keeps it (`player-options.md`, or a file under `story/`);
   - `story/dm-notes.md` § Secrets;
   - each sheet's `## Secrets` (and a record's entries under that section);
   - `story/summary.md` § Premise.
3. **Write** `story/secrets.json` with Write, one entry per secret or fact, as § Secrets says. `about` names the people it concerns. `knownBy` lists who knows it, taken from the sheets' "What they know", the person's own Secrets section (they know their own secret) and `story/canon.md`; when nothing shows that someone knows it, leave them out. `source` is where the fact was first set down: `brief`, `setup`, or the scene. A campaign with none writes `{ "secrets": [] }`.
4. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. The migration adds a file and changes no line, so it should list no `unaccounted:` line; if it lists one, you changed a line you should not have: put it back as it was.

## Judgments

- **What counts.** A fact belongs in the ledger when a character in play could wrongly use it: a secret, or a piece of backstory some people know and others do not. Facts everyone in play knows stay in canon only.
- **Who knows.** When the files leave it unclear whether someone knows, leave them out: the hook then reminds you they may not, which is the safer slip.
- **A module campaign**: the same steps; the module's own secrets in `dm-notes.md` count.

## Declared drops

None: one file is added, and nothing is removed.

## Done when

The check passes: `secrets-ledger-in-place` (`story/secrets.json` exists and reads).
