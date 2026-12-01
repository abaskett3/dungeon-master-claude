# Game state

The present moment only. History goes in `story/sessions/`. Resume reads this whole file, so keep it short: the full save checks its size with `dmc size`.

- **Campaign**:
- **Current session**: 1 <!-- the number only; earlier sessions are in story/sessions/ and summary.md -->
- **Last full save**: never <!-- A full save writes: date and time, session number, "through scene N" (the last scene of the session log it covers). -->

## Scene

- **Location**:
- **In-world date and time**:
- **Conditions** (weather, light):
- **Present**:
- **What is happening**:
- **The player was about to**:

## Party status

<!-- One block per PC and companion: everyone travelling with the party as one of its own, or directed by the player in a fight. Full sheets are in character-sheets/. Resume reads a sheet for each block here. Someone with the party who is not a companion (a rescued NPC, a prisoner, a guest) goes under "With the party, not companions" below instead. -->

### (character name)

- **HP**: 0 / 0 (temp 0)
- **Hit dice left**: 0 / 0
- **Spell slots left**: none
- **Class resources**: none
- **Conditions**: none
- **Concentrating on**: nothing
- **Exhaustion**: 0
- **Death saves**: 0 successes, 0 failures
- **Inspiration**: no
- **Gold**: 0 gp
- **Consumables**: none

### With the party, not companions

<!-- One line each: name, and what matters now (HP or condition). Their sheets are read at resume only when they are in the scene. -->

- none

## Combat tracker

<!--
While a fight is running, replace "No fight in progress." with this block. Whenever it changes, rewrite the whole block in one edit:

- **Round**: 1
- **Current turn**: (name): movement 0 ft used, 30 ft left; action, bonus action, reaction and object interaction unused

| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |
|---|---|---|---|---|---|---|---|

Enemy stat blocks in use: AC, HP, speed, save DCs, traits, then every attack with its bonus, damage, reach or range, and anything it needs:

- Troll (an example): AC 15, HP 84, speed 30 ft, regains 10 HP a turn unless hit by fire or acid
  - bite: +7, 1d6+4 piercing, reach 5 ft
  - hurl stone: +7, 2d6+4 bludgeoning, range 30/60 ft, needs a stone in hand

A plan for the fight (who does what on which trigger) is a quest each, in quests.
-->

No fight in progress.

## Standing rules

<!-- A rule with nothing to carry out (a watch rota, a signal code, camp rules) while the party is where it holds. A plan, an errand, a promise or a goal is a quest. -->

- none

## Quests

<!-- Printed from game-state.json's quests: Active (open), Missed (marked missed, or open and past its deadline), and Closed this session (done or dropped, until dmc state archive moves them to quest-history.json at the full save). -->

### Active

- none

### Missed

- none

### Closed this session

- none

## Clocks

<!-- Anything counting down, with when it runs out. -->

- none

## Reserved by the player

<!-- An item or resource the player is keeping for a named purpose (for example the tar for the hag). Never suggest spending it on something else. -->

- none

## Pending

<!-- An unresolved roll, a question the player has not answered, a choice in front of them. -->

- none
