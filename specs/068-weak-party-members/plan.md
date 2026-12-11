# Plan 068: size an encounter for the members who will fight, each at its own level

Issue #370. From feedback `2026-12-11-encounter-budget-counts-weak-companions-as-full-characters.md` (DMC 0.8.0), quoted
in the issue. That entry, the campaign files and the SRD below are on the maintainer's machine, not in this repository:
each claim from them is marked unverified here.

Branch `claude/project-thread-3l0yh0`, not `068-weak-party-members`: a cloud session pushes only its assigned branch.

**Revised before merge.** The plan first counted a member at half the PC's level or below as half a character, and the
maintainer said "ok" to that. Before the merge of PR #372, in the project thread, the maintainer turned it down: total each member's own budget instead, and let DMC decide
for each encounter who fights ("an audible ... if Tam isn't there Hala would be fighting with Shale and Kibil"). This
is the revised plan.

## Goal and done line

An encounter's XP budget should follow who will really fight and how strong each is. Done when:

1. `kit/dm-rules.md` § Combat encounters sizes against the party members who will fight in that encounter, DMC's call
   each time, named in the combat tracker;
2. step 2 adds up each of those members' budget rows for its own level or CR (a companion with none: the CR of the
   block it is built on), not the party's level times everyone present;
3. a toolkit test holds the wording and checks the old per-head wording is gone; the byte cap rises only by the
   measured bytes;
4. `.docs/decisions.md` and `.docs/roadmap.md` record it.

## Changes

1. **`kit/dm-rules.md:99`.** Today: `Size every encounter before initiative, against the party actually present, every
   party member counted as a character.` Becomes: `Size every encounter before initiative, against the party members
   who will fight in it. Who will is your call for each encounter; name them in the combat tracker.`
2. **`kit/dm-rules.md:102`**, step 2. `Take the budget for the party's level at the campaign's combat difficulty (easy,
   medium, hard = Low, Moderate, High), times the number of characters.` becomes `Add up those members' budgets at the
   campaign's combat difficulty (easy, medium, hard = Low, Moderate, High), each at the row for its own level or CR
   (or its base block's CR).` The rest of step 2 (the band up to the next budget, boss phases, stomping ground, horde)
   is unchanged; "the next one up" is the same sum one difficulty higher.
   - Unverified (SRD 5.2.1 p.202): the table gives a budget per character by level and multiplies by the number of
     characters; it has no rule for weaker members. Its Step 1 says one monster is about a Low encounter for four
     characters of a level equal to its CR, which supports reading a CR as a level for a creature companion.
   - The 2014 DMG summed per-character thresholds by each character's own level (unverified, not on file), so the
     sum fits a 2014 campaign as well.
   - Step 3, "One round" (`:103`), still checks every member's own HP, fighting or not.
3. **`tests/Dmc.Tests/Toolkit/ToolkitTests.cs`.** `FightsArePlannedWithAnEnding` (`:1185`) checks both new sentences
   and that "every party member counted as a character" and "times the number of characters" are gone.
   `DmRulesBytesAllowed` (`:1448`) rises by the measured bytes, with a Plan 068 line in its summary.

## What the player gains (Core 2)

A companion who stays out of the fight (guarding a child, say) adds no enemies, and a weak one who fights adds only
what it can match. Unverified example from the feedback: at level 9, Moderate, a CR 2 wyrmling adds 150 XP where it
added 2,000. The player no longer has to write a house rule for it.

This is a rule, not a preference (`.docs/development.md` § Writing prompts): counting a CR 2 pet as a level-9
character oversizes the encounter for any player.

## Simpler ways considered

- **Leave it to each campaign's player options.** 0 bytes. Rejected: other campaigns stay oversized until the
  player notices, and the feedback asks for the kit to change.
- **Half a character at half the PC's level or below** (this plan's first version). One check per member, but a
  cliff at the threshold, it overrates a lone weak companion, and it still counted members who do not fight.
  Rejected by the maintainer.
- **A fixed rule for who fights.** The maintainer ruled it cannot be fixed: it depends on who else is in the scene.

The change is two sentences in the rule's one home (Development 6). No skill, template or `dmc` change:
`dmc-plan-encounter` only points to § Combat encounters for sizing (`kit/skills/dmc-plan-encounter/SKILL.md:10`), and
the dm-notes template's Opposition comment points to it too (`kit/templates/campaign/story/dm-notes.md:40`).

## Cost (Development 1)

`kit/dm-rules.md`: +70 bytes, 31,925 to 31,995 (`wc -c`), about 18 tokens a turn. The file was at its cap, so the cap
rises by that. No skill changes; `dmc size` is unchanged. Install and `dmc update` gain no step (Development 3).

## Migration (Development 2)

None. No template or file shape changes: the names go in the combat tracker's free text (`kit/templates/campaign/
game-state.md:42`), which is filled for each combat. Each encounter is sized before initiative, so a budget already
written in a campaign's Opposition notes is re-sized in play. A campaign's house rule in its player options still
wins (unverified: highharvestide's "Kibil and Hala count as one character together"; the maintainer may drop it).

## Tests and documents

- Tests: change 3.
- `.docs/decisions.md`: a new entry, "An encounter is sized for the members who will fight, each at its own level
  (issue #370, plan 068)", amending plan 055's Combat encounters bullet (`.docs/decisions.md:1357`).
- `.docs/roadmap.md`: a row, "issue #370, plan 068".
- `.docs/user-guide.md`, `.docs/product-overview.md`: no change; neither describes the budget.

## Decisions taken

- The maintainer's rulings during PR #372 (2026-12-11, the project thread): total each fighting member's own budget; who fights is DMC's
  call for each encounter.
- Once initiative is rolled the size is locked, and a member who joins later does not change it (the maintainer). No
  words needed: sizing is before initiative (`kit/dm-rules.md:99`) and help brings only what the budget counted (`:104`).
- A companion with no CR uses the CR of the block it is built on, so the sum always has a row.
- DMC names who it counted in the combat tracker, so a review can see the call.
- Plan number 068, the next after 067; `specs/356-feedback-traces/` is numbered by its issue.

## Open questions

None.
