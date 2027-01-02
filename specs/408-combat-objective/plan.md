# Plan 408: a won fight ends

Issue #420. The PR says `Closes #420`.

## Goal and done line

The issue's "Done when" list. In short: while a combat runs, its objective is in front of DMC at each player message in the fiction and at the resume.

## Cause

`kit/skills/dmc-plan-encounter/SKILL.md:40` says "The encounter ends when the objective is won or lost, whoever is still standing", and `kit/dm-rules.md` § Combat encounters 4 has DMC know the objective before initiative. DMC had both and played on: the model does not do it reliably (`.docs/feedback-triage.md` § 4, kind 4), which calls for a mechanism. The tracker's template has no objective line (`kit/templates/campaign/game-state.md:45-50`).

## The changes

1. **The Combat tracker gains a line**, in the template's block after Round:
   `- **Objective**: what wins it; what loses it`
   `dmc-update-game-state/SKILL.md:23` names it: "round number; the objective;".
2. **`dmc context-check` prints one line while a combat runs**, in a new `ContextCheck/CombatReminder.cs`. A combat runs when the tracker has a Round line outside comments, which `FightCheck.Read` tests with its private `RoundLine`; that one test is shared, not copied. The campaign is the active one (`CanonReminder.ActiveCampaign`), and a closed one prints nothing (`ClosedCampaign.IsClosed`), as in the other parts.
   - With an objective:
     > Combat objective: <the line's value>. If it is already won or lost, say so and end the combat in this reply (no new enemies, no more orders), unless that opens a new objective: then write that one on the line.
   - Without one:
     > The Combat tracker has no Objective line: add `- **Objective**: what wins it; what loses it`, and if it is already met, end the combat in this reply.
   - The value is cut at 200 characters. The line counts among the one-line parts that always print within `OutputCapBytes` (`ContextCheckCommand.cs`). Any failure prints nothing, as for every part.
   - It prints in a fresh log too, so that the message that resumes carries it. That the hook's output reaches DMC on a typed `/dmc-resume-campaign` is unverified: the build checks it in a play log, and if it does not, the line comes with the next message.
   - **Not on a command other than the resume, or a resume that names another campaign**: a save or a map request is not a turn of the combat.
   - **Not on a message wholly out of character** (an action with an aside in it still gets it). `OocReminder.Line` says to change no file until the player agrees, and the two would contradict each other.
3. **`ReadSet.PresentText` leaves the Objective line out** (`ReadSet.cs:409-414`). It reads the tracker to learn who is present, so "save Nib" would otherwise count Nib as there.

## The simpler way considered

- **Another sentence in the rules.** The rule is there and was not applied.
- **A step in the resume only.** The fight ran on for two rounds before the break.
- **Have `dmc` decide that it is won.** An objective is free text; only DMC can judge it.

## Cost (Development 1)

- `kit/dm-rules.md`: 0 bytes. `dmc-update-game-state`: about +15. The template: about +50, in the copies of campaigns made after this, inside a comment. A resume in a combat reads the objective, one line; the build states it in tokens (`dmc size`). Install and update gain no step.
- The hook: about 150 bytes plus the objective, at each player message in a combat, and 0 outside one.

## Migration (Development 2)

None. The line is part of a block that is written anew for each combat and removed at its end. A combat already running gets the second form of the hook's line, and DMC adds it.

## Tests and documents

- New `CombatReminderTests`, in process and through the published binary, as `OocReminderContract` does: a combat with the line, one without, no combat, the template's commented block alone, a long value, no active campaign, a closed one, an unreadable file, an `ooc` message, a `/` command.
- A test that a name on the Objective line is not present.
- `ContextCheckTests`: the output's cap with the new line.
- `.docs/`: architecture (the hook's parts), dmc-reference (`dmc context-check`), campaign-files (the tracker), decisions, roadmap.

## Decisions taken

- **At each message, not once a round:** a round can take several messages, and the objective can be met in any of them.
- **The resume's rule to settle disagreements with the player first** (`dmc-resume-campaign` § 3) is for files that disagree. An objective the files show as met is no disagreement.
- **Whether the line changes what DMC does is unverified.** The campaign's own session logs show it: an Encounter line and a `conduct` slip for a fight played past its end.

## Decisions left for the maintainer

None beyond the OK on this plan.
