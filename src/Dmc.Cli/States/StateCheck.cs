using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// <c>dmc state check</c>, the full save's list (spec 050 FR-005, plan R6): each break of the state's rules; each open
/// order, so DMC closes it or keeps it with a reason; each order past its due date or kept at three full saves; each
/// temporary worn item past its <c>until</c> date or with an end that is not a date; and each line of the latest session
/// log (its loose ends among them) or of <c>dm-notes.md</c> that restates an open order instead of naming it. One line each.
/// </summary>
internal static class StateCheck
{
    /// <summary>The fewest characters of an order's text that count as a restatement when found elsewhere.</summary>
    const int RestatedAt = 20;

    /// <summary>The full saves that may keep an order open before it is listed as stale.</summary>
    const int KeptAtMost = 2;

    /// <summary>The findings for a campaign, in this order: rules, orders, worn items, restatements.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <exception cref="DmcException">The campaign has no <c>game-state.json</c>, or it cannot be read.</exception>
    public static List<string> Findings(string folder, string campaign)
    {
        string root = Path.Combine(folder, "adventures", campaign);
        var state = StateFile.Read(root, out string? error);
        if (error is not null)
            throw new DmcException(error);
        if (state is null)
            throw new DmcException($"{campaign} has no {StateFile.Name} (it comes with the game-state migration)");
        var findings = StateRules.Check(SceneBook.For(folder, campaign), state, StateRules.PersonsOf(root));
        var today = InWorldDate.Of(state.Date);

        foreach (var order in state.Orders.Where(o => o.State == OrderState.Open))
        {
            findings.Add($"open order{StatePrint.Order(order, sources: true)[1..]}: close it (done or dropped, with the scene) or keep it with a reason");
            if (today is { } now && InWorldDate.Of(order.Due) is { } due && due.IsBefore(now) == true)
                findings.Add($"order {order.Id} is past its due date ({order.Due})");
            if (order.KeptOpen.Count > KeptAtMost)
                findings.Add($"order {order.Id} has been kept open at {order.KeptOpen.Count} full saves: settle it in play, or drop it");
        }

        foreach (var record in RecordFiles.Read(root).Records)
            for (int i = 0; i < record.Lists.Count; i++)
            {
                var entry = record.Lists[i];
                if (entry.Until is not { } until)
                    continue;
                string where = $"{record.Label} list {i + 1} ({record.Person}'s {RecordRules.LooksList}, until {until})";
                if (InWorldDate.Of(until) is { } end)
                {
                    if (today is { } now && end.IsBefore(now) == true)
                        findings.Add($"{where}: its date has passed: take it off, or set a new end");
                }
                else
                    findings.Add($"{where}: temporary: keep it on, or take it off");
            }

        foreach (var (file, line, order) in Restated(root, state))
            findings.Add($"{file}:{line} restates order {order.Id}: name it by its id instead");
        return findings;
    }

    /// <summary>
    /// Each line of the latest session log, its loose ends among them, and of <c>story/dm-notes.md</c>, that holds an open order's
    /// text (its first <see cref="RestatedAt"/> characters or more, ignoring case).
    /// </summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="state">The state.</param>
    static IEnumerable<(string File, int Line, StateOrder Order)> Restated(string root, GameStateRecord state)
    {
        var open = state.Orders.Where(o => o.State == OrderState.Open && o.Text?.Trim().Length >= RestatedAt).ToList();
        if (open.Count == 0)
            yield break;
        var files = new List<string>();
        string sessions = Path.Combine(root, "story", "sessions");
        // The latest log by its number, as the scene book finds the session in play, not by the file name's text.
        if (Directory.Exists(sessions) && Directory.EnumerateFiles(sessions, "session-*.md")
                .Select(f => (File: f, Number: int.TryParse(Path.GetFileNameWithoutExtension(f)["session-".Length..], out int n) ? n : -1))
                .Where(f => f.Number >= 0).OrderBy(f => f.Number).LastOrDefault() is { File: { } latest })
            files.Add(latest);
        string notes = Path.Combine(root, "story", "dm-notes.md");
        if (File.Exists(notes))
            files.Add(notes);
        foreach (string path in files)
        {
            string label = Path.GetRelativePath(root, path).Replace('\\', '/');
            var lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
                foreach (var order in open)
                    if (lines[i].Contains(order.Text!.Trim()[..RestatedAt], StringComparison.OrdinalIgnoreCase))
                        yield return (label, i + 1, order);
        }
    }
}
