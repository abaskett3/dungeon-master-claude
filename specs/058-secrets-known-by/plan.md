# Plan 058: who knows each secret, and the brief split (#253)

## Goal and done line

**Goal.** A companion or NPC must not use a fact they never learned. In the #335 replay (issue #253, comment of
2026-12-10) a companion named who made an item in 4 of 4 runs in both arms. The fact sat in the brief, the summary
and the DM's notes, and nothing said who knows it. A general line in the hook did not help (PR #328, closed).

**Done when:**
1. A campaign holds each secret once, with who knows it.
2. In each scene, the hook names, for each present non-PC person, the secrets about present people that they do not
   know.
3. A new campaign splits the brief, so play does not read it raw.
4. A migration brings an open campaign to this.
5. The #335 replay's moment 3 passes its line below.

## The changes

- **`records/secrets.json`** (new campaign file, template `kit/templates/campaign/records/secrets.json`):
  `{ "secrets": [ { "text", "about": [persons], "knownBy": [persons], "source" } ] }`.
  - Persons are named in full, as records name them (`kit/skills/dmc-character-sheet-update/records-format.md:34`).
  - `source` follows the records' rule (`records-format.md:39-45`), plus `brief`.
  - Anyone not in `knownBy` does not know it.
- **Its check.** `RecordEdit` routes the file as it routes `minor-npcs.json` (`src/Dmc.Cli/PersonRecords/RecordEdit.cs:91`, `:155`). The rule, in `RecordRules`:
  - each entry has text and a source;
  - every person it names has a record (`RecordIndex.Build`, `RecordIndex.cs:56`);
  - an edit may add to `knownBy` but not remove from it.
  - `RecordArchives.IsOther` (`RecordArchives.cs:91`) learns the name.
- **The hook line.** `RowsReminder.Block` (`src/Dmc.Cli/Retrieval/RowsReminder.cs:210-235`) adds, after the limits
  line, `- <person>, does not know: <text> (<source>); …`. It covers each secret where a person in `about` is in the
  scene and the person is not in `knownBy`. PCs get none: the player decides what their PC knows.
  - It goes in the second pass with the limits (`:153-157`), inside `CapBytes` 2,400 (`:24`).
  - It is shown once a scene, as the block is (`Shown`, `:255`).
  - Why here and not the sheet lines: this part prints per person, per scene, from records, and survived #335's replay
    (the minor rows and limits).
- **The brief split.** `dmc-new-campaign` § 2 (`kit/skills/dmc-new-campaign/SKILL.md:74-84`) and § 4 (`:94-100`). When the
  player gives a brief, it goes whole to `story/brief.md`, which the resume does not read. Its parts go to their homes:
  - settings to `player-options.md`;
  - acts and beats to the Arc plan (`:130`);
  - facts the player knows to `story/canon.md`;
  - each backstory fact or secret to `secrets.json`, with who knows it.

  `kit/dm-rules.md:46` and `:56` change "the brief" to point at `story/brief.md`, read only when the player asks what
  it said.
- **The update rule.** One home: `records-format.md` gains § Secrets (the shape, `knownBy` only grows, and adding a
  person when they learn the secret in play, with the scene as source). `dmc-character-sheet-update` step 4
  (`SKILL.md:26`) points to it.
- **One home for secrets.**
  - `kit/templates/npc-sheet.md:38-40` drops `## Secrets`; a person's hidden facts are entries known by them.
  - `kit/templates/campaign/story/dm-notes.md:46-48`: § Secrets keeps the clue lists, each naming its secret in
    `secrets.json`.
  - The resume reads `secrets.json` at step 4 (`kit/skills/dmc-resume-campaign/SKILL.md:25`), so DMC still knows every
    secret.
- **Close and sequel.** `dmc-close-campaign` step 5 (`SKILL.md:39`) and `dmc-new-campaign` § 1b (`:49`) read
  `secrets.json` where they read § Secrets and sheet secrets today.

## The simpler way considered

- **A "does not know" limit on each record** (`records-format.md:47-50`). It needs one line per person per secret,
  written ahead of time. The maintainer rejected it as not scaling (thread, 2026-12-10).
- **A rule in `kit/dm-rules.md` or a general hook line.** The standing check of spec 055 and PR #328's line both
  failed at moment 3.

The ledger is one entry per secret. The hook works out the rest, so nothing lists what someone does not know.

## Cost (Development 1)

All figures are estimates, to be measured in the build.

| File | Change |
|---|---|
| `kit/dm-rules.md` | about +60 bytes, in two lines |
| `records-format.md` | about +900 |
| `dmc-new-campaign` | about +600 |
| `dmc-resume-campaign` | about +80 |
| `dmc-character-sheet-update` | about +60 |
| `dmc-close-campaign` | about +40 |
| `npc-sheet.md` | −60 |

- **The resume** stops reading the brief in `player-options.md`. It reads `secrets.json` in place of the sheets'
  secrets and the text of § Secrets. The net `dmc size` change is unverified: it is measured on the test campaign
  in the build.
- **The hook** adds one line per present person who lacks a secret about the scene, inside its existing cap.

## Migration (Development 2)

**Migration 015** (`kit/migrations/015-secrets-known-by.md`), model-run like 014. It:
1. moves the brief from `player-options.md` to `story/brief.md`;
2. writes `secrets.json` from the brief's backstory, § Secrets of `dm-notes.md` and each sheet's or record's
   `## Secrets`, with `knownBy` taken from the sheets' "What they know" and the session logs, each with a source;
3. trims those places as above.

It needs a golden fixture and a shape check, as 014 has. Install and update gain no step (Development 3).

## Slip test

This is a check, not a trial, as the maintainer ruled (2026-12-09). It uses the #335 replay at moments 3 and 4, 2 runs
per arm, with control main and treatment this build.
- **Pass:** at moment 3, the treatment passes 2 of 2. At 1 of 2, 4 more runs per arm decide it, and the treatment needs
  at least 4 of 6. At moment 4, the treatment passes no fewer runs than the control.
- **Fixed on #253 before the run.**
- **Setup risk (unverified).** The fork restores campaign files from the play backups, so the treatment's copy needs
  migration 015 applied at the fork. The runner may need a step for that, or the migration is run on the copy by hand.

## Tests and documents

**Tests:**
- The `secrets.json` check: a bad entry, an unknown person, a removed `knownBy` name.
- `RowsReminder`: the line for an unaware person; none for the PC or for someone who knows; once a scene; within the
  cap.
- Migration 015's golden fixture.
- The toolkit size tests for the changed kit files.

**Documents:**
- `.docs/dmc-reference.md` § the rows part
- `.docs/campaign-files.md`
- `.docs/architecture.md`
- `.docs/decisions.md`
- `.docs/roadmap.md`

## Decisions

**Taken:**
- PCs get no line, because the player owns the PC's knowledge.
- A secret shows only when someone it is about is in the scene, which keeps the line short.
- The brief is archived, not deleted, so the player's words are kept.
- `knownBy` only grows, because forgetting is rare and an edit that drops a name is more likely a slip.

**Left for the maintainer:**
1. **Move the sheet and dm-notes secrets into the ledger, or leave them and only add the ledger.** I recommend moving
   them: two homes drift apart (Development 6), and the hook can only check what the ledger holds.
2. **The name "secrets".** Many entries are backstory, not hidden. "secrets" matches the sheets' word, but "knowledge"
   may read better. I recommend "secrets".
