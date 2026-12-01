using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// <c>dmc state check</c>, the full save's list (spec 050 FR-005, plan R6): each break of the state's rules; each
/// present-moment line from an earlier session; each open order, so DMC closes it or keeps it with a reason; each order past its due date or kept at three full saves; each
/// temporary worn item past its <c>until</c> date or with an end that is not a date; and each line of the latest session
/// log (its loose ends among them) or of <c>dm-notes.md</c> that restates an open order instead of naming it. One line each.
/// </summary>
internal static class StateCheck
{
    /// <summary>The fewest characters of an order's text that count as a restatement when found elsewhere.</summary>
    const int RestatedAt = 20;

    /// <summary>The full saves that may keep an order open before it is listed as stale.</summary>
    const int KeptAtMost = 2;

    /// <summary>
    /// The lists that hold the present moment only, whose entries a full save asks about when they come from an earlier
    /// session: spec 050's slip test (2026-11-30) found both arms keeping stale lines of these at every save, the source
    /// of most of its stale orders.
    /// </summary>
    static readonly string[] MomentLists = ["What is happening", "Pending"];

    /// <summary>The facts that hold the present moment only, asked about as <see cref="MomentLists"/> are.</summary>
    static readonly string[] MomentFacts = ["The player was about to"];

    /// <summary>
    /// The lists of standing rules, asked about as <see cref="MomentLists"/> are but with their own question (research
    /// R15): an earlier session's plan filed as a rule went stale at every full save of the quick check of 2026-12-01.
    /// </summary>
    static readonly string[] StandingLists = ["Standing orders"];

    /// <summary>The findings for a campaign, in this order: rules, present-moment lines from earlier sessions, orders, worn items, restatements.</summary>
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
        var scenes = SceneBook.For(folder, campaign);
        var findings = StateRules.Check(scenes, state, StateRules.PersonsOf(root));
        var today = InWorldDate.Of(state.Date);
        findings.AddRange(Earlier(state, scenes.LatestSession));

        foreach (var order in state.Orders.Where(o => o.State == OrderState.Open))
        {
            findings.Add($"open order{StatePrint.Order(order, sources: true)[1..]}: did this session carry it out or call it off? Then close it (done or dropped, with the scene); if not, keep it with a reason");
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
    /// Each present-moment line (<see cref="MomentLists"/>, <see cref="MomentFacts"/>) and standing rule (<see cref="StandingLists"/>) whose source is a scene of this
    /// campaign from before the session in play, to confirm with this session's scene or take off; none when the campaign
    /// has no session log.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <param name="session">The session in play, from the latest session log; 0 for none.</param>
    static IEnumerable<string> Earlier(GameStateRecord state, int session)
    {
        if (session == 0)
            yield break;
        bool Old(string? source) => source is not null && RecordSource.Scene(source) is { Campaign: null } scene && scene.Session < session;
        const string Ask = "still so now? Write it again with a scene of this session, or take it off";
        const string AskStanding = "still a rule in force here? A plan or errand is an order (oN); a rule no longer in play goes; one that holds, write it again with a scene of this session";
        for (int i = 0; i < state.Facts.Count; i++)
        {
            var fact = state.Facts[i];
            if (MomentFacts.Any(k => GameStateRecord.Same(fact.Key, k)) && Old(fact.Source))
                yield return $"{StateFile.Name} fact {i + 1} ({fact.Key}): from {fact.Source}, before this session: {Ask}";
        }
        for (int i = 0; i < state.Lists.Count; i++)
        {
            var entry = state.Lists[i];
            if (MomentLists.Any(l => GameStateRecord.Same(entry.List, l)) && Old(entry.Source))
                yield return $"{StateFile.Name} list entry {i + 1} ({entry.List}): from {entry.Source}, before this session: {Ask}";
            else if (StandingLists.Any(l => GameStateRecord.Same(entry.List, l)) && Old(entry.Source))
                yield return $"{StateFile.Name} list entry {i + 1} ({entry.List}): from {entry.Source}, before this session: {AskStanding}";
        }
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
