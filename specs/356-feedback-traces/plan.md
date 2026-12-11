# Plan 356: feedback entries carry their own trace

Issue #357. Branch: `claude/project-thread-xy3umu`. (a cloud session pushes only to its own branch). 356: 355 is the highest pushed `NNN-` branch.

## Goal and done line

**Goal:** a worker can tell, from a feedback entry and the file beside it, whether the right fact was in DMC's context when it slipped, without searching every Claude Code log.

**Done when:**
1. The first Write or Edit by DMC to `feedback/<slug>.md` in a session leaves `feedback/traces/<slug>/<session-id>.md`. The file holds:
the session facts, the slip turn, the Reads loaded at it, the reminder hook's output, the Right fact check and an excerpt of at most 12,000 bytes, each copied line indented four spaces.
2. The hook prints nothing for a feedback write, so DMC's context gains 0 bytes.
3. `dmc feedback trace <entry> [--session ID] [--folder DIR]` writes the same file for an entry written outside play.
4. `review-feedback` § 4 reads the trace before the digest.

## Changes

- **`src/Dmc.Cli/PersonRecords/RecordEdit.cs`:** `Decide` (`:39`) passes anything outside the active campaign (`:41-52`). `:42` finds the folder and `:43` the campaign in one condition, so that condition is split. Once a DMC folder is found, a path under `<folder>/feedback/` that ends in `.md` and is not under `feedback/traces/` calls `FeedbackTrace.Write(folder, path, input)` and returns `Outcome.Pass`. The call sits inside the hook's catch-all (`RecordsCommand.cs:262-281`), so a failure costs the trace, never the edit.
- **New `src/Dmc.Cli/Feedback/FeedbackTrace.cs`:** it reads `session_id` and `transcript_path` with `HookInput.Field` (`HookInput.cs:21`). If the trace file for this session already exists, it stops there, so the second and third Edits of a duplicate do not read the log again. Otherwise it reads the log in one pass and parses only the lines that pass a substring filter, as `CanonReminder` does (`Retrieval/CanonReminder.cs:157-161`).
  - **Slip turn:** the last player message, or DMC text, that holds a quote from the entry's What the player said or Occurrences. Both sides are folded with the `Fold` regex (`RecordEdit.cs:34`, made internal). Occurrences often quote DMC's own line. With no match, the slip turn is the turn of the write, and the trace says so.
  - **Loaded files:** each `Read` after the last `compact_boundary` (`CanonReminder.cs:176`) before the slip turn: the full `file_path`, `offset`, `limit` and turn. `Digest/Session` keeps only base names (`Session.cs:389`), so it is not reused.
  - **Hook output:** the `attachment` records with `hookEvent` `UserPromptSubmit` (`CanonReminder.cs:181`) for the slip turn and the two before it.
  - **Session facts:** the model from `message.model` (as `Session.cs:345`), the effort from `effort` (as `Session.cs:292`), and the context from usage (as `Session.cs:336`). The Claude Code `version` field is unverified, since no fixture holds it; it is written only if present.
  - **Right fact:** the `## Right fact` line's path gets `loaded: yes (turn N, lines a to b)` for each Read of it, or `loaded: no`. The check is at file level.
  - **Excerpt:** player messages, DMC's text and one-line tool calls, from 10 player turns before the slip to the write, cut from the front to 12,000 bytes.
  - **Indenting:** every copied line is indented four spaces. The `^# ` and `^status:` duplicate Greps (`kit/skills/dmc-record-feedback/SKILL.md:20`, `review-transcript` § 6) search `feedback/` recursively, so an unindented copy could match them.
  - **Latency:** target under 1 second for a 30 MB log; the hook's limit is 30 seconds (`kit/settings.json`, PostToolUse).
- **New `src/Dmc.Cli/Commands/FeedbackCommand.cs`:** `dmc feedback trace` finds the log by `--session`, or else by the quote across the DMC folder's logs (`Digest/LogFolder.cs:26`). It overwrites the trace; registered in `src/Dmc.Cli/CommandTable.cs`; one-line failures.
- **`kit/templates/feedback.md`:** a new section between What should happen instead and Occurrences: `## Right fact` and `<!-- The file and section that hold the fact DMC got wrong, or "not in the files"; "none" for a conduct slip. -->`. The session-id clause at `:40` stays, because `review-transcript` § 6 writes the id.
- **`kit/skills/dmc-record-feedback/SKILL.md` § 3:** one bullet after `:29`: `- Right fact: the file and section that hold the fact you got wrong, or "not in the files"; "none" for a conduct slip.`
- **`.claude/skills/review-feedback/SKILL.md` § 4 (`:32`):** it opens by reading `feedback/traces/<slug>/`. `loaded: no` points to kind 2 or 3, and `loaded: yes` to kind 4 (§ 5). Without a trace, it runs `dmc feedback trace`. The digest stays for the stretch beyond the excerpt.
- **`.claude/skills/review-transcript/SKILL.md` § 6:** after writing an entry, it runs `dmc feedback trace <entry> --session <id>`.

## The simpler way considered

- **DMC writes the session id and its reads:** it cannot see the id, and its reads are the thing in doubt.
- **Trace in the entry:** the hook would change a file DMC just wrote, so DMC's next Edit would fail as modified-since-read and cost a Read in play.
- **The hook stores only a pointer and analysis waits for review:** the excerpt needs the same log pass, so analysis adds little, and doing it at record time survives Claude Code deleting the log (30 days by default).
- **Set `cleanupPeriodDays` in `kit/settings.json`:** dropped. It is unverified whether a project setting governs a cleanup started from another folder, and it would keep every log, images included, on the player's disk. The trace and excerpt keep what a worker needs.

## Cost (Development 1), measured with `wc -c`

- `kit/dm-rules.md`: 0 bytes.
- `dmc-record-feedback`: +119 bytes, paid only when feedback is recorded.
- `kit/templates/feedback.md`: +129 bytes, read only by that skill.
- Hook output in play: 0 bytes. Latency: one log pass per entry per session (target above).
- `dmc size`: unchanged, because no resume reads `feedback/`.
- Developer skills: not loaded in play.
- Disk: at most about 20 KB per entry per session.

## Migration

None. `feedback/` is not part of a campaign. `.docs/campaign-files.md:364` (§ Feedback entries) says nothing in play reads it. The new section is optional, and `dmc feedback trace` covers old entries.

## Install and upgrade (Development 3)

No new step or dependency. `dmc update` ships the skill and template (`Kit/GeneratedFiles.cs:30`).

## Tests

- **`tests/Dmc.Tests/PersonRecords`:** a feedback Write writes the trace and prints nothing; a second write in the session does not read the log; a write under `traces/` writes nothing; a bad log exits 0.
- **`tests/Dmc.Tests/Feedback`:** a fixture log with two compactions, player and DMC-text quotes, Reads with and without offset, and copied lines that start with `# ` and `status:`. They check the slip turn, the loaded list, the hook output, `loaded: yes` and `no`, the indenting, the excerpt cap, the no-match case and the latency on a 30 MB synthetic log.
- **`dmc feedback trace`:** it finds the log by session and by quote, and fails in one line when nothing matches.
- **Toolkit tests:** the skills name a real command (`.docs/development.md` § Writing prompts).

## Documents

- `.docs/dmc-reference.md`: `dmc feedback trace`, and the trace that `records edited` writes.
- `.docs/campaign-files.md` § Feedback entries: `traces/` and the Right fact section.
- `.docs/architecture.md`: the hook step.
- `.docs/user-guide.md`: `traces/`.
- `.docs/decisions.md`: the sidecar trace, and why `cleanupPeriodDays` was dropped.
- `.docs/roadmap.md`: the issue's row.

## Decisions taken

- **A sidecar file, written once per entry and session:** it avoids a modified-since-read failure in play and repeated log passes.
- **Right fact is checked by file:** a section may have moved since the slip, and the worker sees the line range.
- **Nothing goes into DMC's context:** the trace is for the worker.
- **Issue #357 is updated to match.**

## Left for the maintainer

- **Is a 12,000-byte excerpt the right size?** Recommended: yes. It holds about ten exchanges of play text, the only copy once the log is gone.
