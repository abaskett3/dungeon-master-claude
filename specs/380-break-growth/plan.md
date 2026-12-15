# Plan 380: the break offer fires on growth since the resume, set by the player (#384)

## Goal and done line

The break line measures only what play added since the resume, by an amount the player sets, or never. Done when:

1. The first band is the baseline plus the player's growth (default 150,000), with no fixed floor, then every 50,000 as now. A test: baseline 131,000 (Highharvestide s16; derived from the 171k band the feedback entry quotes) gives no line at 270,000 and a line at 281,000.
2. A `Break offer` line in `adventures/player-options.md`, or in the campaign's own file (which wins), sets the growth (`100k`, `300k`) or turns it off (`off`, `never`, `none`). Tests cover each value, a missing line and an unreadable value (the default).
3. Off prints no break line, and the hook's other parts are unchanged (a test).
4. The documents below say the new rule.

## The changes

- `src/Dmc.Cli/ContextCheck/BreakReminder.cs`
  - `Threshold` (`:12`) and `Margin` (`:15`) go, and `DefaultGrowth = 150000` replaces them. `Band` (`:21`) stays.
  - `FirstBand(baseline)` (`:26`) becomes `FirstBand(baseline, growth) => Math.Max(0, baseline) + growth`. An unknown baseline (0) gives 150,000 at the default, today's floor.
  - `BandOf` (`:32`) takes `long growth`. `For` (`:46`) takes `long? growth`, where null (off) returns "". The command already skips `BandOf` when the line is empty (`ContextCheckCommand.cs:73`).
  - `For`'s line gains a sentence: " If the player asks to change these offers, set the player options' Break offer line: a size such as 150k, or off." (114 bytes; PR #388's review made it conditional).
  - New `GrowthOf(string input, string? projectFolder)`, shaped like the other reminders' entry points (`CanonReminder.For`, `CanonReminder.cs:44-50`). It finds the folder the same way and the active campaign with `CanonReminder.ActiveCampaign` (`:138`). It reads that campaign's `player-options.md`, then `adventures/player-options.md`, and takes the first line that, trimmed, starts `- **Break offer**:` (case-insensitive, as `CampaignLinks.cs:657-658` reads its lines). On the value, the text before `<!--`:
    - The first `<n>k` (n from 1 to 10,000) means n × 1,000.
    - Else `off`, `never` or `none` mean null.
    - A campaign line saying neither leaves the general file's. Anything else means the default, as does a missing folder, file or line.
- `src/Dmc.Cli/Commands/ContextCheckCommand.cs:70-74`: `long? growth = Quietly(() => BreakReminder.GrowthOf(input, project), (long?)BreakReminder.DefaultGrowth)`, passed to `For` and `BandOf`. A bad file never costs the line (`Quietly`, `:119`). The class summary (`:9-12`) is updated.
- `src/Dmc.Cli/ContextCheck/TranscriptReader.cs:61-64`: doc comment only (a skipped record leaves the baseline at 0, so the first band is the growth alone). The rule doesn't change.
- `kit/templates/player-options.md`, § Talking with DMC (`:16`), after "Recap at session start" (`:23`): `- **Break offer**: once the conversation has grown 150k past where the resume left it <!-- or: another size, such as 100k or 300k, or off -->`.

The folder lookup copies `RowsReminder.cs:50` (also `PlaceReminder.cs:38`, `SheetReminder.cs:97`, `RecordEdit.cs:42`); a shared helper is a refactor this change doesn't need.

## The simpler way considered

- A fixed size the player sets: simpler, but it brings back #35 (a large resume sits past it on turn one). The maintainer chose growth on #384's card.
- DMC reads the option and ignores the note: text in `kit/dm-rules.md` paid every turn, and a model obeying a size it can't see. Rejected.
- Removing the offer: rejected (#384, "Why", last point).

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes; § Breaks (`:201`) already says "grown well past what the resume loaded".
- Skills: 0 bytes.
- `kit/templates/player-options.md`: +142 bytes with the line end, 56 tokens (`Measurement.Tokens`, `src/Dmc.Cli/Size/Measurement.cs:148`). It's read whole at each resume (`src/Dmc.Cli/Size/ReadSet.cs:157`). Existing folders keep their own file and pay nothing.
- Hook output: +114 bytes on the break line. The line prints before every player message from the band's start until a reply offers the break (`ContextCheckCommand.cs:71-75`), and it counts first against the 9,500-byte cap (`:83`). Canon and the sheet lines get 114 bytes less then.
- Play: the default fires later than today for any baseline above 0 (s16: 281k, not 171k), so calls in between re-read up to about 110k more cached tokens, about $0.02 a call at Opus 5.5's $0.20 per million cache reads (unverified live).

## Migration (Development 2), install (Development 3), one home (Development 6)

- **Migration: none.** The line is optional and a missing line gives the default, as with `Map grid` (decisions.md, hex maps: "the `Map grid` line is optional"). The general options file isn't a campaign file, and no migration in `kit/migrations/` touches it. The break line names the setting and its values, so DMC can write it correctly when the player asks.
- **Install and update** gain no step.
- **One home.** The accepted values live in `.docs/dmc-reference.md` § context-check. The template's comment and the break line only show examples.

## Tests and documents

- `tests/Dmc.Tests/ContextCheck/ContextCheckTests.cs`:
  - Rewrite `:89-122` (threshold, bands, first band) for baseline + growth, unknown baseline, off, and a custom growth.
  - Update `ABaselineAbove150kMovesTheFirstBandUp` (`:403`) and `ATypedResumeGetsNoBreakLineAt154k` (`:424`).
  - Add `GrowthOf` tests: campaign over global, off/never/none, `300k`, `0k`, junk, a missing file, no active campaign, spaces and case.
- `tests/Dmc.Tests/ContextCheck/ContextCheckContract.cs`:
  - The expected lines at `:94-109` and `:138-145`.
  - `AnOfferInTheBandSpendsItsLine` (`:130`) and its neighbours (`:136`, `:142`): raise the sizes into the new bands so they still test something.
  - `:153`, `:172` and `:176` use 160k to 175k over a 90k baseline: raise them past 240k.
- `tests/Dmc.Tests/TokenCost/OutputBytesTests.cs:66` and `tests/Dmc.Tests/Toolkit/ToolkitTests.cs:382-403`: the line's words, and the hook log's size grows from 163,400 to 181,400 ("since 181k").
- `dmc size` tests copy the template (`SizeFixtures.cs:47-49`); the review found no hard-coded totals there.
- Documents:
  - `.docs/dmc-reference.md:1047-1066` § context-check: the rule, the example, the setting and its values.
  - `.docs/user-guide.md:187`: 150k of growth by default, how to change it or turn it off, and "never before 150,000" goes.
  - `.docs/architecture.md:71` states the old rule.
  - `.docs/campaign-files.md:75` names the break offer among what the general options file holds.
  - `.docs/decisions.md`: a new entry, plus amendment notes on `:142` (the floor) and `:799` (#181 FR-020's margin).
  - `.docs/roadmap.md`: a row for #384.

## Decisions taken

- **Growth since the resume, player-set, no floor, default 150k.** The maintainer chose this on #384's card, 2026-12-14.
- **The label `Break offer`, in § Talking with DMC.** A campaign overrides it like any line (`kit/templates/campaign/player-options.md:37-41`).
- **Values are `<n>k` or off/never/none.** Anything else, `0k` included, gives the default, so a mistyped value never silences the offer.
- **Later bands stay 50k apart**, not player-set (decisions.md:799).

## Decisions left for the maintainer

These depart from #384's done-when, drafted before the code was read:

1. **No migration** (item 2 asked for one). I recommend none: the line is optional and the default is the chosen behaviour, the same reasoning as `Map grid`.
2. **No new baseline rule** (item 3). I recommend leaving the rule alone. At 150k growth, a whole-file load after the resume stays under the first band. #383 estimates that load at about 90k to 100k (unverified for s16, whose log isn't here). At a player-set `100k`, though, the offer could come soon after such a load. #383, which moves the full load into the resume, removes the case.
3. **No text in `kit/dm-rules.md`** (item 4). I recommend none: dmc applies the setting and the break line names it; text there is paid every turn.
