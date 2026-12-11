---
status: open
category: other
source: player
recorded: YYYY-MM-DD
dmc: X.Y.Z
---
<!--
One file per piece of feedback about how DMC itself runs the game, saved as feedback/YYYY-MM-DD-<slug>.md. It must make sense without the adventure: a worker has to understand it and act on it even if the campaign has been deleted. It is not for the player's tastes (those are lines in a player-options.md): the test is whether the same behaviour would have been wrong for a different player with different preferences.

status: open | filed #N | released in X.Y.Z | fixed in X.Y.Z: no case in N play turns | not a toolkit problem: <why> | moved to player options
  (an older entry may say fixed in PR #N; review-feedback reads it as released)
category (pick one; the frontmatter above holds placeholders to replace):
  consistency  a name, number, count, distance, position or time that changed, or a fact the files held and DMC got wrong
  rules        a rule stated wrongly or applied differently the second time
  combat       combat run against the procedure: combat sized wrongly, enemies that chase or heal without end, turns ended for the player
  context      files read whole, files read again, a large resume, bookkeeping that costs more than the play it records
  pacing       quests or roleplay that never end, routine moments played out at length, rounds of "ready again"
  conduct      acting or rolling for the player's character, spoilers, advice that steered the player off their plan
  maps         a map that disagreed with the state, was drawn late, or was not drawn
  bookkeeping  a campaign file overwritten, left stale or deleted; a fact not saved
  other        anything else about DMC itself
dmc: the version number of dmc when the entry was recorded, from `dmc --version` without the leading "dmc " (for example 0.2.0)
source:
  player             the player said it in play
  DMC                DMC's own slip forced a rewind or a rebuilt file
  transcript review  found in the session logs by review-transcript
-->
# What DMC does wrong, stated generally, in one line

## What happened
<!-- Self-contained. The in-game details are an example, not the subject. -->

## What the player said
<!-- Exact quotes. For a transcript review, the quotes from the log, or "none". -->

## What should happen instead

## Right fact
<!-- The file and section that hold the fact DMC got wrong, or "not in the files"; "none" for a conduct slip. -->

## Occurrences
<!-- One line each: date, campaign, story session, the in-game moment, the quote to search for in the session log, and the Claude Code session id when known. A repeat adds a line here; it does not make a new file. -->
- YYYY-MM-DD, <campaign>, session N, <moment>: "<quote>"

## Done in play
<!-- A rewind or a ruling made in play. "none" if nothing. Never a note in a campaign file. -->

## Context
<!-- Optional pointers to campaign files and sections. Never needed to understand the entry. -->

## Worker notes
<!-- Left empty in play. review-feedback fills it in. -->
