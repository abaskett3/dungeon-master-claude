namespace Dmc.States;

/// <summary>
/// The one place that tells whether a quest's time has passed (spec 050 FR-014): the print, the full save's check, the
/// note after an edit and <c>dmc state archive</c> all ask here, so the reading of a time changes in one place. It
/// compares the day of <see cref="InWorldDate"/> and then the clock time of <see cref="Daylight.Time"/> (FR-013): a
/// deadline has passed once the scene is on a later day, or on its day at a later clock time. A deadline with no clock
/// time expires at the end of its day, and a scene time with none compares by day only. The calendar's day count
/// (#302) replaces the day comparison here when it comes.
/// </summary>
internal static class QuestClock
{
    /// <summary>Whether a time has passed by the scene's in-world date and time; null when either cannot be read.</summary>
    /// <param name="when">The quest's <c>due</c> or <c>ask</c>.</param>
    /// <param name="now">The scene's <c>In-world date and time</c>.</param>
    public static bool? Passed(string? when, string? now)
    {
        if (InWorldDate.Of(when) is not { } at || InWorldDate.Of(now) is not { } today)
            return null;
        if (at != today)
            return at.IsBefore(today);
        return Daylight.Time(when) is { } by && Daylight.Time(now) is { } time && by < time;
    }

    /// <summary>Whether a deadline or check-by time holds what this class compares: a full date and a clock time (FR-013).</summary>
    /// <param name="when">The text.</param>
    public static bool Readable(string? when) => InWorldDate.Of(when) is not null && Daylight.Time(when) is not null;

    /// <summary>Whether an open quest is past its deadline at the state's time: it prints under Missed (FR-014).</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="now">The scene's <c>In-world date and time</c>.</param>
    public static bool Overdue(StateQuest quest, string? now) => quest.IsOpen && Passed(quest.Due, now) == true;

    /// <summary>Whether an open quest is past its check-by time at the state's time (FR-018).</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="now">The scene's <c>In-world date and time</c>.</param>
    public static bool AskDue(StateQuest quest, string? now) => quest.IsOpen && Passed(quest.Ask, now) == true;
}
