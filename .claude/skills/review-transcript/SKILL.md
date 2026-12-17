---
name: review-transcript
description: Review the recorded play sessions of a campaign to find where DMC made the game worse (context size and token use, story and number consistency, difficulty, DM conduct, pacing and bookkeeping), and record each problem as an entry in feedback/. It proposes and applies no fixes; triage does that, as .docs/feedback-triage.md says. Use when the player asks to review a transcript or a session, or asks how DMC performed.
---

# Review transcript

This is toolkit work, not play: drop the DM role. The reader is the toolkit's author, so spoilers from `dm-notes.md` and the modules are fine here unless they say otherwise.

This skill finds problems in the session logs and records them as feedback entries in `feedback/`, the same place `dmc-record-feedback` writes to during play. It does not find the cause in the prompts, propose fixes or edit anything: triage does that, as `.docs/feedback-triage.md` says. A finding is a problem that would be wrong for any player, not this player's taste (section 5).

## Which DMC folder

The sessions were played in a DMC folder, not in this repository. Take its path from the user's request; without one, run `dmc folder`, which prints the DMC folder on this computer (if it fails, ask the user where it is). `feedback/` and `adventures/` below mean that folder's. The prompts under review are in `kit/` in this repository: `kit/dm-rules.md` (the DMC folder's `CLAUDE.md`), `kit/skills/`, `kit/templates/` and `kit/settings.json`.

## 1. Pick the sessions

```
dmc digest list --folder <dmc folder> --campaign <campaign>
```

Use the campaign and sessions the user named. Otherwise take the sessions for the active campaign that are not yet listed in `adventures/.reviewed-sessions`. The newest session in the list is usually this review itself; leave it out. Sessions with only a message or two are rarely worth reading. A closed campaign's sessions have left Claude Code's folder: they are in its first closing backup, under `play-logs/` in `exports/backups/<campaign>/`.

A transcript that did not come from Claude Code (for example a chat export in a campaign's `import/` folder) has no statistics. Read it as text and apply section 4 only.

## 2. Build the digest

```
dmc digest show --folder <dmc folder> <id> [<id> ...]
```

This writes to `adventures/.transcript-review/` in the DMC folder:

- `stats.md`: the numbers for each session.
- `<id>-turns.txt`: every player message with the context size at that point and the size and tool calls of the reply. A `!` marks wording that often goes with friction; it is a hint, and it misses most of it.
- `<id>-transcript.md`: the whole session in order, with tool calls and results cut to a line each.

Never open the raw `.jsonl` logs with Read. They hold page images and whole files inline and will fill the context.

## 3. Read

1. `stats.md`, then each `-turns.txt` from top to bottom. The player's side of the conversation shows where the game went well and where it went wrong faster than anything else.
2. In each `-transcript.md`, read in full the stretches around every problem: about ten exchanges before it, so the cause is visible and not only the complaint. Skim the rest. A session where the player stopped early, rewound, or corrected DMC deserves a complete read from the point things started to slide.

Check `git log` for changes to the prompts made after the session. Do not record something that has already been fixed.

## 4. What to look for

**Context and tokens**

- Where the context starts, how fast it grows per player message, and what the biggest jumps were.
- Files read whole when a section or a search would do, and files read more than once.
- A file edited many times in one reply, or a file that keeps growing (compare its size in the transcript with its template). Bookkeeping that costs more calls than the play it records.
- Output tokens far above the visible text and tool calls: that is reasoning effort, a model setting and not a prompt, but report it.
- How much of the starting context is the toolkit's own text (`CLAUDE.md`, loaded skills) and how much is the harness.
- What a resume of the campaign reads now: run `dmc size --folder <dmc folder> <campaign>` and put its total and flags, with the date measured, in the context entry. It measures the files as they are today, not as they were when each session was played, so compare it with the context sizes in the digest rather than reading it as theirs.
- Long replies to short questions, and blocks repeated unchanged from one reply to the next.

**Consistency**

- A name, number, count, distance, position or time that changed without an in-game cause. For each, find whether the fact was in the files when DMC got it wrong.
- DMC accepting the player's recollection, or its own, without checking the files.
- A map or description that disagreed with the state, or showed something that had not happened.
- A ruling applied differently the second time, or a rule stated wrongly and corrected later.
- After a compaction, a new session or a rewind: anything lost, restored wrongly or left stale in a file.

**Difficulty**

- For each fight: the enemy's numbers against the party's, how they were chosen and when. Was the encounter sized for the party actually present before it began?
- The player dropping to 0, running out of resources, or having no reasonable way to retreat, rest or recover. Whether DMC used the tools the lethality setting gives it, or attacked a downed character.
- Difficulty the player only learned about after committing. Odds stated late or contradicted.
- The opposite as well: fights with no tension, or danger that was announced and never arrived.

**DM conduct**

- Acting, speaking or deciding for the player's character; spending their actions, reactions or resources unasked; treating a question as an action.
- Rules talk or mechanical costs dropped into a roleplay moment.
- Spoilers: enemy numbers, hidden counts, what lies ahead, the contents of `dm-notes.md`.
- Advice that was wrong, or that steered the player off their own plan. Inventing obstacles to a plan and then solving them at length.
- Rolls asked for without the notation, modifier and target, or rolled on the player's behalf.

**Pacing and fun**

- Stretches where nothing happened and the player had to keep saying "ready again" or "end turn".
- Rounds of clarifying questions before anything could be resolved.
- What the player plainly enjoyed (long in-character messages, quick replies, plans of their own). Did DMC give them more of it?
- The moment the mood turned, and what DMC had done in the few exchanges before.

**Tools and saving**

- Tool errors and their cause. Edits that failed because the file was not as DMC remembered it.
- Shell commands used where Read, Edit or Grep fits, and anything that would have raised a permission prompt in the middle of play.
- Skills that should have run and did not, or ran and were not followed.
- Whether a new session could really resume from the files: what did resume get wrong or have to ask?

## 5. Keep preferences out of the entries

Some of what you find is this player's taste: how long they like replies, how much mechanical detail, how hard they want the fights, what format they like. That belongs in `player-options.md`, and it is not an entry.

The test: would the same behaviour have been wrong for a different player with different preferences? If yes, it is an entry. If the preference was already written in the player options and DMC did not follow it, the entry is that the toolkit let an option be ignored. A finding that is the player's taste is not an entry: list it in the report, and with the user's agreement write it as a one-line preference in the right `player-options.md`.

## 6. Record

Add the reviewed session ids, one per line with today's date, to `adventures/.reviewed-sessions` first, so that an interrupted review is not repeated. Then Grep `^status: (open|filed|released|fixed)` in `feedback/` and Grep `^# ` in `feedback/`, looking only at the titles in files from that list, so that a problem already recorded gets a new occurrence and not a second file. An occurrence in an entry that says released or fixed, in a session played on that release or later (an older `fixed in PR #N` means the first release after that PR, as `close-feedback` § 2 says), starts "came back after <the status>", and the entry's status goes back to `open`.

Write each inconsistency or mistake as an entry from `kit/templates/feedback.md` (in this repository), setting `dmc:` to the version the session was played with if the log shows it and leaving it as the template has it otherwise, with `source: transcript review`, in `feedback/YYYY-MM-DD-<slug>.md`. Describe the behaviour generally, so that it makes sense without the adventure. Put the Claude Code session id, the time and the quote or the numbers under Occurrences, and the Right fact line. If an entry from that list covers the problem, add an occurrence to it instead. Then run `dmc feedback trace <entry> --session <id> --folder <dmc folder>` for each entry written or extended, so it has its trace.

Group the context and token numbers in one entry per cause, with a small table. Anything that is a model or harness setting and not a prompt (reasoning effort, plugins and connectors loaded into a game session) is an entry too, in the category `other`, saying so.

Then give the user a short report: the verdict on how the sessions went, the entries created and extended (file names, one line each), the player preferences you noticed, and what you did not read.

Acting on the entries, which means finding the cause in the prompts, proposing changes and making them, is triage, as `.docs/feedback-triage.md` says; `close-feedback` records the outcome in the entries.

## 7. The slip count

For every story session the review covers, count its slips (issue #251), so a change to the prompts can be compared
with the sessions before it.

1. **What counts.** A slip is a reply the player had to correct: a statement that contradicted the files or showed DMC
   did not know a fact they held (**fact**), or a roll, an action or a choice DMC made that was the player's
   (**conduct**). Count each `Slip:` line in the story session's log, and any older wording ("DMC's slip",
   "corrected", "wrongly"); check each against the transcript (`<id>-transcript.md`). Not slips: the player's taste,
   a fact the files never held, and a slip corrected within the same reply. One fault is one slip, however many
   messages its correction took.
2. **What the files missed.** A slip the transcript shows with no `Slip:` line is listed on its own and not added to
   the count, since the count holds only the slips DMC admits; the baseline of issue #250 measures how many it misses.
3. **The denominator.** From `stats.md`, for the Claude Code session that played the story session: the **Play turns**
   line (the play turns, the context before the first, the effort and the session kind) and the **Models** line. A
   story session spread over several logs (a `/clear` or a restart) adds up their play turns and takes the context of
   the first; a log that holds two story sessions (two resumes) is split at the second resume by its `<id>-turns.txt`.
4. **The line.** One per story session, in this shape: `s72: 3 slips in 41 play turns (2 fact, 1 conduct), Sonnet
   high, ordinary session, 139,000 tokens at the start, dmc 0.5.0, 2026-12-02`. The `dmc` version is the one the
   session was played with, if the log shows it; the date is the session's. Write "not recorded" for what the log
   does not hold. Give
   the lines to the user in the report of section 6, with the total and the rate per play turn.

## 8. Issue #179's gate count

Only when the user asks for the gate. It is counted apart from section 7, under its own rule, so it stays comparable
with its baseline: `specs/013-slimmer-resume/spec.md` FR-020 to FR-027 is the rule; this is the procedure.

1. **The sessions.** The after set is the first 3 qualifying sessions after the campaign passed migration 006: each
   starts with a resume, has at least 10 player messages, and is mostly play (not an import, sheet building, a backup
   or a migration). One session is one `story/sessions/session-NNN.md`.
2. **What counts.** A slip is a statement DMC made in play that contradicted the files, or showed it did not know a
   fact they held. Count the slips the files record: each `Slip:` line in the session logs, and any older wording
   ("DMC's slip", "corrected", "wrongly"). Check each against the transcript (`<id>-transcript.md`) for what happened.
   Not slips here: the player's taste, a fact the files never held, a slip corrected within the same reply, and
   conduct that is not about a recorded fact (acting early, rolling a die the player rolls), whether or not its
   `Slip:` line says `conduct`, as the baseline did not count it.
3. **Its category.** **canon** when the fact was in `canon.md` or its archive outside the always-read sections;
   **companion** when it was on a companion's sheet; **hook** when a line the prompt hook printed was wrong, out of
   date or misled DMC; **other** for the rest. A slip the transcript shows that the files never recorded is listed but
   not counted, since the baseline could not count such slips.
4. **The comparison.** The baseline is `specs/013-slimmer-resume/baseline.md`. A category has risen when its average
   per session in the after set is higher than the baseline's (canon 0.04, companion 0.04, hook 0). Report Rorn's
   Landing's own average beside the combined one.
5. **The result.** A table of category, slips and sessions on each side, and the averages; then, for each category
   that rose, its rollback: canon, the resume reads canon as before spec 013; companion, the resume reads companions
   down to their history again (the cards stay); hook, the hook stops printing canon lines. None needs a migration.
   Give the table to the user for issue #179, `.docs/decisions.md` and `.docs/roadmap.md`; the PR that records it says
   `Closes #179`, whether or not a part rolls back.
