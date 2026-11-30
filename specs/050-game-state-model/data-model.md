# Data model: the game state (spec 050)

One file a campaign, `adventures/<campaign>/game-state.json` (plan R2), in place of `game-state.md`. Every entry has a
`source` in the records' shapes (`RecordSource`, `src/Dmc.Cli/PersonRecords/RecordModel.cs`): a scene (`s97.3`), a
scene of a linked campaign, `player: "…"`, `setup` or `inference`. A date in any value or text is a full date
(spec 036 FR-005).

```json
{
  "facts": [
    { "key": "Campaign", "value": "Rope and Lantern", "source": "setup" },
    { "key": "Current session", "value": "4", "source": "s4" },
    { "key": "Last full save", "value": "…, session 3 through scene 5", "source": "s3.5" },
    { "key": "In-world date and time", "value": "the 3rd of Eleint, 1492 DR, dusk", "section": "Scene", "source": "s4.2" },
    { "key": "Location", "value": "The Gull's Rest, common room", "section": "Scene", "source": "s4.2" },
    { "key": "HP", "person": "Pim", "value": "14 / 22 (temp 0)", "section": "Party status", "source": "s4.1" }
  ],
  "lists": [
    { "list": "What is happening", "text": "The harbourmaster is late.", "section": "Scene", "source": "s4.2" },
    { "list": "Active", "text": "Find the lost bell", "section": "Quests", "source": "s1.3" }
  ],
  "places": [
    { "person": "Pim", "place": "The Gull's Rest, common room", "source": "s4.2" },
    { "person": "Benno", "place": "the harbour, on an errand (o2)", "source": "s4.1" }
  ],
  "orders": [
    { "id": "o2", "by": "Pim", "to": "Benno", "text": "Sell the garnets and split the money", "source": "s3.4",
      "due": "the 5th of Eleint, 1492 DR", "state": "open", "kept": [] }
  ],
  "combat": null
}
```

## Fact

`{ key, value, source, section?, person? }`. One value for a key within its section and person: a second is refused.
`person` puts it in that person's Party status block. Keys are not a fixed list. The few `dmc` computes with
(`Current session`, `In-world date and time`) have their values checked.

## List entry

`{ list, text, source, section? }`. One fact an entry. `dmc` checks the source and dates, never the text.
"What is happening" holds events; the location and who is present are not restated there (the rule lives in
`state-format.md`; `dmc` does not check prose).

## Place

`{ person, place, source }`. One for each person in the records, `minor-npcs.json` or a party block, at most. The
Present line prints the persons whose place is the scene's `Location`, and a party block prints its person's place.
A PC with no place after a change of day is refused (FR-003).

## Order

`{ id, by, to, text, source, due?, state, closed?, kept[] }`. `id` is `o` and a number, unique in the file. `state` is
`open`, `done` or `dropped`; `done` and `dropped` need `closed` (a source). `kept` holds `{ reason, source }`, one a
full save that kept it open. A session log's loose end or a `dm-notes.md` line names it by id.

## Combat

`null`, or `{ round, turn, rows[], blocks[] }`: a row is `{ init, name, ac, hp, conditions, cell, acted, readied }`; a
block is the enemy stat block text. Rewritten in one edit a reply (plan R5).

## Until (person records)

A list entry of a person record (spec 036) may carry `until`: a full date, a scene id, or a condition's text. Only on
the `Looks` list. `dmc state check` lists one whose date is before the state's in-world date, and every one whose
`until` is not a date.
