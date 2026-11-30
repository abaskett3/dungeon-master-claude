// Unit tests of the label set's name rules from spec 046: titles stripped from a label (FR-003).
using Dmc.Labels;

namespace Dmc.Tests.Labels;

/// <summary>Tests of <see cref="LabelSet.Bare"/> (spec 046 FR-003).</summary>
[TestClass]
public sealed class LabelSetTests
{
    /// <summary>Leading titles are stripped, and a label with none has no bare name.</summary>
    [TestMethod]
    public void BareStripsLeadingTitles()
    {
        Assert.AreEqual("Tull", LabelSet.Bare("Watchman Tull"));
        Assert.AreEqual("Dole", LabelSet.Bare("Private 1st Class Dole"));
        Assert.IsNull(LabelSet.Bare("Mossa Venn"));
    }

    /// <summary>A label whose rest is one title or common word ("King") has no bare name, so it cannot pass on that word.</summary>
    [TestMethod]
    public void BareIsNullWhenOnlyAnOrdinaryWordIsLeft()
    {
        Assert.IsNull(LabelSet.Bare("The Old King"));
        Assert.IsNull(LabelSet.Bare("Sergeant Al"));
    }
}
