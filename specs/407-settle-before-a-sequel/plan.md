# Plan 407: settle what a campaign leaves open, before it reaches the next one

Issue #419. The PR says `Closes #419`.

## Goal and done line

The issue's "Done when" list. In short: the player settles small loose ends once, in plain words, and a sequel's files hold only what is still live (Core 1, Core 2).

## Causes

- `kit/skills/dmc-close-campaign/SKILL.md:36` has DMC write each loose end as a canon line. No step shows them to the player.
- `kit/skills/dmc-new-campaign/SKILL.md` § 1c sorts paid and kept promises out of the brief, but never asks what happened in a gap between the two campaigns.
- `kit/skills/dmc-check-campaign/SKILL.md:24`: "List the loose ends carried for many sessions and ask which to close." A list of labels obeys it.
- The full save never names `story/secrets.json`, and `SequelCarry.Ledgers` (`src/Dmc.Cli/Campaign/SequelCarry.cs`) copies it whole. § 1c step 3 has part 1 take out secrets that cannot come up, but only after the copy, by judgment, and the edit check can refuse it.
- `Secrets.CheckEdit` (`src/Dmc.Cli/Retrieval/Secrets.cs`) looks for an old entry by its text, then at the same place in the list. After a deletion another entry stands there, so its `knownBy` is compared with the deleted one's.

## The changes

1. **`dmc-close-campaign` § 2**, added to the one question it already asks:
   > In the same message, unless the summary already has § How it ended, list the small loose ends in canon's Prices, debts and promises and `story/promises.json` (debts, bets, things borrowed, errands), each in a plain sentence for someone who has forgotten it, with how you would settle it, or that it stays open. In the closing save, replace each settled line in canon, or delete its entry in `story/promises.json`, with one canon line of what happened; if they don't close, write none.

   Step 4's "Write each loose end" becomes "Write each loose end still open". Settled ones are written as what happened.
2. **`dmc-close-campaign` § 3, step 5**, added:
   > First give each entry of `story/secrets.json` that § Secrets lacks a line there, with its outcome. Then delete from that file each secret `never revealed` that the player saw no clue to, unless it concerns someone or something that will matter again.

   The digest takes secrets from the DM notes (§ 1c step 3), so `dmc recall` still finds it in a sequel. The line must come first: the ledger itself is not a digest source (`SequelDigest.Sources`).
3. **`dmc-new-campaign` § 1c**, a new last step, after the sample passes:
   > Ask when this campaign starts. If that is later than the closed one ended, list each carried debt, promise and errand in a plain sentence with what ordinarily became of it in between, for the player to approve at once. Replace each settled line in canon, or delete its entry in `story/promises.json`, with one canon line of what happened.
4. **`dmc-check-campaign` step 3**, the sentence replaced:
   > For each loose end carried for many sessions, say in a plain sentence what it is and where it comes from, and propose an answer.
5. **`dmc-campaign-full-save` step 5**, added:
   > In `story/secrets.json`, delete an entry that is over (nobody is left who could wrongly speak of it, or play overtook it) once canon or a record holds the fact; then, in another edit, rewrite one no longer true.
6. **`Secrets.CheckEdit`**: an edit that only deletes entries passes, if every entry left has its old text and no one dropped from it. An edit that leaves fewer entries and brings a new text is refused, and told to put the file back, then delete and rewrite in separate edits, since `dmc` can't tell which entry was reworded. With no fewer entries the check stays as it is, so dropping a person from a kept or reworded entry is still refused. `records-format.md` § Secrets gets: "Deleting a whole entry is allowed."

## The simpler way considered

- **Have `--start` leave secrets out.** An entry has no outcome (`EntryKeys`: text, about, knownBy, source), so `dmc` can't tell which are finished. An outcome key would need a migration. Clearing them at the save needs neither.
- **Only ask at the sequel.** The player remembers the small things best when the campaign closes, and the sequel's question is then only about the gap.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes.
- Skills, when each loads: `dmc-close-campaign` about +750 bytes, `dmc-new-campaign` +420, `dmc-campaign-full-save` +200 (each full save), `dmc-check-campaign` +60, `records-format.md` +40. The build states the exact counts.
- A smaller `secrets.json` prints fewer hook lines. The saving is unverified.

These add sentences to skills, which feedback alone may not do (`.docs/feedback-triage.md` § 5); they rest on the maintainer's word on this issue. Install and update gain no step.

## Migration (Development 2)

None. No file changes shape. A campaign in play is cleared at its next full save. One already closed is never changed, so its sequel gets change 3's question, and its old secrets go at the sequel's first full save.

## Tests and documents

- `SecretsTests`: deleting the first, a middle and the last entry; deleting several; deleting one while a person leaves another (refused); rewording one in place while a person leaves it (refused, as now); deleting one and rewording another in one edit, with and without a person dropped (refused, with the message).
- The toolkit tests that check paths and commands in the skills.
- `.docs/`: campaign-files (`knownBy` "only grows" gains the deletion), user-guide (closing, sequels), decisions, roadmap.

## Decisions taken

- **One list at closing, in the message that asks to close**, so there is no extra round.
- **A known limit:** an edit that deletes one entry and adds a new one, so that the count stays, can still be refused. Two edits pass.

## Decisions left for the maintainer

None: the loose-ends steps are the ones the maintainer agreed to on 2027-01-02.
