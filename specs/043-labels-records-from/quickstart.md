# Quickstart: The label backtest reads the campaigns from an audited copy

The contract is [contracts/slip-test-labels.md](contracts/slip-test-labels.md).

1. Tests:

   ```
   dotnet test tests/Dmc.Tests --filter "FullyQualifiedName~LabelBacktest"
   ```

2. On the maintainer's computer, after the PR merges, #258's trial (its pass line is on #258):

   ```
   dotnet run --project src/Dmc.SlipTest -- labels --folder D:\Claude\dmc --records-from D:\Claude\dm-036 --work D:\Claude\slip-test\258-labels
   ```

   Expected: `summary.txt` names `D:\Claude\dm-036` as the folder the campaigns were read from, and counts more than 0
   watched edits checked for `rorns-landing` (SC-003).

3. A work folder inside `D:\Claude\dm-036` is refused in one line.
