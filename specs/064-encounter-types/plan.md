# Plan 064: encounter types and objectives

Issue #359. Lands after #358 (plan 063, on branch `claude/project-thread-4lg9xf`, not yet on `main`), which owns the full save's Mix check, "Last played", the vocabulary entry for "encounter" and the parser for the Mix tag. Everything here that rests on #358 is **unverified** until it merges; line numbers and byte counts are against `origin/main` 9ab23fd and are re-measured at build.

## Goal and done line

Every encounter gets a **type** and one or more **objectives**, so encounters tell a story and boss battles stop feeling flat. Done when:

1. `kit/skills/dmc-plan-encounter/SKILL.md` holds the 8 types, 12 objectives and the maintainer's rulings of 2026-12-10 (issue #359), and nothing else holds them.
2. `kit/dm-rules.md` § Combat encounters has the skill read before the first encounter of a session outside a module's own encounters, and carries the budget exceptions; § Fun first lifts the `balanced` safety net in a boss battle the player was warned of.
3. `dmc-new-campaign` step 4a and the Arc plan template have planned encounters tagged `<beat>: <type>, <objective>[, <objective>]` on the stage's Mix line.
4. `kit/dm-rules.md` stays within its byte cap, or the cap rises by the count below with the maintainer's OK.

## Changes, file by file

1. **New `kit/skills/dmc-plan-encounter/SKILL.md`.** Body: `guide-draft.md` here (the maintainer's text from the two videos, tightened): encounters only where the story leads; not every encounter is combat (#358's definition, not restated); pick, never roll; 8 types; 12 objectives; running them (end on the objective; tell the player objective, cost and prize in the fiction; a fallback); leveling (budget measures difficulty only, `kit/dm-rules.md:102`; new rule: a boss battle or elite team at a turning point or the climax is a natural place for a milestone, which `kit/skills/dmc-new-campaign/SKILL.md:153` places there; under XP, an objective won gives the budgeted XP); boss phases (at 0 HP for the first time, back at full HP with new actions or form; phase 2, rarely 3; optional intermission; every phase planned before initiative, each block in the tracker). The horde's drawing (change 4a) and the module exception (change 2) live at their homes.
2. **`kit/dm-rules.md` § Combat encounters** (`kit/dm-rules.md:97-107`):
   - item 1 (`:101`): "It does not change mid-combat" gains ", except into a boss's next phase".
   - item 2 (`:102`): adds "Size each boss phase on its own; a horde or a stomping ground is not sized."
   - item 4 (`:104`) becomes **Type and objective**: "Before an encounter (before initiative, in combat), read `dmc-plan-encounter` if it is not already in context, except for a module's own encounters (`:117`); take its type and objectives from the Arc plan, or pick them. It ends when the objective is won or lost, or the enemy flees for good or is caught; know where the party can rest afterwards." The rest of item 4 stays. A change of instruction: tagged or not, every non-module encounter reads the skill, so phases and the stated objective reach play. The heading stays (#358 owns the vocabulary).
3. **`kit/dm-rules.md` § Fun first** (`:162`): "bad luck alone should not end the campaign" gains ", except in a boss battle you warned them of in the fiction". `:163` warns only of reckless choices, so the warning is new and lives here, beside the exception. Item 3's one-round cap (`:103`) stays for bosses, as ruled.
4. **`kit/skills/dmc-new-campaign/SKILL.md` § Running the plan** (`:149-157`), after Milestones (`:153`), an **Encounters** line: tag each planned encounter on its stage's Mix line with `dmc-plan-encounter`, in the fixed shape, for #358's check (unverified until it exists).
4a. **`kit/skills/dmc-draw-map/SKILL.md`**, one line: a horde is drawn as a zone, a legend symbol defined `{"name": "the horde", "as": "difficult"}` over the cells it fills (`map-format.md:55-59` allows it), with `enemy` tokens for those in reach; no map code. Not size 2-4 tokens: `size` means Large to Gargantuan (`map-format.md:45`).
5. **`kit/templates/campaign/story/dm-notes.md:17`**, the Mix comment: adds the tag's shape and an example (`crisis: boss battle, stop the ritual`), and one line per stage, so no line passes the 400-character flag of `dmc size` (`src/Dmc.Cli/Size/Budgets.cs:97`).
6. **Tests**, `tests/Dmc.Tests/Toolkit/ToolkitTests.cs`: `EveryPlayerSkillFolderAndNameIsDmcPrefixed` (`:859-865`) lists the new skill; a new test checks § Combat encounters names `dmc-plan-encounter`, the skill names all 8 types and 12 objectives, and the template's Mix comment holds the tag example; `DmRulesBytesAllowed` (`:1415`) only if the maintainer raises the cap.

## Simpler way considered

- **All in `kit/dm-rules.md`.** About 5 KB every turn, and the file is at its cap (31,282, `wc -c`; `ToolkitTests.cs:1415`).
- **Only in step 4a.** The maintainer: encounters are improvised between full saves too.
- **A file read by path.** A skill is the kit's way to load a procedure on demand; same bytes.

## Cost (Development 1)

- `kit/dm-rules.md`: **about +300 bytes** (+220 measured by applying the first draft's four edits to `origin/main` 9ab23fd, and the reviewer got the same; about +80 more for the read-once and module clause and the warning), about 75 tokens a turn. The file is at its cap, so build first looks for cuts that change no instruction; whatever is left needs the maintainer to raise the cap (see Open questions).
- New skill: the draft's guide is 4,925 bytes (`awk` between the `---` lines, `wc -c`); with front matter and the leveling lines, about 5,300 bytes, about 1,300 tokens. Read once in a session that has a non-module encounter, and it then stays in context for every later turn of that session. Its description, about 250 bytes, is in every session's skill list.
- `dmc-draw-map`: about +200 bytes, read whenever a map is drawn.
- `dmc-new-campaign`: about +300 bytes, read at creation and full saves.
- Template: about +120 bytes in a comment, in new campaigns' `dm-notes.md`, read on resume.
- `dmc size`: unchanged for existing campaigns.

## Migration (Development 2)

None: the tag is optional (an untagged encounter is picked in play, item 4) and old Mix lines stay valid. Install and `dmc update` gain no step; `kit/**` is embedded (`Dmc.Cli.csproj:68`).

## Tests and documents

Tests as change 6. Documents: `.docs/architecture.md:12` (says twelve and omits `dmc-close-campaign`; there are 13 today, `ls kit/skills`: becomes fourteen, listing both), `.docs/product-overview.md` (a row), `.docs/user-guide.md` (boss battles can kill at `balanced`, after a warning), `.docs/campaign-files.md` (the Mix tag), `.docs/roadmap.md`, `.docs/decisions.md` (the rulings below). Release notes at release time.

## Decisions taken

- **A skill, pointed to from § Combat encounters and step 4a** (Development 6: one home for the guide; the budget exceptions stay in § Combat encounters, their home; the safety-net exception stays in § Fun first, its home).
- **Pick, never roll** the type and objective: a random type can fight the beat (Core 2).
- **Horde as a terrain zone** with a few tokens, not a new map feature (Development 8); see open question 2.
- **The maintainer's rulings of 2026-12-10**, as listed in issue #359.

## Open questions for the maintainer

1. **The cap.** If cuts that change no instruction cannot pay for the about 300 bytes, raise `DmRulesBytesAllowed` by the rest? Recommend yes: about 75 tokens a turn, and it carries the fixes for the fights you called mediocre.
2. **The horde on the map.** You ruled "one mob token or a zone". One token would draw as a single creature; a zone (a `difficult` legend symbol over the cells it fills, with a few tokens for the ones in reach) needs no code. Recommend the zone.
3. **Reading the skill.** It is now read once per session with any non-module encounter (about 1,300 tokens, kept in context), so a tagged boss battle still gets the phase and warning rules. The cheaper option, reading it only for untagged encounters, loses those in play. Recommend read once.
