using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Dmc.Feedback;
using Dmc.Tests.Support;

namespace Dmc.Tests.Feedback;

/// <summary>
/// The trace of a feedback entry (issue #357, plan 356): written by the <c>records edited</c> hook on DMC's first write of
/// an entry in a session, and by <c>dmc feedback trace</c>. It finds the slip turn by the entry's quotes, lists the Reads
/// loaded at it since the last compaction, copies the reminder hook's output and an excerpt indented, checks the Right
/// fact's file, prints nothing into DMC's context, and never stops an edit.
/// </summary>
[TestClass]
public sealed class FeedbackTraceTests
{
    /// <summary>The test's DMC folder.</summary>
    string _folder = "";

    /// <summary>A fresh DMC folder for each test.</summary>
    [TestInitialize]
    public void Start()
    {
        _folder = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());
        Directory.CreateDirectory(Path.Combine(_folder, "feedback"));
    }

    /// <summary>Deletes it.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_folder);

    /// <summary>The entry the tests trace: a quote of DMC's slip line under Occurrences, the player's correction, and a Right fact file.</summary>
    const string Entry = """
---
status: open
category: consistency
source: player
recorded: 2026-12-11
dmc: 0.7.0
---
# DMC has an NPC say a fact she was never told

## What happened
An NPC stated a count she could not know.

## What the player said
- "ooc how did Hala know there were three?"

## What should happen instead
Say only what the listener could know.

## Right fact
<!-- The file and section that hold the fact DMC got wrong. -->
`story/sessions/session-056.md` § Scene 4

## Occurrences
- 2026-12-11, test-campaign, session 59, the kitchen: "Cowd, dead wocks. Aww thwee."

## Done in play
none
""";

    /// <summary>One user record with a typed message.</summary>
    static JsonObject Player(string text, string time) => new()
    {
        ["type"] = "user", ["timestamp"] = $"2026-12-11T{time}:00.000Z", ["version"] = "2.9.1",
        ["message"] = new JsonObject { ["role"] = "user", ["content"] = text },
    };

    /// <summary>One assistant record with text and Read calls.</summary>
    static JsonObject Reply(string text, double context, params (string Path, int? Offset, int? Limit)[] reads)
    {
        var content = new JsonArray();
        foreach (var (path, offset, limit) in reads)
        {
            var input = new JsonObject { ["file_path"] = path };
            if (offset is { } o)
                input["offset"] = o;
            if (limit is { } l)
                input["limit"] = l;
            content.Add(new JsonObject { ["type"] = "tool_use", ["id"] = Guid.NewGuid().ToString("N"), ["name"] = "Read", ["input"] = input });
        }
        if (text.Length > 0)
            content.Add(new JsonObject { ["type"] = "text", ["text"] = text });
        return new JsonObject
        {
            ["type"] = "assistant", ["effort"] = "high",
            ["message"] = new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString("N"), ["model"] = "claude-sonnet-5-5", ["content"] = content,
                ["usage"] = new JsonObject { ["input_tokens"] = context, ["cache_read_input_tokens"] = 0, ["cache_creation_input_tokens"] = 0 },
            },
        };
    }

    /// <summary>The reminder hook's output as the log records it.</summary>
    static JsonObject Hook(string text) => new()
    {
        ["type"] = "attachment", ["attachment"] = new JsonObject { ["type"] = "hook_additional_context", ["hookEvent"] = "UserPromptSubmit", ["content"] = text },
    };

    /// <summary>A compaction boundary.</summary>
    static JsonObject Compaction() => new() { ["type"] = "system", ["subtype"] = "compact_boundary" };

    /// <summary>
    /// The fixture log: a read before a compaction (not loaded at the slip), then a resume that reads the session log
    /// in a range and a sheet whole, a hook reminder, the slip reply, the player's correction and the record.
    /// </summary>
    string WriteLog()
    {
        JsonObject[] records =
        [
            Player("resume", "20:00"),
            Reply("Resumed.", 100_000, ("/dmc/adventures/test-campaign/story/canon.md", null, null)),
            Compaction(),
            Player("go on", "20:10"),
            Reply("", 140_000, ("/dmc/adventures/test-campaign/story/sessions/session-059.md", 120, 80), ("/dmc/adventures/test-campaign/character-sheets/npc-hala.md", null, null)),
            Player("Shale gives Hala the Ember back", "20:20"),
            Hook("Canon on Hala (a reminder of some lines, not all canon says; recall for more):\n# Hala\nstatus: a wyrmling"),
            Reply("Hala sniffs the Ember. \"Cowd, dead wocks. Aww thwee.\"", 151_234),
            Player("ooc how did Hala know there were three?", "20:21"),
            Reply("You're right, she couldn't know.", 152_000, ("/dmc/adventures/test-campaign/story/sessions/session-056.md", null, null)),
            Player("record feedback", "20:25"),
            Reply("Recorded.", 153_000),
        ];
        string path = Path.Combine(_folder, "session.jsonl");
        File.WriteAllLines(path, records.Select(r => r.ToJsonString()).Append("not json"));
        return path;
    }

    /// <summary>The hook's input for a Write of the entry.</summary>
    string HookInput(string entry, string log, string session = "abc-123") => new JsonObject
    {
        ["tool_name"] = "Write", ["cwd"] = _folder, ["session_id"] = session, ["transcript_path"] = log,
        ["tool_input"] = new JsonObject { ["file_path"] = entry, ["content"] = Entry },
    }.ToJsonString();

    /// <summary>Writes the entry and returns its path.</summary>
    string WriteEntry(string text = Entry)
    {
        string entry = Path.Combine(_folder, "feedback", "2026-12-11-npc-knows-count.md");
        File.WriteAllText(entry, text);
        return entry;
    }

    [TestMethod]
    public void TheHookWritesTheTraceBesideTheEntryAndPrintsNothing()
    {
        string entry = WriteEntry();
        string before = File.ReadAllText(entry);
        var result = DmcRunner.InProcess(["records", "edited"], HookInput(entry, WriteLog()));
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        Assert.AreEqual("", result.Stdout + result.Stderr, "nothing goes into DMC's context");
        Assert.AreEqual(before, File.ReadAllText(entry), "the entry itself is never changed");
        string trace = Path.Combine(_folder, "feedback", "traces", "2026-12-11-npc-knows-count", "abc-123.md");
        Assert.IsTrue(File.Exists(trace));
        StringAssert.Contains(File.ReadAllText(trace), "Session: abc-123.");
    }

    [TestMethod]
    public void TheTraceFindsTheSlipTurnAndWhatWasLoadedAtIt()
    {
        string text = Build();
        StringAssert.Contains(text, "Claude Code: 2.9.1. Model: claude-sonnet-5-5. Effort: high.");
        StringAssert.Contains(text, "Slip turn: 3 of 5 (player message at 20:20), found by a quote in DMC's reply.");
        StringAssert.Contains(text, "Context at the slip turn: 151,234 tokens. Compactions before it: 1.");
        StringAssert.Contains(text, "- turn 2: /dmc/adventures/test-campaign/story/sessions/session-059.md (lines 120 to 199)");
        StringAssert.Contains(text, "- turn 2: /dmc/adventures/test-campaign/character-sheets/npc-hala.md (whole file)");
        string list = text[text.IndexOf("## Files read", StringComparison.Ordinal)..text.IndexOf("## Reminder", StringComparison.Ordinal)];
        Assert.IsFalse(list.Contains("canon.md", StringComparison.Ordinal), "a read before the compaction was not loaded at the slip");
        Assert.IsFalse(list.Contains("session-056.md", StringComparison.Ordinal), "a read after the slip was not loaded at it");
    }

    [TestMethod]
    public void TheRightFactSaysWhetherItsFileWasLoaded()
    {
        StringAssert.Contains(Build(), "story/sessions/session-056.md: loaded: no.");
        string loaded = Build(Entry.Replace("story/sessions/session-056.md", "character-sheets/npc-hala.md", StringComparison.Ordinal));
        StringAssert.Contains(loaded, "character-sheets/npc-hala.md: loaded: yes (turn 2, whole file).");
        StringAssert.Contains(Build(Entry.Replace("`story/sessions/session-056.md` § Scene 4", "not in the files", StringComparison.Ordinal)), "No file named: not in the files");
    }

    [TestMethod]
    public void APlayerQuoteMarksTheReplyBeforeIt()
    {
        string onlyPlayer = Entry.Replace("\"Cowd, dead wocks. Aww thwee.\"", "the count", StringComparison.Ordinal);
        StringAssert.Contains(Build(onlyPlayer), "Slip turn: 3 of 5 (player message at 20:20), found by a quote in the player's message of turn 4");
    }

    [TestMethod]
    public void WithNoQuoteTheTraceIsOfTheWrite()
    {
        string none = Entry.Replace("\"Cowd, dead wocks. Aww thwee.\"", "x", StringComparison.Ordinal).Replace("\"ooc how did Hala know there were three?\"", "none", StringComparison.Ordinal);
        StringAssert.Contains(Build(none), "Slip turn: no quote of the entry is in this log, so this is the turn of the write, 5 of 5");
    }

    [TestMethod]
    public void CopiedLinesAreIndentedSoTheDuplicateSearchesNeverMatchThem()
    {
        string text = Build();
        StringAssert.Contains(text, "    # Hala\n    status: a wyrmling", "the hook's output is copied, indented");
        foreach (string line in text.Split('\n'))
        {
            Assert.IsFalse(line.StartsWith("# ", StringComparison.Ordinal), line);
            Assert.IsFalse(line.StartsWith("status:", StringComparison.Ordinal), line);
        }
        StringAssert.Contains(text, "    PLAYER, turn 1, 20:00:");
    }

    [TestMethod]
    public void TheExcerptIsCutFromTheFront()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < 40; i++)
            builder.AppendLine(Player("long " + new string('x', 700) + i, "21:00").ToJsonString()).AppendLine(Reply(new string('y', 700), 1000).ToJsonString());
        builder.AppendLine(Reply("\"Cowd, dead wocks. Aww thwee.\"", 1000).ToJsonString());
        var log = TraceLog.Parse(new StringReader(builder.ToString()));
        string text = FeedbackTrace.Build(Entry, "feedback/x.md", "s", "log", log, DateTime.UnixEpoch);
        string excerpt = text[text.IndexOf("## Excerpt", StringComparison.Ordinal)..];
        excerpt = excerpt[(excerpt.IndexOf('\n') + 2)..];
        Assert.IsTrue(Encoding.UTF8.GetByteCount(excerpt) <= FeedbackTrace.ExcerptCap, excerpt.Length.ToString());
        StringAssert.Contains(excerpt, "Aww thwee");
    }

    [TestMethod]
    public void ASecondWriteInTheSameSessionLeavesTheTrace()
    {
        string entry = WriteEntry(), log = WriteLog();
        DmcRunner.InProcess(["records", "edited"], HookInput(entry, log));
        string trace = FeedbackTrace.TargetPath(entry, "abc-123");
        File.WriteAllText(trace, "kept");
        DmcRunner.InProcess(["records", "edited"], HookInput(entry, log));
        Assert.AreEqual("kept", File.ReadAllText(trace));
    }

    [TestMethod]
    public void AWriteUnderTracesOrOutsideFeedbackWritesNothing()
    {
        string log = WriteLog();
        string inTraces = Path.Combine(_folder, "feedback", "traces", "a.md");
        Directory.CreateDirectory(Path.GetDirectoryName(inTraces)!);
        File.WriteAllText(inTraces, Entry);
        Assert.AreEqual(0, DmcRunner.InProcess(["records", "edited"], HookInput(inTraces, log)).ExitCode);
        Assert.AreEqual(1, Directory.GetFiles(Path.Combine(_folder, "feedback"), "*", SearchOption.AllDirectories).Length);
    }

    [TestMethod]
    public void ABadLogOrInputNeverStopsTheEdit()
    {
        string entry = WriteEntry();
        string bad = Path.Combine(_folder, "bad.jsonl");
        File.WriteAllBytes(bad, [0xff, 0xfe, 0x00, 0x7b]);
        foreach (string input in new[] { HookInput(entry, bad), HookInput(entry, Path.Combine(_folder, "missing.jsonl")), HookInput(entry, WriteLog(), session: ""), "{", "" })
        {
            var result = DmcRunner.InProcess(["records", "edited"], input);
            Assert.AreEqual(0, result.ExitCode, input);
            Assert.AreEqual("", result.Stdout + result.Stderr, input);
        }
    }

    [TestMethod]
    public void TheCommandFindsTheLogByQuoteOrBySession()
    {
        string entry = WriteEntry();
        string logs = Path.Combine(_folder, "logs");
        Directory.CreateDirectory(logs);
        File.Move(WriteLog(), Path.Combine(logs, "sess-one.jsonl"));
        File.WriteAllText(Path.Combine(logs, "sess-two.jsonl"), Player("nothing here", "09:00").ToJsonString() + "\n");

        var byQuote = DmcRunner.InProcess(["feedback", "trace", Path.GetFileName(entry), "--folder", _folder, "--logs", logs]);
        Assert.AreEqual(0, byQuote.ExitCode, byQuote.ToString());
        Assert.AreEqual(FeedbackTrace.TargetPath(entry, "sess-one"), byQuote.Stdout.Trim());

        var bySession = DmcRunner.InProcess(["feedback", "trace", entry, "--session", "sess-two", "--folder", _folder, "--logs", logs]);
        Assert.AreEqual(0, bySession.ExitCode, bySession.ToString());
        StringAssert.Contains(File.ReadAllText(bySession.Stdout.Trim()), "no quote of the entry is in this log");

        File.Delete(Path.Combine(logs, "sess-one.jsonl"));
        var none = DmcRunner.InProcess(["feedback", "trace", entry, "--folder", _folder, "--logs", logs]);
        Assert.AreEqual(1, none.ExitCode);
        Assert.AreEqual("dmc feedback: no session log holds a quote of the entry; give --session", none.Stderr.Trim());
    }

    [TestMethod]
    public void TheCommandsErrorsAreOneLine()
    {
        string[][] cases =
        [
            ["feedback"], ["feedback", "nope"], ["feedback", "trace"], ["feedback", "trace", "x", "--bogus", "y"],
            ["feedback", "trace", "x", "--session"], ["feedback", "trace", "missing.md", "--folder", _folder],
            ["feedback", "trace", "a", "b", "--folder", _folder],
        ];
        foreach (string[] args in cases)
        {
            var result = DmcRunner.InProcess(args);
            Assert.AreNotEqual(0, result.ExitCode, string.Join(' ', args));
            Assert.AreEqual("", result.Stdout, string.Join(' ', args));
            Assert.AreEqual(1, result.Stderr.Trim().Split('\n').Length, string.Join(' ', args) + ": " + result.Stderr);
        }
    }

    [TestMethod]
    public void OnePassOverA30MegabyteLogTakesUnderASecond()
    {
        var builder = new StringBuilder();
        string big = new('z', 4000);
        int i = 0;
        while (builder.Length < 30_000_000)
        {
            builder.AppendLine(Player("message " + i, "10:00").ToJsonString());
            builder.AppendLine(Reply(big, 1000, ("/dmc/adventures/c/file" + i++ + ".md", 1, 100)).ToJsonString());
        }
        string log = Path.Combine(_folder, "big.jsonl");
        File.WriteAllText(log, builder.ToString());
        var watch = Stopwatch.StartNew();
        var parsed = TraceLog.Read(log);
        FeedbackTrace.Build(Entry, "feedback/x.md", "s", log, parsed, DateTime.UnixEpoch);
        watch.Stop();
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(1), $"{watch.ElapsedMilliseconds} ms");
    }

    /// <summary>The trace of an entry over the fixture log.</summary>
    string Build(string entry = Entry) =>
        FeedbackTrace.Build(entry, "feedback/x.md", "abc-123", "session.jsonl", TraceLog.Read(WriteLog()), DateTime.UnixEpoch);
}
