using System.Text.Json;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// The check after each edit of <c>game-state.md</c> once its lines are checked (spec 050 FR-007, FR-019), reached from <c>dmc records edited</c>
/// (<see cref="RecordEdit.Decide"/>) so the hook stays one command. It refuses, in one line: a line <c>dmc</c> cannot
/// read, or one that breaks <see cref="StateRules"/>; a fact or place whose value the edit changed while its source is not
/// the session in play, the player's words or <c>inference</c> (plan R3); and a change of the in-world day that leaves a
/// player character with no place (FR-003, plan R4); a closed quest changed or any quest taken out, or a quest id the
/// history already holds (FR-015, FR-016). When the edit moves the scene, it passes with a note naming who went with it
/// and who did not (research R13); when it moves the in-world time past a quest's deadline or check-by time, with a note
/// naming each (FR-014).
/// </summary>
internal static class StateEdit
{
    /// <summary>Decides one edit of the state.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    /// <param name="response">The hook's <c>tool_response</c>, or null.</param>
    public static RecordEdit.Outcome Decide(string folder, string campaign, string campaignFolder, JsonElement tool, string toolName, JsonElement? response)
    {
        string path = StateFile.PathIn(campaignFolder);
        string now = File.Exists(path) ? File.ReadAllText(path) : "";
        if (StateFile.Parse(now, out var state) is { } bad)
            return Refuse(bad);
        var scenes = SceneBook.For(folder, campaign);
        var persons = StateRules.PersonsOf(campaignFolder);
        if (StateRules.Check(scenes, state!, persons) is { Count: > 0 } errors)
            return Refuse(Several(errors));
        if (QuestHistory.Check(scenes, [.. QuestHistory.Read(campaignFolder, out _)], state, StateRules.Persons.None).FirstOrDefault(e => e.StartsWith(StateFile.Name, StringComparison.Ordinal)) is { } reused)
            return Refuse(reused);

        string was = RecordEdit.OriginalFile(response) ?? RecordEdit.Undone(now, tool, toolName);
        // The edit that first gives the file its checked shape (migration 012) has nothing to compare with.
        if (was.Length == 0 || !StateFile.IsChecked(was) || StateFile.Parse(was, out var before) is not null || before is null)
            return RecordEdit.Outcome.Pass;
        if (Stale(scenes, before, state!) is { } stale)
            return Refuse(stale);
        if (Unplaced(before, state!, persons) is { } unplaced)
            return Refuse(unplaced);
        if (Moved(before, state!) is { } moved)
            return Refuse(moved);
        if (Frozen(before, state!) is { } frozen)
            return Refuse(frozen);
        var notes = new[] { Along(before, state!), Passed(before, state!) }.OfType<string>().ToList();
        return notes.Count > 0 ? new RecordEdit.Outcome(null, "dmc records: " + string.Join(" ", notes)) : RecordEdit.Outcome.Pass;
    }

    /// <summary>The most a refusal names: one refusal for every break would cost a request each (the cost check of T047).</summary>
    const int MostBreaks = 3;

    /// <summary>The first breaks, joined into one line, with how many more there are.</summary>
    /// <param name="errors">Every break, in the file's order.</param>
    internal static string Several(IReadOnlyList<string> errors) =>
        string.Join("; ", errors.Take(MostBreaks)) + (errors.Count > MostBreaks ? $"; and {errors.Count - MostBreaks} more" : "");

    /// <summary>The refusal's one line.</summary>
    /// <param name="error">What is wrong.</param>
    static RecordEdit.Outcome Refuse(string error) =>
        new($"dmc records: {error}. Fix {StateFile.Name} now, or put it back as it was.", null);

    /// <summary>
    /// The first fact or place whose value changed while its source is not fresh (plan R3), as a line; null when there is
    /// none, or when the campaign has no session log to tell the session in play.
    /// </summary>
    /// <param name="scenes">The campaign's scene book.</param>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    internal static string? Stale(SceneBook scenes, GameStateRecord before, GameStateRecord after)
    {
        int session = scenes.LatestSession;
        if (session == 0)
            return null;
        bool Fresh(string? source) => source is not null && (source == RecordSource.Inference || RecordSource.PlayerWords(source) is not null
            || RecordSource.Scene(source) is { Campaign: null } scene && scene.Session == session);
        string Why(string what, string? source) =>
            $"{StateFile.Name} {what}: its value changed, so its source must be a scene of the session in play (s{session}.N), player: \"…\" or inference, not \"{source}\"";
        var stale = new List<string>();
        for (int i = 0; i < after.Facts.Count; i++)
        {
            var fact = after.Facts[i];
            var old = before.Facts.FirstOrDefault(f => GameStateRecord.Same(f.Key, fact.Key) && GameStateRecord.Same(f.Section, fact.Section) && GameStateRecord.Same(f.Person, fact.Person));
            if (old is not null && old.Value != fact.Value && !Fresh(fact.Source))
                stale.Add(Why(fact.Line > 0 ? $"line {fact.Line} ({fact.Key})" : $"fact {i + 1} ({fact.Key})", fact.Source));
        }
        for (int i = 0; i < after.Places.Count; i++)
        {
            var place = after.Places[i];
            var old = before.Places.FirstOrDefault(p => GameStateRecord.Same(p.Person, place.Person));
            if (old is not null && !GameStateRecord.Same(old.Where, place.Where) && !Fresh(place.Source))
                stale.Add(Why(place.Line > 0 ? $"line {place.Line} ({place.Person})" : $"place {i + 1} ({place.Person})", place.Source));
        }
        return stale.Count == 0 ? null : Several(stale) + StateRules.LatestScene(scenes);
    }

    /// <summary>
    /// When the edit changed the in-world day, the first player character with no place, as a line; null when the day is
    /// the same, either date cannot be read, or every player character has one (FR-003).
    /// </summary>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    /// <param name="persons">The campaign's persons and player characters.</param>
    internal static string? Unplaced(GameStateRecord before, GameStateRecord after, StateRules.Persons persons)
    {
        if (InWorldDate.Of(before.Date) is not { } from || InWorldDate.Of(after.Date) is not { } to || from == to)
            return null;
        foreach (string pc in persons.Pcs.Order(StringComparer.Ordinal))
            if (!after.Places.Any(p => GameStateRecord.Same(p.Person, pc) && !string.IsNullOrWhiteSpace(p.Where)))
                return $"{StateFile.Name}: the in-world day changed and {pc} has no place; set it under ## {StateMarkdown.Places} in the same edit (a time jump moves the player character)";
        return null;
    }

    /// <summary>
    /// When the edit changed the scene's Location and nobody's place is there (<see cref="StatePrint.AtScene"/>), as a
    /// line, so Present never prints "none" because the places were left behind; null otherwise (spec 050 FR-002).
    /// </summary>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    internal static string? Moved(GameStateRecord before, GameStateRecord after)
    {
        string? from = before.SceneLocation, to = after.SceneLocation;
        if (string.IsNullOrWhiteSpace(to) || GameStateRecord.Same(from, to) || after.Places.Any(p => StatePrint.AtScene(p.Where, to)))
            return null;
        return $"{StateFile.Name}: the scene's Location changed to \"{to.Trim()}\" and nobody's place is there; set the place of each person who goes with it to \"here\" in the same edit";
    }

    /// <summary>
    /// A closed quest whose fields the edit changed, or a quest the edit took out, as a line; null when there is none
    /// (FR-015): a closed quest is frozen and leaves only through <c>dmc state archive</c>, and an open one is closed,
    /// never deleted, so what happened stays known.
    /// </summary>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    internal static string? Frozen(GameStateRecord before, GameStateRecord after)
    {
        foreach (var old in before.Quests.Where(q => q.Id is not null))
        {
            var now = after.Quests.FirstOrDefault(q => q.Id == old.Id);
            if (now is null)
                return old.IsOpen
                    ? $"{StateFile.Name}: quest {old.Id} was taken out; close it instead (\"; done sN.M\", \"; dropped sN.M\" or \"; missed sN.M\", and move it under its heading), so what happened stays known"
                    : $"{StateFile.Name}: quest {old.Id} is {old.State} and leaves {StateFile.Name} only through dmc state archive at the full save";
            if (!old.IsOpen && now.Fingerprint != old.Fingerprint)
                return $"{StateFile.Name}: quest {old.Id} is {old.State}, so it is never edited; a late follow-up is a new quest";
        }
        return null;
    }

    /// <summary>
    /// When the edit moved the in-world time past an open quest's deadline or check-by time, a note naming each, so the
    /// story can react to a missed errand and an event can be asked about (FR-014); null when none passed.
    /// </summary>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    internal static string? Passed(GameStateRecord before, GameStateRecord after)
    {
        var lines = new List<string>();
        foreach (var quest in after.Quests.Where(q => q.IsOpen))
        {
            if (quest.Due is { } due && QuestClock.Passed(due, after.Date) == true && QuestClock.Passed(due, before.Date) != true)
                lines.Add($"{quest.Id}'s time ({due}) has passed: it now prints as missed. Was it done in time (mark it done), or missed? Does anyone react?");
            if (quest.Ask is { } ask && QuestClock.Passed(ask, after.Date) == true && QuestClock.Passed(ask, before.Date) != true)
                lines.Add($"{quest.Id} waits on an event ({quest.Text}): has it happened? Close it, or set a new \"; ask …\".");
        }
        return lines.Count == 0 ? null : $"{StateFile.Name}: the in-world time moved. " + string.Join(" ", lines);
    }

    /// <summary>The most people <see cref="Along"/> names as not in the scene before it gives a count instead.</summary>
    const int MostNamed = 8;

    /// <summary>
    /// When the edit changed the scene's Location, a note naming who moved with it (place <c>here</c>, with any spot, so
    /// a spot that is not in the new scene shows), who did not, with their places, and the running fight's rows with
    /// their cells, so a person who stayed behind is not carried along, one who came is not left out, and a fight is not
    /// left at the old place (research R13, R14); null when the Location did not change or nobody's place is
    /// <c>here</c>, which <see cref="Moved"/> refuses.
    /// </summary>
    /// <param name="before">The state before the edit.</param>
    /// <param name="after">The state after it.</param>
    internal static string? Along(GameStateRecord before, GameStateRecord after)
    {
        string? from = before.SceneLocation, to = after.SceneLocation;
        if (string.IsNullOrWhiteSpace(to) || GameStateRecord.Same(from, to))
            return null;
        var here = after.Places.Where(p => StatePrint.IsHere(p.Where)).Select(p => Spot(p.Where!) is { } spot ? $"{p.Person} ({spot})" : p.Person).ToList();
        if (here.Count == 0)
            return null;
        var away = after.Places.Where(p => !StatePrint.IsHere(p.Where) && !string.IsNullOrWhiteSpace(p.Where)).ToList();
        string rest = away.Count switch
        {
            0 => "Nobody has a place of their own.",
            <= MostNamed => "Not in it: " + string.Join("; ", away.Select(p => $"{p.Person} ({p.Where!.Trim()})")) + ".",
            _ => $"{away.Count} people have a place of their own.",
        };
        string fight = after.Combat is { Rows.Count: > 0 } combat
            ? " A fight is running: " + string.Join("; ", combat.Rows.Select(r => $"{Cell(r, "name")} at {Cell(r, "cell")}")) + "; if it moved with the scene, rewrite its cells, or end it."
            : "";
        return $"{StateFile.Name}: the scene moved to \"{to.Trim()}\". Moving with it (\"here\"): {string.Join(", ", here)}. {rest}{fight} " +
            "Check this against the story now: give anyone who stayed behind the place they stayed in, anyone who is in the new scene \"here\", and a spot only inside the new scene.";
    }

    /// <summary>The spot of a <c>here, &lt;spot&gt;</c> place, or null for a bare <c>here</c>.</summary>
    /// <param name="place">A place that <see cref="StatePrint.IsHere"/> accepts.</param>
    static string? Spot(string place)
    {
        int comma = place.IndexOf(',');
        return comma < 0 || place[(comma + 1)..].Trim() is not { Length: > 0 } spot ? null : spot;
    }

    /// <summary>A combat row's text in one column, or <c>?</c>.</summary>
    /// <param name="row">The row.</param>
    /// <param name="column">The column's name.</param>
    static string Cell(IReadOnlyList<(string Column, string Text)> row, string column) =>
        row.FirstOrDefault(c => c.Column == column).Text is { Length: > 0 } text ? text : "?";
}
