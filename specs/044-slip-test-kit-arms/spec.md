# Feature Specification: Fork mode takes a kit per arm

**Feature Branch**: `claude/project-thread-zk1rmu` (spec 044)

**Created**: 2026-11-29

**Status**: Implemented

**Input**: The maintainer approved fork mode with a kit per arm for the slip test of PR #307 (spec 041, sourced
writes), whose change is in kit skills as well as the rules. Spec 040 listed "fork-mode arms that change a skill, a
template or the `dmc` program" as a separate change; this is it, without the program.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - An arm runs with its own kit (Priority: P1)

The maintainer names a kit folder as a fork-mode arm in `trial.json`, laid out as the repository's `kit/`. Each of
that arm's runs has the kit's rules, settings, skills, templates and migrations in the copy, where Claude Code reads
them; every other arm's runs have the DMC folder's.

**Why this priority**: today the runner swaps only `CLAUDE.md`, so #307's trial would run the released skills in
both arms and measure nothing of its skill changes.

**Independent Test**: a fork run with the stand-in for Claude Code: what it reads in the copy is the kit's in the kit
arm's runs and the DMC folder's in the others'.

**Acceptance Scenarios**:

1. **Given** a kit arm and a rules-file arm, **When** the runner runs both, **Then** the kit arm's runs see the
   kit's `CLAUDE.md`, `.claude/settings.json` and skills, and the other arm's see the DMC folder's.
2. **Given** a kit that leaves out a skill or a part, **When** it runs, **Then** that skill or part is the DMC
   folder's.

### User Story 2 - The history holds the arm's skills (Priority: P1)

A skill loaded earlier in play stays in the conversation as the text Claude Code loaded. In a kit arm's base log,
every such load of a skill the kit has holds the kit's version, as the rules do (spec 040).

**Acceptance Scenarios**:

1. **Given** a play log that loaded a skill the kit changes, **When** the runner writes the base log, **Then** that
   load holds the kit's body, with its header and any `ARGUMENTS:` line kept, and the run's line counts it.

### User Story 3 - The pilot checks the kit reached the request (Priority: P1)

**Acceptance Scenarios**:

1. **Given** a kit arm whose fork log holds a load of one of its skills that is not the kit's, **When** the
   maintainer runs `pilot`, **Then** the rules check fails, naming the skill and no text of play.

### Edge Cases

- A kit with a file or folder that is not a kit part, a part of the wrong kind, or no `dm-rules.md`: refused.
- A kit skill whose body places its arguments or a variable (`$ARGUMENTS`, `$1`, `${…}`): refused, since Claude Code
  fills those in on loading it and the history's load is then not the file's body. No DMC skill does.
- A kit skill that play never loaded: nothing to replace; Claude Code reads the copy's file when it loads it.
- Fresh mode: unchanged; its overlays already lay any files over the copy.

## Requirements *(mandatory)*

- **FR-001**: In fork mode, an arm MAY name a folder. A folder MUST hold `dm-rules.md` and nothing but the kit's
  parts (`dm-rules.md`, `settings.json`, `skills/`, `templates/`, `migrations/`).
- **FR-002**: Before each run, the copy's generated files MUST be the DMC folder's; for a kit arm the kit's parts are
  then laid over them as `dmc install` places them, a skill replacing the copy's skill of that name whole.
- **FR-003**: A kit arm's base log MUST hold the kit's rules (as spec 040) and, in every recorded load of a skill the
  kit has, the kit's body. The run's line MUST give the count.
- **FR-004**: The pilot's rules check MUST fail a kit arm whose fork log holds a load of one of its skills that is not
  the kit's.
- **FR-005**: The documents: spec 024's contract, `.docs/development.md` § The slip test, `.docs/decisions.md`,
  `.docs/roadmap.md`.

## Success Criteria *(mandatory)*

- **SC-001**: A pilot of #307's slip test on the maintainer's computer, with the control as the released kit and the
  treatment as #307's kit, passes the rules check, and each treatment run's first request writes a cache of its own.
- **SC-002**: Every present test passes, and the new tests pass.

## Assumptions

- **The skill load's shape**, read from Claude Code 2.1.332's code: `Base directory for this skill: <folder>`, a blank
  line, the body after the front matter, and `ARGUMENTS: …` when the body does not place its arguments. Not verified
  on 2.1.317 or in the maintainer's logs: SC-001 checks it.
- **Not covered**: a skill's description in the recorded skill listing (#307 changes none), a skill's other files
  read earlier with the Read tool (their recorded text stays play's), and the `dmc` program (both arms run the one on
  the PATH).
- Cost (Development 1): none in play. No migration (Development 2).
