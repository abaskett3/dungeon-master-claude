using Dmc.PersonRecords;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// The full-date rule (spec 036 FR-005, data-model.md § Full dates, tasks T006, T039, T043, T051): a date is an ordinal
/// next to a Harptos month, and it needs a year; a range shares the year at its end; any other ordinal is not a date.
/// </summary>
[TestClass]
public sealed class RecordDatesTests
{
    [TestMethod]
    public void ADateWithItsYearIsFull()
    {
        Assert.IsNull(RecordDates.Error("ready on the 14th of Eleasis, 1493 DR"));
        Assert.IsNull(RecordDates.Error("hatched on the 12th Nightal 1492, at dusk"));
        Assert.IsNull(RecordDates.Error("the 14th of Eleasis in the year 1492"));
        Assert.IsNull(RecordDates.Error("Mirtul 3rd, 1492 DR"));
        Assert.IsNull(RecordDates.Error("no date at all"));
        Assert.IsNull(RecordDates.Error(null));
    }

    [TestMethod]
    public void ADateWithNoYearIsRefusedWithTheDate()
    {
        Assert.AreEqual("\"the 14th of Eleasis\" has no year: write the full in-world date with its year (<year> DR)", RecordDates.Error("the 14th of Eleasis"));
        Assert.AreEqual("\"3rd Mirtul\" has no year: write the full in-world date with its year (<year> DR)", RecordDates.Error("met on 3rd Mirtul at the ferry"));
        Assert.AreEqual("\"Mirtul 3rd\" has no year: write the full in-world date with its year (<year> DR)", RecordDates.Error("met on Mirtul 3rd at the ferry"));
        Assert.IsNotNull(RecordDates.Error("hatched on the 12th Nightal, at dusk"));
    }

    [TestMethod]
    public void AnOrdinalThatIsNotNextToAMonthIsNotADate()
    {
        // The code review of PR 304, item 4 (the player's ruling, ASSUMED): only an ordinal next to a month name is a date.
        Assert.IsNull(RecordDates.Error("Extra Attack at 5th level"));
        Assert.IsNull(RecordDates.Error("casts 3rd-level spells"));
        Assert.IsNull(RecordDates.Error("slots: 1st 4, 2nd 2"));
        Assert.IsNull(RecordDates.Error("wrote to the former 58th informant"));
        Assert.IsNull(RecordDates.Error("the 58th Dwarven Company"));
        Assert.IsNull(RecordDates.Error("ready on the 14th"), "a day alone names no month: not a date (the ruling's cost)");
        Assert.IsNull(RecordDates.Error("the 3rd of Harvestmoon"), "Harvestmoon is not a month name");
    }

    [TestMethod]
    public void TheAndADayWithNoMonthIsWarnedOfNotRefused()
    {
        // T052: "the" and an ordinal with no month next to it may be a day alone: a warning, never a refusal.
        Assert.IsNull(RecordDates.Error("ready on the 14th"));
        Assert.AreEqual("\"the 14th\" has no month: if it is a date, write its month and year (the 14th of <month>, <year> DR)", RecordDates.Warning("ready on the 14th"));
        Assert.AreEqual("\"the 8th to the 10th\" has no month: if it is a date, write its month and year (the 10th of <month>, <year> DR)", RecordDates.Warning("rests from the 8th to the 10th"));
        Assert.IsNull(RecordDates.Warning("ready on the 14th of Eleasis, 1493 DR"));
        Assert.IsNull(RecordDates.Warning("ready on the 14th of Eleasis"), "a month date: the error says what is missing");
        Assert.IsNull(RecordDates.Warning("Extra Attack at 5th level"));
        Assert.IsNull(RecordDates.Warning("wrote to the former 58th informant"));
        Assert.IsNull(RecordDates.Warning("slots: 1st 4, 2nd 2"));
        Assert.IsNull(RecordDates.Warning("she said \"back by the 14th\""));
    }

    /// <summary>An ordinal above 30 is no day of a Harptos month, so "the" before it is no warning (spec 047, #303).</summary>
    [TestMethod]
    public void AnOrdinalAbove30IsNoDayAndNoWarning()
    {
        Assert.IsNull(RecordDates.Warning("wrote to the 58th informant"));
        Assert.IsNull(RecordDates.Warning("rode with the 31st"));
        Assert.IsNull(RecordDates.Warning("the 31st or the 58th"), "a run with no day in it is no date");
        Assert.AreEqual("\"the 14th or the 31st\" has no month: if it is a date, write its month and year (the 31st of <month>, <year> DR)", RecordDates.Warning("back on the 14th or the 31st"), "a run with a day in it is warned of");
        Assert.IsNull(RecordDates.Warning("the ١٤th of nothing"), "digits that are not ASCII are no day, and never throw");
        Assert.AreEqual("\"the 30th\" has no month: if it is a date, write its month and year (the 30th of <month>, <year> DR)", RecordDates.Warning("ready on the 30th"));
        Assert.AreEqual("\"the 1st\" has no month: if it is a date, write its month and year (the 1st of <month>, <year> DR)", RecordDates.Warning("the 58th informant, back on the 1st"));
    }

    [TestMethod]
    public void ARangeSharesTheYearAtItsEnd()
    {
        Assert.IsNull(RecordDates.Error("the 8th to the 10th of Flamerule, 1493 DR"));
        Assert.IsNull(RecordDates.Error("long rests the nights of the 5th and 6th of Kythorn 1493"));
        Assert.IsNull(RecordDates.Error("the 1st-3rd of Ches, 1493 DR"));
        Assert.IsNotNull(RecordDates.Error("the 8th to the 10th of Flamerule"));
        // T034: a word before the joint.
        Assert.IsNull(RecordDates.Error("the 14th night to the 18th of Eleasis, 1493 DR"));
        // T043: a month at both ends, the year at the end (the live run of 2026-11-28).
        Assert.IsNull(RecordDates.Error("from the 5th of Flamerule to the 9th of Eleasis, 1493 DR"));
        Assert.IsNotNull(RecordDates.Error("from the 5th of Flamerule to the 9th of Eleasis"));
    }

    [TestMethod]
    public void AQuotationIsNotChecked()
    {
        // T043: a quotation is as it was said or written.
        Assert.IsNull(RecordDates.Error("the plaque reads \"Lit the 28th of Flamerule by Hala\""));
        Assert.IsNull(RecordDates.Error("she said “back by the 14th of Eleasis”"));
        Assert.IsNotNull(RecordDates.Error("\"Lit\" on the 28th of Flamerule"));
    }
}
