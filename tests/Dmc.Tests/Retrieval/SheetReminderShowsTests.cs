using Dmc.Retrieval;

namespace Dmc.Tests.Retrieval;

/// <summary>
/// Spec 049: how the hook's sheet lines find a <c>dmc records show</c> that prints a sheet in a shell command
/// (<see cref="SheetReminder.ShowsIn"/>): its campaign and names, split as a shell would, up to the end of its command.
/// </summary>
[TestClass]
public sealed class SheetReminderShowsTests
{
    /// <summary>The shows of a command, each as its campaign then its names joined with <c>|</c>.</summary>
    static List<string> Shows(string command) =>
        SheetReminder.ShowsIn(command).Select(s => string.Join("|", new[] { s.Campaign }.Concat(s.Names))).ToList();

    [TestMethod]
    public void QuotedNamesAreOneWordWithoutTheirQuotes() =>
        CollectionAssert.AreEqual(new[] { "rorns-landing|Kibil Rornson|Shalefire \"Shale\" Stoutheart" },
            Shows("dmc records show rorns-landing \"Kibil Rornson\" 'Shalefire \"Shale\" Stoutheart' --card"));

    [TestMethod]
    public void EachShowOfAChainedCommandIsFoundAndEndsAtItsOwnCommand() =>
        CollectionAssert.AreEqual(new[] { "c|Hala", "c|Tam" },
            Shows("cd /x && dmc records show c Hala --card 2>&1; dmc records show c Tam --sheet | head -40\ndmc records show c Pim"));

    [TestMethod]
    public void TheFolderOptionAndItsPathAreLeftOut() =>
        CollectionAssert.AreEqual(new[] { "c|Hala" }, Shows("dmc records show --folder \"D:\\Claude\\dmc\" c Hala --all"));

    [TestMethod]
    public void APathToDmcOrPowerShellsCallOperatorIsAllowed()
    {
        CollectionAssert.AreEqual(new[] { "c|Hala" }, Shows("& \"C:\\Users\\a\\.dmc\\dmc.exe\" records show c Hala --card"));
        CollectionAssert.AreEqual(new[] { "c" }, Shows("~/.local/bin/dmc records show c --sheet"));
    }

    [TestMethod]
    public void AShowThatPrintsNoSheetOrIsNotDmcIsNotFound()
    {
        foreach (string command in new[]
        {
            "dmc records show c Hala",
            "dmc records show c Hala --history",
            "dmc records show c --minor",
            "dmc records show --card",
            "dmc records check c",
            "notdmc records show c Hala --card",
            "dmc records showing c Hala --card",
            "grep -n 'records show' notes.md --card",
        })
            Assert.HasCount(0, Shows(command), command);
    }
}
