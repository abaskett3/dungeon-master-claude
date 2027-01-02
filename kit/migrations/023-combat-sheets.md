---
standard: 23
title: Each party member's combat numbers have a field of their own
shipped: plan 405
touches: [records/, game-state.md]
drops: []
checks: [combat-in-place]
---

# Combat sheets

## What changes

A party member's AC, saves, attacks and limited abilities were written as sentences, so the sheets on the map page were walls of text. Each record now holds them in `combat`, one field for each number, and the page draws the same clear sheet for everyone from it, with the live counts beside what spends them. Nothing is lost: what `combat` has no place for moves to the sheet's traits.

## Steps

Read `game-state.md` and the section "Combat: what the map page draws" of `records-format.md` (the `dmc-character-sheet-update` skill) before you change anything. Do steps 1 to 5 for each party member who has a block under Party status with HP, one member at a time. A block whose member has no record that prints a sheet gets one first, as that file says.

1. **Write `combat`** in the member's record, after `limits`. Take every number from the sheet's own lines: the play card, the stat block, and on a player character's sheet Combat, Abilities, Spellcasting, Features and traits and Attacks. Never take one from the rulebook or from memory. What the sheet does not say is left out.
2. **Split an NPC's scores.** A `Stat block` fact `STR / DEX / CON / INT / WIS / CHA` becomes six facts, `STR` to `CHA`, in `Stat block`, each a whole number, with the same source.
3. **Move what `combat` has no place for**, in its own words: where an AC or an HP maximum comes from, how often something comes back, a rule in full, an item's story. It goes to `Traits` in `Stat block` (an item's to `Gear`); on a player character's sheet, or a companion's on that template, to `Features and traits`. Skills go to `Saves and skills`. What another line of the record already says is not written twice.
4. **Remove the facts and lists `combat` replaces**, once every word of each that says something stands in the record: verify does not list the lines of a record, so this reading is the only check of its words. The edit's note names each one still there.
5. **Name the resources.** In the member's block in `game-state.md`, each thing `combat` `uses` is one part of `Class resources` or `Spell slots left`, with the same name and its count (`Warding Flare 4 / 4`), the parts separated by `;`. Keep every count as it is.
6. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says, and account for each line of `game-state.md` it lists: `reworded`, with words of the line it is now.

## Judgments

- **A paragraph does not fit**: say what the player needs at the moment of use (`30 ft, WIS save 16 or frightened for 1 minute`), and keep the full rule in step 3's place.
- **Two lines disagree** on a number: the play card's wins over the stat block's, and the later source over the earlier. Name the pair to the player.
- **An ability with no count** still belongs when the player chooses when to use it or has to remember it (a reaction, an effect on a hit). One that is already in the numbers (a fighting style's +2) does not.
- **An ally or NPC outside the party**: leave their record as it is.

## Declared drops

None. Every number stays in the record or the member's block.

## Done when

The check passes: `combat-in-place` (each party member has a readable `combat`, with nothing it replaces left beside it, every `uses` named in `game-state.md`, and no number of a changed line missing from the record).
