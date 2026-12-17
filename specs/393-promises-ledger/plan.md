# Plan 393: open-ended promises in a ledger the hook prints by who is present

Issue #387 (part of #238).

## Goal and done line

Canon's **Prices, debts and promises** keeps prices and what is coming due. Promises with no end move to `story/promises.json`, which the resume does not read. The prompt hook prints a promise once per log part when a non-PC person, or a place or thing, it is about is in the scene. A sequel sorts the closed campaign's promises into the two places instead of copying the section word for word. The player gains a shorter resume and promises that come back when their people do (Core 2).

Done when:
1. `dmc size candles-under-riverhold` on a migrated copy shows canon smaller; the section's bytes are posted on #387 against 13,364.
2. Tests: an entry prints once per log part when one of its non-PC people or places is in the scene, with no word of the promise in the message, including on a later prompt when the cap held it back.
3. `dmc campaign sequel --start` copies the closed campaign's ledger, own-scene sources gaining its folder name.
4. The sequel import text names no word-for-word copy of the section.

From the issue, dropped: the `due` field (the ledger holds only open-ended promises) and posting the ledger's size (the resume does not read it; the hook's cap bounds it).

## Changes

**Code**
- `src/Dmc.Cli/Retrieval/Promises.cs` (new), shaped like `Secrets.cs`: `Label`, `PathIn`, `Read`, `Parse` (an object with a `promises` list; each entry `text`, `about` (at least one name), `source`), and `About`: entries whose `about` means someone in the scene who is not a PC, or names a place or thing found as a whole word in the scene's text. It reuses `Secrets.Means` (`Secrets.cs:136`, made internal) and the place match of `Secrets.NotKnownBy` (`Secrets.cs:128-130`). A PC is a record whose `Sheet` is `pc-*` (`RecordSheet.cs:31`, `RecordModel.cs:72`); a PC record without one is not excluded, so the rule's home (below) also says `about` never names the PC.
- `RowsReminder.cs`: `For` reads the ledger beside the secrets (`:66`). `Lines` (`:131`) adds, after the header block (`:180-186`) and outside its `if`, one line per matched entry, `- Promise: <text> (<source>)`, skipping lines already printed in the log part, within what the cap leaves. They need no header, so they print on prompts where no block is due. `Shown` (`:290`) collects lines starting `- Promise: ` as it collects word lines.
- `RecordEdit.cs:75-82`: the edit hook refuses a `story/promises.json` that does not `Parse`, as it does place records (`:80-82`).
- `RecallScope.cs:147-149`: the start campaign's ledger is searched as canon, in a one-line-per-entry print, as place records are. Linked campaigns' ledgers are not: `--start` already copied them into the sequel's.
- `SequelDigest.cs`: `--start` copies the closed `story/promises.json` when the sequel's is empty, prefixing own-scene sources with the folder name, as `CopyMinor` does (`:294`, `:303-312`).
- `MigrationChecks.cs:54`: check `promises-in-place`: the ledger exists and reads, and canon's § Prices comment is the template's (as `PlacesInPlace`, `:683`).

**Kit** (each rule's home named)
- `kit/templates/campaign/story/promises.json` (new): `{ "promises": [] }`. `dmc-new-campaign` copies `templates/campaign/` already (`SKILL.md:14`).
- `kit/templates/campaign/story/canon.md:29`: the section holds prices and what is coming due; promises with no end go to `story/promises.json`.
- `kit/skills/dmc-character-sheet-update/records-format.md`, a § Promises after § Secrets (`:93-114`): **home of the ledger's rules**: what goes in (no end, or due far off), `about` names the other side, never the PC, a kept promise is removed, one coming due moves to canon, sources as `sN.M` or `<folder> sN.M`.
- `kit/dm-rules.md:71`: "a promise" becomes "a promise (one with no end: `story/promises.json`)".
- `dmc-campaign-full-save/SKILL.md:38`: pruning the section also moves a promise with no end to the ledger, and an event or lore line to its section.
- `dmc-new-campaign/SKILL.md:54`: the canon part copies Rulings and sorts the section: coming due as one short line in canon; open-ended appended to the ledger `--start` filled, skipping one already there; settled lines and non-promises left to the digest.
- `dmc-close-campaign/SKILL.md:37-38`: an open-ended promise goes to the ledger.

## Simpler way considered

A Markdown `story/promises.md` searched by recall and the canon reminder: no new code. decisions.md:152 says the section is always read because a search by scene names "would miss a house ruling or a debt that the current scene does not mention". The ledger matches people by who is present, which needs no word of the promise; places and things still match by word (`Secrets.cs:130`), as secrets do.

Not done: adding the ledger to the digest's accounted sources (`SequelDigest.cs:653-670`). `--start` carries it whole and recall searches it, so digest units would add accounting with no new reader.

## Cost (Development 1)

Estimates; the build measures each.
- `kit/dm-rules.md`: about +45 bytes. It is at its cap (31,734, `ToolkitTests.cs:1449`); the cap rises to the new size with a plan-393 note.
- `records-format.md` about +700; `dmc-campaign-full-save` +120; `dmc-new-campaign` +200; `dmc-close-campaign` +40; canon template +60.
- Resume on Candles Under Riverhold: the section is 13,364 bytes (measured 2026-12-15). Sorting its 43 lines by hand gives about 8 coming due or prices, about 2 KB; about −11 KB, −2.8k tokens a resume. The build posts `dmc size` before and after.
- The hook: each entry at most once per log part, within the existing 2,400-byte cap (`RowsReminder.cs:24`). Candles would hold about 25 entries, about 3.5 KB (estimate), printed over several prompts.

No new install or update step: the binary and kit ship through `dmc update` as now (Development 3).

## Migration (Development 2)

`kit/migrations/019-promises-ledger.md`, standard 19, touches `story/canon.md`, `story/promises.json`; drops `[settled]`; check `promises-in-place`. Steps: skip if done; move each open-ended promise to the ledger (accounted `reworded`, as 017 does, `017-place-records.md:40`, anchored on a stretch with no quotation mark, since JSON escapes it, `CampaignVerifier.cs:306-310`); shorten each coming-due line; move events and lore to their sections; delete a paid debt or kept promise (`canon.md:29` already says to), declared under `## Declared drops` as `settled` (`MigrationFile.cs:121-124`); update the comment. A campaign with none writes an empty ledger.

## Tests and documents

- `PromisesTests`: parse, refusals, `About` (person, place word, PC excluded, nothing matched).
- `RowsReminderTests`: once per part across two scene keys; printed on a later prompt with no block due; never crowds out a block.
- Edit hook refusal; recall finds an entry; `--start` copy, prefix, and a filled sequel ledger kept; the new migration check; `ToolkitTests` for texts and the cap.
- Docs: `.docs/campaign-files.md` (a ledger row; the canon row; `:149`, `:314`), `.docs/user-guide.md:88` (player wording), `.docs/dmc-reference.md` (hook output, `--start`), `.docs/decisions.md` (an entry; amends the spec 013 reason), `.docs/roadmap.md`, `ReadSet.cs:44-47`'s comment.

## Decisions taken

- The ledger mirrors `secrets.json`: one shape to learn, and its matching code exists.
- Lines print for the scene, once per log part, outside the header: a companion's promise would otherwise print at every scene change, or never once the cap filled.
- The PC never triggers a print: the PC is in every scene.
- Prices stay in canon: no one's presence signals shopping.

## Left for the maintainer

- **Lore lines in the section** (Highharvestide's "The tower relit" and others). Recommend the migration moves them to Timeline or History and lore, not the ledger: they are events, not promises.
