# Plan 069: a sample line about a third person is no finding when it also names the one it is to

Issue #371. Follows #303 (closed, not planned), #290 (spec 032), #321 (spec 047).

## Goal and done line

`dmc records check` reports `sample-breaks-rows` for Hala's card sample "Unca Shawe! Hawa fwy now! Nytha say no high." (to Shale), though it speaks *to* Shale *about* Tam. The finding has come back after every check since migration 010 (#303's comments of 2026-11-29 and its close-out) and again in play on 2026-12-11. Done when:

1. A `(to X)` sample that holds a word its speaker uses for X gives no "means someone else" finding for its other words. Hala's line passes.
2. A `(to X)` sample with no word the speaker uses for X, and a word the speaker uses only for someone else, is still a finding: "Nytha, fwy now!" (to Shale) is reported.
3. The finding names the speaker as the speaker, not as the one spoken to.

Each is a test (below).

## Changes

1. **`src/Dmc.Cli/PersonRecords/RecordCheck.cs:177-186`**, the `(to X)` branch of `Samples`. Today, for each word in the line, `mine` is the speaker's usage rows for persons other than themselves (`:182`). If none of them is the addressee, that is a finding (`:182-184`). The change: first look for a word in the line that the speaker may use for the addressee. That is either the speaker's usage row for them (`RowKind.Usage`, `src/Dmc.Cli/PersonRecords/RecordModel.cs:9`) or a name row from anyone (`RowKind.Name`, `:12`) whose `never` list leaves the speaker out. If there is one, the line is addressed correctly and the branch adds nothing. Otherwise it reports as today. This is under ten lines, with no new type or method.
   - Hala's word for Shale is her usage row `"Unca Shawe"`, and "Nytha" is her usage row for Tam. Both were checked read-only on the player's campaign (`records/shalefire-stoutheart.json:14`, `records/tam-birch.json:8`). They are not in this repo, so they are unverified here.
   - A name row counts because a name is a word anyone may use. A name a speaker must not say is already a `never` row, and `:172-176` checks that.
   - `Samples` also runs for `records check --draft` (`:147`), so migration 010's draft check changes the same way.
2. **`RecordCheck.cs:184`**, the finding's text. Today it is `to {speaker}, "{word}" means {persons}, not {addressee}`, which reads as if the line were spoken to Hala (#371). It becomes `in {speaker}'s words, "{word}" means {persons}, not {addressee}, whom the line is to`.
3. **`RecordCheck.cs:151-155`**, the summary of `Samples`. It adds the rule from change 1.

The never-list part (`:172-176`) and `sample-stale` (`:187-191`) do not change.

## What it still flags, and what it stops catching

- **Still flagged:** a sample with none of the speaker's words for the listener that names someone else. An example is "Nytha say no high." (to Shale). Nothing in that line shows who it is to. The fix is to name the listener in the line. A `(to X; of Y)` marker (#371, option B) is a later change, if such lines turn out to be common.
- **No longer caught:** a line that names the listener correctly and also miscalls them, for example "Mam, look, Cap!" (to Hessa Kettering). From the text alone, the check cannot tell this apart from Hala's line. It is an accepted limit, recorded in the decision.

## What the player gains (Core 2)

The records check stops sending a DMC session after a false alarm, and DMC stops editing the player's records to quiet it (2026-12-11: `(to Shale, of Tam)`). A good sample line that sets a speaker's word for the listener next to their word for someone else stays as written. That pairing teaches DMC whom each word is for. The slip the check exists for, calling the listener by someone else's word, is still caught.

## Simpler way considered (Development 8)

- **Rewrite Hala's line.** No code, but it hides the bug for one line, and the player chose this line.
- **Drop the "means someone else" half of the check.** It is less code, but it would stop catching "Nytha, fwy now!" (to Shale), and Kibil really calls Shale "Nytha" (`records/shalefire-stoutheart.json:12`). That makes it an easy slip.
- **A `(to X; of Y)` marker.** It changes the voice-note shape in two templates, a skill and `campaign-files.md`, and needs a migration note. It also depends on DMC remembering to write it. Change 1 is smaller and needs nothing from the campaign files.

## Cost (Development 1)

0 bytes, and no kit file changes. `kit/dm-rules.md`, the skills and the templates are untouched, and `dmc size` is unchanged. Each finding of this kind grows by about 20 bytes, and it is printed only by `records check`. No file holds new state (Core 1).

## Migration (Development 2)

None. No campaign-file shape changes, and `(to X)` is unchanged. The record edit made in play on 2026-12-11 (`(to Shale, of Tam)`) is the player's data. It is not reverted by any migration, and it is not in the player's DMC folder copy that was read (`D:\Claude\dmc`, where Hala's card sample is now "Kibiw! Kibiw, come see!" (to Kibil)). Install and `dmc update` gain no step (Development 3).

## Tests

In `tests/Dmc.Tests/PersonRecords/RecordCheckTests.cs`, next to `ASpeakersWordForThemselvesInASampleIsNoFinding` (`:194`), each on the existing fixture (`RecordFixtures.cs`). There, Pim says "Mam" for Hessa (`:28`) and "Auntie Ilvane" and "Cap" for Ilvane (`:50`, `:52`):

1. `ASampleAboutSomeoneElseThatNamesItsListenerIsNoFinding`: "Mam, Cap says look at the fish!" (to Hessa Kettering) gives no finding that names "Cap" (done line 1, Hala's shape). It fails on today's code.
2. `ANameTheSpeakerMayUseClearsASample`: "Hessa, Cap says look!" (to Hessa Kettering) gives no finding that names "Cap". It uses the fixture's name row `Hessa` (`RecordFixtures.cs:27`).
3. `ASampleThatCallsItsListenerBySomeoneElsesWordIsAFinding`: "Cap, look at the fish!" (to Hessa Kettering) has the finding (`CollectionAssert.Contains`: the fixture always gives `sample-stale` for Ilvane too, `RecordsCommandContract.cs:58`) `sample-breaks-rows: character-sheets/npc-pim-kettering.md:5: in Pim Kettering's words, "Cap" means Ilvane Vell, not Hessa Kettering, whom the line is to` (done lines 2 and 3). No test covers this branch today: `grep -rn "means" tests/Dmc.Tests/PersonRecords/RecordCheckTests.cs` finds none, and the contract's check list (`RecordsCommandContract.cs:53-60`) has only the never-list finding.
4. After PR 375's review: `ANameTheSpeakerNeverSaysDoesNotClearASample` and `TheSpeakersWordForSomeoneElseDoesNotClearASampleAsTheListenersName`.

The full suite runs on CI. These are unit tests with no tool to skip (Development 7).

## Documents

- `.docs/dmc-reference.md:876` (`records check`): "or that means someone else to them" gains "when the line has none of the speaker's words for the one it is to".
- `.docs/decisions.md`: a new entry, "A sample line about a third person names its listener (issue #371, plan 069)", with the reason and what was rejected.
- `.docs/roadmap.md`: a row for #371.
- `specs/032-who-calls-whom/data-model.md:86` and `spec.md:265` stay as a record, per `.docs/development.md:167`.
- No kit file states this rule (`kit/skills/dmc-character-sheet-update/SKILL.md:27`, `kit/migrations/010-who-calls-whom.md`), so none changes.
- XML doc comments on the changed method and both tests.

## Decisions taken

- **A line is cleared by the speaker's usage word for the listener, or by a name row the speaker is not barred from.** The `never` list is how the records already mark a name a speaker must not say (review finding).
- **The finding keeps its class name** `sample-breaks-rows`, so nothing that reads the class changes. Only its text changes.
- **Leave the 2026-12-11 edit alone.** It is the player's data, and the copy read no longer has that line.

## Left for the maintainer

None. The maintainer agreed to option A in the project thread on 2026-12-11. It changes no campaign files, reverses no ruling and costs nothing. Its limits are listed above.

Branch: this cloud session must work on `claude/project-thread-gwlhec`, so the plan is there and not on `069-sample-third-person` (`.docs/development.md:163`).
