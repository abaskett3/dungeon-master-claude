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

    /// <summary>A quoted name is one word, its quotes removed and a quote of the other kind kept.</summary>
    [TestMethod]
    public void QuotedNamesAreOneWordWithoutTheirQuotes() =>
        CollectionAssert.AreEqual(new[] { "rorns-landing|Kibil Rornson|Shalefire \"Shale\" Stoutheart" },
            Shows("dmc records show rorns-landing \"Kibil Rornson\" 'Shalefire \"Shale\" Stoutheart' --card"));

    /// <summary>Each show of a chained command is found, its words ending at its own command and before a redirection.</summary>
    [TestMethod]
    public void EachShowOfAChainedCommandIsFoundAndEndsAtItsOwnCommand() =>
        CollectionAssert.AreEqual(new[] { "c|Hala", "c|Tam" },
            Shows("cd /x && dmc records show c Hala --card 2>&1; dmc records show c Tam --sheet | head -40\ndmc records show c Pim"));

    /// <summary><c>--folder</c> and its path are not the campaign or a name.</summary>
    [TestMethod]
    public void TheFolderOptionAndItsPathAreLeftOut() =>
        CollectionAssert.AreEqual(new[] { "c|Hala" }, Shows("dmc records show --folder \"D:\\Claude\\dmc\" c Hala --all"));

    /// <summary><c>dmc</c> may be named by a path, quoted with spaces in it, or after PowerShell's call operator.</summary>
    [TestMethod]
    public void APathToDmcOrPowerShellsCallOperatorIsAllowed()
    {
        CollectionAssert.AreEqual(new[] { "c|Hala" }, Shows("& \"C:\\Users\\a\\.dmc\\dmc.exe\" records show c Hala --card"));
        CollectionAssert.AreEqual(new[] { "c" }, Shows("~/.local/bin/dmc records show c --sheet"));
        CollectionAssert.AreEqual(new[] { "c|Hala" }, Shows("& \"C:\\Users\\Jo Reed\\.dmc\\dmc.exe\" records show c Hala --card"));
    }

    /// <summary>A show that prints no sheet, one the command refuses, and a command that is not <c>dmc records show</c> are not found.</summary>
    [TestMethod]
    public void AShowThatPrintsNoSheetOrIsNotDmcIsNotFound()
    {
        foreach (string command in new[]
        {
            "dmc records show c Hala",
            "dmc records show c Hala --history",
            "dmc records show c --minor",
            "dmc records show --card",
            "dmc records show --card c Hala",
            "dmc records show c Hala --card --sheet",
            "dmc records show c Hala --card --folder",
            "dmc records check c",
            "notdmc records show c Hala --card",
            "dmc records showing c Hala --card",
            "grep -n 'records show' notes.md --card",
        })
            Assert.HasCount(0, Shows(command), command);
    }
}
