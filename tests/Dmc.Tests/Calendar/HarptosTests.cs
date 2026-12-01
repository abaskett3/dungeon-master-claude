using Dmc.Calendar;
using Dmc.PersonRecords;
using Dmc.States;

namespace Dmc.Tests.Calendar;

/// <summary>
/// The Harptos calendar (spec 037 FR-001, FR-007, FR-010; tasks T004, T006a, T006b): months of 30 days and festival days,
/// Shieldmeet every fourth year, weekdays counted from one reference through festival days, and full dates on the way out.
/// </summary>
[TestClass]
public sealed class HarptosTests
{
    /// <summary>Rorn's Landing's reference: the 1st of Hammer, 1494 DR, is a Tuesday (the player's ruling).</summary>
    static readonly WeekdayReference Reference = new(Harptos.FromMonth(1494, 1, 1)!.Value, Harptos.WeekdayIndex("Tuesday"));

    [TestMethod]
    public void TheYearRunsThroughItsFestivalDays()
    {
        Assert.AreEqual(213, Harptos.FromFestival(1493, "Midsummer")!.Value.DayOfYear);
        Assert.AreEqual(31, Harptos.FromFestival(1493, "Midwinter")!.Value.DayOfYear);
        Assert.AreEqual(Harptos.FromMonth(1493, 1, 30)!.Value.AddDays(1), Harptos.FromFestival(1493, "Midwinter"));
        Assert.AreEqual("Highharvestide, 1493 DR", Harptos.Text(Harptos.FromMonth(1493, 9, 30)!.Value.AddDays(1)));
        Assert.AreEqual("the 1st of Marpenoth, 1493 DR", Harptos.Text(Harptos.FromMonth(1493, 9, 30)!.Value.AddDays(2)));
        Assert.AreEqual(365, Harptos.DaysIn(1493));
    }

    [TestMethod]
    public void ShieldmeetComesEveryFourthYearOnly()
    {
        Assert.IsNotNull(Harptos.FromFestival(1492, "Shieldmeet"));
        Assert.IsNull(Harptos.FromFestival(1493, "Shieldmeet"));
        Assert.AreEqual(366, Harptos.DaysIn(1492));
        Assert.AreEqual("the 1st of Eleasis, 1492 DR", Harptos.Text(Harptos.FromFestival(1492, "Shieldmeet")!.Value.AddDays(1)));
    }

    [TestMethod]
    public void ADatePastTheYearsEndRollsIntoTheNext()
    {
        var last = Harptos.FromMonth(1492, 12, 30)!.Value;
        Assert.AreEqual(new HarptosDate(1493, 1), last.AddDays(1));
        Assert.AreEqual(last, new HarptosDate(1493, 1).AddDays(-1));
        Assert.AreEqual(366, Harptos.DaysBetween(new HarptosDate(1492, 1), new HarptosDate(1493, 1)));
    }

    [TestMethod]
    public void WeekdaysCountFromTheReferenceThroughFestivalDays()
    {
        var closing = Harptos.FromMonth(1493, 9, 12)!.Value;
        Assert.AreEqual("Wednesday", Harptos.Weekday(closing, Reference), "Rorn's Landing's last day");
        Assert.AreEqual(new HarptosDate(1494, 1), closing.AddDays(111));
        Assert.AreEqual("Sunday the 30th of Eleint, 1493 DR", Harptos.FullText(Harptos.FromMonth(1493, 9, 30)!.Value, Reference));
        Assert.AreEqual("Monday, Highharvestide, 1493 DR", Harptos.FullText(Harptos.FromFestival(1493, "Highharvestide")!.Value, Reference));
        Assert.AreEqual("Tuesday the 1st of Marpenoth, 1493 DR", Harptos.FullText(Harptos.FromMonth(1493, 10, 1)!.Value, Reference));
    }

    [TestMethod]
    public void FullAddsTheWeekdayToADateWithItsYearAndLeavesTheRest()
    {
        Assert.AreEqual("- **In-world date and time**: Sunday the 30th of Eleint, 1493 DR, dusk (s1.2)",
            Harptos.Full("- **In-world date and time**: the 30th of Eleint, 1493 DR, dusk (s1.2)", Reference));
        Assert.AreEqual("due Monday, Highharvestide, 1493 DR", Harptos.Full("due Highharvestide, 1493 DR", Reference));
        Assert.AreEqual("on Friday the 30th of Eleint, 1493 DR", Harptos.Full("on Friday the 30th of Eleint, 1493 DR", Reference), "a written weekday is left as written");
        Assert.AreEqual("the 30th of Eleint, and Highharvestide", Harptos.Full("the 30th of Eleint, and Highharvestide", Reference), "no year: nothing to count");
        Assert.AreEqual("the 30th of Eleint, 1493 DR", Harptos.Full("the 30th of Eleint, 1493 DR", null), "no reference: as written");
    }

    [TestMethod]
    public void ADayAboveThirtyIsNoDate()
    {
        Assert.IsNull(Harptos.First("the 31st of Eleint, 1493 DR"));
        Assert.IsNull(Harptos.FromMonth(1493, 9, 31));
    }

    [TestMethod]
    public void TheRecordRuleRefusesADayThatHarptosDoesNotHave()
    {
        StringAssert.Contains(RecordDates.Error("met on the 31st of Eleint, 1493 DR"), "every month has thirty days");
        StringAssert.Contains(RecordDates.Error("on the 2nd of Midsummer, 1493 DR"), "a festival day has no day number");
        Assert.IsNull(RecordDates.Error("on Midsummer, 1493 DR"));
        Assert.IsNull(RecordDates.Error("Highharvestide is Kole's one day off"), "a festival's name alone is the holiday, not a date");
    }

    [TestMethod]
    public void TheStatesDatesOrderAcrossAFestivalDay()
    {
        var due = InWorldDate.Of("the 1st of Marpenoth, 1493 DR")!.Value;
        var festival = InWorldDate.Of("Highharvestide, 1493 DR, noon")!.Value;
        var after = InWorldDate.Of("the 2nd of Marpenoth, 1493 DR")!.Value;
        Assert.IsFalse(due.IsBefore(festival), "not past due on the festival");
        Assert.IsTrue(due.IsBefore(after), "past due on the 2nd");
        Assert.IsTrue(InWorldDate.Of("the 30th of Eleint, 1493 DR")!.Value.IsBefore(festival));
        Assert.AreEqual(festival, InWorldDate.Of("Highharvestide, 1493 DR"));
    }

    [TestMethod]
    public void ARangeGetsNoWeekdayInItsMiddle()
    {
        // The code review of PR 330: the range's end is no date of its own.
        Assert.AreEqual("the 8th to the 10th of Flamerule, 1493 DR", Harptos.Full("the 8th to the 10th of Flamerule, 1493 DR", Reference));
        Assert.AreEqual("the 5th of Flamerule to the 9th of Eleasis, 1493 DR", Harptos.Full("the 5th of Flamerule to the 9th of Eleasis, 1493 DR", Reference));
    }

    [TestMethod]
    public void ACountAfterADateIsNoYear()
    {
        Assert.AreEqual("On the 3rd of Ches, 120 orcs attacked", Harptos.Full("On the 3rd of Ches, 120 orcs attacked", Reference));
        Assert.IsNull(Harptos.First("the 5th of Kythorn, 300 gold paid"));
        Assert.AreEqual(new HarptosDate(1492, Harptos.FromMonth(1492, 9, 3)!.Value.DayOfYear), Harptos.First("the 3rd of Eleint, dusk, 1492 DR"));
        Assert.IsNotNull(Harptos.First("hatched on the 12th Nightal 1492, at dusk"));
    }

    [TestMethod]
    public void AFestivalNameWithNoYearDoesNotHideTheDateAfterIt()
    {
        Assert.AreEqual(new InWorldDate(1492, Harptos.FromMonth(1492, 7, 30)!.Value.DayOfYear), InWorldDate.Of("the eve of Midsummer, the 30th of Flamerule, 1492 DR"));
    }
}
