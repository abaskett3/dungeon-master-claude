---
standard: 17
title: Places that matter get a record, with what is and is not there
shipped: plan 182
touches: [places/, story/canon.md, story/canon-archive.md]
drops: []
checks: [places-in-place]
---

# Place records

## What changes

The campaign gains `places/`: a record for each place that matters (`places/<name>.json`), holding where it sits, what kind of place it is, its neighbours with direction and travel time, what play fixed there and what play ruled out, each with its source. The prompt hook prints a place's record when the scene or the player's message names it, so the party's town, home and the lair stay where play put them. Each place's lines move out of `story/canon.md` § Places into its record; places with no record keep theirs.

## Steps

Read `templates/campaign/story/canon.md` and `.claude/skills/dmc-update-place/SKILL.md` before you write anything.

1. **Skip if done.** If `places/` holds a record for each place that earns one and canon's § Places comment is the template's, go to step 6.
2. **Gather** what the files say about places:
   - `story/canon.md` § Places, and canon lines in other sections that give a place's direction, distance or travel time;
   - `story/canon-archive.md`'s place lines;
   - the names and notes of `maps/`;
   - `game-state.md`'s Location;
   - in a sequel, the digest's `places.md` (`digests/<closed>/`), and `dmc recall <campaign> <place>` for each place, which searches the linked campaigns.
3. **Conflicts.** List every pair of lines that disagree about one place: two directions or two travel times between the same places (Pinebrook north of Riverhold in one line, south of it in another), a place in two parents, something both here and not here; within this campaign or between it and the campaign it continues. Show the list to the player out of character, each with both lines and their sources, and ask which is true. Write only their ruling, with the source `player, <date>`. Never pick one yourself.
4. **Write** a record with Write for each place that earns one (`dmc-update-place` § When a place gets a record), each fact with the source its line gave. A direction or distance goes on one of the two records only. A smaller place inside it becomes a `here` line.
5. **Move.** Delete from `story/canon.md` and `story/canon-archive.md` each line now in a record, and replace canon's § Places comment with the template's (add it where there is none). Keep lines about places with no record, and lines that are about something else and only name the place (a fight's Timeline line, a person's home in § People, "Millbrook, two hours east of Pinebrook"): a § Places line moves when it opens with the place's name or an alias.
6. **Account.** Run the list form of verify, as the `dmc-migrate-campaign` skill says. Account each line you moved as `reworded`, with an anchor in the record that now holds it (the entry's `"text"`, or the neighbour's `"place"` and `"direction"` as written); a line the player ruled out in step 3 is `reworded` too, its anchor the ruling's text. A moved line is never `dropped`.

## Judgments

- **Only what the files say.** A record holds no fact its lines did not state. A place's kind (size, peoples) is written only where a line gave it.
- **`notHere` only from play or lore**: a line where something was asked for there and refused, or that places it elsewhere ("the only temple is in Riverhold"). Never a guess at what a place lacks.
- **A module campaign**: the same steps; the module's own geography wins over a line of play that contradicts it, unless play changed the place.

## Declared drops

None: every moved line is accounted as `reworded`.

## Done when

The check passes: `places-in-place` (every `places/*.json` reads, canon's § Places comment is the template's, and no line of that section opens with the name of a place with a record).
