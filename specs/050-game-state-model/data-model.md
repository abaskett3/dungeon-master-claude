# Data model: the game state (spec 050)

> **FR-019 (2026-12-02):** the model below is unchanged, but it is no longer stored as JSON. `game-state.md` holds it
> in line shapes (`kit/skills/dmc-update-game-state/state-format.md`): a fact `- **Key**: value (source)`, an entry
> `- text (source)` under its `### ` heading or section, a place under `## Places`, a quest `- qN: by → to: text; …
> (source)` under `## Quests`. `quest-history.json` stays JSON as below. Each entry also carries its line number.

Field order: `source` comes right after the field that names the entry (`key`, `list`, `person`, `id`) and before
the value or text, so an Edit that changes the start of a value and its source carries no long tail between them
(T001: with `source` last, the changed-fact rule made a JSON edit 2.78 times its Markdown; without the rule, 1.84).

One file a campaign, `adventures/<campaign>/game-state.json` (plan R2), in place of `game-state.md`. Every entry has a
`source` in the records' shapes (`RecordSource`, `src/Dmc.Cli/PersonRecords/RecordModel.cs`): a scene (`s97.3`), a
scene of a linked campaign, `player: "…"`, `setup` or `inference`. A date in any value or text is a full date
(spec 036 FR-005).

```json
{
  "facts": [
    { "key": "Campaign", "source": "setup", "value": "Rope and Lantern" },
    { "key": "Current session", "source": "s4", "value": "4" },
    { "key": "Last full save", "source": "s3.5", "value": "…, session 3 through scene 5" },
    { "key": "In-world date and time", "source": "s4.2", "value": "the 3rd of Eleint, 1492 DR, dusk", "section": "Scene" },
    { "key": "Location", "source": "s4.2", "value": "The Gull's Rest, common room", "section": "Scene" },
    { "key": "HP", "person": "Pim", "source": "s4.1", "value": "14 / 22 (temp 0)", "section": "Party status" }
  ],
  "lists": [
    { "list": "What is happening", "source": "s4.2", "text": "The harbourmaster is late.", "section": "Scene" },
    { "list": "Active", "source": "s1.3", "text": "Find the lost bell", "section": "Quests" }
  ],
  "places": [
    { "person": "Pim", "source": "s4.2", "place": "The Gull's Rest, common room" },
    { "person": "Benno", "source": "s4.1", "place": "the harbour, on an errand (o2)" }
  ],
  "orders": [
    { "id": "o2", "by": "Pim", "to": "Benno", "source": "s3.4", "text": "Sell the garnets and split the money",
      "due": "the 5th of Eleint, 1492 DR", "state": "open", "kept": [] }
  ],
  "combat": null
}
```

## Fact

`{ key, source, value, section?, person? }`. One value for a key within its section and person: a second is refused.
`person` puts it in that person's Party status block, and is allowed only there. Keys are not a fixed list. The few `dmc` computes with
(`Current session`, `In-world date and time`) have their values checked.

## List entry

`{ list, source, text, section? }`. One fact an entry. `dmc` checks the source and dates, never the text.
"What is happening" holds events; the location and who is present are not restated there (the rule lives in
`state-format.md`; `dmc` does not check prose).

## Place

`{ person, source, place }`. One for each person in the records, `minor-npcs.json` or a party block, at most. The
Present line prints the persons whose place is the scene's `Location`, and a party block prints its person's place.
A PC with no place after a change of day is refused (FR-003).

## Order

`{ id, source, by, to, text, due?, state, closed?, kept[] }`. `id` is `o` and a number, unique in the file. `state` is
`open`, `done` or `dropped`; `done` and `dropped` need `closed` (a source). `kept` holds `{ reason, source }`, one a
full save that kept it open. A session log's loose end or a `dm-notes.md` line names it by id.

## Quest (2026-12-01, research R15; replaces Order)

`{ id, source, by, to, text, with[], due?, ask?, state, closed? }`. `id` is `q` and a number, unique across
`game-state.json` and `quest-history.json`. `text` keeps the words said. `due` and `ask` are a full date and a clock time,
with the words said kept beside it (`the 14th of Flamerule, 1492 DR, after lunch (about 1 PM)`). `with` names people in the records or
`minor-npcs.json`. `state` is `open`, `done`, `dropped` or `missed`; `done`, `dropped` and `missed` need `closed` (a
source) and freeze the entry. An open quest past its `due` prints as missed.

## Quest history (2026-12-01)

`adventures/<campaign>/quest-history.json`: `{ "quests": [ … ] }`, closed quests in the order `dmc state archive`
moved them, unchanged. Only added to; the resume does not read it. `dmc` reads it for the note of FR-017.

## Combat

`null`, or `{ round, turn, rows[], blocks[] }`: a row is `{ init, name, ac, hp, conditions, cell, acted, readied }`; a
block is the enemy stat block text. Rewritten in one edit a reply (plan R5).

## Until (person records)

A list entry of a person record (spec 036) may carry `until`: a full date, a scene id, or a condition's text. Only on
the `Looks` list. `dmc state check` lists one whose date is before the state's in-world date, and every one whose
`until` is not a date.
