# Plan 384: the Stop hook checks names and pronouns in DMC's reply; every carried-over person gets a row (#382)

## Goal and done line

The player gains (Core 2): a wrong pronoun, or another speaker's word for a person, is corrected in the same turn, before the player has to say "ooc hess is a girl". Done when:
- `dmc redraw` (the Stop hook) reports, with one line and exit 2, a known speaker's quote that positive evidence says misnames someone (Kibil's "Not Nytha Tam", s9), and, as the gate passed, a subject he or she of the other set (Pip's "he says he saw", s4; Dray's "he's not to mention", s1). Built: s2's "whoever's with him" and Rowan's "his" are out of reach (object and possessive forms gave ~250 false reports).
- Every record and minor row has `pronouns` (migration 018).
- A sequel's import gives a row to each person not carried; `--check` names a sheet person with none.
- The PR says `Part of #382`; after 5 sessions a comment counts pronoun and name-form `Slip:` lines and closes the issue.

Evidence: #382; the player's `feedback/2026-11-17-npc-line-uses-wrong-name-…:28` (the hook had shown "Unk-ul Tam"); Tam's rows (Kibil "Unk-ul Tam", Hala "Nytha"; Kibil's "Nytha" is Shale).

## Changes

1. **Pronouns:** a top-level `pronouns` key on a record (`RecordFiles.cs:16`), not a fact, so a rows-only record does not become a sheet (`RecordModel.cs:90`, `RecordRules.cs:88`); and on a minor row (`RecordArchives.cs:33,79,151`), printed in the table (`:66`) and by the hook (`SheetReminder.cs:166`). `RecordRules.Notes` (`:259`) notes one missing. `records-format.md:129-142` says so.
2. **The check**, new `src/Dmc.Cli/PersonRecords/ReplyCheck.cs`, `Findings(campaignFolder, reply)` (built: the folder from `MapRedraw.CampaignFolder`), from the active campaign's own records and minor table. A person is named by their full name, a `name` row, or the first or last word of either, whole and with case (as `ReadSet.cs:422`); a word several people share goes to the one on the Present line, else nowhere. The reply is cut into paragraphs, each into quotes and narration; no window crosses between them.
   - **Name form**, positive evidence only (as `RecordCheck.cs:176-190`): in a quote whose speaker is known (built: a name by a speech verb after it, else the name starting the narration's last sentence before it, else the speaker of the quote before when the narration names no one) and is not the PC, a word (case kept) is reported when a row of it lists the speaker under `never` and the speaker has no usage row of it, or when the next word names person P and the speaker's own usage row gives the word for someone else and none for P.
   - **Pronoun** (built, narrowed by the gate): a sentence naming exactly one person (a name spoken to, in a quote, is dropped), whose first he or she after the name is of another set. Skipped when a pronoun of that set comes before the name, or one of the person's own set is in the sentence; when the paragraph before it (in a quote, the quote before it) names a person of that set; or when it holds another capitalised word not at a sentence start or after "the", or a role noun (man, woman, lad, father, lord, guard, dragon, dog and the like).
   - Anything unsure is skipped; a failure is swallowed.
3. **`RedrawCommand.Run`** (`RedrawCommand.cs:59-82`), before its `path is null` return (`:61-64`): findings on the hook's `last_assistant_message` print `dmc redraw: check your last reply: <up to 3>. If a line is wrong, give the player the corrected line now; if it is right, end your turn without a word.` (with a map refusal's line when both), exit 2, unless `stop_hook_active`. No field, no check. **Unverified:** whether the field holds text written before a tool call; DMC writes after its tool calls (`decisions.md:182`); a test turn settles it.
4. **Sequel import.** `dmc-new-campaign/SKILL.md:53`: the part that writes a person's digest heading writes their short row (name, role, pronouns, where, met, source) unless they are carried or have one, and fills `pronouns` on rows `CopyMinor` copied (`SequelDigest.cs:312`). `SequelDigest.Check` (`:394`): `no-row: <title>` for each person sheet (`RecordFiles.IsPersonSheet`, `RecordFiles.cs:69`) or sheet record (`HoldsASheet`, `:634`) in the closing backup, not on Carried (`:540`), with no record or row; `no-pronouns:` for a record or row without them. People with no sheet are the skill's: `dmc` cannot tell a person's heading from a group's.
5. **Migration 018**, `kit/migrations/018-pronouns-and-carried-rows.md`, check `pronouns-filled` (`MigrationChecks.cs:35-56`): pronouns from the files, one question to the player for any left open; in a sequel, a short row for each `## ` heading of `digests/*/people*.md` that is one person, not carried, with no record or row, from the heading's first lines (one search).

## Simpler ways considered

- **A rule in the prompt:** `dm-rules.md:89` says to look first; it failed three times for Hess.
- **A draft tool:** doubles each reply's output; DMC must remember it.
- **The transcript:** the hooks docs (code.claude.com/docs/en/hooks) say to use `last_assistant_message`; issue 74340: the log may lag.
- **Reporting any word no row allows:** rows hold only words that differ (`records-format.md:24`), so Tam's "The Captain's festival" (`session-004.md:46`) would be reported.
- **Records for carried people:** Q1.

## Cost (Development 1)

- `kit/dm-rules.md` 0 bytes. `dmc-new-campaign/SKILL.md` +265 bytes, `records-format.md` +120; migration 018 3,342 bytes, read once.
- Running 018 on Candles: one search of the digests' headings (≈ 21k tokens), Edits for ~65 rows (≈ 6.5k out): ~15 calls (estimate).
- Resume (plan 381 reads `records/` whole): `pronouns` ≈ +8 tokens a record or row; Candles' ~65 rows ≈ +6.5k (estimate: 91 Rorn's Landing and Silver Egg headings less carried, groups, beasts, doubles).
- Stop hook: 0 tokens on a clean reply; a report is one line, one more call over the cached context (130k to 200k) and DMC's fix.
- Install, update, `kit/settings.json` unchanged (Development 3).

## Migration (Development 2)

018, above; `records/` only. Candles under Riverhold, being imported now, gets its rows from 018.

## Tests and documents

- `ReplyCheckTests`: the three slips, with Highharvestide's rows as they are ("Watchman Hess"), and "Hess" resolved by the Present line when a "Young Hess" row exists. Not reported: the right pronoun; two people; another person in the sentence before; a role noun; an unknown name; Kibil's bare "Nytha"; Tam's "Captain"; the PC's line; no speaker.
- **Gate, before the PR:** DMC's replies fed through the check against the Highharvestide copy in `dmc-scratch/`, each report read by hand, the count in the PR; the pronoun part only with no false report. Built: 1,086 Highharvestide replies from its play logs (tuned on), then 177 held out (Rorn's Landing, Silver Egg, `feedback/traces/`): 4 reports, all true, 0 false.
- `RedrawCommand`: exit 2; `stop_hook_active` 0; no field 0; with a map refusal. `SequelDigest` `no-row`, `no-pronouns`; `pronouns` parsed; golden fixture `migrations/018/`; a live run (`development.md:204-214`; built: not possible, `claude` cannot sign in in the build container).
- Docs: `.docs/dmc-reference.md` § redraw, § A sequel's import, § records; `campaign-files.md`; `architecture.md`; `decisions.md`; `roadmap.md`. XML docs on every new and changed member.

## Decisions taken

- A Stop hook inside `dmc redraw`, one process.
- Positive evidence only for names, he and she words only for pronouns, anything unsure skipped: a false report costs a call over the whole context and teaches DMC to ignore the check.
- Pronouns come from the active campaign's own records and rows only.
- A right line after a report gets no word to the player: a note on a non-error is noise.

## Maintainer's rulings (2026-12-14)

1. **Rows, not records, for carried-over people:** plan 381 reads records whole at resume; Rorn's Landing's 19 person sheets are ≈ 122k tokens, a row ≈ 100.
2. **Every person with a digest heading gets a row** (≈ 65 for Candles, +6.5k a resume): Perrin and Linnet, named in the issue, had no sheet.
