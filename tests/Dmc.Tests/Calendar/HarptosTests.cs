using Dmc.Calendar;
using Dmc.PersonRecords;

namespace Dmc.Tests.Calendar;

/// <summary>
/// The Harptos calendar (spec 037 FR-001, FR-007, FR-010; tasks T004, T006a, T006b): months of 30 days and festival days,
/// Shieldmeet every fourth year, weekdays counted from one reference through festival days, and full dates on the way out.
/// </summary>
[TestClass]
public sealed class HarptosTests
{
    /// <summary>Harptos with seven-day weeks, Monday to Sunday, as a campaign's <c>calendar.json</c> writes it after migration 015.</summary>
    internal static readonly CalendarSystem H = CalendarFile.Parse(CalendarOutputTests.SevenDayHarptosCalendar).System;

    /// <summary>Rorn's Landing's reference: the 1st of Hammer, 1494 DR, is a Tuesday (the player's ruling).</summary>
    static readonly WeekdayReference Reference = new(H.FromMonth(1494, 1, 1)!.Value, H.WeekdayIndex("Tuesday"));

    [TestMethod]
    public void TheYearRunsThroughItsFestivalDays()
    {
        Assert.AreEqual(213, H.FromFestival(1493, "Midsummer")!.Value.DayOfYear);
        Assert.AreEqual(31, H.FromFestival(1493, "Midwinter")!.Value.DayOfYear);
        Assert.AreEqual(H.AddDays(H.FromMonth(1493, 1, 30)!.Value, 1), H.FromFestival(1493, "Midwinter"));
        Assert.AreEqual("Highharvestide, 1493 DR", H.Text(H.AddDays(H.FromMonth(1493, 9, 30)!.Value, 1)));
        Assert.AreEqual("the 1st of Marpenoth, 1493 DR", H.Text(H.AddDays(H.FromMonth(1493, 9, 30)!.Value, 2)));
        Assert.AreEqual(365, H.DaysIn(1493));
    }

    [TestMethod]
    public void ShieldmeetComesEveryFourthYearOnly()
    {
        Assert.IsNotNull(H.FromFestival(1492, "Shieldmeet"));
        Assert.IsNull(H.FromFestival(1493, "Shieldmeet"));
        Assert.AreEqual(366, H.DaysIn(1492));
        Assert.AreEqual("the 1st of Eleasis, 1492 DR", H.Text(H.AddDays(H.FromFestival(1492, "Shieldmeet")!.Value, 1)));
    }

    [TestMethod]
    public void ADatePastTheYearsEndRollsIntoTheNext()
    {
        var last = H.FromMonth(1492, 12, 30)!.Value;
        Assert.AreEqual(new CalendarDate(1493, 1), H.AddDays(last, 1));
        Assert.AreEqual(last, H.AddDays(new CalendarDate(1493, 1), -1));
        Assert.AreEqual(366, H.DaysBetween(new CalendarDate(1492, 1), new CalendarDate(1493, 1)));
    }

    [TestMethod]
    public void WeekdaysCountFromTheReferenceThroughFestivalDays()
    {
        var closing = H.FromMonth(1493, 9, 12)!.Value;
        Assert.AreEqual("Wednesday", H.Weekday(closing, Reference), "Rorn's Landing's last day");
        Assert.AreEqual(new CalendarDate(1494, 1), H.AddDays(closing, 111));
        Assert.AreEqual("Sunday the 30th of Eleint, 1493 DR", H.FullText(H.FromMonth(1493, 9, 30)!.Value, Reference));
        Assert.AreEqual("Monday, Highharvestide, 1493 DR", H.FullText(H.FromFestival(1493, "Highharvestide")!.Value, Reference));
        Assert.AreEqual("Tuesday the 1st of Marpenoth, 1493 DR", H.FullText(H.FromMonth(1493, 10, 1)!.Value, Reference));
    }

    [TestMethod]
    public void FullAddsTheWeekdayToADateWithItsYearAndLeavesTheRest()
    {
        Assert.AreEqual("- **In-world date and time**: Sunday the 30th of Eleint, 1493 DR, dusk (s1.2)",
            H.Full("- **In-world date and time**: the 30th of Eleint, 1493 DR, dusk (s1.2)", Reference));
        Assert.AreEqual("due Monday, Highharvestide, 1493 DR", H.Full("due Highharvestide, 1493 DR", Reference));
        Assert.AreEqual("on Friday the 30th of Eleint, 1493 DR", H.Full("on Friday the 30th of Eleint, 1493 DR", Reference), "a written weekday is left as written");
        Assert.AreEqual("the 30th of Eleint, and Highharvestide", H.Full("the 30th of Eleint, and Highharvestide", Reference), "no year: nothing to count");
        Assert.AreEqual("the 30th of Eleint, 1493 DR", H.Full("the 30th of Eleint, 1493 DR", null), "no reference: as written");
    }

    [TestMethod]
    public void ADayAboveThirtyIsNoDate()
    {
        Assert.IsNull(H.First("the 31st of Eleint, 1493 DR"));
        Assert.IsNull(H.FromMonth(1493, 9, 31));
    }

    [TestMethod]
    public void TheRecordRuleRefusesADayThatHarptosDoesNotHave()
    {
        StringAssert.Contains(RecordDates.Error("met on the 31st of Eleint, 1493 DR", H), "every month has thirty days");
        StringAssert.Contains(RecordDates.Error("on the 2nd of Midsummer, 1493 DR", H), "a festival day has no day number");
        Assert.IsNull(RecordDates.Error("on Midsummer, 1493 DR", H));
        Assert.IsNull(RecordDates.Error("Highharvestide is the miller's one day off", H), "a festival's name alone is the holiday, not a date");
    }

    [TestMethod]
    public void DatesOrderAcrossAFestivalDay()
    {
        var due = H.First("the 1st of Marpenoth, 1493 DR")!.Value;
        var festival = H.First("Highharvestide, 1493 DR, noon")!.Value;
        var after = H.First("the 2nd of Marpenoth, 1493 DR")!.Value;
        Assert.IsTrue(festival.CompareTo(due) < 0, "the festival comes before the 1st of Marpenoth");
        Assert.IsTrue(due.CompareTo(after) < 0);
        Assert.IsTrue(H.First("the 30th of Eleint, 1493 DR")!.Value.CompareTo(festival) < 0);
        Assert.AreEqual(festival, H.First("Highharvestide, 1493 DR"));
    }

    [TestMethod]
    public void ARangeGetsNoWeekdayInItsMiddle()
    {
        // The code review of PR 330: the range's end is no date of its own.
        Assert.AreEqual("the 8th to the 10th of Flamerule, 1493 DR", H.Full("the 8th to the 10th of Flamerule, 1493 DR", Reference));
        Assert.AreEqual("the 5th of Flamerule to the 9th of Eleasis, 1493 DR", H.Full("the 5th of Flamerule to the 9th of Eleasis, 1493 DR", Reference));
    }

    [TestMethod]
    public void ACountAfterADateIsNoYear()
    {
        Assert.AreEqual("On the 3rd of Ches, 120 orcs attacked", H.Full("On the 3rd of Ches, 120 orcs attacked", Reference));
        Assert.IsNull(H.First("the 5th of Kythorn, 300 gold paid"));
        Assert.AreEqual(new CalendarDate(1492, H.FromMonth(1492, 9, 3)!.Value.DayOfYear), H.First("the 3rd of Eleint, dusk, 1492 DR"));
        Assert.IsNotNull(H.First("hatched on the 12th Nightal 1492, at dusk"));
    }

    [TestMethod]
    public void AFestivalNameWithNoYearDoesNotHideTheDateAfterIt()
    {
        Assert.AreEqual(H.FromMonth(1492, 7, 30), H.First("the eve of Midsummer, the 30th of Flamerule, 1492 DR"));
    }
}
