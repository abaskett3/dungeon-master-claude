# Plan 066: no first-attack "no, but" in a boss battle

Issue #367. Follows #359 (PR #366).

## Goal and done line

The first-attack "no, but" protects an NPC the main plot needs from an attack at the wrong time. It must not fire in that NPC's boss battle, which is the right time. Done when `kit/dm-rules.md` § Fun first says:

1. the first early attack is turned aside **with no roll**;
2. it is never turned aside in their boss battle;
3. later attacks are rolled as today (the maintainer's ruling of 2026-12-11 on #367).

A toolkit test holds the wording.

## Changes

1. **`kit/dm-rules.md:163`**, the "Recklessness is not bad luck" bullet. Today it reads: `gets a "no, but": they stop it, no one dies, and a canon line records it. After that, the dice fall where they fall.` It becomes `gets a "no, but", with no roll: they stop it, no one dies, and a canon line records it; never in their boss battle (`dmc-plan-encounter`). After that, the dice fall where they fall.`
   - Today's text does not say whether the turned-aside attack is rolled. Saying "with no roll" follows the maintainer's example on #367: a disguised boss attacked on a hunch in act 1 gets no roll.
2. **`tests/Dmc.Tests/Toolkit/ToolkitTests.cs`.** `FunFirstNamesYesAndAndNoBut` (`:1471`) also checks for `"no, but", with no roll` and `never in their boss battle`, and its summary names plan 066. `DmRulesBytesAllowed` (`:1420`) rises by the measured bytes, with a Plan 066 line in its summary.

## What the player gains (Core 2)

The climax opens with a real blow. A hunch in act 1 still can't kill the arc, and it is never charged a roll. "Their boss battle" means only that NPC's own boss battle. A plot-critical lieutenant who fights inside another boss's battle is still protected from a first attack.

## Simpler way considered

- **Say nothing, since the boss battle is rarely the first attack.** Rejected: for a disguised antagonist it often is the first attack, and the climax would open on a blocked blow (PR #366's review).
- **Protect the NPC until their boss battle.** The maintainer rejected this on #367: only the first attack is protected.

## Cost (Development 1)

`kit/dm-rules.md` gains about +64 bytes (+61 for the reviewer's measure of "unrolled", +3 for "with no roll"), about 15 tokens a turn. The exact count is measured at build. The file is at its cap, 31,837 (`wc -c`), so the cap rises by the measured bytes, as the maintainer accepted for #359. No skill changes, and `dmc size` is unchanged.

## Migration

None. No campaign file changes.

## Tests and documents

- Tests: change 2.
- `.docs/decisions.md`: a new entry for the ruling. It says it amends #216's entry (`.docs/decisions.md:755`, `:759`) and lists the rejected options.
- `.docs/roadmap.md`: a row, and #359's row goes from "In review" to Done (PR #366), since that PR has merged.
- `.docs/user-guide.md`: no change. It does not describe the first-attack rule (`grep -n "first attack" .docs/user-guide.md` finds nothing).

## Decisions taken

- The boss-battle exception sits in the first-attack bullet, where that rule lives (Development 6). The skill is only pointed to.
- The maintainer's rulings of 2026-12-11 on #367: a boss battle at the right time rolls as normal; an early first attack gets no roll; only the first attack is protected.

## Open questions

None.
