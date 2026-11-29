# Implementation Plan: The slip test's forks see what play saw

**Branch**: `claude/project-thread-zk1rmu` (spec 040) | **Date**: 2026-11-29 | **Spec**: [spec.md](spec.md)

## Summary

Story 1 shipped in PR #296. `LogRewriter` leaves out the fork turn's `api-request-blob` records and counts them, and
`Runner` prints the count on each fork run's line (FR-002). A new `Trust` reads Claude Code's global config, and
`prepare` and `run` refuse a copy folder it does not trust (FR-003). `PilotCheck`'s hook check fails a fork with no
hook output where play had some, whatever `allow.tsv` says (FR-004).

## Technical Context

**Language/Version**: C# on .NET 10 (`src/Dmc.SlipTest/`)

**Testing**: MSTest, `tests/Dmc.Tests/SlipTest/ForkDefectsTests.cs` (new), on invented logs with the stand-in for
Claude Code. The fixtures write a global config that trusts the copy folder.

## Design

- **Which request records.** Claude Code 2.1.332 writes `{"type":"api-request-blob","sessionId",…,"hash","message"}`,
  one record per message of a request. The fork turn's is the one whose message is the user's and has a text (the
  string content, or a text block) equal to the fork message, trimmed. Equality, not containment, so an assistant
  reply that quotes a short message is kept. Only records after the player's previous message count, so an earlier
  turn with the same text keeps its record. The `api-request` record of that turn holds hashes, not text, and is kept.
- **The count.** On the run's output line (`, 1 request record left out`), not in `runs.tsv`, whose columns `ReadAll`
  and the contract fix.
- **Trust.** Read from Claude Code 2.1.332's code: `projects[<path>].hasTrustDialogAccepted` in the global config,
  the path with `/` on Windows; a folder above counts, but not above a git repository's root. The config is
  `.claude.json` beside `~/.claude` (in `CLAUDE_CONFIG_DIR` when set). `Program.Main` passes that path; the tests get
  the file beside their own Claude Code folder. Case is ignored on Windows.
- **Where `prepare` checks.** After making the copy and before `lock.json`, since a folder that does not exist yet
  cannot be trusted. The refused copy stays, with its marker, so the maintainer opens it once and runs `prepare`
  again. That run makes a marked copy again from nothing and deletes its project folder's logs, so the trust session
  (the kit's start hook, its log) leaves nothing in the trial.
- **FR-004.** A replayed turn whose hook outputs are all blank, where the original's are not, fails as
  `no hook output where play had some`, which `allow.tsv` cannot document.

## Constitution Check

| Principle | Result |
|---|---|
| Core 1 Consistency | Pass. The slip test measures play only if its forks see what play saw |
| Core 2 Fun | Pass. No change to play |
| Core 3, Development 1 Cost | Pass. 0 bytes to `kit/dm-rules.md` and to every skill; a developer tool |
| Development 2 Migration | Pass. None needed: no campaign file changes |
| Development 3 One step | Pass. A developer tool, not released |
| Development 4 Grounded | Pass. The record's shape and the trust rule are read from Claude Code 2.1.332's code; the record's place and the hook's output are checked on the maintainer's computer (SC-001, SC-002) |
| Development 6 One home | Pass. Trust's home is `Trust`; the request records' is `LogRewriter` |
| Development 7 | Pass. The tests use invented logs in a temporary folder |
| Documentation 4 | Planned: spec 024's contract, development.md, decisions.md, roadmap.md |
