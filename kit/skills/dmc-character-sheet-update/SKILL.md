---
name: dmc-character-sheet-update
description: Create or update a character sheet for a PC, party member or NPC in the active campaign, including stats, inventory, notes, objectives, relationships and backstory. Also shows the player a printable sheet. Use on level-up, when the player asks for sheets or to see one (the party's or one character's), when items or abilities change, when an NPC is introduced or becomes recurring, or when a character's goals, knowledge or attitude change.
---

# Character sheet update

Sheets live in `character-sheets/` in the active campaign folder: `pc-<name>.md` for player characters, `npc-<name>.md` for companions, allies and recurring NPCs, and `records/minor-npcs.json` for one-line entries (`records-format.md`).

A sheet must let a DM who has never met the character play them correctly: the numbers for the rules, and the voice, wants and history for the story.

A person whose record names a `"sheet"` has no Markdown sheet: their sheet is the record's facts and lists, which `dmc records show <campaign> <name> --all` prints in the template's shape. Read the record and change it with Edit, as `records-format.md` beside this skill says; everything below applies to its entries (a template's label is a key or a list's name, its section the `section`, the play card `"card": true`). A new character in a campaign whose sheets are records gets a record with Write instead of a Markdown sheet.

## Which kind of record

- **PC or party member**: full sheet from `templates/pc-sheet.md`, with `combat` in their record (`records-format.md` § Combat).
- **An ally's or companion's sheet** starts with the template's `## Play card`: fill it from the rest of the sheet when the character joins the party, and write their `combat` in the same edit. Anyone else's sheet leaves it out.
- **Recurring NPC, antagonist, patron, rival, anyone with a stat block the party may face in combat or travel with**: sheet from `templates/npc-sheet.md`.
- **Shopkeeper, guard, passer-by with a name**: one entry in `records/minor-npcs.json` (name, pronouns, role, place, one distinguishing trait, attitude to the PC, when first met, and a source). Promote to a full sheet on their second meaningful appearance.

## Updating

1. Read the existing sheet first. Edit the lines that changed; do not rewrite the sheet.
2. On a rules change, recompute everything that depends on it. A level-up touches HP, hit dice, proficiency bonus, features, spell slots, spells known, save DC and attack bonuses. An ability score change touches modifiers, saves, skills, AC, attacks and DCs. A party member's are in `combat`; the map page shows them from there. Follow the edition in `player-options.md`.
3. On a level-up, the player makes the choices (subclass, feats, spells, ability increases). Explain the options, then record what they pick. Roll or use fixed HP according to `player-options.md`.
4. Keep the story sections current: what the character wants now, what they know, how they feel about the PC, what they have promised or been promised, what has happened to them. Add dated notes to the sheet's `## History` section, which is its last section, and delete none for its age: however old, an entry may be the only place a fact stands.
5. For NPCs, allies and companions, keep the voice note (speech pattern, mannerism, a sample line, with whom it addresses: `"…" (to the innkeeper)`), the names they use for places and things, and the secrets section up to date. When someone learns a secret, add them to its `knownBy` (`records-format.md` § Secrets). Secrets are spoilers; do not show the player an NPC sheet without warning them.
6. If current HP, slots or conditions changed, `game-state.md` is where those live during play. Update it too so the two agree.
7. On an ally's or companion's sheet, change anything the play card holds on the card, in the same edit. The card is the only copy of each number on it; keep it within the budget `dmc size` checks.
8. Looks (Appearance on a sheet with no card) is what they wear now. What they own and are not wearing or carrying goes under `## Wardrobe and keepsakes` on the owner's sheet, with where it is kept, who holds it and when it is worn. A change of clothes moves the old outfit there and the new one to Looks, so nothing is lost; read that section before you dress them.
9. Who calls whom what, and what someone cannot do, live in the person's record, `records/<name>.json`, not on a sheet: a row for each word one person (or a group, or anyone) uses for another, and each relationship; a limit for each thing they cannot do. When play settles one, add it with Edit (Write for a new person), following `records-format.md` beside this skill. Never guess a speaker or a source; `dmc` checks each edit and refuses a bad one in one line: fix it or put it back.

## Showing a sheet to the player

When the player asks to see a sheet, never type it out: run `dmc sheet` (every player character), `dmc sheet NAME` (one, by the sheet's title or file name) or `dmc sheet --party`, and give the page's path it prints. If the player options say `Maps are shown as: remote`, send that file with the file-sending tool. The page holds only what the player character could know. If it refuses, it prints one line per thing to fix in the files: fix each with Read and Edit, from what the sheet and play already say, and run it again.

## New character

Fill in every field of the template that applies; write "none" instead of leaving a field blank, so a later reader knows it was considered. Add a line to `story/canon.md`'s People for the character's first appearance, starting with their bold name, and write their record (step 9) with the names the files give them.

A character from a linked campaign, carried over into a sequel or returning later, already has a history: look them up first with `dmc lookup` or `dmc recall`, in that campaign's digest (`digests/<campaign>/`) or in the campaign itself. Build the sheet from that history. Their voice, their appearance and their wardrobe and keepsakes go on the sheet itself; what they are called, and by whom, in their record, with `"of": "<that campaign>"` when they belong to it.

For every character, linked or not, use species or class defaults only where the files and play say nothing. Where they contradict a default (a trait lost or never had), the field says so in their words, with the reason when they give one, so no later reader puts the default back.

## Check

Before finishing, verify the derived numbers once more, and confirm the name is spelled the same as everywhere else in the campaign.
