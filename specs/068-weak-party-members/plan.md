# Plan 068: a weak party member counts as half a character

Issue #370. From feedback `2026-12-11-encounter-budget-counts-weak-companions-as-full-characters.md` (DMC 0.8.0), quoted
in the issue. That entry, the campaign files and the SRD below are on the maintainer's machine, not in this repository:
each claim from them is marked unverified here.

Branch `claude/project-thread-3l0yh0`, not `068-weak-party-members`: a cloud session pushes only its assigned branch.

## Goal and done line

An encounter's XP budget should follow what the party can really do. A companion or ally far below the party's level
should not add a full character's budget. Done when:

1. `kit/dm-rules.md` § Combat encounters counts a party member whose CR or class level is at most half the PC's level
   as half a character, and everyone else as one;
2. the feedback's case comes out as the player ruled: at level 9, the two wyrmlings (base CR 2) count as one together;
3. a toolkit test holds the wording, and the byte cap rises only by the measured bytes;
4. `.docs/decisions.md` and `.docs/roadmap.md` record it.

## Changes

1. **`kit/dm-rules.md:99`**, the first line of § Combat encounters. Today: `Size every encounter before initiative,
   against the party actually present, every party member counted as a character.` It becomes: `Size every encounter
   before initiative, against the party actually present: each party member counts as a character, or as half of one
   if its CR or class level is at most half the PC's.`
   - "The PC's" level, not "the party's": the party includes the companions and allies (`kit/dm-rules.md:66`), so a
     level taken over the whole party could include the weak members themselves. "The PC" is defined at `:66`.
   - A member with a CR uses it, one with only class levels uses those. A member with neither counts as one.
   - The weight has a cliff: at level 9, a CR 4 companion counts as half and a CR 5 one in full. Accepted for one
     threshold DMC can apply the same way every time.
   - Step 3, "One round" (`:103`), still checks each member's own HP, the half-counted ones included: "character"
     there is a creature, here a count.
   - 2014 campaigns: step 2 uses "the edition's encounter-building rules" (`:102`). In 2014 sizing the half applies to
     that member's own XP threshold. Unverified against the 2014 DMG, which is not on file.
   - Step 2 (`:102`) already multiplies by "the number of characters", so a half counts as 0.5 there. Its row,
     "the party's level", becomes "the PC's level" (-3 bytes), so the weak members cannot lower it. Added at build,
     from PR #372's review.
   - Unverified (SRD 5.2.1 p.202, on the maintainer's machine): the SRD gives no rule for a weaker member; its Step 2
     uses "the party's level" times "the number of characters". Its Step 1 says a single monster is about a Low
     encounter for four characters of a level equal to its CR, which supports reading a CR as a level here.
   - A companion built on a monster's block with no CR of its own has the CR of that block. Unverified: the
     highharvestide wyrmlings' records say they are built below the 2024 silver dragon wyrmling (CR 2).
     See open question 2.
2. **`tests/Dmc.Tests/Toolkit/ToolkitTests.cs`.** `FightsArePlannedWithAnEnding` (`:1185` after the change) also checks for the new
   sentence and step 2's "PC's level", asserts the old sentence is gone, and its summary names plan 068. `DmRulesBytesAllowed` (`:1447` after the change) rises by the measured bytes, with a
   Plan 068 line in its summary (`:1434` holds plan 067's).

## What the player gains (Core 2)

Encounters with a pet, a child or a hireling in the party stop growing to match a strength the party does not have.
The player no longer has to notice and make a house rule, as they did in highharvestide.
A module campaign's DMC-run allies (`kit/skills/dmc-new-campaign/SKILL.md:26`) fill the module's four or five only if
they are near the PC's level, which is intended: a weak ally does not fill a character's place.

This is a rule, not a preference (`.docs/development.md` § Writing prompts): counting a CR 2 pet as a level-9
character oversizes the encounter for any player. How hard a player likes encounters stays in their combat difficulty.

## Simpler ways considered

- **Leave it to each campaign's player options.** It costs 0 bytes, and highharvestide already has its house rule
  (`player-options.md` § Difficulty). Rejected: every other campaign with a weak companion is oversized until the
  player sees it, and the feedback asks for the rule in the kit.
- **Add the budget row for each member's own level or CR** (a sum over the party). Closer to the per-character idea,
  but it is a second table lookup for each member, and for the feedback's case it gives 150 + 150 = 300 XP for the
  two wyrmlings at Moderate (SRD p.202, level 2; unverified here), where the player ruled 2,000 (one level-9 character). Rejected as
  more work for DMC and further from the player's ruling.
- **"Two such members count as one."** The same as a half each when both are there, but undefined for one or three.

The half is the one threshold and one weight. It is one sentence in the rule's existing home (Development 6). No new
file, field or skill change.

## Cost (Development 1)

`kit/dm-rules.md`: +64 bytes: +67 (`, every party member counted as a character.`, 44 bytes, becomes the new 111-byte tail;
measured with Python's `len(s.encode())`) and -3 in step 2; about 16 tokens a turn. The file is at its cap, 31,925
(`wc -c kit/dm-rules.md`, `ToolkitTests.cs:1437`), so the cap rises by the bytes measured at build. No skill changes;
`dmc-plan-encounter` already points to § Combat encounters for sizing (`kit/skills/dmc-plan-encounter/SKILL.md:10`).
`dmc size` is unchanged: no campaign file changes. Install and `dmc update` gain no step (Development 3).

## Migration (Development 2)

None. No template or file shape changes. Each encounter is sized before initiative (`kit/dm-rules.md:99`), so a
budget already written in a campaign's Opposition section is re-sized at play under the new rule. A campaign house
rule (highharvestide's "Kibil and Hala count as one character together") is a player option and still wins.

## Tests and documents

- Tests: change 2.
- `.docs/decisions.md`: a new entry, "A party member far below the PC's level counts as half a character (issue
  #370, plan 068)", with the rejected options. It amends plan 055's Combat encounters bullet (`.docs/decisions.md:1357`).
- `.docs/roadmap.md`: a row, "issue #370, plan 068".
- `kit/templates/campaign/story/dm-notes.md:40`: no change; it points to Combat encounters.
- `.docs/user-guide.md`, `.docs/product-overview.md`: no change. Neither describes the budget
  (`grep -n -i "budget" .docs/user-guide.md .docs/product-overview.md` finds nothing on sizing).

## Decisions taken

- The rule's home stays § Combat encounters' first line (Development 6); `dmc-plan-encounter` is not changed.
- Plan number 068, the next after 067. `specs/356-feedback-traces/` on main is numbered by its issue, not in the
  sequence; taking 357 from it would skip 288 numbers.

## Open questions for the maintainer

1. **The weight and threshold.** Recommended: half a character at CR or class level ≤ half the PC's level. It
   matches the player's ruling in the feedback exactly. The alternative is the sum of each member's own budget row,
   which weighs the wyrmlings far lower (300 XP against 2,000).
2. **A companion that "levels" with the PC** but is built on a monster block (the wyrmlings grow at "levels 8 and 9"
   in their records). Recommended: its CR is the block it is built on, not the PC's level. Say so in the rule (+about
   40 bytes) only if you expect DMC to read such a companion's level as the party's.

Both answered on #370 (2026-12-11): the recommendations stand.
