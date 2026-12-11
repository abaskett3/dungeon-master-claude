# Feature Specification: A smaller resume, tested against the full one

**Feature Branch**: `claude/project-thread-goupi9` (spec 051), on `main` after spec 050 (PR #327) merged

**Created**: 2026-12-01

**Status**: In review. Rebased on `main` 2026-12-10 after spec 050 merged. The slip test was cancelled with the Slips work (#238, #343) on 2026-12-10, so SC-002 and the plan's quick check and trial no longer apply.

**Input**: Issue #256 (Slips 2.5, H2 of #237 as amended, trial T8 of Plan F; part of #241, plan #238). It waited on
real token figures for the resume: #246 (`dmc size` in real tokens, spec 021) and #291's T050 (2026-11-30), which
measured the long campaign's resume at 77.5k before migration 011 and 78.8k after.

## Background

#256 asks whether the size of the files a resume reads causes slips. Player-side corrections rise with context across
play sessions (0.0% below 100k tokens, 3.7% at 100k to 140k, 4.5% to 5.8% at 140k to 250k; #237), but no play session
of these campaigns started below 78k, so there is no play with a small context to compare.

**What a resume reads now** (`kit/skills/dmc-resume-campaign/SKILL.md` § 2; measured by `src/Dmc.Cli/Size/ReadSet.cs`).
Rorn's Landing's closing backup (`rorns-landing_closed_20261126120922.zip`, standard 8), estimated at 2 tokens for 5
characters, the rule of `dmc size` (`.docs/dmc-reference.md` § size), by section with a script, not by `dmc size`
(unverified to within a few hundred tokens):

| Part | Tokens | Read now |
|---|---|---|
| Both `player-options.md` | 6.5k | whole |
| `game-state.md` | 6.9k | whole |
| `story/summary.md` | 4.9k | whole |
| `story/dm-notes.md` | 14.8k | whole |
| The PC's sheet | 9.9k | down to History |
| Five companions | 7.9k | play cards |
| `story/sessions/session-098.md` | 3.5k | last three scenes |
| `story/canon.md` (32.7k whole) | about 17k | Rulings 7.8k, Prices 6.2k and `dmc recall --scene` (about 3k), because it is over its 30.4k limit |

T050 measured the same campaign, migrated and audited, at 78.8k with `dmc size` (#291). PR #327 (spec 050,
`game-state.json`) adds about 3.3% to it (plan.md of spec 050, § T001's result).

`dm-notes.md`'s sections in that copy: a campaign-added "Read first" brief 1.1k, central conflict 0.3k, theme 0.3k,
Arc plan 2.5k, Antagonists 0.5k, Opposition 0.6k, Secrets and clues 0.5k, Cast 0.7k, Treasure 0.4k, Milestones 0.4k,
Open threads 2.0k, Foreshadowing 1.2k, About this player 3.4k, and one more 0.7k.

**What went wrong last time.** Spec 013 Phase D read canon as Rulings, Prices and the scene's matches at any size.
Three canon slips came in the first three play sessions after it, each a canon line outside the sections read, against
0.04 a session before, and canon was rolled back to a whole read under its limit (PR #223; `.docs/decisions.md`, the
Phase D gate). Phase D's companion play cards and the hook's canon lines were kept.

**The slip rate a trial can see.** #291's T029 (2026-11-30) forked fresh resumes of Rorn's Landing at its s96 state
with real player messages about people present: 3 slip replies in 30 for each arm, a rate of 0.10. At that rate a
decrease of 30% (0.10 to 0.07) needs about 1,000 to 1,100 replies an arm for 80% power (normal approximation,
one-sided 5%), against T029's 30. See plan.md § Power.

## Clarifications

### Session 2026-12-01

- Q: How small? → **Proposed and built: 65.5k on the long campaign's closing backup, 12k (15%) less than its 77.5k**
  (`dmc size` with this branch and with spec 050's, 2026-12-01; the 54k first proposed came from a script that left out
  the scene read's 4.8k and undercounted canon's sections). Two parts change:
  `dm-notes.md` is read from its top to the line before its first `## Secrets` heading, then its `## About this player`
  section (9k of 14.8k), and canon is read by `dmc recall --scene` only, with its Rulings section (12.4k of
  18.7k; see the next question). Everything else is read as now. #237's figure was about 50k ("sheets to their play card,
  `dm-notes.md` to the arc plan and the antagonists, canon by recall only"): the PC's sheet stays as it is because
  the PC template has no play card (`kit/templates/pc-sheet.md`, "A companion's only"), and About this player stays
  because it is how the campaign is run, not a fact. Plan F's 15k to 20k would need a new file written at every full
  save (a briefing) and a migration; not proposed.
- Q: Canon's Rulings? → **Proposed: kept.** A ruling is the player's word on how a rule works, which play cannot
  recall by its subject when the subject is a game mechanic. Without it the cut is 7.8k more (about 57.7k, 26% less).
- Q: What lets the smaller resume ship? #256 says: the lean arm has fewer wrong uses of a fact by 30% or more.
  → **Ruled by the player, 2026-12-01: no worse, ship for cost.** At T029's rate the 30% line cannot be reached at any affordable size (Background). A smaller
  resume has its own reason, cost (constitution Core 3): 12k tokens less at the start of every play session of the long
  campaign. It
  ships when the trial shows it is no worse, by a margin fixed before the run; #256's 30% line is reported as well.
- Q: Which fork points? → **Proposed: T029's window, all story messages.** The s96 backup of Rorn's Landing at
  standard 11 (and 12 once #327 merges), the 102 typed story messages from s96 to the close (#291, 2026-11-30), every
  one whose original reply uses a fact the s96 files hold, scored against a key written from all the s96 files, not
  only the records. The rules of the lean arm are fixed in this spec before the points are picked, so the facts are not
  selected by anyone who knows the messages (#256).

## User Scenarios & Testing

### User Story 1 - A resume that reads less (Priority: P1)

The player resumes a long campaign. DMC reads the files it needs to run the next scene and leaves the rest of
`dm-notes.md` and canon to recall, so play starts with 12k tokens less on the long campaign.

**Independent Test**: `dmc size` on a copy of the long campaign reports the smaller total; a resume from that copy
reads only the parts the skill names (the slip-test pilot's read check).

**Acceptance Scenarios**:

1. **Given** a campaign whose `dm-notes.md` has a `## Secrets` heading after its Arc plan, Antagonists and Opposition,
   **When** DMC resumes, **Then** it reads the file from the top to the line before that heading, then its
   `## Foreshadowing` and `## About this player` sections, and nothing else of it.
2. **Given** a `dm-notes.md` with no `## Secrets` heading, **When** DMC resumes, **Then** it reads the file whole.
3. **Given** any campaign, **When** DMC resumes, **Then** it reads canon's `## Rulings` section and the lines
   `dmc recall <campaign> --scene` prints, and no other part of canon, whatever canon's size.
4. **Given** a subject that comes up in play and is in a part of canon or `dm-notes.md` the resume did not read,
   **When** DMC states anything about it, **Then** it recalls it first (`kit/dm-rules.md` § Accuracy, unchanged).

### User Story 2 - The trial decides whether it ships (Priority: P1)

Before merge, a slip test of fresh resumes compares the smaller resume with the present one on the same campaign state
and the same player messages, scored blind against a key.

**Independent Test**: the trial's report against the pass line posted on #256 before the run.

### Edge Cases

- A campaign with a small canon (below 30.4k) is read whole now; with this change it is read by Rulings and recall
  like a large one. This is the case Phase D's rollback was about.
- A `dm-notes.md` with several `## Secrets` headings: the first one ends the read.
- A module campaign: unchanged apart from the two parts above.
- `dmc recall --scene` prints nothing (no scene words): only Rulings is read of canon.

## Requirements

### Functional Requirements

- **FR-001**: `dmc-resume-campaign` § 2 step 4 reads `dm-notes.md` as Acceptance Scenarios 1 and 2 say.
- **FR-002**: § 2 step 7 reads canon as Acceptance Scenario 3 says, at any size, and the full save keeps archiving
  canon at its limit as now.
- **FR-003**: `dmc size` measures the resume by the same rules, part by part (`ReadSet`), and `ToolkitTests` keeps the
  skill and `ReadSet` in step through `ReadSet.Markers`.
- **FR-004**: No campaign file changes shape, so no migration (constitution Development 2). The canon template's Prices
  comment loses "Always read"; `dmc` ignores that phrase on Prices in older campaigns.
- **FR-005**: `kit/dm-rules.md` and the hook's code do not change. The scene read and the hook search Prices, debts and
  promises, since the resume no longer reads it; the full save still never archives it, and its wording says what the
  resume reads.

### Key Entities

None new.

## Success Criteria

- **SC-001**: `dmc size` on the long campaign is at least 10k tokens below the base branch's figure for the same copy
  (met: on the audited copy, 2026-12-10, Rorn's Landing 78.8k to 66.8k and The Silver Egg 90.7k to 69.3k).
- **SC-002**: ~~The slip test passes its pass line.~~ Withdrawn 2026-12-10: the slip test was cancelled (#343).
- **SC-003**: `dotnet test` passes, and CI.

## Assumptions

- Spec 050 (#327) merges first; this branch is rebased on it, and the measurements are taken on the migrated copy.
- The trial runs on the maintainer's computer, one a night, after spec 050's slip test.
