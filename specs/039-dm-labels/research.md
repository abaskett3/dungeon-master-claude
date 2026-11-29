# Research: spec 039, a check for DM labels

## R1. Where the check runs: `PreToolUse`, exit code 2

A `PreToolUse` hook that exits 2 blocks the tool call and Claude Code gives its standard error to the model (Claude Code
hooks reference, as #238 cites it under "What the two analyses found"). The edit never lands, so the diff never reaches
the player. `dmc records edited` is the `PostToolUse` example of the same shape (`src/Dmc.Cli/Commands/RecordsCommand.cs:258-277`):
read the hook's JSON, one line on stderr and exit 2 for a refusal, catch everything else and exit 0. `dmc labels check`
copies that shape. Not verified here: the cloud container runs no project hooks, so the wiring PR's fork test is where
a real refusal is first seen.

## R2. What a label is

The records hold every person DMC has written (spec 032, `src/Dmc.Cli/PersonRecords/RecordModel.cs:58-91`), with
`name` rows for any other names and `usage` rows for the words one speaker uses (`RecordModel.cs:5-18`). The minor table
(`records/minor-npcs.json`, `src/Dmc.Cli/PersonRecords/RecordArchives.cs:33-61`) holds the rest. So a label is a
record's person, a `name` row's word, or a part of a full name, and the same for a minor row's name. A `usage` word
("Mama", "Auntie") is how one person addresses another, not a name the player could learn too early, and #237's two
cases ("Elowen", Sabbe Ruul) are both full names. Titles and common words are never a label alone; the list is the one
the read set and the register share (`src/Dmc.Cli/Size/ReadSet.cs:94-110`). A part must start with a capital and is
matched with it, so a surname that is an ordinary word does not match the word. The match is whole-word and longest
first, as `RecordIndex.WordsIn` matches row words (`src/Dmc.Cli/PersonRecords/RecordIndex.cs:94-117`).

The PC: a record whose `sheet` is a `pc-` file (standard 11, `RecordSheet.IsPc`, `src/Dmc.Cli/PersonRecords/RecordSheet.cs:31`),
or the title of `character-sheets/pc-*.md` before it (`RecordFiles.SheetPerson`, `RecordFiles.cs:81`).

## R3. What "met" is, before #263

`kit/dm-rules.md:81` asks for "names and facts the character has met in play". The files hold that only in part:

1. A `usage` row from the PC says the PC calls that person by that word, with a source. This is the met fact for a name.
2. The PC's own sheet or record names the people of the PC's life (a backstory's family). Only the record's names,
   facts and list entries count, never a row's speaker: an NPC who calls the PC "kid" has not given their own name by
   that (code review of PR #309). The PCs are the active campaign's (`LabelSet.Build`); an earlier campaign's PC is a
   person the new PC may not have met.
3. The player's own messages: a name the player typed is known to the player. `RecordEdit.PlayerMessages` already reads
   them from the hook's log (`src/Dmc.Cli/PersonRecords/RecordEdit.cs:378-411`).
4. Quoted speech: an NPC tells the PC a name in dialogue, which DMC writes in double quotes; the session-log template
   asks for lines worth remembering "quoted exactly" (`kit/templates/session-log.md`). Narration outside quotes is left
   out on purpose: a name in narration before the PC learns it is itself the slip.

Not used: the Present lines (who was there, not whose name the PC knows) and the minor table's "First met" column (when
the person first appeared). Not verified: how often the PC learned a name in narration only. Each such name is a false
flag, which the trial counts.

## R4. The backtest's state

`slip-test labels` uses today's records for every past edit: the records began with migration 010 (spec 032), after most
of the logs. A person added later has no label then, which can only lose flags (a miss), and a row from the PC added
later meets a name too early (a miss too). The session logs count only when their "Played on" day is before the edit's,
so a quotation written later does not meet a name early; a log with no such day counts, as it does for the hook, and
`summary.txt` counts them. The active campaign at the time is not logged, so the backtest checks every campaign with
records and counts each campaign's edits apart; a campaign closed today was open when it was played, so it is not
left out. A Write's old text is the `originalFile` Claude Code logs with
the tool's result (`toolUseResult`, as `RecordEdit.OriginalFile` reads it, `RecordEdit.cs:220-223`); a Write with none
is checked as all new and counted apart. Not verified: that every Claude Code version in the logs writes
`originalFile` for a Write.

## R5. One check for the hook and the backtest

The backtest must try the code the hook runs. `slip-test` gains a project reference to `dmc` and `dmc` gives it its
internals (`InternalsVisibleTo`), as it does the tests (`src/Dmc.Cli/Dmc.Cli.csproj`). `dmc` is marked for Windows and
Linux (`src/Dmc.Cli/SupportedPlatforms.cs`), so `slip-test` links the same file, as the tests project does
(`tests/Dmc.Tests/Dmc.Tests.csproj:33`). `slip-test` is never published (`src/Dmc.SlipTest/Dmc.SlipTest.csproj`), so
nothing reaches players.

## R6. Which play sessions are held out

#258 asks for sessions the check was not built from. This check was built from no session: only from the two cases
#237 names. #237's own check was backtested on the logs up to 2026-11-17. The trial counts ordinary play sessions that
started on or after 2026-11-18 and reports the earlier ones apart. Background sessions are left out, as in #249: a log
whose `sessionKind` is set and is not `interactive` (`src/Dmc.SlipTest/LogFile.cs:158`; not verified on real logs, so
the summary names each kind it left out).
