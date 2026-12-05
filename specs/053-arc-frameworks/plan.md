# Plan 053: arc design as narrative, campaign and dungeon frameworks

Issue #331. PR #334 (branch `claude/project-thread-ytjc1s`, draft), which says `Part of #331`. Research and sources: the issue's links.

## Goal and done line

**Goal.** Step 4a of `dmc-new-campaign` lays out the frameworks a DM can use to design an arc, in three kinds (narrative, campaign, dungeon), keeps the Five Commandments and the Hero's Journey word for word, and adds the three-act structure. Source: the player's messages in the project thread, 2026-12-05 (not on GitHub; unverified from the repository).

**Done when:**

1. `kit/skills/dmc-new-campaign/SKILL.md` § 4a has the headings `### Narrative frameworks`, `### Campaign frameworks`, `### Dungeon frameworks` and `### Running the plan`, and names the three-act structure; a toolkit test checks them.
2. The Five Commandments and Hero's Journey paragraphs, Plan situations, Budgets, Milestones, Revising and After a module are unchanged word for word against `origin/main` (`git diff origin/main -- kit/skills/dmc-new-campaign/SKILL.md` shows them only as context).
3. Every new instruction in § 4a says which existing `dm-notes.md` section it writes into, so the full save keeps it (no orphan fields).
4. The existing tests that read § 4a pass: `tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1480` (After a module) and `:1543-1544` (Five Commandments, Hero's Journey).

## The changes, file by file

`kit/skills/dmc-new-campaign/SKILL.md` § 4a (`:104-158`). Commit `efb320e` did most of it:

- `:106` opening: three kinds; one narrative framework per arc, named on the Arc plan's first line (already the rule at `origin/main` § 4a).
- `:108` Narrative frameworks: Five Commandments and Hero's Journey moved unchanged; the three-act structure added (Syd Field, *Screenplay*, 1979, per [Wikipedia](https://en.wikipedia.org/wiki/Third_act)), with how its acts map onto the Five Commandments.
- `:128` Campaign frameworks: Plan situations moved unchanged; Three clues, Fronts, Threat by tier added.
- `:140` Dungeon frameworks: five-room dungeon, Many ways through, Points and paths.
- `:148` Running the plan: Budgets, Milestones, Revising, After a module, unchanged.

Done after the review:

- **Fronts (`:136`)** say where they are written: on the antagonist's entry under `## Antagonists`, its impulse with what they want, its portents and doom after its next move. Drop "Advance them slowly", which no rule measures; keep "leave the party openings to push them back".
- **Leads (`:134`)** fold into Three clues as one sentence (each place or person leads to more than one other, so none is a dead end), and the paragraph goes. Leads are clues, so they are written under Secrets (`kit/templates/campaign/story/dm-notes.md:48`, "Note any clues already planted and where").
- **Dungeon frameworks (`:140`)** open with where a designed site or route is written: under `## Ideas for what comes next` (`dm-notes.md:58`) until play reaches it.
- `kit/skills/dmc-campaign-full-save/SKILL.md:47` (Clocks): "give them a next move" becomes "give them a next move, as step 4a's Fronts say", so a front's next move is its next portent. One pointer; the rule's home stays § 4a (Development 6).
- `tests/Dmc.Tests/Toolkit/ToolkitTests.cs:1539` `NewCampaignCarriesTheArcGuidanceInStepFourA`: also check the four `###` headings and "three-act structure"; its XML doc comment updated.
- `.docs/roadmap.md`: the new row says "no slip test, by the player's ruling" instead of "the slip test, whose pass line is not fixed yet".

`dmc-draw-map` does not change. It draws the place the party is in (`kit/skills/dmc-draw-map/SKILL.md:3`); the loop and the second entrance are made when the site is designed, in § 4a. Issue #331 item 4 is met there.

## The simpler way considered

Add three paragraphs (three-act, three clues, fronts) to § 4a with no headings and nothing else. Smaller, but the player asked for the guidance in kinds. The headings are for the reader; no tool reads them (`grep -rn 'Designing the arc' src/` finds nothing). They add about 97 bytes.

Cut as over-building after review: the separate Leads paragraph, folded into Three clues.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes.
- `kit/skills/dmc-new-campaign/SKILL.md`: +3,439 bytes so far (`wc -c`: 17,185 on `origin/main`, 20,624 at `efb320e`). The fixes above should net about -150 (Leads paragraph out, three pointers in); measured again when built. Paid when the skill loads (a new campaign) and when the full save reads § 4a (`dmc-campaign-full-save/SKILL.md:44-45`), not every turn.
- `kit/skills/dmc-campaign-full-save/SKILL.md`: about +25 bytes, paid each full save.
- **Resume:** `dm-notes.md` is read whole at each resume (`src/Dmc.Cli/Size/Budgets.cs:17-18`, budget 16,000). Fronts and three clues make it grow: an estimate of 3 antagonists × 5 portents × about 80 bytes, plus 3 clues × about 60 bytes per needed secret, is roughly 1.5 to 2k bytes. Unverified; `dmc size` was not run, since no campaign has been planned with the new text yet.

## Migration (Development 2) and slip test

**Migration 013**, by the maintainer's ruling (Decisions the maintainer took, 1). Migration 008's check (`src/Dmc.Cli/Campaign/MigrationChecks.cs`, `arc-plan-guidance-current`) still passes on the new template, which keeps "next move".

**Slip test: none**, by the player's ruling in the project thread, 2026-12-05 (recorded in the body of #331 and of PR #334).

## Tests and documents

- Tests: the extended toolkit test. No `dmc` code changes. CI passed on `c0304af`.
- Documents: `.docs/decisions.md` and `.docs/roadmap.md` as above; `.docs/campaign-files.md` unchanged, since no file changes shape.

## Constitution checks

Core 1: no state outside existing `dm-notes.md` sections. Core 2: threats that move and can be pushed back, mysteries that do not stall, sites with a mix of play. Development 3: install unchanged. Development 6: each framework's home is § 4a; the template and full save point to it. Dungeon Master 1: § 4a names the Five Commandments and the Hero's Journey. Dungeon Master 4: a front leaves the party openings to push it back, and Revising (`:154`) changes only what the world does next.

## Decisions taken

- Fronts sit under campaign frameworks, not a fourth kind: the player named three.
- "The five beats also shape a good scene" stays in Plan situations (`:130`), word for word, though the beats now sit under Narrative frameworks: Done line 2 keeps it unchanged.
- Threat by tier: the bands and names come from a blog ([Arcane Eye](https://arcaneeye.com/dm-tools-5e/what-are-the-tiers-of-play-in-dd/)); the official text is unverified. A separate thread covers the 2024 DMG.
- Points and paths stays, though #331 did not list it: the player put pointcrawls in their own research and asked for dungeon frameworks.

## Decisions the maintainer took (2026-12-05)

1. **Template fields for portents and clues, with a migration: yes.** The template's Antagonists comment (`kit/templates/campaign/story/dm-notes.md:32`) asks for the impulse, grim portents and impending doom, and the Secrets comment (`:48`) for at least three clues, each pointing to step 4a (the rule's home). Migration 013 (`kit/migrations/013-fronts-and-clues.md`) replaces the older comments the way migration 008 did, and adds the template's where a section has none; its check `fronts-and-clues-guidance-current` (`src/Dmc.Cli/Campaign/MigrationChecks.cs`) fails on either older comment or a missing section. Fixture `tests/Dmc.Tests/Fixtures/migrations/013/` starts from 012's `after/`: one comment replaced, one added, no content line changed. Template cost: +293 bytes, read at every resume in each campaign's copy. The live run (`.docs/development.md` § Changing a campaign-file standard, step 5) needs `dmc play` and was not done in the cloud session.
2. **Portents on sessions, for now.** A front's next move keeps its `by sN`; the full save's Clocks points to step 4a's Fronts.
