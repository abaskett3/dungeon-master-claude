# Plan 409: the campaign check does not count "none"

Issue #421. The PR says `Closes #421`.

## Goal and done line

`dmc campaign check` counts only real slips, beats and encounters, so "drifting" means what it says. Done when a line whose whole value is "none" is not counted.

## The change

`src/Dmc.Cli/Campaign/CampaignCheck.cs`, `Logs`: each line that `Marked()` matches is counted whatever follows the colon. Skip it when the rest of the line, without spaces, backticks, bold or italic marks and a last full stop, is `none` in any case. "None of them knew her name" is still counted.

`SlipsTracked` and `Tracked` stay: a log with `Slip: none.` does track slips, and its zero belongs in the average.

## The simpler way considered

Telling DMC not to write `Slip: none.`: it costs words in the template and leaves the logs already written miscounted.

## Cost, migration

0 bytes: no kit file changes. No migration: the logs are read as they are. Install and update gain no step.

## Tests and documents

- `CampaignCheckTests`: `Slip: none`, `- Slip: none.`, `` `Slip: None.` ``, `**Slip:** none`, the same for Beat and Encounter, and "Slip: none of them knew her name (canon)" still counted.
- `.docs/`: dmc-reference (`dmc campaign check`), roadmap.

## Decisions left for the maintainer

None beyond the OK on this plan.
