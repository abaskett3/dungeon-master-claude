# Plan 357: `dmc` copies a sequel's lines, the model only places them (issue #198, option A)

## Goal and done line

Each part of a sequel's import retypes the lines it copies, so the player waits hours for the first scene; the maintainer chose option A (#198, 2026-11-14). From the maintainer's live sequel import (2026-12-05, 98 sessions, 17 parts; its `import/progress.md` and digest, read on the device):
- 1,945 of the digest's 2,317 non-heading lines are exact copies of a source line (664 of 824 KB). 372 lines (160 KB) are model-written, mostly from the logs. Log-derived lines stitch quotes from several log bullets (`people-21.md` against `session-087.md`).
- Parts 3 to 9 all moved whole subjects for size, about 49 moves by their own notes, retyping each section.
- Last-write times put parts 1 to 9 at about 86 min and log parts 10 to 17 at about 53 (inferred, unverified per part). Per-part tokens: unverified (transcripts not reachable).

Done:
1. `dmc campaign sequel NAME --place FILE` copies each addressed line from the closing backup under its subject and keeps every digest file under the cap. A digest built this way passes `--check`.
2. In § 1c, no part edits a digest file.
3. A rehearsal import passes `--check` and the sample. Its parts' output tokens and wall time are reported against the Sonnet baseline (0.59M, 73 min, #198), with a target of under half of each.

## Changes

- **`src/Dmc.Cli/Campaign/SequelPlacement.cs`** (new, `Place(root, sequel, file)`). It opens the closed campaign with `SequelDigest.Open` (`SequelDigest.cs:124`), refuses a closed sequel as `Start` does (`:175`), and refuses with no `index.md` (`--start` first). Each TSV line is:
  - `<path>:<n>` or `<path>:<n>-<m>`, a tab, a kind (`people`, `places`, `factions`, `items`, `world`, `secrets`), a tab and a heading, then for `secrets` only a required tab and outcome, appended as ` Outcome: <outcome>`. The path must be an accounted source (`Sources`, `:493`), and its numbers are the closing backup's. A range copies every unit of its lines except headings, which step 4 still drops as `structure`. A unit is worded as now (`ContentUnits.Lines`, `SectionUnits` `:590`, `RecordUnits` `:543`) and written `- <unit>`, so it normalises back to itself and `IsCopied` (`:423`) counts it.
  - `text`, a tab, the kind, a tab, the heading, a tab and one line, written `- <line>`.
  - Units are found per file: `Units`' path switch (`:370`) moves to a helper both use, since `Units` keeps each text once.
- **Validation first, then writes.** Every line is checked before anything is written: an unknown path or line, a heading address, a bad kind, an empty heading, a missing or misplaced outcome. Each prints `refused: <line N>: <reason>` (at most 40), then exit 1, `place refused: N lines`, as `--check` fails (`CampaignCommand.cs:396-418`). A unit or text already in the digest (`Holds`, `:432`) is skipped and counted, so a rerun of the same file changes nothing.
- **Size.** A heading matches case-blind, as `HeadingProblems` does (`:783`), and keeps its first spelling. Lines go at the end of the subject's last section. A new subject goes in the kind's last file. When a file would pass `Budgets.NearCapTokens` (`Size/Budgets.cs:83`), measured as `Check` measures (`:330-334`), the whole section moves to the kind's last file, or to a new `kind-N.md`. A section alone over the cap goes on under `## <heading> (continued N)` in a new file. `secrets` splits the same way, and recall keeps `secrets-2.md` DM-only (`Retrieval/LineUnits.cs:34`). A new file opens `# <Kind> of <closed>`.
- **Output.** `placed <digest>: N lines (C copied, T written, S already there)`, then `new:`, `moved:` and `continued:` lines naming file and heading, at most 40.
- **`CampaignArguments.cs`.** `SequelForm.Place`. `--place` takes a value (`:66`, `:125`, `:239-259`), and `SequelRequest` gains `File`.
- **`CampaignCommand.cs`.** A `Place` case (`:396`). The usage line, the help text "Only --start writes" (`:86`) and the class summary (`:10`).
- **`SequelDigest.cs:49-57`**: the summary names `--place` as a writer.
- **`kit/skills/dmc-new-campaign/SKILL.md` § 1c.**
  - Step 3 (`:46-49`) loses lookup-the-section and move-on-`too large:`. Instead, each part writes `import/part-<N>.tsv` and runs `--place`.
  - The bullets say "placed". A fact only in a log, a merged line or a cut line becomes a `text` line.
  - Part 1's secrets go in with kind `secrets`; step 5's fixes with `--place`. The format's home is `dmc campaign --help` and `dmc-reference.md`; § 1c gives the parts only what they write.

## Simpler ways considered (Development 8)

- **Option B (no sorting).** Lookup loses one section per subject; superseded lines stay in.
- **No `text` lines.** The model would Edit for log facts, so it would have to find each subject's file and track the cap again.
- **No size handling in `dmc`.** Live, about 49 moves.
- **Not built:** name matching that places lines before the model sees them; parallel parts; unit ids as addresses; log lines as addresses (they are syntheses).

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes.
- `dmc-new-campaign`: about +300 bytes (drafted: 1,024 out, 1,307 in), about 75 tokens, paid when the skill loads.
- `dmc size`: unchanged. The resume skill names neither `digests/` nor `import/`, recall skips `import/` (`Retrieval/LookupSource.cs:125`, `RecallScope.cs:123`).
- Install and `dmc update` gain no step.

## Migration (Development 2)

None. The digest's format (`Format: 1`), `--check`, `--list`, `--sample` and the accounting stay the same, so a digest built by hand still passes. An import in progress goes on under the new § 1c: `--place` adds to files written by hand and keeps what is above their first heading. `import/part-N.tsv` is a new record file nothing reads.

## Tests and documents

- Library tests (`SequelPlacementTests.cs`): a line, a range with a heading inside, a record unit, a `text` line, a secret's outcome, a heading matched case-blind, a move at the cap, a continued section, a rerun that skips everything, and each refusal with nothing written. The result passes `Check`.
- Contract (`SequelCommandContract.cs`): output, exit 1 on a refusal, the argument mistakes (exit 2), and help naming five forms (`:236`).
- Toolkit (`SequelPromptTests.cs:49`, `:76-80`): updated for the new step 3. `--place` joins the forms test (`:28`).
- Documents:
  - `.docs/dmc-reference.md` § A sequel's import (`:639`).
  - `.docs/campaign-files.md` § A digest (Written by).
  - `.docs/architecture.md:111`.
  - `.docs/roadmap.md`.
  - `.docs/decisions.md`: a new entry, plus one line each on "Each part … keeps its files under the cap" and "keeps its parts on Sonnet" (Limits).

## Decisions taken

- **Option A** (maintainer, #198). Running parts on Opus is on hold there and out of scope.
- **Interface (Q1).** One file per part, which runs `--place` itself, so a refusal goes back to the part that can fix it.
- **Addressing (Q2).** `path:line` and ranges only. Read and `--list` show line numbers, and ranges cover whole sheets.
- **Log facts (Q3).** Written by the model as `text`, because live log lines are syntheses.
- **Order (Q4).** Order of placement. Parts run in source order, and many lines carry no single `sN.M`.
- **Secrets (Q5).** A fourth column, required for `secrets`. This enforces "each with its outcome" in code.
- **Mistakes (Q6).** Refuse bad lines all or nothing; skip what is already there, so a rerun is safe. A misspelled heading shows in the `new:` lines.
- **Parallel (Q7).** No: later parts search what earlier ones placed.
- **Scope (Q8).** This plan (Spec Kit is gone).
- **Number.** 357: one more than `specs/356-feedback-traces`.

## Left for the maintainer

1. **Scope.** This fixes retyping only. The log parts (about 53 min live) and accounting plus sample (about an hour) stay as they are. Recommend a follow-up issue for them, since their cost is reading and judgment, not copying.
2. **The rehearsal.** The done line needs a live run in the maintainer's test folder (The Silver Egg into a copy of Rorn's Landing). Recommend that exact rerun, because it has the 73-minute baseline.
