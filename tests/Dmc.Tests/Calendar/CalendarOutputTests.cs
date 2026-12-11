using Dmc.Tests.Campaign;
using Dmc.Tests.Support;

namespace Dmc.Tests.Calendar;

/// <summary>
/// The output of every command that returns a campaign's dates full (spec 056 done line 1), pinned before the calendar
/// became data and unchanged after: <c>dmc calendar today</c> and <c>day</c>, <c>records show</c>, <c>recall</c> and
/// <c>lookup</c>, for a campaign that keeps Harptos with seven-day weeks (the closed campaigns' calendar).
/// </summary>
[TestClass]
public sealed class CalendarOutputTests
{
    /// <summary>Harptos with seven-day weeks, Monday to Sunday, running through the festival days, and no reference.</summary>
    internal const string SevenDayHarptosCalendar = """
{
  "calendar": "harptos",
  "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] }
}
""";

    /// <summary>
    /// The calendar of a campaign that keeps Harptos with seven-day weeks, as migration 015 leaves it: before spec 056
    /// the file held the <c>weekday</c> line alone, and these tests pinned its output then.
    /// </summary>
    internal const string SevenDayHarptos = """
{
  "calendar": "harptos",
  "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] },
  "weekday": { "date": "the 15th of Flamerule, 1492 DR", "is": "Thursday" }
}
""";

    /// <summary>A campaign from migration 014's fixture, with dates in its record, canon and game state.</summary>
    /// <param name="calendar">The campaign's <c>calendar.json</c>.</param>
    internal static MigrationRoot Campaign(string calendar)
    {
        var root = new MigrationRoot();
        MigrationFixtures.CopyInto("014", "after", root.Campaign());
        root.Write("calendar.json", calendar);
        root.Write("records/wren.json", root.Read("records/wren.json").Replace(
            "\"s1.3: pulled Mara from the sinkhole.\"", "\"s1.3: on the 30th of Eleint, 1493 DR, pulled Mara from the sinkhole.\""));
        root.Write("story/canon.md", root.Read("story/canon.md").Replace(
            "- **Mara Quill**: Wren's sworn companion (s1.3)", "- **Mara Quill**: Wren's sworn companion since Highharvestide, 1493 DR (s1.3)"));
        return root;
    }

    /// <summary>Runs <c>dmc</c> in this process.</summary>
    /// <param name="args">The arguments.</param>
    static ProcessResult Dmc(params string[] args) => DmcRunner.InProcess(args);

    /// <summary>The line of an output that holds a text.</summary>
    /// <param name="result">The output.</param>
    /// <param name="text">The text.</param>
    static string Line(ProcessResult result, string text) =>
        result.StdoutLines.FirstOrDefault(l => l.Contains(text, StringComparison.Ordinal)) ?? $"(no line with \"{text}\" in: {result})";

    /// <summary>A campaign that gives Harptos a seven-day week of its own gets the same weekdays from every command as before spec 056.</summary>
    [TestMethod]
    public void TheCommandsReturnTheSevenDayWeekdays()
    {
        using var root = Campaign(SevenDayHarptos);
        Assert.AreEqual("Thursday the 15th of Flamerule, 1492 DR", Dmc("calendar", "today", MigrationRoot.Name).StdoutLines[0]);
        Assert.AreEqual("Saturday, Highharvestide, 1493 DR", Dmc("calendar", "day", MigrationRoot.Name, "Highharvestide, 1493 DR").StdoutLines[0]);
        Assert.AreEqual("Friday the 30th of Eleint, 1493 DR", Dmc("calendar", "day", MigrationRoot.Name, "the 30th of Eleint, 1493 DR").StdoutLines[0]);
        StringAssert.Contains(Line(Dmc("records", "show", MigrationRoot.Name, "Wren"), "sinkhole"), "on Friday the 30th of Eleint, 1493 DR, pulled Mara");
        StringAssert.Contains(Line(Dmc("recall", MigrationRoot.Name, "sworn", "companion"), "sworn companion"), "since Saturday, Highharvestide, 1493 DR");
        StringAssert.Contains(Line(Dmc("lookup", MigrationRoot.Name + "/story/canon.md", "People"), "sworn companion"), "since Saturday, Highharvestide, 1493 DR");
    }

    /// <summary>A day the calendar does not have is refused with the calendar's name and the days its month has.</summary>
    [TestMethod]
    public void TheRefusalsOfADayNameTheCalendar()
    {
        using var root = Campaign(SevenDayHarptos);
        Assert.AreEqual("dmc calendar: \"the 31st of Eleint, 1493 DR\" is not a day of the Harptos calendar (a month has thirty days; Shieldmeet comes only in a year divisible by four)",
            Dmc("calendar", "day", MigrationRoot.Name, "the 31st of Eleint, 1493 DR").Stderr.Trim());
        Assert.AreEqual("dmc calendar: \"the 30th of Eleint\" has no year: write it with its year (<year> DR)",
            Dmc("calendar", "day", MigrationRoot.Name, "the 30th of Eleint").Stderr.Trim());
        Assert.AreEqual("dmc calendar: \"tomorrow\" is not a Harptos date (the 30th of Nightal, <year> DR; Midwinter, <year> DR)",
            Dmc("calendar", "day", MigrationRoot.Name, "tomorrow").Stderr.Trim());
    }
}
