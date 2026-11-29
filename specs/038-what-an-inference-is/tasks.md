---
description: "Task list for spec 038, say what an inference is, and that it is not a fact"
---

# Tasks: Say what an inference is, and that it is not a fact

**Input**: `specs/038-what-an-inference-is/spec.md`, `plan.md`

- [X] T001 Test first: `ToolkitTests.AnInferenceIsAGuessNotAFact` (FR-007); the cap's comment in `DmRulesBytesAllowed` (FR-006).
- [X] T002 [US1, US2] `kit/dm-rules.md` § Accuracy and consistency, item 1: the two sentences (FR-001 to FR-003), with the plan's cuts (FR-006).
- [X] T003 [US2] `kit/skills/dmc-update-game-state/SKILL.md` step 5 points at the home (FR-004).
- [X] T004 Documents: `.docs/architecture.md`, `.docs/campaign-files.md` (FR-005), `.docs/decisions.md`, `.docs/roadmap.md`.
- [X] T005 Slip test: not run, with the reason (SC-003).
- [ ] T006 `dotnet test` passes on CI.
