using System.Text.Json;
using Dmc.Calendar;
using Dmc.Campaign;
using Dmc.Tests.Campaign;

namespace Dmc.Tests.Calendar;

/// <summary>
/// The conversion of an old calendar (spec 037 FR-002 to FR-005; tasks T006, T007 to T009): dates placed by their span's
/// anchor, the change list written outside the campaign, and the run, which refuses an unapproved list, a ruling left
/// open, or a line that moved, and in a closed campaign backs it up and closes it again.
/// </summary>
[TestClass]
public sealed class CalendarConversionTests
{
    /// <summary>The two campaigns' old calendar and spans, as the player ruled them (Rorn's Landing's file).</summary>
    const string Json = """
{
  "calendar": "harptos",
  "week": { "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] },
  "weekday": { "date": "the 1st of Hammer, 1494 DR", "is": "Tuesday" },
  "old": { "months": ["Hammer","Alturiak","Ches","Tarsakh","Mirtul","Kythorn","Flamerule","Eleasis","Eleint","Marpenoth","Uktar","Harvestmoon","Nightal"], "days": 28,
    "aliases": { "the first month": "Hammer", "the second month": "Alturiak" }, "aliasSpan": "The Silver Egg", "newYearMonth": "Hammer" },
  "holidays": ["Midsummer", "harvest festival"],
  "spans": [
    { "name": "The Silver Egg", "from": "the 1st of Nightal", "until": "the 5th of Alturiak", "anchor": "the 1st of Hammer", "to": "the 1st of Hammer, 1493 DR" },
    { "name": "Rorn's Landing", "from": "the 6th of Alturiak", "until": "the 28th of Uktar", "anchor": "the 4th of Flamerule", "to": "Midsummer, 1493 DR" }
  ],
  "lines": [ { "files": "digests/the-silver-egg/", "spans": ["The Silver Egg"] } ],
  "default": ["The Silver Egg", "Rorn's Landing"]
}
""";

    static OldCalendar Old()
    {
        using var doc = JsonDocument.Parse(Json);
        return OldCalendar.Parse(doc.RootElement)!;
    }

    static string Placed(string month, int day) =>
        CalendarSystem.Default.Text(Old().Place(month, day, ["The Silver Egg", "Rorn's Landing"], out _)!.Value);

    [TestMethod]
    public void EachOldDateMovesByItsSpansAnchor()
    {
        Assert.AreEqual("the 12th of Nightal, 1492 DR", Placed("Nightal", 10), "The Silver Egg's Day 1");
        Assert.AreEqual("the 30th of Hammer, 1493 DR", Placed("Alturiak", 2), "Day 49, the leave-taking");
        Assert.AreEqual("Midwinter, 1493 DR", Placed("Alturiak", 3), "Day 50, on the road home");
        Assert.AreEqual("the 27th of Flamerule, 1493 DR", Placed("Kythorn", 28), "Rorn's Landing's first day");
        Assert.AreEqual("the 12th of Eleint, 1493 DR", Placed("Eleasis", 18), "Rorn's Landing's last day");
        Assert.AreEqual("the 25th of Tarsakh, 1493 DR", Placed("Ches", 19), "the first flight, in the gap");
        Assert.IsNull(Old().Place("Harvestmoon", 10, ["The Silver Egg", "Rorn's Landing"], out _), "no span holds it: a ruling");
    }

    /// <summary>A closed sample campaign with old dates and a calendar.json.</summary>
    static MigrationRoot ClosedWithOldDates()
    {
        var root = new MigrationRoot();
        root.WriteCampaign();
        root.Write("story/sessions/session-001.md", "# Session 1\n\n- **In-world start**: Saturday the 28th of Kythorn, about dawn\n- The harvest festival is in Harvestmoon.\n- Then the 8th to the 10th of Flamerule.\n");
        root.Write("digests/the-silver-egg/people.md", "- Kibil hatched on the 10th of Nightal; the first day of the new year with the Birches.\n- s46 (the 27th to the 5th of the second month): ran on the water meadows.\n");
        root.SetStandard("1\n");
        Assert.AreEqual(0, MigrationRoot.Run("close", MigrationRoot.Name, "--yes").ExitCode);
        root.Write("calendar.json", Json);
        return root;
    }

    static Support.ProcessResult Calendar(params string[] args) => Support.DmcRunner.InProcess(["calendar", .. args]);

    static string DraftPath(MigrationRoot root) => root.InBackups(MigrationRoot.Name + ".calendar-draft.md");

    [TestMethod]
    public void TheDraftListsEveryChangeAndWritesNothingElse()
    {
        using var root = ClosedWithOldDates();
        var result = Calendar("draft", MigrationRoot.Name);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        string draft = File.ReadAllText(DraftPath(root));
        StringAssert.Contains(draft, "approved: no");
        StringAssert.Contains(draft, "- `story/sessions/session-001.md:3:23`: Saturday the 28th of Kythorn → Saturday the 27th of Flamerule, 1493 DR");
        StringAssert.Contains(draft, "the 8th to the 10th of Flamerule → the 4th to the 6th of Eleasis, 1493 DR");
        StringAssert.Contains(draft, "the 10th of Nightal → the 12th of Nightal, 1492 DR");
        StringAssert.Contains(draft, "the first day of the new year → the 1st of Hammer, 1493 DR");
        StringAssert.Contains(draft, "harvest festival → keep");
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).StdoutLines.Count(l => !l.Contains("calendar.json") && !l.StartsWith("verified")),
            "only calendar.json differs from the closing backup");
    }

    [TestMethod]
    public void TheRunRefusesAListNotApprovedOrWithARulingLeft()
    {
        using var root = ClosedWithOldDates();
        Calendar("draft", MigrationRoot.Name);
        var result = Calendar("apply", MigrationRoot.Name, "--yes");
        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(result.Stderr, "not approved");
        File.WriteAllText(DraftPath(root), File.ReadAllText(DraftPath(root)).Replace("approved: no", "approved: not yet"));
        Assert.AreEqual(1, Calendar("apply", MigrationRoot.Name, "--yes").ExitCode, "only a date is an approval");
        File.WriteAllText(DraftPath(root), File.ReadAllText(DraftPath(root)).Replace("approved: not yet", "approved: no"));
        File.WriteAllText(DraftPath(root), File.ReadAllText(DraftPath(root)).Replace("approved: no", "approved: 2026-12-01")
            + "\n## a ruling\n\n- `story/canon.md:1:1`: # Canon → ?\n");
        result = Calendar("apply", MigrationRoot.Name, "--yes");
        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(result.Stderr, "still needs a ruling");
        Assert.AreEqual(2, Calendar("apply", MigrationRoot.Name).ExitCode, "--yes is required");
    }

    [TestMethod]
    public void ALineThatMovedRefusesTheRunWithNothingWritten()
    {
        using var root = ClosedWithOldDates();
        Calendar("draft", MigrationRoot.Name);
        File.WriteAllText(DraftPath(root), File.ReadAllText(DraftPath(root)).Replace("approved: no", "approved: 2026-12-01")
            .Replace("session-001.md:3:23`", "session-001.md:3:24`"));
        string before = root.Read("story/sessions/session-001.md");
        var result = Calendar("apply", MigrationRoot.Name, "--yes");
        Assert.AreEqual(1, result.ExitCode);
        StringAssert.Contains(result.Stderr, "is not there");
        Assert.AreEqual(before, root.Read("story/sessions/session-001.md"));
        Assert.AreEqual(0, Directory.GetFiles(root.Backups(), "*_backup_*").Length, "no backup either");
    }

    [TestMethod]
    public void TheRunOnAClosedCampaignBacksItUpAndClosesItAgain()
    {
        using var root = ClosedWithOldDates();
        string oldClosing = ClosedCampaign.Read(root.Campaign())!.Backup;
        Calendar("draft", MigrationRoot.Name);
        File.WriteAllText(DraftPath(root), File.ReadAllText(DraftPath(root)).Replace("approved: no", "approved: 2026-12-01")
            .Replace("harvest festival → keep", "harvest festival → Highharvestide"));
        var result = Calendar("apply", MigrationRoot.Name, "--yes");
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("- **In-world start**: Saturday the 27th of Flamerule, 1493 DR, about dawn", root.Read("story/sessions/session-001.md").Split('\n')[2]);
        StringAssert.Contains(root.Read("story/sessions/session-001.md"), "The Highharvestide is in Harvestmoon.");
        StringAssert.Contains(root.Read("digests/the-silver-egg/people.md"), "the 12th of Nightal, 1492 DR; the 1st of Hammer, 1493 DR with the Birches");
        StringAssert.Contains(root.Read("digests/the-silver-egg/people.md"), "s46 (the 27th of Hammer, 1493 DR to the 2nd of Alturiak, 1493 DR)", "each half of a range across a month's end has its year");
        Assert.IsTrue(ClosedCampaign.IsClosed(root.Campaign()));
        string newClosing = ClosedCampaign.Read(root.Campaign())!.Backup;
        Assert.AreNotEqual(oldClosing, newClosing);
        Assert.IsTrue(File.Exists(root.InBackups(oldClosing)), "the old closing backup stays");
        Assert.IsTrue(File.Exists(root.InBackups(newClosing)), "the new closing backup is in the backups folder");
        Assert.IsFalse(File.Exists(Path.Combine(root.Folder, "exports", newClosing)), "and nowhere else (spec 062)");
        Assert.AreEqual(1, Directory.GetFiles(root.Backups(), "*_backup_*.zip").Length, "the backup before the run");
        Assert.AreEqual(0, MigrationRoot.Run("verify", MigrationRoot.Name).ExitCode);
        Assert.AreEqual("Sunday the 30th of Eleint, 1493 DR", Calendar("day", MigrationRoot.Name, "the 30th of Eleint, 1493 DR").StdoutLines[0]);

        Assert.IsTrue(File.Exists(root.Campaign() + "/calendar.json"));
        Assert.IsFalse(File.Exists(root.InBackups(MigrationRoot.Name + ".calendar.json")), "no kept copy is left to go stale");
        // Drafted again, the campaign has no old date left: only the holiday words to review.
        Calendar("draft", MigrationRoot.Name);
        Assert.IsFalse(File.ReadAllLines(DraftPath(root)).Any(l => l.StartsWith("- `", StringComparison.Ordinal) && !l.EndsWith("→ keep", StringComparison.Ordinal)));
    }
    /// <summary>
    /// A conversion file that names no calendar is refused by <c>draft --calendar</c> and by the migration's check, so a
    /// converted campaign never falls to the default calendar, and loses its weekdays, unseen (spec 056, code review).
    /// </summary>
    [TestMethod]
    public void AConversionThatNamesNoCalendarIsRefused()
    {
        using var root = ClosedWithOldDates();
        using var doc = JsonDocument.Parse(Json);
        var bare = string.Join(",\n", doc.RootElement.EnumerateObject()
            .Where(p => p.Name is not ("calendar" or "week" or "weekday")).Select(p => $"\"{p.Name}\": {p.Value.GetRawText()}"));
        string file = Path.Combine(Path.GetTempPath(), $"dmc-no-calendar-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, "{\n" + bare + "\n}");
        try
        {
            var result = Calendar("draft", MigrationRoot.Name, "--calendar", file);
            Assert.AreEqual(1, result.ExitCode, result.ToString());
            StringAssert.Contains(result.Stderr, "no \"calendar\": name the calendar the campaign converts into");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
