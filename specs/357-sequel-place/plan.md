# Plan 357: `dmc` copies a sequel's lines, the model only places them (issue #198, option A)

## Goal and done line

Each part of a sequel's import retypes the lines it copies, so the first scene waits hours; the maintainer chose option A (#198, 2026-11-14). The maintainer's live import (2026-12-05, 98 sessions, 17 parts; its `import/progress.md` and digest):
- 1,945 of 2,317 non-heading digest lines (664 of 824 KB) copy a source line exactly. 372 (160 KB) are model-written, mostly log syntheses of several bullets (`people-21.md` against `session-087.md`).
- Parts 3 to 9 noted about 49 whole-subject moves for size.
- From last-write times (inferred): parts 1 to 9 about 86 min, log parts 10 to 17 about 53. Tokens per part: unverified.

Done:
1. `dmc campaign sequel NAME --place FILE` copies each addressed line from the closing backup under its subject, each file holding whole subjects under the cap (bar one subject alone over it, which `--check` reports). The result passes `--check`.
2. In § 1c, no part edits a digest file.
3. A rehearsal passes `--check` and the sample, its parts' output tokens and wall time under half the Sonnet baseline (0.59M, 73 min, #198).

## Changes

Bare line numbers are `SequelDigest.cs`'s.

- **`src/Dmc.Cli/Campaign/SequelPlacement.cs`** (new, `Place(root, sequel, file)`). `SequelDigest.Open` (`:124`) refuses a closed sequel (`:129-130`); it also refuses with no `index.md`. FILE is relative to the sequel's folder (`import/part-<N>.tsv`). Tab-separated lines:
  - `<path>:<n>[-<m>]`, a kind (`people`, `places`, `factions`, `items`, `world`, `secrets`), a heading, and for `secrets` an outcome, written ` Outcome: <o>`. The path is an accounted source (`Sources`, `:493`) in closing-backup numbers. Units are worded as now (`ContentUnits.Lines`, `SectionUnits` `:590`, `RecordUnits` `:543`) and written `- <unit>`, which `IsCopied` (`:423`) counts. A range's headings are written `### <unit>`: `Normalise` strips the hashes (`ContentUnits.cs:90-91`) and `heading twice:` sees only `## ` (`Measurement.cs:271`).
  - `text`, a kind, a heading, one line (and an outcome for `secrets`).
  - A secret under 20 characters is not copied once its outcome follows (`CampaignVerifier.cs:38`, `Holds` `:432-434`), so it goes as `text`, accounted `merged`.
  - `Units`' path switch (`:370`) becomes a shared helper, as `Units` keeps each text once (`:365`, `:379`).
- **Validation first.** Unknown path or line, a heading address, bad kind, empty heading, missing or misplaced outcome: each prints `refused: <line N>: <reason>` (at most 40), then exit 1, `place refused: N lines`, as `--check` fails (`Commands/CampaignCommand.cs:396-418`). Nothing is written.
- **Skip.** A line the subject's own section (heading case-blind, same kind) already holds (`Holds`, `:432`) is skipped and counted: a rerun changes nothing, and a fact two sheets share (`**Race**: human`, `:560-561`) goes under both.
- **Size.** Headings match case-blind (`HeadingProblems`, `:783-801`), keeping the first spelling. A kind's files go by number (`people.md`, `people-2.md`, … `people-10.md`), not name order (`DigestFiles`, `:401`). Lines go at the end of their section; a new subject goes in the last file. A section that would take its file past `Budgets.NearCapTokens` (`Size/Budgets.cs:83`, measured as `:330-334`) moves to the last file or a new `kind-N.md`. One alone over the cap gets its own file, and `too large:` (`:333-334`) sends it back to the model at step 4. So files keep whole subjects (`kit/skills/dmc-new-campaign/SKILL.md:47`, `.docs/campaign-files.md:281`). `secrets-2.md` stays DM-only (`Retrieval/LineUnits.cs:34`). A new file opens `# <Kind> of <closed>`.
- **Output.** `placed <digest>: N lines (C copied, T written, S already there)`, then `new:` and `moved:` lines, at most 40.
- **Only adds.** The DM moves a misplaced line with Edit at step 4 or 5, which are not parts.
- **`src/Dmc.Cli/Campaign/CampaignArguments.cs`.** `SequelForm.Place` (`:66-79`); `--place` with a value (`:125`); `SequelOf` (`:239-259`, called `:212-213`), `NeedForm` (`:106`); `SequelRequest.File` (`:81-86`).
- **`src/Dmc.Cli/Commands/CampaignCommand.cs`.** A `Place` case (`:396`); usage (`:40-43`), "Only --start writes" (`:86`), options (`:103-104`), summary (`:10`).
- **`SequelDigest.cs:49-57`**: names `--place` as a writer.
- **`kit/skills/dmc-new-campaign/SKILL.md` § 1c.**
  - Step 3 loses the lookup sentence (191 bytes), the `too large:` sentence (215) and `:47`'s `people-2` clause (117). New (172): "It writes no digest file: it writes `import/part-<N>.tsv` and runs `dmc campaign sequel <folder> --place import/part-<N>.tsv`, fixing each `refused:` line until it passes."
  - Bullets say "placed"; a log-only fact, merged or cut line is `text`. Part 1's secrets use kind `secrets`; step 5 fixes with `--place`.
  - The format's one home is `.docs/dmc-reference.md`; the help points to it. A DMC folder has no `.docs/` (`.docs/architecture.md:58`), so the help line also names the columns, and § 1c points to the help (`dmc campaign --help`). (Corrected in the build: § 1c pointing to `.docs/` would name a file the part cannot read.)

## Simpler ways considered (Development 8)

- **Option B (no sorting).** Lookup loses one section per subject; superseded lines stay.
- **No `text` lines.** Log facts by Edit: finding files and the cap again.
- **No size handling.** Live, about 49 moves.
- **`(continued N)` sections.** `Lookup.FindSection` matches exactly first (`Retrieval/Lookup.cs:110-112`), so lookup misses them.
- **Not built:** name matching; parallel parts; unit ids as addresses.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes.
- `dmc-new-campaign`: about −250 bytes when it loads (estimate; removals measured).
- `dmc size`: unchanged. Resume names neither `digests/` nor `import/`; recall skips `import/` (`Retrieval/LookupSource.cs:125`, `RecallScope.cs:123`). No install step.
- Expected saving (estimate): about 1,945 placement lines × ~45 bytes ≈ 88 KB written, against 664 KB retyped today.

## Migration (Development 2)

None. `Format: 1`, `--check`, `--list`, `--sample` and the accounting stay, so a hand-built digest still passes. An import in progress goes on: `--place` adds to hand-written files, keeping what is above their first heading. `import/part-N.tsv` is a record nothing reads.

## Tests and documents

- Library (`SequelPlacementTests.cs`): line; range with `###` heading; record unit; `text`; outcome; case-blind heading; shared fact; `people-10.md` after `people-2.md`; move at the cap; oversize subject then `too large:`; rerun; each refusal writing nothing. Result passes `Check`.
- Contract (`SequelCommandContract.cs`): output, refusal exit 1, usage exit 2, help's five forms (`:233-236`).
- Toolkit (`SequelPromptTests.cs:49`, `:76-80`): new step 3; `--place` in the forms list (`:31`).
- Documents:
  - `.docs/dmc-reference.md` § A sequel's import (`:634`): the format; "Only `--start` writes" and "exactly one of" (`:639-640`).
  - `.docs/campaign-files.md` § A digest: Written by; `secrets.md` row (` Outcome:`, `secrets-2.md`); lookup, moves, `too large:` (`:290-292`).
  - `.docs/architecture.md:111`; `.docs/roadmap.md`.
  - `.docs/decisions.md`: a new entry superseding `:621-627` (marked as `:44` is); a line on `:648`.

## Decisions taken

- **Option A** (maintainer, #198). Opus parts are out of scope.
- **Q1.** One file per part, run by that part, so a refusal returns to who can fix it.
- **Q2.** `path:line` and ranges: Read and `--list` show numbers; ranges cover sheets.
- **Q3.** Log facts are `text`: live log lines are syntheses.
- **Q4.** Placement order; parts run in source order.
- **Q5.** Required outcome column: "each with its outcome" in code.
- **Q6.** Refuse all or nothing; skip what the subject holds. A misspelled heading shows in `new:`.
- **Q7.** Sequential: later parts search what earlier ones placed.
- **Q8.** This plan; 357 follows `specs/356-feedback-traces`.

## Left for the maintainer

1. **Scope.** Retyping only. Log parts (about 53 min) and accounting plus sample (mtimes: `accounting.tsv` 20:51 UTC, sample fixes 21:48-21:51) stay. Recommend a follow-up issue: their cost is reading and judgment.
2. **Rehearsal.** Recommend rerunning the 73-minute baseline import in the test folder.
