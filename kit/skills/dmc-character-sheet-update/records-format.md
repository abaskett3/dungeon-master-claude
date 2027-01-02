# Records: who calls whom what, and limits

Each person has one record, `records/<name>.json` in the campaign folder: the name in lower case, each run of other
characters a hyphen (`records/hessa-kettering.json`). It holds the words people use for them, the relationships that
name them, and what they cannot do. Read it before you change it; change it with Edit, and create a new one with
Write. `dmc` checks every record right after each edit and refuses a bad one in one line: fix it, or put it back as it
was, before you reply. `dmc records show <campaign> <name>` prints a record as text. `pronouns` are the person's own; `dmc` checks your
replies against them.

```json
{
  "person": "Hessa Kettering",
  "pronouns": "she/her",
  "rows": [
    { "kind": "name", "from": "anyone", "word": "Hessa", "source": "setup" },
    { "kind": "usage", "from": "Pim Kettering", "word": "Mam", "when": "when she is frightened", "source": "s5.1" },
    { "kind": "usage", "from": "group: the dock crews", "word": "the Salt-wife", "never": ["Pim Kettering"], "source": "s3.1" },
    { "kind": "relationship", "from": "Pim Kettering", "word": "mother", "source": "s1.2" }
  ],
  "limits": [
    { "text": "Cannot read.", "source": "s2.4" }
  ]
}
```

## Rows

A row sits on the record of the person it names, and says who uses the word:

- **`usage`**: one person, or a group (`group: …`), says the word for this person. "Pim calls her mother Hessa Mam" is a
  usage from Pim on Hessa's record, **not** a relationship.
- **`name`**: anyone says it; `from` is `anyone`.
- **`relationship`**: what this person is to the speaker, never a word anyone calls them. On Hessa's record, from Pim,
  word `mother`: Hessa is Pim's mother. Never write a usage because a relationship exists: someone may call a person
  "Mama" who is not their mother.

`from` and `never` name persons in full, as their records do. Each form of a name is its own row, with a short `when`
when it is used at some times only; choosing a form in a scene is yours, so the record holds no rule for it. `never`
lists who never says the word for this person. A pronoun ("she") is never a row's word.

## Sources

Every row and limit has a `source`: a scene of this campaign's session logs (`s4.2`), a scene of a campaign this one
continues (`the-silver-egg s8`), the player's own words quoted exactly (`player: "…"`), `setup`, or `inference`.
Quote the player only with words they wrote in this session. If a change has no speaker or no source, or contradicts a
row, write nothing and tell the player what is missing or what it contradicts; never guess one, and never change a row
to get past a refusal.

## Limits

One fact a line: what the person cannot do, or where they differ from what their kind usually can ("Cannot fly yet").
The hook shows a person's limits in each scene they are in.

## A person of an earlier campaign

A person who belongs to a campaign this one continues, and has no record there, gets one here with
`"of": "<that campaign>"`, sourced to that campaign's scenes. Never change a closed campaign.

## The rest of a sheet: facts and lists

A person whose sheet is in their record names it, `"sheet": "npc-hessa-kettering.md"` (`pc-<name>.md` for a player
character), with `"title": "Ash (Ashvaeroth)"` when the sheet's `# ` title adds a bracket to the person's name, and
holds it as facts and lists, which `dmc records show <campaign> <name> --all` prints as the sheet:

```json
  "facts": [
    { "key": "Status", "value": "alive", "source": "s5.1" },
    { "key": "Names for places and things", "value": "the river is \"the old lady\"", "card": true, "source": "setup" },
    { "key": "STR", "value": "10", "section": "Stat block", "source": "setup" }
  ],
  "lists": [
    { "list": "Looks", "text": "Grey shawl, a net needle behind one ear.", "card": true, "source": "s1.2" },
    { "list": "What they know", "text": "The smugglers land at the north stair on the 3rd of Mirtul, 1492 DR.", "section": "What they know", "source": "s4.1" }
  ]
```

- **A fact** is one key and its one value: a status, a size, a score. A key is any words, the template's label where it
  has one. `dmc` refuses a second fact with a key the record has: change that fact instead. When you add a key, `dmc`
  lists the record's keys: use the one that means the same ("Hair", not "Hair colour").
- **A list entry** is one fact in free text: one thing they wear, one thing they know, one event of their history.
  Several facts are several entries of one list.
- **`section`** is the sheet heading it prints under (`What they know`, `Stat block`); none for the opening fields.
  **`"card": true`** prints it on the play card instead, once: never write a fact twice for the card.
- **Numbers `dmc` computes with**: `STR` to `CHA` (a score from 1 to 30) and `STR save` to `CHA save` (signed) print as
  the ability table in `Abilities`; `Proficiency bonus` and `Passive Perception`. A party member's saves, attacks, AC
  and HP maximum are in `combat` instead.
- **A date** is a full in-world date: the day, its month of the campaign's calendar and its year (`the 14th of Eleasis,
  1493 DR`), never a day alone. `dmc` refuses a month date with no year ("the 14th of Eleasis"), and warns of "the"
  and a day with no month ("ready on the 14th"): give it its month and year, unless it is not a date. Words in quotation marks are left as they were said or written;
  give the full date outside them.
- **Every fact and entry has a source**, as a row does.

## Combat: what the map page draws

Each player character, and each companion with a block of their own under Party status, has `combat` in their record,
after `limits`. It is the only home of these numbers: it prints on the sheet under the template's labels, and the map
page draws the same sheet for everyone from it.

```json
  "combat": {
    "class": "Cleric 5, Life Domain", "ac": 18, "maxHp": 38, "initiative": "+0", "speed": "30 ft",
    "senses": "Darkvision 60 ft", "resistances": "Resists poison",
    "notes": ["Passive Perception 13", "AC 19 with Bram within 5 ft"],
    "saves": { "WIS": "+6", "CHA": "+4" },
    "stats": [["Spell save DC", "14"], ["Spell attack", "+6"]],
    "attacks": [
      { "name": "Mace", "roll": "+5 to hit", "damage": "1d6+2 bludgeoning", "range": "5 ft" },
      { "name": "Sacred Flame", "roll": "DEX save 14", "damage": "2d8 radiant", "range": "60 ft", "note": "Ignores cover" }
    ],
    "abilities": [
      { "name": "Turn Undead", "when": "Action", "text": "30 ft: WIS save 14, or it flees for 1 minute.", "uses": "Channel Divinity" }
    ],
    "spells": [
      { "level": "Cantrips", "text": "Guidance, Light, Sacred Flame" },
      { "level": "1st", "text": "Bless, Cure Wounds, Healing Word" }
    ],
    "items": ["Healer's kit"]
  }
```

- **Only what a turn of combat needs**, in as few words as the player can act on. `ac` and `maxHp` are one whole number
  each, and required; leave out any other key with nothing to say. A text is at most 60 characters, an ability's 160, a
  row of spells' 300. Where a number comes from, a rule in full and an item's story go in `Features and traits`
  (`Traits` in an NPC's `Stat block`); scores stay facts, `STR` to `CHA`.
- **`saves`** holds the saves that differ from the modifier. **`notes`** hold what changes a number now and then.
  The first two **`stats`** get a tile of their own.
- **`attacks`**: everything that rolls to hit or forces a save for damage, damage cantrips included.
- **`when`** is `Action`, `Bonus action`, `Reaction`, `Any time`, `On a hit` or `On a miss`.
- **`spells`**: every cantrip in the row `Cantrips`, then a row a level, named as `Spell slots left` names it. A spell
  that never matters in a fight goes in the row `Out of combat`, which the page leaves off.
- **`uses`** names the resource an attack, an ability or a row of spells spends, word for word as `Class resources` in
  `game-state.md` names it. Counts are never written here: the page reads them from `game-state.md`, where resources are
  parted by `;`, each a name and its count (`Channel Divinity 2 / 2; Second Wind 1 / 2`) or `ready` or `spent`.

## Secrets

`story/secrets.json` holds each secret or backstory fact that not everyone in play knows, once, with who knows it:

```json
{ "secrets": [
  { "text": "Old Tobin carved Hessa's ring.", "about": ["Hessa Kettering"], "knownBy": ["Hessa Kettering", "Old Tobin"], "source": "brief" }
] }
```

- **One entry is one fact, cut where knowledge differs.** What anyone can see (Hessa wears a ring) is not a secret;
  who carved it is. A further layer only some know is its own entry.
- **`about`**: the people, places or things it concerns; none for a secret about nothing (a trap's trigger), which the
  hook never prints. **`knownBy`**: everyone who knows it; anyone not listed does not, the PC included. Name people in
  full, as records do; someone with no record may be named too.
- **`source`**: as a row's, or `brief` for the player's brief.
- **When someone learns it in play**, add them to `knownBy` in the same reply. `dmc` refuses an edit that takes
  anyone out of it.
- **A new secret** (one you invent, or a backstory fact the files hold) gets an entry when it is set down.

The hook prints, once a scene, what each person there does not know about the people, places or things in it.

## Promises

`story/promises.json` holds each promise or debt with no end, once: a standing vow, "whenever you wish", a favour owed some day.

```json
{ "promises": [
  { "text": "The sprites owe Shale one favour, for freeing Nib.", "about": ["Tisk"], "source": "s41.2" }
] }
```

- **`about`**: the people, places or things whose presence should bring it up: the other side, never the PC, who is in every scene.
- **`source`**: as a row's; `<closed campaign's folder> sN.M` for one carried from a closed campaign.
- **Coming due** (a date, a near trigger): move it to canon's Prices, debts and promises. **Kept or paid**: remove it.

The hook prints a promise once a session part, when someone or something in its `about` is in the scene; recall searches it.

## A sheet's archive and the minor table

The older history the start of a sequel moves off a carried sheet is the person's archive, `records/<name>-history.json`, which
`dmc records show <campaign> <name> --history` prints as the `-history.md` file it replaces. The resume never reads
it; `dmc recall` searches it, and `dmc campaign sequel <campaign> --history all` puts it all back. Each line is one list entry, its list the section it came from:

```json
{
  "person": "Hessa Kettering",
  "archive": "npc-hessa-kettering-history.md",
  "lists": [
    { "list": "History", "text": "s2.1: mended the ferry's sail in a storm.", "source": "s2.1" }
  ]
}
```

Minor NPCs are one entry each in `records/minor-npcs.json`, which `dmc records show <campaign> --minor` prints as
`minor-npcs.md`. `notes` are paragraphs printed above the table:

```json
{
  "notes": [],
  "minor": [
    { "name": "Old Tob", "pronouns": "he/him", "role": "ferryman", "where": "the south landing", "trait": "hums sea songs", "attitude": "wary", "met": "s1.1", "source": "s1.1" }
  ]
}
```

In a sequel, a row's `met` also holds a line or two of what happened with them in the campaigns before, copied word for word by
`dmc campaign sequel <campaign> --place` inside “ ”, each with its scene. Keep them when you change the row; add to them only what play did.

`dmc` checks both after each edit as it checks a record: a source for every entry, full dates, one entry a name, and no
minor entry for a person whose record holds their sheet (on promotion, move the entry into their record).
