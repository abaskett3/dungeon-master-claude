---
name: dmc-character-sheet-update
description: Create or update a character sheet for a player character, companion or NPC in the active campaign, including stats, inventory, notes, objectives, relationships and backstory. Also shows the player a printable sheet. Use on level-up, when the player asks for sheets or to see one (the party's or one character's), when items or abilities change, when an NPC is introduced or becomes recurring, or when a character's goals, knowledge or attitude change.
---

# Character sheet update

Sheets live in `character-sheets/` in the active campaign folder: `pc-<name>.md` for player characters, `npc-<name>.md` for companions and recurring NPCs, and `records/minor-npcs.json` for one-line entries (`records-format.md`).

A sheet must let a DM who has never met the character play them correctly: the numbers for the rules, and the voice, wants and history for the story.

A person whose record names a `"sheet"` has no Markdown sheet: their sheet is the record's facts and lists, which `dmc records show <campaign> <name> --all` prints in the template's shape. Read the record and change it with Edit, as `records-format.md` beside this skill says; everything below applies to its entries (a template's label is a key or a list's name, its section the `section`, the play card `"card": true`). A new character in a campaign whose sheets are records gets a record with Write instead of a Markdown sheet.

## Which kind of record

- **PC or companion**: full sheet from `templates/pc-sheet.md`.
- **A companion's sheet** starts with the template's `## Play card`, the only part resume reads: fill it from the rest of the sheet when the character joins the party or the player asks, copying each line's words once `dmc recall` shows no later ruling or History entry changed it. Anyone else's sheet leaves it out.
- **Recurring NPC, villain, patron, rival, anyone with a stat block the player may fight or travel with**: sheet from `templates/npc-sheet.md`.
- **Shopkeeper, guard, passer-by with a name**: one entry in `records/minor-npcs.json` (name, role, place, one distinguishing trait, attitude to the PC, when first met, and a source). Promote to a full sheet on their second meaningful appearance.

## Updating

1. Read the existing sheet first. Edit the lines that changed; do not rewrite the sheet. When play or a ruling changes a fact, find every other line of this campaign that still holds it with `dmc recall <campaign> <its words>` (a sample line, the play card, canon, `game-state.md`) and change each in the same turn; never a linked or closed campaign's.
2. On a rules change, recompute everything that depends on it. A level-up touches HP, hit dice, proficiency bonus, features, spell slots, spells known, save DC and attack bonuses. An ability score change touches modifiers, saves, skills, AC, attacks and DCs. Follow the edition in `player-options.md`.
3. On a level-up, the player makes the choices (subclass, feats, spells, ability increases). Explain the options, then record what they pick. Roll or use fixed HP according to `player-options.md`.
4. Keep the story sections current: what the character wants now, what they know, how they feel about the PC, what they have promised or been promised, what has happened to them. Add dated notes to the sheet's `## History` section, which is its last section, instead of deleting old ones when history matters. The full save moves history older than the current stretch of the story to a separate file, so the sheet stays a size resume can read.
5. For NPCs and companions, keep the voice note (speech pattern, mannerism, a sample line, with whom it addresses: `"…" (to Tam)`), the names they use for places and things, and the secrets section up to date. Secrets are spoilers; do not show the player an NPC sheet without warning them.
6. If current HP, slots or conditions changed, `game-state.md` is where those live during play. Update it too so the two agree.
7. On a companion's sheet, change anything the play card holds on the card, in the same edit. The card is the only copy of each number on it; keep it within the budget `dmc size` checks.
8. Looks (Appearance on a sheet with no card) is what they wear now. What they own and are not wearing or carrying goes under `## Wardrobe and keepsakes` on the owner's sheet, with where it is kept, who holds it and when it is worn. A change of clothes moves the old outfit there and the new one to Looks, so nothing is lost; read that section before you dress them.
9. Who calls whom what, and what someone cannot do, live in the person's record, `records/<name>.json`, not on a sheet: a row for each word one person (or a group, or anyone) uses for another, and each relationship; a limit for each thing they cannot do. When play settles one, add it with Edit (Write for a new person), following `records-format.md` beside this skill. Never guess a speaker or a source; `dmc` checks each edit and refuses a bad one in one line: fix it or put it back.

## Showing a sheet to the player

When the player asks to see a sheet, never type it out: run `dmc sheet` (every player character), `dmc sheet NAME` (one, by the sheet's title or file name) or `dmc sheet --party`, and give the page's path it prints. If the player options say `Maps are shown as: remote`, send that file with the file-sending tool. The page holds only what the player character could know. If it refuses, it prints one line per thing to fix in the files: fix each with Read and Edit, from what the sheet and play already say, and run it again.

## New character

Fill in every field of the template that applies; write "none" instead of leaving a field blank, so a later reader knows it was considered. Add a line to `story/canon.md`'s People for the character's first appearance, starting with their bold name, and write their record (step 9) with the names the files give them.

A character from a linked campaign, carried over into a sequel or returning later, already has a history: look them up first with `dmc lookup` or `dmc recall`, in that campaign's digest (`digests/<campaign>/`) or in the campaign itself. Build the sheet from that history. Their voice, their appearance and their wardrobe and keepsakes go on the sheet itself; what they are called, and by whom, in their record, with `"of": "<that campaign>"` when they belong to it.

For every character, linked or not, use species or class defaults only where the files and play say nothing, and only for a character new to the files. A character with a history in the files before this sheet (carried over, imported, or a PC or companion already played) can do only what their files or the player show: never give them an ability, speed, sense, resistance or immunity from species or class defaults; write what they lack as a limit (`Cannot fly yet`), or ask the player. Where they contradict a default (a trait lost or never had), the field says so in their words, with the reason when they give one, so no later reader puts the default back.

## Check

Before finishing, verify the derived numbers once more, and confirm the name is spelled the same as everywhere else in the campaign.
