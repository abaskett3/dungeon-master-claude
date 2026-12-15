---
standard: 18
title: Every person's record and minor row gives their pronouns, and a sequel's returning people get a row
shipped: plan 384
touches: [records/]
drops: []
checks: [pronouns-filled]
---

# Pronouns, and rows for returning people

## What changes

Each person's record and each row of the minor table gains `pronouns` (`she/her`, `he/him`, `they/them`, or what the person uses). When a reply ends, `dmc` checks DMC's he and she against them, so "Hess was up there, and he says he saw" is caught before the player has to say it. In a sequel, each person the closed campaign gave a digest heading who was not carried over and has no record or row gets a short row in the minor table, so the hook shows their role and pronouns when they come back. Nothing already written is removed.

## Steps

Read `records-format.md` of the `dmc-character-sheet-update` skill before you write anything. Every step first checks whether it is needed.

1. **Skip if done.** If every `records/*.json` person record and every row of `records/minor-npcs.json` has `pronouns`, and the campaign is not a sequel (`player-options.md` § Continuity's Continues names no campaign with a folder in `digests/`), go to step 5.
2. **From the files.** For each record and row without `pronouns`, read what the files already say: the record's facts and lists (a "Species, occupation, age" of "Human woman"), the row's role and trait ("a young woman (she/her)"), canon § People, and in a sequel `dmc lookup <campaign> <name>`. Write the pronouns those words give with Edit: a top-level `"pronouns"` after `"person"` on a record, a `"pronouns"` key after `"name"` on a row. Never guess from a name, a voice or a job.
3. **Ask once.** List, out of character, every person whose pronouns the files do not settle, in one question, and write each answer the same way, with the player's words as they gave them. A person the player leaves open gets `they/them`; say so.
4. **A sequel's returning people.** For each closed campaign in `digests/`, find the `## ` headings of its `people*.md` files with their first three lines, in one Grep (`^## ` with three lines after). For each heading that is one person (not a group, a beast or a crowd), is not on the digest's `index.md` Carried line, and has no record or row here, add a row to `records/minor-npcs.json`: `name` (the heading), `pronouns` (as step 2, or step 3's question), `role`, `where` and `trait` in a few words from those lines, `met` and `source` the closed campaign's folder name and the scene the lines give (`rorns-landing s12`), or `setup`. Write only what those lines say.
5. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. It should list nothing: pronouns and new rows change no line that was there. If it lists a line, you changed one you should not have: put it back as it was.

## Judgments

- **Pronouns are the person's**, not a guess: the files' words, else the player's answer.
- **A row is short**: name, role, pronouns, where, met, source. The digest keeps everything else; `dmc lookup` finds it.
- **A module campaign**: the same steps.

## Declared drops

None: keys and rows are added, and nothing is removed.

## Done when

The check passes: `pronouns-filled` (every person record in `records/` and every named row of `records/minor-npcs.json` has `pronouns`).
