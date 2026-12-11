# Plan 058: who knows each secret, phase A (#253)

## Goal and done line

**Goal.** A companion or NPC must not use a fact they never learned. In the #335 replay, a companion named who made an
item in 4 of 4 runs, in both arms (#253, comment of 2026-12-10). The fact sat in the brief, `story/summary.md` and
`story/dm-notes.md`, and nothing said who knows it. A general line in the hook did not help (PR #328, closed).

**Phase A (this plan)** adds a ledger of who knows each secret, and a hook line built from it. **Phase B** (a later
issue) makes the ledger the one home of secrets: the brief split the maintainer asked for, trimming `summary.md`,
`dm-notes.md` and the sheets, and the sequel import, `dmc recall` and `dmc size`. A comes first, and B is worth
doing only if A works.

**Done when:**
1. `story/secrets.json` holds secrets with who knows each one.
2. The hook prints, once a scene, for each person in the scene, the secrets about someone in the scene that they do
   not know.
3. New campaigns and play keep the file.
4. Migration 016 fills it for an open campaign.
5. The #335 replay's moment 3 passes its line below.

## The changes

- **`story/secrets.json`** (template `kit/templates/campaign/story/secrets.json`, `{ "secrets": [] }`):
  `{ "secrets": [ { "text", "about": [names], "knownBy": [names], "source" } ] }`.
  - It sits outside `records/` on purpose. `RecordFiles.Read` parses every `records/*.json` that is not the minor table
    or an archive as a person (`src/Dmc.Cli/PersonRecords/RecordFiles.cs:100-123`), and widening `IsOther`
    (`RecordArchives.cs:91`) would reach the sequel digest and migration checks.
  - Names are free text, matched as the rows part matches people. They need no record, so a dead maker or a minor NPC
    can be named.
  - `source` follows the records' rule (`kit/skills/dmc-character-sheet-update/records-format.md:39-45`), plus `brief`.
- **Its check** (new `src/Dmc.Cli/Retrieval/Secrets.cs`: a parser and a check). `RecordEdit.Decide` routes an edit of
  `story/secrets.json` to it, next to the records route (`RecordEdit.cs:56-59`). The check is:
  - each entry has text and a source;
  - `about` is optional and may name people, places or things (the maintainer, 2026-12-10, after the plan);
  - against the file as it was (`tool_response.originalFile`, as `RecordEdit.cs:91-99` reads it), no name leaves
    `knownBy`.

  A bad file prints no hook lines.
- **The hook line.** `RowsReminder.Block` (`src/Dmc.Cli/Retrieval/RowsReminder.cs:210-235`) adds
  `- <person>, does not know: <text>; …` for each secret that names someone in `scene` (`:131`) in `about` and does not
  have `<person>` in `knownBy`. A place or thing in `about` matches as a whole word of the game state's Scene section, the Present text or the message; a secret about nothing never prints.
  - It covers everyone in the scene, the PC included, as `kit/dm-rules.md:92` says no character knows a fact until play
    shows it.
  - It prints in the third pass, within `CapBytes` 2,400 (`:24`, `:158-159`), not in the second pass's `room`
    (`:156-157`), which can reach the whole output's 9,500 (`ContextCheckCommand.cs:39`, `:82-83`). So secrets about the
    PC, who is in every scene, cannot crowd out canon or the sheet lines.
  - It is shown once a scene with the block (`Shown`, `:255-301`).
  - It needs `records/` (`:54`), as the rows part does.
- **The update rule.** Its home is a new § Secrets in `records-format.md`: the shape; `knownBy` only grows; add a person,
  with the scene as source, when play shows they learned it; and a new secret's entry when DMC invents or reveals one.
  - `dmc-character-sheet-update` steps 4 and 5 (`SKILL.md:26-27`) point to it.
  - `kit/dm-rules.md:92` gains one clause pointing to it.
  - The ledger holds who knows a secret. "What they know" keeps the rest of what a person knows (`records-format.md:71`).
- **New campaign.** `dmc-new-campaign` § 4 (`SKILL.md:94-100`) writes an entry for each secret and each backstory fact
  that not everyone in play knows, including those in the player's brief, with who knows each.

## The simpler ways considered

- **A "does not know" limit on each record** (`records-format.md:47-50`). A line per person per secret; the maintainer
  turned it down (project thread, 2026-12-10, not on GitHub).
- **A rule, or a general hook line.** Spec 055's standing check and PR #328's line both failed at moment 3.
- **Phase B at once.** It holds most of the risk and the cost, and a fork cannot test it.

## Cost (Development 1)

All figures are estimates, to be measured in the build.

| File | Change |
|---|---|
| `kit/dm-rules.md` | about +90 bytes, one clause at `:92` and a row in the files table at `:56-62` |
| `records-format.md` | about +800 |
| `dmc-new-campaign` | about +250 |
| `dmc-character-sheet-update` | about +80 |

- **The resume** reads nothing new, so `dmc size` does not change: the DM still has its secrets in `dm-notes.md` and the
  sheets.
- **The hook** adds at most the rows part's existing 2,400-byte cap, once a scene.
- **The duplication** with `dm-notes.md` § Secrets lasts until phase B (Development 6).

## Migration (Development 2)

**Migration 016** (`kit/migrations/016-secrets-known-by.md`), model-run like 014 and 015. It writes `story/secrets.json` from:
- the brief, wherever the campaign keeps it (judgment: `player-options.md` or `story/`);
- `dm-notes.md` § Secrets;
- each sheet's or record's `## Secrets`.

`knownBy` comes from the sheets' "What they know" and the canon. It moves nothing. It gets a golden fixture and a shape
check in `MigrationChecks.cs`. A campaign without the file works as today: the hook prints no secret lines. Install and
update gain no step (Development 3).

## Slip test

**None (2026-12-10).** The maintainer dropped the slip-test gate and wound down the Slips program, so phase A is
judged in real play. The check planned here, the #335 replay of moments 3 and 4 at 2 runs per arm with the line
delivered as an arm's context text (spec 029, because a fork restores `adventures/` from the play backups,
`src/Dmc.SlipTest/Runner.cs:306-315`), runs only if the maintainer asks; its pass line is on #253.

## Tests and documents

**Tests:**
- The `Secrets` check: a bad entry, an empty `about`, and a name removed from `knownBy`. An edit of a file with no
  original passes.
- `RowsReminder`: the line for a person who does not know a secret, including the PC; none for someone who knows it;
  none when no one it is about is in the scene; once a scene; within `CapBytes`.
- Migration 016's fixture and its shape check.
- The toolkit size tests.

**Documents:** `.docs/dmc-reference.md` (the rows part), `.docs/campaign-files.md`, `.docs/architecture.md`,
`.docs/decisions.md`, `.docs/roadmap.md`.

## Decisions

**Taken:**
- The PC is included (`kit/dm-rules.md:92`).
- A line prints only when someone the secret is about is in the scene.
- Names need no record.
- `knownBy` only grows, because a name dropped by an edit is more likely a slip than forgetting.
- The file sits in `story/`.
- The check delivers the line as context, not through a runner change.

**Left for the maintainer:**
1. **Phase A first, with the brief split in phase B.** I recommend this, because only phase A can be tested by a fork.
   If moment 3 still fails with the line in front of DMC, phase B is not worth its cost.
2. **The name "secrets".** Many entries are backstory, not hidden. I recommend "secrets", the word the sheets and
   `dm-notes.md` already use.
