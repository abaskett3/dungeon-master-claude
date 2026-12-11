using Dmc.Calendar;
using Dmc.PersonRecords;
using Dmc.Tests.Campaign;
using Dmc.Tests.Support;

namespace Dmc.Tests.Calendar;

/// <summary>
/// A calendar as data (spec 056, issue #337): the kit's two calendars, Harptos proper (the default, no week) and
/// Greyhawk (a week that starts again each month, festivals outside it), a calendar a campaign makes up, a week a
/// campaign adds to a shipped calendar, and the refusals of a <c>calendar.json</c> that does not read.
/// </summary>
[TestClass]
public sealed class CalendarSystemTests
{
    /// <summary>A calendar a player made up: two months around a named day, a leap day every third year, a five-day week.</summary>
    const string Tide = """
{
  "calendar": {
    "name": "Tide",
    "era": "AT",
    "months": [ { "name": "Ebb", "days": 20 }, { "name": "the Turn", "days": 1, "festival": true }, { "name": "High Flow", "days": 20 } ],
    "leap": { "name": "Slack", "after": "the Turn", "every": 3 },
    "week": { "days": ["Oneday", "Twoday", "Threeday", "Fourday", "Fiveday"] }
  },
  "weekday": { "date": "the 1st of Ebb, 12 AT", "is": "Oneday" }
}
""";

    /// <summary>Runs <c>dmc</c> in this process.</summary>
    /// <param name="args">The arguments.</param>
    static ProcessResult Dmc(params string[] args) => DmcRunner.InProcess(args);

    /// <summary>The kit ships Harptos and Greyhawk, and Harptos is the calendar of a campaign that names none.</summary>
    [TestMethod]
    public void TheKitShipsHarptosAndGreyhawkAndHarptosIsTheDefault()
    {
        CollectionAssert.AreEqual(new[] { "greyhawk", "harptos" }, CalendarSystem.ShippedNames.ToArray());
        Assert.AreEqual("Harptos", CalendarSystem.Default.Name);
        Assert.AreEqual("Harptos", CampaignCalendar.Default.System.Name);
    }

    /// <summary>Harptos proper has no week, so a date comes back with no weekday.</summary>
    [TestMethod]
    public void HarptosProperHasNoWeekdayAndItsDatesComeBackAsWritten()
    {
        var h = CalendarSystem.Default;
        Assert.AreEqual(365, h.DaysIn(1493));
        Assert.AreEqual(366, h.DaysIn(1492));
        Assert.IsEmpty(h.Weekdays);
        Assert.IsNull(h.Weekday(h.FromMonth(1493, 9, 30)!.Value, null));
        Assert.AreEqual("Midsummer, 1493 DR", h.FullText(h.FromFestival(1493, "Midsummer")!.Value, null));
        Assert.AreEqual("the 1st of Hammer, 1492 DR", h.FullText(h.FromMonth(1492, 1, 1)!.Value, null));
        Assert.AreEqual("met on the 28th of Eleint, 1493 DR", h.Full("met on the 28th of Eleint, 1493 DR", null));
    }

    /// <summary>A campaign with no <c>calendar.json</c> keeps Harptos proper, and the commands return its dates with no weekday.</summary>
    [TestMethod]
    public void ACampaignWithNoCalendarFileGetsBareDatesFromTheCommands()
    {
        using var root = CalendarOutputTests.Campaign("{}");
        Assert.AreEqual("the 15th of Flamerule, 1492 DR", Dmc("calendar", "today", MigrationRoot.Name).StdoutLines[0]);
        Assert.AreEqual("Highharvestide, 1493 DR", Dmc("calendar", "day", MigrationRoot.Name, "Highharvestide, 1493 DR").StdoutLines[0]);
        File.Delete(root.Campaign() + "/calendar.json");
        Assert.AreEqual("the 15th of Flamerule, 1492 DR", Dmc("calendar", "today", MigrationRoot.Name).StdoutLines[0]);
    }

    /// <summary>Greyhawk's year is twelve months and four festivals, 360 days, as the 2024 DMG gives it.</summary>
    [TestMethod]
    public void GreyhawksYearIsSixteenEntriesOfThreeHundredSixtyDays()
    {
        var g = CalendarSystem.Shipped("greyhawk")!;
        Assert.AreEqual(360, g.DaysIn(576));
        Assert.AreEqual(360, g.DaysIn(580), "no leap day");
        Assert.AreEqual("CY", g.Era);
        Assert.AreEqual(16, g.Months.Count, "twelve months and four festivals, each written with a day number");
        Assert.AreEqual("the 3rd of Needfest, 576 CY", g.Text(new CalendarDate(576, 3)));
        Assert.AreEqual("the 1st of Fireseek, 576 CY", g.Text(new CalendarDate(576, 7)));
        Assert.AreEqual("the 28th of Sunsebb, 576 CY", g.Text(new CalendarDate(576, 360)));
        Assert.AreEqual("the 1st of Needfest, 577 CY", g.Text(g.AddDays(new CalendarDate(576, 360), 1)));
        Assert.AreEqual(new CalendarDate(576, 7), g.First("the 1st of Fireseek, 576 CY"));
        Assert.AreEqual(g.FromMonth(576, 15, 4), g.First("the 4th of Ready'reat, 576 CY"));
        Assert.IsNull(g.First("the 29th of Fireseek, 576 CY"), "a month has twenty-eight days");
        Assert.IsNull(g.First("the 7th of Needfest, 576 CY"), "a festival has six");
    }

    /// <summary>Greyhawk's week starts each month on Starday, and its festival weeks have no weekday.</summary>
    [TestMethod]
    public void GreyhawksWeekStartsEachMonthOnStardayAndLeavesTheFestivalsOut()
    {
        var g = CalendarSystem.Shipped("greyhawk")!;
        Assert.IsFalse(g.NeedsReference);
        Assert.AreEqual("Starday", g.Weekday(g.First("the 1st of Fireseek, 576 CY")!.Value, null));
        Assert.AreEqual("Freeday", g.Weekday(g.First("the 28th of Fireseek, 576 CY")!.Value, null));
        Assert.AreEqual("Starday", g.Weekday(g.First("the 1st of Readying, 576 CY")!.Value, null));
        Assert.AreEqual("Godsday", g.Weekday(g.First("the 4th of Planting, 577 CY")!.Value, null));
        Assert.IsNull(g.Weekday(g.First("the 3rd of Growfest, 576 CY")!.Value, null), "a festival is outside the weeks");
        Assert.AreEqual("on Starday the 1st of Fireseek, 576 CY, and the 3rd of Growfest, 576 CY",
            g.Full("on the 1st of Fireseek, 576 CY, and the 3rd of Growfest, 576 CY", null));
    }

    /// <summary>A Greyhawk campaign needs no weekday reference, since its week starts again each month.</summary>
    [TestMethod]
    public void AGreyhawkCampaignGetsItsWeekdaysWithNoReference()
    {
        using var root = CalendarOutputTests.Campaign("""{ "calendar": "greyhawk" }""");
        Assert.AreEqual("Moonday the 3rd of Wealsun, 576 CY", Dmc("calendar", "day", MigrationRoot.Name, "the 3rd of Wealsun, 576 CY").StdoutLines[0]);
        Assert.AreEqual("the 2nd of Richfest, 576 CY", Dmc("calendar", "day", MigrationRoot.Name, "the 2nd of Richfest, 576 CY").StdoutLines[0]);
        Assert.AreEqual("dmc calendar: \"the 29th of Wealsun, 576 CY\" is not a day of the Greyhawk calendar (Wealsun has twenty-eight days)",
            Dmc("calendar", "day", MigrationRoot.Name, "the 29th of Wealsun, 576 CY").Stderr.Trim());
        Assert.AreEqual("dmc calendar: \"the 7th of Needfest, 576 CY\" is not a day of the Greyhawk calendar (Needfest has six days)",
            Dmc("calendar", "day", MigrationRoot.Name, "the 7th of Needfest, 576 CY").Stderr.Trim());
        Assert.AreEqual("dmc calendar: \"the 3rd of Wealsun\" has no year: write it with its year (<year> CY)",
            Dmc("calendar", "day", MigrationRoot.Name, "the 3rd of Wealsun").Stderr.Trim());
    }

    /// <summary>An era that ends in a point (<c>A.R.</c>) is read before a comma and at the end of a line.</summary>
    [TestMethod]
    public void AnEraThatEndsInAPointIsRead()
    {
        var c = CalendarFile.Parse("""{ "calendar": { "name": "Frost", "era": "A.R.", "months": [ { "name": "Frost", "days": 30 }, { "name": "Thaw", "days": 30 } ] } }""").System;
        Assert.AreEqual("the 3rd of Frost, 412 A.R.", c.Text(c.First("on the 3rd of Frost, 412 A.R., we left")!.Value));
        Assert.IsNotNull(c.First("the 3rd of Frost, 412 A.R."));
        Assert.IsNull(RecordDates.Error("on the 3rd of Frost, 412 A.R., we left", c));
        Assert.IsNull(RecordDates.Error("on the 3rd of Frost, 412 A.R.", c));
    }

    /// <summary>A calendar the player writes out counts its own leap day and week.</summary>
    [TestMethod]
    public void ACalendarAPlayerMakesUpCountsItsLeapDayAndWeek()
    {
        var tide = CalendarFile.Parse(Tide);
        var t = tide.System;
        Assert.AreEqual(41, t.DaysIn(13));
        Assert.AreEqual(42, t.DaysIn(12), "Slack comes in a year divisible by three");
        Assert.AreEqual("Slack, 12 AT", t.Text(t.AddDays(t.FromFestival(12, "the Turn")!.Value, 1)));
        Assert.IsNull(t.FromFestival(13, "Slack"));
        Assert.AreEqual("the 1st of High Flow, 13 AT", t.Text(t.AddDays(t.FromFestival(13, "Turn")!.Value, 1)));
        Assert.AreEqual("Oneday the 1st of Ebb, 12 AT", t.FullText(t.FromMonth(12, 1, 1)!.Value, tide.Reference));
        Assert.AreEqual("Oneday, the Turn, 12 AT", t.FullText(t.FromFestival(12, "the Turn")!.Value, tide.Reference), "the week runs through the named days");
        Assert.AreEqual("Twoday, Slack, 12 AT", tide.Full("Slack, 12 AT"));
        Assert.AreEqual("Threeday the 1st of High Flow, 12 AT", tide.Full("the 1st of High Flow, 12 AT"));
        Assert.AreEqual(t.FromMonth(13, 1, 1), t.AddDays(t.FromMonth(12, 2, 20)!.Value, 1));
    }

    /// <summary>A campaign can give a shipped calendar a week of its own.</summary>
    [TestMethod]
    public void ACampaignCanGiveAShippedCalendarAWeekOfItsOwn()
    {
        var c = CalendarFile.Parse("""
{ "calendar": "harptos", "week": { "days": ["First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth"], "monthly": true } }
""");
        Assert.AreEqual("Third the 13th of Eleint, 1493 DR", c.Full("the 13th of Eleint, 1493 DR"));
        Assert.AreEqual("Midsummer, 1493 DR", c.Full("Midsummer, 1493 DR"), "a named day is outside a monthly week");
        Assert.AreEqual(365, c.System.DaysIn(1493));
    }

    /// <summary>A <c>calendar.json</c> that does not read is refused in one line that says what is wrong.</summary>
    [TestMethod]
    public void ACalendarFileThatDoesNotReadIsRefusedInOneLine()
    {
        string Refusal(string json)
        {
            try
            {
                CalendarFile.Parse(json);
                return "read";
            }
            catch (DmcException e)
            {
                return e.Message;
            }
        }
        Assert.AreEqual("calendar.json: no calendar \"harptos-seven\" in the kit (greyhawk, harptos); write a calendar of your own as an object",
            Refusal("""{ "calendar": "harptos-seven" }"""));
        StringAssert.StartsWith(Refusal("""{ "weekday": { "date": "the 15th of Flamerule, 1492 DR", "is": "Thursday" } }"""),
            "calendar.json: \"weekday\" is given, but the Harptos calendar has no week: name the campaign's calendar in \"calendar\" (migration 015)");
        StringAssert.Contains(Refusal("""{ "calendar": "greyhawk", "weekday": { "date": "the 1st of Fireseek, 576 CY", "is": "Starday" } }"""), "starts again each month and needs none");
        Assert.AreEqual("calendar.json: calendar \"Mine\": no \"era\" (the letters written after a year)",
            Refusal("""{ "calendar": { "name": "Mine", "months": [ { "name": "One", "days": 30 } ] } }"""));
        Assert.AreEqual("calendar.json: calendar \"Mine\": \"One\" is named twice",
            Refusal("""{ "calendar": { "name": "Mine", "era": "M", "months": [ { "name": "One", "days": 30 }, { "name": "One", "days": 30 } ] } }"""));
        Assert.AreEqual("calendar.json: \"week\": calendar \"Harptos\": a week needs its \"days\", two or more", Refusal("""{ "calendar": "harptos", "week": {} }"""));
        StringAssert.StartsWith(Refusal("{"), "calendar.json: not JSON");
    }

    /// <summary>The calendar commands refuse a <c>calendar.json</c> that does not read, and the other commands return dates as written.</summary>
    [TestMethod]
    public void TheCalendarCommandsRefuseAFileThatDoesNotReadAndTheOthersReturnTheTextAsWritten()
    {
        using var root = CalendarOutputTests.Campaign("""{ "calendar": "harptos-seven" }""");
        var today = Dmc("calendar", "today", MigrationRoot.Name);
        Assert.AreEqual(1, today.ExitCode);
        StringAssert.StartsWith(today.Stderr, "dmc calendar: calendar.json: no calendar \"harptos-seven\"");
        StringAssert.Contains(Dmc("lookup", MigrationRoot.Name + "/story/canon.md", "People").Stdout, "since Highharvestide, 1493 DR (s1.3)");
    }

    /// <summary>The record date rule reads the campaign's own calendar, its months and its days.</summary>
    [TestMethod]
    public void TheRecordRuleReadsTheCampaignsCalendar()
    {
        var g = CalendarSystem.Shipped("greyhawk")!;
        Assert.IsNull(RecordDates.Error("met on the 28th of Fireseek, 576 CY", g));
        Assert.AreEqual("\"the 29th\" is not a Greyhawk date: Fireseek has twenty-eight days", RecordDates.Error("met on the 29th of Fireseek, 576 CY", g));
        Assert.AreEqual("\"the 20th\" is not a Greyhawk date: Needfest has six days", RecordDates.Error("born the 20th of Needfest, 591 CY", g));
        Assert.AreEqual("\"the 7th\" is not a Greyhawk date: Needfest has six days", RecordDates.Error("born Needfest the 7th, 591 CY", g));
        Assert.IsNull(RecordDates.Error("born the 6th of Needfest, 591 CY", g));
        Assert.AreEqual("\"the 4th of Planting\" has no year: write the full in-world date with its year (<year> CY)", RecordDates.Error("the 4th of Planting", g));
        Assert.IsNull(RecordDates.Error("the 3rd of Harvester", null), "not a Harptos month");
        Assert.AreEqual("\"the 28th\" has no month: if it is a date, write its month and year (the 28th of <month>, <year> CY)", RecordDates.Warning("back on the 28th", g));
        Assert.IsNull(RecordDates.Warning("back on the 29th", g), "no Greyhawk month has a 29th");
        Assert.AreEqual("\"the 2nd of Midsummer\" is not a Harptos date: a festival day has no day number (write \"Midsummer, <year> DR\")", RecordDates.Error("on the 2nd of Midsummer"));
    }
}
