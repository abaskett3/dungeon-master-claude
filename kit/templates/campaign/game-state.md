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

<!-- One block per party member: the PC, companions and allies, everyone travelling with the party as one of its own, or directed by the player in combat. Full sheets are in character-sheets/. Resume reads a sheet for each block here. Someone with the party who is not in it (a rescued NPC, a prisoner, a guest) goes under "With the party, not in it" below instead. -->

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

### With the party, not in it

<!-- One line each: name, and what matters now (HP or condition). Their sheets are read at resume only when they are in the scene. -->

- none

## Combat tracker

<!--
While combat is running, replace "No combat in progress." with this block. Whenever it changes, rewrite the whole block in one edit, together with the Plan section below it if that changed too:

- **Round**: 1
- **Current turn**: (name): movement 0 ft used, 30 ft left; action, bonus action, reaction and object interaction unused

| Init | Combatant | AC | HP | Conditions | Position (map cell) | Acted this round | Readied (trigger → action) |
|---|---|---|---|---|---|---|---|

A Large or bigger creature's Combatant cell ends with its size: "Spear-carrier a (Large)".

Enemy stat blocks in use: AC, HP, speed, save DCs, traits, then every attack with its bonus, damage, reach or range, and anything it needs:

- Troll (an example): AC 15, HP 84, speed 30 ft, regains 10 HP a turn unless hit by fire or acid
  - bite: +7, 1d6+4 piercing, reach 5 ft
  - hurl stone: +7, 2d6+4 bludgeoning, range 30/60 ft, needs a stone in hand

Plan and standing orders: an agreed plan for a combat or a scene, one line per person, trigger → action. Delete a line once it is done or called off.
-->

No combat in progress.

## Plan and standing orders

<!-- Only orders for where the party is now or for what is about to happen. A standing order not in play (camp rules, a signal code) goes in story/canon.md. -->

- none

## Quests

### Active

- none

### Completed

- none

### Failed or abandoned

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
