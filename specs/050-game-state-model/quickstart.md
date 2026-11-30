# Quickstart: checking spec 050 by hand

1. Publish and test: `dotnet publish src/Dmc.Cli -r win-x64 -o artifacts/bin`, then `dotnet test`.
2. In a scratch DMC folder (`artifacts/bin/dmc install --path <folder>`, in a terminal), copy
   `tests/Dmc.Tests/Fixtures/migrations/012/after/` in as a campaign at standard 12 and make it active.
3. `dmc state show <campaign>` prints the state with sources: Present is "Wren, Mara Quill", from `places`, and Plan
   and standing orders lists o1 and o2.
4. `dmc state check <campaign>` lists both open orders, each to close or keep with a reason.
5. In a `dmc play` session, add a second `Location` fact to the Scene with Edit: `dmc` refuses it (a second value for
   the key). Change Wren's HP and leave its source `s5.2`: refused (not a scene of the session in play). Move the
   in-world date to the 16th with Wren's place removed: refused (no place after a change of day).
6. Close o1 (`"state": "done", "closed": "s6.1"`): `dmc state show` no longer prints it, and `check` no longer lists it.
7. Migration 012 live run (T024): put `before/` in place at standard 11, start `dmc play`, ask DMC to bring the
   campaign's files up to date, and compare with `after/` (`.docs/development.md` § Changing a campaign-file standard,
   step 5).
8. T001 (done, read only on the maintainer's computer): `/mnt/project-files/slips/050-t001-local-prompt.md` in the
   project folder; the numbers are in plan.md § T001's result. T026 repeats its sections 2 to 4 after the migration.
9. The slip test (T027): build each point's overlay from the migration on a copy at that point, hash the overlays and
   post the pass line on #326, run the pilot, and run the counted trial only on the player's OK.
