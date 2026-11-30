# Research: The label check counts what the player has seen, and runs in shadow mode

## R1. Where the false flags came from

The trial's files are on the maintainer's computer, outside the repository: `D:\Claude\slip-test\258-labels\flags.tsv`
(26 held-out flags, labelled) and `labelling\verdicts-flags.tsv` (the labeller's note for each). Each false flag's note
names where the player had already seen the name: DMC's narration in the same Claude Code log (F125, F129 to F135), or
narration in an earlier log and the session logs (F052, F054, F061 to F063, F097 to F099, F109, F122, F123), or the
bare name behind a rank (F053, F055, F126). A script over the session logs of `D:\Claude\dm-036` confirmed that every
name of the second group is in a session log played before the edit, outside quotes. The cause in code is
`MetWords.Build`, which kept only `QuotedIn` of each reply and each session log (spec 039 research R3).

## R2. Why the real flags survive

The 4 real flags (F095, F096, F127, F128) name people whose name first appears in DMC's reply after the edit, in the
same turn, and in no earlier session log. The hook reads the Claude Code log as it is when the edit runs, so the later
reply is not in it, and the backtest builds the replies list in log order, so it holds only the replies before the
edit's record. F095 and F096 share their word with a different person named a day earlier, but in another
play session's narration, which the check does not read.

## R3. The backtest's day for session logs

The backtest reads today's copy of each session log. Spec 039 counted a log when its "Played on" day was before the
edit's day. A play session that runs past midnight, as the trial's did (a log that started on 2026-11-22 local and had
edits on 2026-11-23), then counts its own session log, which today holds names written after the edit: with narration
counted, that would meet F127 and F128. The play session's first day is the right cut: a log played that day or later
is not counted.

## R4. Matching shadow rows to logged edits

`PreToolUse` input carries `session_id`, which is the Claude Code log's file name, and `tool_use_id`, the id of the
`tool_use` block in that log. The shadow log stores both, so the trial matches a row to the edit the replay read by
(log, call id) with no guess on time or text. A row whose call the logs lack (a log deleted, or a hook input with no
id) is counted apart.
