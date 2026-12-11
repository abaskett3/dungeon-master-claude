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
    [GeneratedRegex(@"[\s""'“”‘’*_.,!?;:…\-–—]+", RegexOptions.CultureInvariant)]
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

    /// <summary>Where a quote was found: the turn, and whether in the player's message or DMC's reply.</summary>
    /// <param name="Turn">The turn's index.</param>
    /// <param name="InReply">True when the quote is in DMC's reply, false in the player's message.</param>
    /// <param name="Quote">The folded quote that matched.</param>
    public readonly record struct Anchor(int Turn, bool InReply, string Quote);

    /// <summary>
    /// The earliest place in the log that holds one of the quotes: a quote of DMC's own line marks its reply, and a quote
    /// of the player's correction marks their message, whose slip is in the reply before it. Null when none matches.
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
                    return new Anchor(i, false, quote);
            string reply = Folded(string.Join(" ", turn.Replies));
            foreach (string quote in quotes)
                if (reply.Contains(quote, StringComparison.Ordinal))
                    return new Anchor(i, true, quote);
        }
        return null;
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

        var anchor = Find(log, Quotes(entryText));
        int slip;
        if (log.Turns.Count == 0)
        {
            o.Append("Slip turn: the log has no player message.\n");
            return o.ToString();
        }
        if (anchor is { } a)
        {
            slip = a.InReply ? a.Turn : Math.Max(0, a.Turn - 1);
            string where = a.InReply ? "in DMC's reply" : $"in the player's message of turn {a.Turn + 1}, so the slip is in the reply before it";
            o.Append($"Slip turn: {slip + 1} of {log.Turns.Count} (player message at {log.Turns[slip].Time}), found by a quote {where}.\n");
        }
        else
        {
            slip = log.Turns.Count - 1;
            o.Append($"Slip turn: no quote of the entry is in this log, so this is the turn of the write, {slip + 1} of {log.Turns.Count} (player message at {log.Turns[slip].Time}).\n");
        }
        var turn = log.Turns[slip];
        string context = turn.Context is { } ctx ? ctx.ToString("N0", CultureInfo.InvariantCulture) + " tokens" : "not recorded";
        o.Append($"Context at the slip turn: {context}. Compactions before it: {turn.Part}.\n");

        var loaded = log.Reads.Where(r => r.Part == turn.EndPart && r.Turn <= slip).ToList();

        o.Append("\n## Right fact\n\n");
        string right = Section(entryText, "Right fact");
        var named = FilePath().Match(right);
        if (right.Length == 0)
            o.Append("The entry has no Right fact line.\n");
        else if (!named.Success)
            o.Append($"No file named: {OneLine(right, 200)}\n");
        else
        {
            string file = named.Groups[1].Value.Replace('\\', '/');
            var hits = loaded.Where(r => r.Path.Replace('\\', '/').EndsWith(file.TrimStart('.', '/'), StringComparison.OrdinalIgnoreCase)).ToList();
            o.Append($"{file}: loaded: ");
            o.Append(hits.Count == 0 ? "no" : "yes (" + string.Join("; ", hits.Select(h => $"turn {h.Turn + 1}, {h.Range}")) + ")");
            o.Append(". Checked by file; see whether the range holds the section.\n");
        }

        o.Append($"\n## Files read in this part of the session, up to the slip turn ({loaded.Count})\n\n");
        foreach (var read in loaded)
            o.Append($"- turn {(read.Turn < 0 ? "0" : (read.Turn + 1).ToString(CultureInfo.InvariantCulture))}: {read.Path} ({read.Range})\n");

        o.Append("\n## Reminder hook output, the slip turn and the two before it\n");
        for (int i = Math.Max(0, slip - 2); i <= slip; i++)
        {
            o.Append($"\n### Turn {i + 1}\n\n");
            var hooks = log.Turns[i].Hooks;
            if (hooks.Count == 0)
                o.Append("(none)\n");
            foreach (string hook in hooks)
                o.Append(Indented(hook));
        }

        int from = Math.Max(0, slip - ExcerptTurnsBefore);
        var excerpt = new StringBuilder();
        for (int i = from; i < log.Turns.Count; i++)
        {
            var t = log.Turns[i];
            excerpt.Append($"PLAYER, turn {i + 1}, {t.Time}:\n{Cut(t.Player)}\n");
            foreach (string reply in t.Replies)
                excerpt.Append($"DMC:\n{Cut(reply)}\n");
            foreach (string call in t.Calls)
                excerpt.Append($"  -> {call}\n");
            excerpt.Append('\n');
        }
        string cut = CutFront(Indented(excerpt.ToString()), ExcerptCap);
        o.Append($"\n## Excerpt, turn {from + 1} to the end, cut to {ExcerptCap:N0} bytes from the front\n\n");
        o.Append(cut);
        return o.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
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
    static string Cut(string text) => text.Length <= ExcerptTextCut ? text : text[..ExcerptTextCut] + "…";

    /// <summary>A text on one line, cut to <paramref name="max"/> characters.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The most characters.</param>
    static string OneLine(string text, int max)
    {
        string one = string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return one.Length <= max ? one : one[..max] + "…";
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
