---
name: dmc-update-place
description: Write or add to a place's record in places/ (where it sits, what is and is not there). Use when a place gains a fixed fact, before anything new appears in a place (a shop, a service, a person, a room), and when the full save promotes a place.
---

# Update a place

A place that matters has a record, `places/<name>.json`, so what play has said about it stays true while what it has not said stays open. The prompt hook prints a place's record when the Scene's Location or the player's message names it. Write records with Edit (a new one with Write); a record that does not read is refused.

## When a place gets a record

A settlement or larger (a village, a town, a region), or a site the party returns to (their home, a lair, a camp), once it has a fact beyond its name. Anything smaller (a tavern, a shop, a room) is a `here` line on the record of the place it is in, until it earns one. A place with no record keeps its lines in `story/canon.md` § Places.

## The record

```json
{
  "name": "Pinebrook",
  "aliases": ["the village"],
  "parent": "the Dales",
  "kind": { "text": "a farming village of about 300, humans and halflings", "source": "s1" },
  "neighbours": [{ "place": "Riverhold", "direction": "south", "travel": "a day on foot", "source": "s3" }],
  "here": [{ "text": "Old Wenna's enchanting: cantrip trinkets only, no rune work", "source": "s12" }],
  "notHere": [{ "text": "rune work; the nearest is Riverhold's guild", "source": "s12" }],
  "map": "maps/pinebrook.json"
}
```

- `name` is required; the rest may be left out until play sets them. `parent` is the place it is inside, `map` its saved map.
- Each fact has its `source`: the scene (`s12`, `s12.3`), `setup`, the module, or the player's words.
- **A direction or a distance is written once**, on one of the two places' records, never on both: a copy is how two records come to disagree. A plain compass word, `up` or `down` says where the place lies, and the edit hook checks it against the other records; word an exit another way (`by the south door`).
- **`notHere` holds only what play asked for there and was refused, or what lore or the module rules out.** Never a list made ahead of time.
- Write the fact the moment it is spoken. A changed fact (by agreement with the player) replaces the old one and notes the change in its source, `s15 (was s3)`.

## Before anything new appears in a place

Two hard limits, which never bend. Check both first, with `dmc recall <campaign> <words>` (it searches the records, canon, the sheets, linked campaigns and the module):

1. **What play has fixed.** A place stays where it is, and what is in it stays there.
2. **What play or lore has ruled out.** An absence is a fact: if the Alchemists' Guild is in Riverhold, it is not in Pinebrook.

Then weigh what kind of place it is against what the story needs now:

1. **Can the character go, given what the story holds them to?** If they can and the journey is worth playing, the thing stays far. If the arc pins them in place, meet the need without making them leave: a local-sized version is here; or it comes to them (a travelling seller, a courier, a letter); or the full version becomes a promise for later, a thread in `game-state.md`, with enough now that the interest is not simply refused.
2. **What is the local-sized version?** A village gets one enchanter with a short list, not a guild hall. The full service stays somewhere larger, so larger places keep a reason to exist.
3. **Does it break what the place is?** No coffee shop in a dragon's cave.

The world gives a small need rather than force a choice between it and the story's stakes. A large need is never given: a wizards' college never simply appears; the character travels, and the story makes room (an arc stage, a side quest). Being pointed toward the distant thing is a hook: write it as a thread.

**After adding,** write the new thing at once with its limits (what it offers, what it cannot do): a `here` line, and a `notHere` line for what was asked and is elsewhere. Both are then fixed.
