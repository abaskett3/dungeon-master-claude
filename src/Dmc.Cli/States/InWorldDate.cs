using Dmc.Calendar;

namespace Dmc.States;

/// <summary>
/// An in-world date of the Harptos calendar (<see cref="Harptos"/>), read from the first date in a text: a day and a
/// month, or a festival day (spec 037 FR-007), and the year when one follows (<c>the 3rd of Eleint, 1492 DR, dusk</c>,
/// <c>Highharvestide, 1493 DR</c>). Used to tell a change of day (spec 050 FR-003) and a date that has passed (FR-005);
/// a text with no such date gives none, and is then compared by neither rule. Dates order by their day of the year, so
/// the 30th of Eleint, Highharvestide and the 1st of Marpenoth compare in that order.
/// </summary>
/// <param name="Year">The year, or null when the text gives none.</param>
/// <param name="DayOfYear">The day of the year; with no year, counted in a year with Shieldmeet.</param>
internal readonly record struct InWorldDate(int? Year, int DayOfYear)
{
    /// <summary>The first date in a text, or null when it holds none.</summary>
    /// <param name="text">The text.</param>
    public static InWorldDate? Of(string? text)
    {
        var all = Harptos.Find(text);
        // A date with its year wins over an earlier festival's name with none ("the eve of Midsummer, the 30th of Flamerule, 1492 DR").
        if (all.FirstOrDefault(f => f.Date is not null).Date is { } dated)
            return new InWorldDate(dated.Year, dated.DayOfYear);
        foreach (var found in all)
        {
            // No year: place the day in a year with Shieldmeet, so two such dates still order.
            var undated = found.Festival is { } festival ? Harptos.FromFestival(0, festival) : Harptos.FromMonth(0, found.Month, found.Day);
            if (undated is { } d)
                return new InWorldDate(null, d.DayOfYear);
        }
        return null;
    }

    /// <summary>
    /// The month the day belongs to, 1 to 12; a festival day takes the month before it (Highharvestide is Eleint's), so
    /// the month's sunrise and sunset (<see cref="Daylight"/>) hold on every day of the year.
    /// </summary>
    public int Month
    {
        get
        {
            for (int day = DayOfYear; ; day--)
                if (Harptos.Parts(new HarptosDate(Year ?? 0, day)).Month is var month and > 0)
                    return month;
        }
    }

    /// <summary>Whether this date is before another; null when one has a year and the other none.</summary>
    /// <param name="other">The other date.</param>
    public bool? IsBefore(InWorldDate other)
    {
        if (Year.HasValue != other.Year.HasValue)
            return null;
        return (Year ?? 0, DayOfYear).CompareTo((other.Year ?? 0, other.DayOfYear)) < 0;
    }
}
