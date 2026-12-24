# Plan 403: a homebrew arc has a calendar

Issue #413. Lines are of `main` at be57c35. Not built until the maintainer approves it on the issue.

## Goal

Danger comes at the story's pace, neither bunched nor dragging, and following a lead fast still pays (Dungeon Master 1 and 4). Done: the issue's boxes.

## Why session clocks are not enough

Spec 015 timed antagonists by session because "a threat timed in in-world days never came while five sessions covered one day" (`.docs/decisions.md:787`). Session clocks cured that and caused the opposite: at about a quarter of a day a session, `by s14` two sessions on is the same night. Dates need the thing that was missing then, a way for play to reach them: the offered jump, and a full save that brings a date nearer when the player plays the days out instead.

## Changes

1. **`kit/dm-rules.md` § Running the story and § Narration** (`:20-22`, `:30-32`, `:191-193`, `:200`):
   - antagonists move on an in-world date, not a session;
   - when a stage's beats are done, DMC offers the jump to the next date, by days or weeks, stopping at any clock. "The date binds the antagonist, not the party, who may strike first";
   - ordinary life comes between dangers, with a sign of the arc;
   - a skipped encounter "stands and pays", whoever it hurt needs longer, and one of the same weight goes into a stage ahead, with another foe or of another kind, before the next scene. Never the foe they settled.
   - Paid for by cuts in the same lines: the timeline as a size for quests, what § Fun first already says, what the resume already does.
2. **`kit/skills/dmc-new-campaign/SKILL.md` step 4a**:
   - Budgets (`:154`) becomes Dates and budgets. Each stage's danger has a date and a "why not sooner" the party can find out, never a shut door; early, they find it unready. The brief's own dates stand. The player's timeline is the last date, not the pace; with none, DMC sets one. DMC counts the days, and says before play when they do not fit. The main antagonist is met, and known as the enemy, by the middle; a setback follows.
   - Three clues (`:136`): a lead out of a stage says when the next danger comes or what it still needs.
   - Fronts (`:138`), Revising (`:160`) and `:98`: dates for sessions; a thin plan is revised as an untrue one is; stages are dated again inside the end date.
3. **`kit/skills/dmc-campaign-full-save/SKILL.md` step 5** (`:44-47`): Revise also fires when the plan is thin (the issue's fifth box); "If nothing is untrue, change nothing" goes. Pace writes in the jump or brings the date nearer. Clocks: each next move ends with `due: <date>`, and `by s14` is restated.
4. **`kit/skills/dmc-check-campaign/SKILL.md:22`** points at those three bullets and no longer repeats them.
5. **Templates**: `story/dm-notes.md:14,16,32` ask for the date and `due:`; `player-options.md:35` calls the timeline "the end date, not the pace".
6. **`src/Dmc.Cli/Size/ArcFlags.cs:94-102`** flags a living antagonist with no `due:` instead of no `by sN`. An old `by s14` has none, so it is flagged once and restated. Spec 016 added this flag because wording alone failed (`.docs/decisions.md:814`).
7. **Migration 022** (`story/dm-notes.md`, `player-options.md`): the three template comments, replaced only where they are the template's own, added where the section has none, as migration 013 does. Check `dated-plan-guidance-current` in `MigrationChecks.cs`. It dates nothing: the next full save does, with the story in front of it.

## Simpler ways considered (Development 8)

- **A longer dated version** (design A): the same dates, with more cases spelled out, and at the climax an early party finds the place but not the antagonist. That protects the last fight, and can read as stonewalling. About 2.8 KB more. Not play-tested.
- **A rhythm with no dates** (design B): each danger has a need and a rough number of days, counted from the end of the last one, and a skipped encounter is noted as owed. It follows the player's pace, but the antagonist has no calendar, so a save cannot tell that the story is late. About 3.7 KB more. Not play-tested.
- **`dmc campaign check` printing in-world dates**: dropped. The plan's own dates show the save the same thing, and in-world time did not tell good stretches from bad ones when it was measured (`.docs/decisions.md:1495`).
- **A quota of fights**: ruled out before (`.docs/decisions.md:1491`), and still.

## Cost

`kit/dm-rules.md` 0 bytes (31,959, at its cap). Full save +205. Check campaign -133. New campaign +921, read only when an arc is planned or revised. Templates -16. Each revision reads step 4a (about 3.3k tokens), and revisions become more frequent.

## Play tests done on the wording (2026-12-23, Claude as DM and as a player who follows every lead)

One run each, in summary, no dice in most: they show direction, not a rate.

| Scenario | Today's rules | New rules |
|---|---|---|
| Full save after the first two fights of the two-week campaign | "change nothing": three more dangers in the next two days | crisis and climax moved 2 and 3 days out, the antagonist's first word added |
| The planned fight is talked away | replaced the same day; crisis and climax the next day, 4 hours apart; the antagonist first speaks and is beaten the same evening | replaced further on; four dangers over four days, two of them the player's own early strikes, let in; never refused |
| Planning the two-week brief | not run | said before play that the last fight would have to land halfway, and offered a fix |
| A brief with no timeline | not run | end date 35 days out, six dangers, a middle that neither bunched nor dragged |

A first round found and fixed: a trigger that padded every arc, a flag that misread history lines, a "nobody is home" for the early player, and wording that made DMC wait to be asked.

## Tests

- `Size/ArcFlagsContract.cs`: the eight methods that name sessions; a move with `due:`, with only `by sN`, with neither.
- `Campaign/MigrationChecksTests.cs` and `Fixtures/migrations/022/`; one live run of 022, as `.docs/development.md` § Changing a campaign-file standard asks.
- `Toolkit/ToolkitTests.cs`: the template test that asks for sessions; the byte caps.

**Documents:** `decisions.md` (a new entry; notes on spec 015, 016 and 2026-10-17's timeline rule), `dmc-reference.md`, `campaign-files.md`, `user-guide.md`, `roadmap.md`, `dmc size --help`.

## Decisions taken

- **Dates replace session clocks** for antagonists, reversing one point of spec 015; session budgets stay as a measure of pace.
- **"Keep every beat not yet played" leaves Revising**, so an early strike can really end something.
- **An early strike may crowd two dangers.** The player chose it; the rules do not stop it.
- **The first attack on an antagonist the plot needs still gets its "no, but"** (`kit/dm-rules.md:163`). It is an older ruling, and the one refusal the tests met.

## Left for the maintainer

Which of the three designs to build. Recommended: this one. The choice that matters is between this and design A: whether a player who rushes the antagonist may win early, or the climax is protected.

## Review

One reviewer on the draft wording, 2026-12-23: 3 blocking, 11 major, 10 minor. The blocking and major findings are fixed above; the wording was then replayed.
