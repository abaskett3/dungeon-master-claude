# Quickstart: the trial of #258, on the maintainer's computer

1. Post the pass line on #258 before any run (spec.md SC-003): held-out sessions from 2026-11-18, seeds 258, every
   flag up to 60 (else a random 60), 80% or more real of at least 20, the misses from a random 100.
2. Check the live campaign has `records/` (standard 10 or later). A campaign without it gives no flags.
3. Run, with the work folder outside the DMC folder:

   ```
   dotnet run --project src/Dmc.SlipTest -- labels --folder D:\Claude\dmc --work D:\Claude\slip-test\258-labels
   ```

4. Label `real` in `flags.tsv` (rows with `check` = `yes`) and in `sample.tsv`, from the session logs and the Claude
   Code log up to each edit (contracts/slip-test-labels.md § The hand check). An agent may label them; the player
   checks ten of its verdicts.
5. `dotnet run --project src/Dmc.SlipTest -- labels-score --work D:\Claude\slip-test\258-labels`, and post the score
   on #258 with the counts of `summary.txt`. Quote no play.
6. On a pass: the wiring PR adds the hook (contracts/dmc-labels.md), changes `kit/dm-rules.md:81` so `game-state.md`
   is no longer a place for labels, runs SC-004's fork test, and says `Closes #258`. On a fail: #258 closes with the
   result.
