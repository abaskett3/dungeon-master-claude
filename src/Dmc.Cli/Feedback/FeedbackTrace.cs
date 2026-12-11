using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.SessionLog;

namespace Dmc.Feedback;

/// <summary>
/// The trace of a feedback entry (issue #357, plan 356): what a worker needs to tell whether the fact DMC got wrong was
/// in its context when it slipped. Written to <c>feedback/traces/&lt;slug&gt;/&lt;session-id&gt;.md</c> beside the entry,
/// by the <c>PostToolUse</c> hook (<c>dmc records edited</c>) on DMC's first write of the entry in a session, and by
/// <c>dmc feedback trace</c> for an entry written elsewhere. It never touches the entry itself, so DMC's next Edit of
/// the entry does not fail as changed since read, and it prints nothing into DMC's context.
/// </summary>
internal static partial class FeedbackTrace
{
    /// <summary>The folder under <c>feedback/</c> that holds the traces.</summary>
    public const string Folder = "traces";

    /// <summary>The most bytes the excerpt of the log may take.</summary>
    public const int ExcerptCap = 12_000;

    /// <summary>How many player turns before the slip turn the excerpt starts.</summary>
    public const int ExcerptTurnsBefore = 10;

    /// <summary>How many player turns after the slip turn the excerpt ends.</summary>
    public const int ExcerptTurnsAfter = 5;

    /// <summary>How many characters of one player message or one reply the excerpt keeps.</summary>
    const int ExcerptTextCut = 800;

    /// <summary>
    /// A quote in an entry: text in straight or curly double quotes, at least 6 characters, as the template asks for
    /// under What the player said and Occurrences.
    /// </summary>
    [GeneratedRegex(@"[""“]([^""“”\r\n]{6,})[""”]", RegexOptions.CultureInvariant)]
    private static partial Regex Quote();

    /// <summary>A file path in the Right fact line: a run without spaces that ends in a file extension, in backticks or not.</summary>
    [GeneratedRegex(@"`?([^\s`""]+\.(?:md|json|txt))`?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FilePath();

    /// <summary>Quotes, white space and punctuation that a quotation is compared without, so a quote matches the log whatever its spacing or quote marks.</summary>
    [GeneratedRegex(@"[\s""'“”‘’*_.,!?;:…\-–—\\]+", RegexOptions.CultureInvariant)]
    private static partial Regex Fold();

    /// <summary>An HTML comment, as the template's guidance is written.</summary>
    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Comment();

    /// <summary>The entry a hook's Write or Edit wrote, when it is a feedback entry: a <c>.md</c> file directly in <c>feedback/</c> of the DMC folder.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="input">The hook's JSON.</param>
    /// <returns>The entry's full path, or null for any other file or input.</returns>
    public static string? EntryPath(string folder, string input)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(input) ? "{}" : input);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("tool_input", out var tool)
            || tool.ValueKind != JsonValueKind.Object || !tool.TryGetProperty("file_path", out var file) || file.ValueKind != JsonValueKind.String)
            return null;
        string filePath = file.GetString() ?? "";
        string path = Path.GetFullPath(Path.IsPathRooted(filePath) ? filePath : Path.Combine(folder, filePath));
        string feedback = Path.GetFullPath(Path.Combine(folder, "feedback"));
        return string.Equals(Path.GetDirectoryName(path), feedback, StringComparison.OrdinalIgnoreCase)
            && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? path : null;
    }

    /// <summary>
    /// The hook's part: writes the trace of <paramref name="entry"/> for the hook's session, unless that session's trace
    /// of it exists already, so the second and third Edits of a repeat do not read the log again.
    /// </summary>
    /// <param name="entry">The entry's full path.</param>
    /// <param name="input">The hook's JSON (<c>session_id</c>, <c>transcript_path</c>).</param>
    public static void FromHook(string entry, string input)
    {
        var (_, session) = HookInput.Field(input, "session_id");
        var (_, log) = HookInput.Field(input, "transcript_path");
        if (string.IsNullOrEmpty(session) || string.IsNullOrEmpty(log))
            return;
        if (log.StartsWith('~'))
            log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), log.TrimStart('~', '/', '\\'));
        string target = TargetPath(entry, session);
        if (File.Exists(target) || !File.Exists(log) || !File.Exists(entry))
            return;
        Write(entry, log, session, target);
    }

    /// <summary>Where the trace of <paramref name="entry"/> for <paramref name="session"/> goes: <c>feedback/traces/&lt;slug&gt;/&lt;session&gt;.md</c>.</summary>
    /// <param name="entry">The entry's full path.</param>
    /// <param name="session">The Claude Code session id.</param>
    public static string TargetPath(string entry, string session)
    {
        string safe = string.Concat(session.Select(c => char.IsAsciiLetterOrDigit(c) || c == '-' ? c : '-'));
        return Path.Combine(Path.GetDirectoryName(entry)!, Folder, Path.GetFileNameWithoutExtension(entry), safe + ".md");
    }

    /// <summary>Builds the trace and writes it to <paramref name="target"/>, making its folder.</summary>
    /// <param name="entry">The entry's full path.</param>
    /// <param name="log">The session's log.</param>
    /// <param name="session">The session id.</param>
    /// <param name="target">The trace's path.</param>
    public static void Write(string entry, string log, string session, string target)
    {
        var parsed = TraceLog.Read(log);
        string text = Build(File.ReadAllText(entry), "feedback/" + Path.GetFileName(entry), session, log, parsed, DateTime.UtcNow);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllText(target, text, Io.Utf8);
    }

    /// <summary>The quotes in an entry's What the player said and Occurrences sections, folded, longest first.</summary>
    /// <param name="entryText">The entry's text.</param>
    public static List<string> Quotes(string entryText)
    {
        var quotes = new List<string>();
        foreach (string section in new[] { "What the player said", "Occurrences" })
            foreach (Match match in Quote().Matches(Section(entryText, section)))
            {
                string folded = Folded(match.Groups[1].Value);
                if (folded.Length >= 6 && !quotes.Contains(folded))
                    quotes.Add(folded);
            }
        return [.. quotes.OrderByDescending(q => q.Length)];
    }

    /// <summary>The text of one <c>## </c> section of an entry, its HTML comments removed; "" when it has none.</summary>
    /// <param name="entryText">The entry's text.</param>
    /// <param name="heading">The heading's words.</param>
    public static string Section(string entryText, string heading)
    {
        var lines = entryText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var body = new StringBuilder();
        bool inside = false;
        foreach (string line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                inside = line[3..].Trim().Equals(heading, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (inside)
                body.Append(line).Append('\n');
        }
        return Comment().Replace(body.ToString(), "").Trim();
    }

    /// <summary>A text folded for comparison: lower case, without quotes, white space and punctuation.</summary>
    /// <param name="text">The text.</param>
    public static string Folded(string text) => Fold().Replace(text, "").ToLowerInvariant();

    /// <summary>
    /// True when some line of the log, folded as it stands (JSON escapes included), holds one of the quotes: a cheap test
    /// before a log is parsed, so <c>dmc feedback trace</c> does not parse every log of a folder. A quote whose characters
    /// the log stores as <c>\u</c> escapes is missed, and <c>--session</c> finds that log.
    /// </summary>
    /// <param name="logPath">The log.</param>
    /// <param name="quotes">The folded quotes.</param>
    public static bool MayHold(string logPath, IReadOnlyList<string> quotes)
    {
        if (quotes.Count == 0)
            return false;
        using var file = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file, Io.Utf8Replacing);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string folded = Folded(line);
            foreach (string quote in quotes)
                if (folded.Contains(quote, StringComparison.Ordinal))
                    return true;
        }
        return false;
    }

    /// <summary>Where a quote was found: the turn, and the reply block or the player's message.</summary>
    /// <param name="Turn">The turn's index.</param>
    /// <param name="Reply">The index of the reply block that holds the quote, or -1 for the player's message.</param>
    /// <param name="Quote">The folded quote that matched.</param>
    public readonly record struct Anchor(int Turn, int Reply, string Quote)
    {
        /// <summary>True when the quote is in DMC's reply.</summary>
        public bool InReply => Reply >= 0;
    }

    /// <summary>
    /// The earliest place in the log that holds one of the quotes: a quote of DMC's own line marks that reply block, and a
    /// quote of the player's correction marks their message, whose slip is in the reply before it. Null when none matches.
    /// </summary>
    /// <param name="log">The parsed log.</param>
    /// <param name="quotes">The folded quotes.</param>
    public static Anchor? Find(TraceLog log, IReadOnlyList<string> quotes)
    {
        if (quotes.Count == 0)
            return null;
        for (int i = 0; i < log.Turns.Count; i++)
        {
            var turn = log.Turns[i];
            string player = Folded(turn.Player);
            foreach (string quote in quotes)
                if (player.Contains(quote, StringComparison.Ordinal))
                    return new Anchor(i, -1, quote);
            for (int r = 0; r < turn.Replies.Count; r++)
            {
                string reply = Folded(turn.Replies[r].Text);
                foreach (string quote in quotes)
                    if (reply.Contains(quote, StringComparison.Ordinal))
                        return new Anchor(i, r, quote);
            }
        }
        return null;
    }

    /// <summary>The point of the slip in the log: its turn, the part it falls in, how many loads came before it, and what the trace says about it.</summary>
    /// <param name="Turn">The slip turn's index, or -1 when the slip is before this log.</param>
    /// <param name="Part">How many compactions came before the slip.</param>
    /// <param name="LoadsBefore">How many Reads and <c>dmc</c> calls came before the slip.</param>
    /// <param name="Line">The trace's Slip turn line.</param>
    readonly record struct SlipPoint(int Turn, int Part, int LoadsBefore, string Line);

    /// <summary>
    /// Where the slip is. A quote in a reply block: that block, and only the loads before it count. A quote in the player's
    /// message: the last reply block of the turn before (or that turn's start when it has none); in the log's first
    /// message, the slip is before this log. No quote: the turn of the write, counting only the loads before it, since DMC
    /// reads files there to write the entry.
    /// </summary>
    /// <param name="log">The parsed log, with at least one turn.</param>
    /// <param name="anchor">The quote's place, or null.</param>
    static SlipPoint Locate(TraceLog log, Anchor? anchor)
    {
        int count = log.Turns.Count;
        string At(int t) => $"{t + 1} of {count.ToString(CultureInfo.InvariantCulture)} (player message at {log.Turns[t].Time})";
        if (anchor is not { } a)
        {
            var last = log.Turns[^1];
            return new SlipPoint(count - 1, last.Part, last.LoadsBefore,
                $"Slip turn: no quote of the entry is in this log, so this is the turn of the write, {At(count - 1)}; the loads of that turn are left out, since DMC reads files there to write the entry.");
        }
        if (a.InReply)
        {
            var reply = log.Turns[a.Turn].Replies[a.Reply];
            return new SlipPoint(a.Turn, reply.Part, reply.LoadsBefore, $"Slip turn: {At(a.Turn)}, found by a quote in DMC's reply; only the loads before that reply block count.");
        }
        if (a.Turn == 0)
            return new SlipPoint(-1, 0, 0, "Slip turn: the quote is in the player's first message of this log, so the slip is before this log; trace the session before it with dmc feedback trace --session.");
        var before = log.Turns[a.Turn - 1];
        var slipReply = before.Replies.Count > 0 ? before.Replies[^1] : new TraceLog.Reply("", before.Part, before.LoadsBefore);
        return new SlipPoint(a.Turn - 1, slipReply.Part, slipReply.LoadsBefore,
            $"Slip turn: {At(a.Turn - 1)}, found by a quote in the player's message of turn {a.Turn + 1}, so the slip is in the reply before it; only the loads before that reply's last block count.");
    }

    /// <summary>The trace's text. Every line copied from the log is indented four spaces, so no line of it starts <c># </c> or <c>status:</c> and the duplicate searches in <c>feedback/</c> never match it.</summary>
    /// <param name="entryText">The entry's text.</param>
    /// <param name="entryName">The entry's name, <c>feedback/&lt;slug&gt;.md</c>.</param>
    /// <param name="session">The session id.</param>
    /// <param name="logPath">The log's path, printed for the worker.</param>
    /// <param name="log">The parsed log.</param>
    /// <param name="now">When the trace is written.</param>
    public static string Build(string entryText, string entryName, string session, string logPath, TraceLog log, DateTime now)
    {
        var o = new StringBuilder();
        o.Append($"Trace of {entryName}, written by dmc {CommandLine.Version} at {now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC.\n");
        o.Append($"Session: {session}. Log: {logPath}\n");
        o.Append($"Claude Code: {log.ClaudeCodeVersion ?? "not recorded"}. Model: {log.Model ?? "not recorded"}. Effort: {log.Effort ?? "not recorded"}.\n");
        if (log.Turns.Count == 0)
        {
            o.Append("Slip turn: the log has no player message.\n");
            return o.ToString();
        }
        var point = Locate(log, Find(log, Quotes(entryText)));
        o.Append(point.Line).Append('\n');
        if (point.Turn < 0)
            return o.ToString();
        var turn = log.Turns[point.Turn];
        string context = turn.Context is { } ctx ? ctx.ToString("N0", CultureInfo.InvariantCulture) + " tokens" : "not recorded";
        o.Append($"Context at the slip turn: {context}. Compactions before the slip: {point.Part}.\n");

        var loaded = log.Reads.Take(point.LoadsBefore).Where(r => r.Part == point.Part).ToList();

        o.Append("\n## Right fact\n\n");
        string right = Section(entryText, "Right fact");
        var named = FilePath().Match(right);
        if (right.Length == 0)
            o.Append("The entry has no Right fact line.\n");
        else if (!named.Success)
            o.Append($"No file named: {OneLine(right, 200)}\n");
        else
        {
            string file = named.Groups[1].Value.Replace('\\', '/').TrimStart('.', '/');
            var hits = loaded.Where(r => SameFile(r.Path, file)).ToList();
            o.Append($"{file}: loaded: ");
            o.Append(hits.Count == 0 ? "no" : "yes (" + string.Join("; ", hits.Select(h => $"turn {Number(h.Turn)}, {h.Range}")) + ")");
            o.Append(". Only Read calls of the file count: a dmc command below or the hook's output may hold the fact too. Checked by file; see whether the range holds the section.\n");
        }

        o.Append($"\n## Files read and dmc commands in this part of the session, before the slip ({loaded.Count})\n\n");
        foreach (var read in loaded)
            o.Append($"- turn {Number(read.Turn)}: {read.Path} ({read.Range})\n");

        o.Append("\n## Reminder hook output, the slip turn and the two before it\n");
        for (int i = Math.Max(0, point.Turn - 2); i <= point.Turn; i++)
        {
            o.Append($"\n### Turn {i + 1}\n\n");
            var hooks = log.Turns[i].Hooks;
            if (hooks.Count == 0)
                o.Append("(none)\n");
            foreach (string hook in hooks)
                o.Append(Indented(hook));
        }

        int from = Math.Max(0, point.Turn - ExcerptTurnsBefore), to = Math.Min(log.Turns.Count - 1, point.Turn + ExcerptTurnsAfter);
        var excerpt = new StringBuilder();
        for (int i = from; i <= to; i++)
        {
            var t = log.Turns[i];
            excerpt.Append($"PLAYER, turn {i + 1}, {t.Time}:\n{Cut(t.Player)}\n");
            foreach (var reply in t.Replies)
                excerpt.Append($"DMC:\n{Cut(reply.Text)}\n");
            foreach (string call in t.Calls)
                excerpt.Append($"  -> {call}\n");
            excerpt.Append('\n');
        }
        o.Append($"\n## Excerpt, turns {from + 1} to {to + 1}, cut to {ExcerptCap:N0} bytes from the front\n\n");
        o.Append(CutFront(Indented(excerpt.ToString()), ExcerptCap));
        return o.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>A turn's number as the trace prints it: from 1, and 0 for before the first player message.</summary>
    /// <param name="turn">The turn's index, -1 before the first.</param>
    static string Number(int turn) => (turn + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>True when <paramref name="path"/> is the file <paramref name="file"/> names: the same path, or one ending in it at a folder boundary.</summary>
    /// <param name="path">A Read's path.</param>
    /// <param name="file">The Right fact's file, with <c>/</c> separators and no leading <c>./</c>.</param>
    internal static bool SameFile(string path, string file)
    {
        string p = path.Replace('\\', '/');
        return p.Equals(file, StringComparison.OrdinalIgnoreCase) || p.EndsWith("/" + file, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Every line of <paramref name="text"/> indented four spaces, ending in a line break.</summary>
    /// <param name="text">The text.</param>
    static string Indented(string text)
    {
        var o = new StringBuilder();
        foreach (string line in text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n').Split('\n'))
            o.Append("    ").Append(line).Append('\n');
        return o.ToString();
    }

    /// <summary>A text cut to <see cref="ExcerptTextCut"/> characters, with "…" when cut.</summary>
    /// <param name="text">The text.</param>
    static string Cut(string text) => text.Length <= ExcerptTextCut ? text : Prefix(text, ExcerptTextCut) + "…";

    /// <summary>The first <paramref name="max"/> characters of <paramref name="text"/>, one fewer when the cut would split a surrogate pair.</summary>
    /// <param name="text">The text, longer than <paramref name="max"/>.</param>
    /// <param name="max">The most characters.</param>
    static string Prefix(string text, int max) => text[..(char.IsHighSurrogate(text[max - 1]) ? max - 1 : max)];

    /// <summary>A text on one line, cut to <paramref name="max"/> characters.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The most characters.</param>
    static string OneLine(string text, int max)
    {
        string one = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return one.Length <= max ? one : Prefix(one, max) + "…";
    }

    /// <summary>The last <paramref name="cap"/> bytes of <paramref name="text"/> in UTF-8, starting at a whole line.</summary>
    /// <param name="text">The text, whose lines end in "\n".</param>
    /// <param name="cap">The most bytes.</param>
    static string CutFront(string text, int cap)
    {
        if (Encoding.UTF8.GetByteCount(text) <= cap)
            return text;
        var lines = text.Split('\n');
        var kept = new List<string>();
        int bytes = 0;
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            int size = Encoding.UTF8.GetByteCount(lines[i]) + 1;
            if (bytes + size > cap)
                break;
            kept.Insert(0, lines[i]);
            bytes += size;
        }
        return string.Join('\n', kept);
    }

    /// <summary>True when <paramref name="text"/> is a message the player typed, as the digest and the context check read it.</summary>
    /// <param name="text">A text block of a user record.</param>
    internal static bool IsPlayer(string text) => UserText.IsTyped(text);
}
