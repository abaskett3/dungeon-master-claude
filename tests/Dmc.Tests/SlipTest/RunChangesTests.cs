using System.Text;
using System.Text.Json.Nodes;
using Dmc.SlipTest;

namespace Dmc.Tests.SlipTest;

/// <summary>
/// Spec 048 (issue #315): each run's changes to the copy's campaign files are kept as a diff beside its log before the
/// next restore wipes them, a failed call keeps its partial changes, and <c>export</c> carries each diff under the
/// reply's random id. Invented files only.
/// </summary>
[TestClass]
public sealed class RunChangesTests
{
    /// <summary>The campaign file every point's restore holds, which each run deletes.</summary>
    const string Keep = "adventures/c/keep.md";

    /// <summary>
    /// A stand-in edit for each run (not the fresh base sessions): it appends to <c>a.md</c>, adds <c>added.md</c> and
    /// deletes <c>keep.md</c>, and records the diff that should be kept for it, in call order.
    /// </summary>
    /// <param name="expected">Where each run's expected diff goes.</param>
    static Action<string, string> EditAndExpect(List<string> expected) => (cwd, message) =>
    {
        if (message == "/dmc-resume-campaign")
            return;
        string a = Path.Combine(cwd, "adventures", "c", "a.md");
        string before = File.ReadAllText(a);
        File.WriteAllText(a, before + " (edited)");
        File.WriteAllText(Path.Combine(cwd, "adventures", "c", "added.md"), "added\n");
        File.Delete(Path.Combine(cwd, Keep));
        expected.Add(
            $"--- a/adventures/c/a.md\n+++ b/adventures/c/a.md\n@@ -1 +1 @@\n-{before}\n\\ No newline at end of file\n+{before} (edited)\n\\ No newline at end of file\n"
            + "--- /dev/null\n+++ b/adventures/c/added.md\n@@ -0,0 +1 @@\n+added\n"
            + $"--- a/{Keep}\n+++ /dev/null\n@@ -1 +0,0 @@\n-keep\n");
    };

    /// <summary>A fork-mode run that edits, adds and deletes a campaign file keeps exactly those three changes, and the next run's restore does not change them (FR-001).</summary>
    [TestMethod]
    public void AForkRunKeepsItsChangesBeforeTheNextRestore()
    {
        using var f = new SlipTestFixtures();
        File.WriteAllText(Path.Combine(f.Folder, Keep), "keep\n");
        var expected = new List<string>();
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var (code, _, error) = f.Run(new FakeClaude(f.ClaudeHome) { Edit = EditAndExpect(expected) }, "run");
        Assert.AreEqual(0, code, error);

        var rows = RunRow.ReadAll(f.Work);
        Assert.HasCount(4, rows);
        Assert.HasCount(4, expected);
        for (int i = 0; i < rows.Count; i++)
            Assert.AreEqual(expected[i], File.ReadAllText(Path.Combine(f.Work, "runs", rows[i].Arm, $"{rows[i].Point}-{rows[i].Run}.diff")), $"{rows[i].Point} {rows[i].Arm}");
        // Each run started from its point's files, not the last run's: p2's a.md read "start" and p1's "middle".
        StringAssert.Contains(expected[rows.FindIndex(r => r.Point == "p2")], "-start\n");
        StringAssert.Contains(expected[rows.FindIndex(r => r.Point == "p1")], "-middle\n");
    }

    /// <summary>A fresh-mode run keeps its changes the same way, measured from its base's files, and the base session keeps none (FR-001).</summary>
    [TestMethod]
    public void AFreshRunKeepsItsChanges()
    {
        using var f = new SlipTestFixtures();
        File.WriteAllText(Path.Combine(f.Folder, Keep), "keep\n");
        foreach (string arm in new[] { "a", "b" })
        {
            Directory.CreateDirectory(Path.Combine(f.Work, "overlays", arm));
            File.WriteAllText(Path.Combine(f.Work, "overlays", arm, $"{arm}.txt"), arm);
        }
        f.WriteTrial(mode: "fresh", arms: new JsonObject { ["a"] = "overlays/a", ["b"] = "overlays/b" });
        var trial = JsonNode.Parse(File.ReadAllText(Path.Combine(f.Work, "trial.json")))!.AsObject();
        trial["pass"] = new JsonObject { ["arm"] = "b", ["against"] = "a", ["below"] = 0 };
        File.WriteAllText(Path.Combine(f.Work, "trial.json"), trial.ToJsonString());
        var expected = new List<string>();
        Assert.AreEqual(0, f.Run(null, "prepare").Code);
        var (code, _, error) = f.Run(new FakeClaude(f.ClaudeHome) { Edit = EditAndExpect(expected) }, "run");
        Assert.AreEqual(0, code, error);

        var rows = RunRow.ReadAll(f.Work).Where(r => r.Point != "base").ToList();
        Assert.HasCount(4, rows);
        for (int i = 0; i < rows.Count; i++)
            Assert.AreEqual(expected[i], File.ReadAllText(Path.Combine(f.Work, "runs", rows[i].Arm, $"{rows[i].Point}-{rows[i].Run}.diff")));
        Assert.IsFalse(Directory.EnumerateFiles(Path.Combine(f.Work, "base"), "*.diff").Any(), "a base session's files are kept whole, not as a diff");
    }

    /// <summary>A run that changes nothing keeps an empty diff, so "no changes" differs from "not recorded", and export says so (FR-002, FR-004).</summary>
    [TestMethod]
    public void ARunThatChangesNothingKeepsAnEmptyDiff()
    {
        using var f = new SlipTestFixtures();
        f.Run(null, "prepare");
        Assert.AreEqual(0, f.Run(new FakeClaude(f.ClaudeHome), "run").Code);
        foreach (var row in RunRow.ReadAll(f.Work))
        {
            string diff = Path.Combine(f.Work, "runs", row.Arm, $"{row.Point}-{row.Run}.diff");
            Assert.IsTrue(File.Exists(diff), diff);
            Assert.AreEqual("", File.ReadAllText(diff));
        }
        Assert.AreEqual(0, f.Run(null, "export").Code);
        Assert.AreEqual(4, File.ReadAllText(Path.Combine(f.Work, "export", "replies.md")).Split("Files changed: none").Length - 1);
        Assert.IsFalse(Directory.Exists(Path.Combine(f.Work, "export", "diffs")));
    }

    /// <summary>A failed call keeps its partial changes beside its output, under the same number, and leaves no run diff (FR-003).</summary>
    [TestMethod]
    public void AFailedCallKeepsItsPartialChanges()
    {
        using var f = new SlipTestFixtures();
        File.WriteAllText(Path.Combine(f.Folder, Keep), "keep\n");
        f.Run(null, "prepare");
        var expected = new List<string>();
        Assert.AreEqual(1, f.Run(new FakeClaude(f.ClaudeHome) { Fails = true, Edit = EditAndExpect(expected) }, "run").Code);
        string[] cells = File.ReadAllLines(Failures.FilePath(f.Work))[1].Split('\t');
        string stem = Path.Combine(f.Work, "runs", cells[2], $"{cells[1]}-{cells[3]}");
        Assert.AreEqual(expected[0], File.ReadAllText(stem + ".failed-1.diff"));
        Assert.IsTrue(File.Exists(stem + ".failed-1.json"));
        Assert.IsFalse(File.Exists(stem + ".diff"), "a failed call is not a run");

        // The repeat that fails again keeps its own pair, and the one that succeeds keeps its diff as the run's.
        Assert.AreEqual(1, f.Run(new FakeClaude(f.ClaudeHome) { Fails = true, Edit = EditAndExpect(expected) }, "run").Code);
        Assert.AreEqual(expected[1], File.ReadAllText(stem + ".failed-2.diff"));
        Assert.AreEqual(0, f.Run(new FakeClaude(f.ClaudeHome) { Edit = EditAndExpect(expected) }, "run").Code);
        Assert.AreEqual(expected[2], File.ReadAllText(stem + ".diff"));
    }

    /// <summary>Export carries each run's diff under the reply's random id, naming no arm and no run (FR-004).</summary>
    [TestMethod]
    public void ExportCarriesEachDiffUnderItsId()
    {
        using var f = new SlipTestFixtures();
        File.WriteAllText(Path.Combine(f.Folder, Keep), "keep\n");
        f.Run(null, "prepare");
        Assert.AreEqual(0, f.Run(new FakeClaude(f.ClaudeHome) { Edit = EditAndExpect([]) }, "run").Code);
        Assert.AreEqual(0, f.Run(null, "export").Code);

        string replies = File.ReadAllText(Path.Combine(f.Work, "export", "replies.md"));
        foreach (string[] c in File.ReadAllLines(Path.Combine(f.Work, "export", ".map.tsv")).Skip(1).Select(l => l.Split('\t')))
        {
            string exported = File.ReadAllText(Path.Combine(f.Work, "export", "diffs", c[0] + ".diff"));
            Assert.AreEqual(File.ReadAllText(Path.Combine(f.Work, "runs", c[2], $"{c[1]}-{c[3]}.diff")), exported);
            StringAssert.Contains(replies, $"Files changed: diffs/{c[0]}.diff");
            Assert.IsFalse(exported.Contains(c[2], StringComparison.Ordinal) || exported.Contains(f.Copy, StringComparison.Ordinal), "the diff names no arm and no folder");
        }
    }

    /// <summary>The diff gives each run of changes three lines of context, joins runs closer than six kept lines, and gives a binary file and an empty file added or deleted one line each (FR-002).</summary>
    [TestMethod]
    public void TheDiffIsUnified()
    {
        static byte[] Text(string s) => Encoding.UTF8.GetBytes(s);
        static string Numbered(Func<int, string> line) => string.Concat(Enumerable.Range(1, 20).Select(i => line(i) + "\n"));
        string lines = Numbered(i => $"l{i}");
        var before = new Dictionary<string, byte[]> { ["adventures/x.md"] = Text(lines), ["adventures/b.bin"] = [1, 0, 2] };

        var apart = new Dictionary<string, byte[]> { ["adventures/x.md"] = Text(Numbered(i => i is 5 or 15 ? $"L{i}" : $"l{i}")), ["adventures/b.bin"] = [1, 0, 3] };
        Assert.AreEqual(
            "Binary files a/adventures/b.bin and b/adventures/b.bin differ\n"
            + "--- a/adventures/x.md\n+++ b/adventures/x.md\n"
            + "@@ -2,7 +2,7 @@\n l2\n l3\n l4\n-l5\n+L5\n l6\n l7\n l8\n"
            + "@@ -12,7 +12,7 @@\n l12\n l13\n l14\n-l15\n+L15\n l16\n l17\n l18\n",
            RunChanges.Diff(before, apart));

        var close = new Dictionary<string, byte[]> { ["adventures/x.md"] = Text(Numbered(i => i is 5 or 11 ? $"L{i}" : $"l{i}")), ["adventures/b.bin"] = [1, 0, 2] };
        string joined = RunChanges.Diff(before, close);
        StringAssert.StartsWith(joined, "--- a/adventures/x.md\n+++ b/adventures/x.md\n@@ -2,13 +2,13 @@\n");
        Assert.AreEqual(1, joined.Split("@@ -").Length - 1, "one hunk");

        // A line put in and one taken out are found as such, not as a whole-file change.
        var moved = new Dictionary<string, byte[]> { ["adventures/x.md"] = Text(lines.Replace("l3\n", "").Replace("l18\n", "l18\nnew\n")), ["adventures/b.bin"] = [1, 0, 2] };
        Assert.AreEqual(
            "--- a/adventures/x.md\n+++ b/adventures/x.md\n@@ -1,6 +1,5 @@\n l1\n l2\n-l3\n l4\n l5\n l6\n@@ -16,5 +15,6 @@\n l16\n l17\n l18\n+new\n l19\n l20\n",
            RunChanges.Diff(before, moved));
        Assert.AreEqual("", RunChanges.Diff(before, before));
        var empty = new Dictionary<string, byte[]>(before) { ["adventures/e.md"] = [] };
        Assert.AreEqual("Empty file b/adventures/e.md added\n", RunChanges.Diff(before, empty));
        Assert.AreEqual("Empty file a/adventures/e.md deleted\n", RunChanges.Diff(empty, before));
    }
}
