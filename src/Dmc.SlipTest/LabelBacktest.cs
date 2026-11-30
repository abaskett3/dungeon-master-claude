using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dmc.Labels;

namespace Dmc.SlipTest;

/// <summary>
/// The offline trial of the label check (spec 039 FR-007 and FR-008, issue #258): <c>slip-test labels</c> runs
/// <see cref="LabelCheck"/> on every past Edit, Write and MultiEdit of a watched file in the DMC folder's Claude Code
/// logs and writes the sheets of the hand check (of every campaign with records, as the active one was not logged:
/// the summary counts each campaign's edits apart, so a closed campaign's edits can be read alone); <c>slip-test labels-score</c> reads the labelled sheets back and prints
/// the result against the pass line. With <c>--records-from</c>, the campaigns are read from another DMC folder, an
/// audited copy, while the logs and the placing of each edit stay on <c>--folder</c> (spec 043, issue #310). The
/// contracts are <c>specs/039-dm-labels/contracts/slip-test-labels.md</c> and
/// <c>specs/043-labels-records-from/contracts/slip-test-labels.md</c>. With <c>--shadow</c> (spec 046, contract
/// <c>specs/046-labels-seen-and-shadow/contracts/slip-test-labels.md</c>), the held-out flags are the rows the hook logged in
/// shadow mode at the time, not the replay's, and the replay gives only the sample of unflagged edits.
/// </summary>
internal static partial class LabelBacktest
{
    /// <summary>The usage line.</summary>
    public const string Usage = "usage: slip-test labels --folder <DMC folder> [--records-from <DMC folder>] [--shadow] --work <folder> [--since yyyy-MM-dd] [--sample N] [--check N] [--seed N] | slip-test labels-score --work <folder>";

    /// <summary>The summary's line that says the records are today's (spec 043 FR-005, spec 039 research R4).</summary>
    public const string TodaysRecords = "records: today's, not as they were at each edit (spec 039 research R4)";

    /// <summary>The first day of the held-out play sessions (spec 039 Clarifications): after #237's backtest.</summary>
    public static readonly DateOnly DefaultSince = new(2026, 11, 18);

    /// <summary>The flags the hand check takes, at most: all of them up to this many, else a seeded random sample.</summary>
    public const int DefaultCheck = 60;

    /// <summary>The size of the seeded random sample of unflagged edits, for the misses.</summary>
    public const int DefaultSample = 100;

    /// <summary>The seed of both samples: the issue's number.</summary>
    public const int DefaultSeed = 258;

    /// <summary>The fewest checked flags the pass line takes (#258 § The trial).</summary>
    public const int MinChecked = 20;

    /// <summary>The share of real flags the pass line needs (#258 § The trial).</summary>
    public const double PassPrecision = 0.80;

    /// <summary>The z value of a two-sided 90% interval.</summary>
    const double Z = 1.6448536269514722;

    /// <summary>A word that starts with a capital: what an added name looks like, for the sample's eligible edits.</summary>
    [GeneratedRegex(@"(?<![\w'’-])\p{Lu}[\p{L}'’-]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Capitalised();

    /// <summary>One watched edit the backtest checked.</summary>
    /// <param name="Held">Whether its play session is held out.</param>
    /// <param name="Log">The session's id.</param>
    /// <param name="Time">The time of the record that holds the call.</param>
    /// <param name="Campaign">The campaign's folder name.</param>
    /// <param name="File">The file, relative to the campaign folder.</param>
    /// <param name="Tool">The tool.</param>
    /// <param name="Changes">The texts it replaced and put in their place.</param>
    /// <param name="Flags">The unmet labels it added.</param>
    /// <param name="OldUnknown">True for a Write whose log has no <c>originalFile</c>, checked as if all its text were new.</param>
    /// <param name="Call">The tool call's id in the log, which the shadow log names too (spec 046); null when the log gives none.</param>
    internal sealed record Checked(bool Held, string Log, DateTimeOffset Time, string Campaign, string File, string Tool,
        IReadOnlyList<(string Old, string New)> Changes, IReadOnlyList<LabelFlag> Flags, bool OldUnknown, string? Call = null);

    /// <summary>Runs <c>labels</c> or <c>labels-score</c>.</summary>
    /// <param name="command">The command: <c>labels</c> or <c>labels-score</c>.</param>
    /// <param name="args">The arguments after it.</param>
    /// <param name="output">Where the summary or the score goes.</param>
    /// <param name="claudeHome">Claude Code's folder, which holds <c>projects/</c>.</param>
    /// <exception cref="SlipTestException">
    /// A malformed command line, a <c>--records-from</c> that is not a DMC folder, or a work folder inside either DMC
    /// folder or their logs.
    /// </exception>
    public static void Run(string command, string[] args, TextWriter output, string claudeHome)
    {
        if (args is ["--help"] or ["-h"])
        {
            output.WriteLine(Usage);
            return;
        }
        string? folder = null, work = null, recordsFrom = null;
        bool shadow = false;
        var since = DefaultSince;
        int sample = DefaultSample, check = DefaultCheck, seed = DefaultSeed;
        for (int i = 0; i < args.Length; i++)
        {
            bool hasValue = i + 1 < args.Length;
            switch (args[i])
            {
                case "--folder" when hasValue: folder = args[++i]; break;
                case "--work" when hasValue: work = args[++i]; break;
                case "--records-from" when hasValue: recordsFrom = args[++i]; break;
                case "--shadow": shadow = true; break;
                case "--since" when hasValue && DateOnly.TryParseExact(args[i + 1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day):
                    since = day;
                    i++;
                    break;
                case "--sample" when hasValue && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int n) && n >= 0: sample = n; i++; break;
                case "--check" when hasValue && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int c) && c > 0: check = c; i++; break;
                case "--seed" when hasValue && int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out int s): seed = s; i++; break;
                default: throw new SlipTestException(Usage);
            }
        }
        if (work is null || (command == "labels") != (folder is not null) || (command != "labels" && (recordsFrom is not null || shadow)))
            throw new SlipTestException(Usage);
        if (command == "labels-score")
        {
            output.Write(Score(work));
            return;
        }
        string dmc = DmcFolderOf(folder!);
        string campaigns = recordsFrom is null ? dmc : DmcFolderOf(recordsFrom);
        // The copy holds play too, and may have logs of its own (spec 043 research R2).
        foreach (string held in new[] { dmc, campaigns }.Distinct(StringComparer.FromComparison(Folders.PathComparison)))
            Folders.GuardWrite(Path.Combine(work, "flags.tsv"), held, claudeHome);
        string project = Path.Combine(claudeHome, "projects", Folders.Slug(dmc));
        if (!Directory.Exists(project))
            throw new SlipTestException($"no Claude Code logs for {dmc} in {project}");
        string shadowLog = Path.Combine(dmc, LabelCheck.ShadowFile);
        if (shadow && !File.Exists(shadowLog))
            throw new SlipTestException($"no shadow log in {shadowLog}: the hook writes it as dmc labels check --shadow");
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var all = Collect(dmc, campaigns, project, since, counts);
        if (shadow)
            all = FromShadow(all, File.ReadAllText(shadowLog), counts);
        Directory.CreateDirectory(work);
        output.Write(Write(work, all, counts, since, sample, check, seed, campaigns, shadow ? shadowLog : null));
    }

    /// <summary>
    /// The full path of a DMC folder given on the command line; a path that is empty or malformed, or that is not a
    /// DMC folder, is refused in one line (spec 043 FR-003).
    /// </summary>
    /// <param name="given">The folder as given.</param>
    /// <exception cref="SlipTestException">It is not a DMC folder.</exception>
    static string DmcFolderOf(string given)
    {
        string full;
        try
        {
            full = Folders.Full(given);
        }
        catch (ArgumentException)
        {
            throw new SlipTestException($"{given} is not a DMC folder");
        }
        return DmcFolder.IsDmcFolder(full) ? full : throw new SlipTestException($"{given} is not a DMC folder");
    }

    /// <summary>
    /// Every watched edit of every ordinary play session's log, checked as the hook would have checked it then: the
    /// labels from today's records, what the player had met from the log up to the call and the session logs played
    /// before that day (research R4). Each edit is placed in a campaign of <paramref name="dmc"/>, whose logs these are,
    /// and checked against that campaign as <paramref name="campaigns"/> holds it (spec 043 research R1).
    /// </summary>
    /// <param name="dmc">The DMC folder's full path: the logs' folder, in which each edit is placed.</param>
    /// <param name="campaigns">The DMC folder each campaign is read from: <c>--records-from</c>, else <paramref name="dmc"/>.</param>
    /// <param name="project">The Claude Code project folder of <paramref name="dmc"/>.</param>
    /// <param name="since">The first day of the held-out sessions.</param>
    /// <param name="counts">Counts for the summary, added to.</param>
    internal static List<Checked> Collect(string dmc, string campaigns, string project, DateOnly since, IDictionary<string, int> counts)
    {
        void Count(string key, int by = 1) => counts[key] = counts.TryGetValue(key, out int n) ? n + by : by;
        var labelsOf = new Dictionary<string, (LabelSet Labels, MetWords.CampaignTexts Texts)?>(StringComparer.OrdinalIgnoreCase);
        var all = new List<Checked>();
        foreach (string path in Directory.EnumerateFiles(project, "*.jsonl").Order(StringComparer.Ordinal))
        {
            var log = LogFile.Read(path);
            Count("logs read");
            if (log.Kind() is { } kind && kind != "interactive")
            {
                Count($"logs left out, session kind {kind}");
                continue;
            }
            if (log.Records.Select(LogFile.TimeOf).FirstOrDefault(t => t is not null) is not { } start)
            {
                Count("logs left out, no time");
                continue;
            }
            bool held = DateOnly.FromDateTime(start.LocalDateTime) >= since;
            Count(held ? "logs held out" : "logs before the held-out day");
            string? cwd = log.Cwd();
            var originals = Originals(log);
            var player = new List<string>();
            var replies = new List<string>();
            foreach (var record in log.Records)
            {
                if (record["isSidechain"]?.GetValueKind() == JsonValueKind.True)
                    continue;
                if (LogFile.IsTyped(record))
                {
                    player.Add(LogFile.MessageText(record)!);
                    continue;
                }
                if (LogFile.TypeOf(record) != "assistant" || (record["message"] as JsonObject)?["content"] is not JsonArray blocks)
                    continue;
                foreach (var block in blocks.OfType<JsonObject>())
                {
                    if (LogFile.Text(block, "type") == "text" && LogFile.Text(block, "text") is { Length: > 0 } said)
                    {
                        replies.Add(said);
                        continue;
                    }
                    string tool = LogFile.Text(block, "name") ?? "";
                    if (LogFile.Text(block, "type") != "tool_use" || !LabelCheck.Tools.Contains(tool) || block["input"] is not JsonObject input
                        || LogFile.Text(input, "file_path") is not { Length: > 0 } file || cwd is null
                        || Place(dmc, campaigns, cwd, file) is not { } placed || !LabelCheck.Watched(placed.Relative))
                        continue;
                    var (campaign, relative) = placed;
                    if (LogFile.TimeOf(record) is not { } time)
                        continue;
                    if (!labelsOf.TryGetValue(campaign, out var set))
                    {
                        labelsOf[campaign] = set = LabelSet.Build(campaigns, campaign) is { } built ? (built, MetWords.Read(built)) : null;
                        if (set is { } read)
                            Count($"session logs with no Played on day, counted as met ({campaign})", read.Texts.Logs.Count(l => l.Played is null));
                    }
                    if (set is not { } found)
                    {
                        Count("watched edits in a campaign with no records");
                        continue;
                    }
                    var (labels, texts) = found;
                    bool unknown = false;
                    using var doc = JsonDocument.Parse(input.ToJsonString());
                    var changes = LabelCheck.Changes(tool, doc.RootElement, () =>
                    {
                        string? id = LogFile.Text(block, "id");
                        if (id is not null && originals.TryGetValue(id, out string? original) && original is not null)
                            return original;
                        unknown = id is null || !originals.ContainsKey(id);
                        return "";
                    });
                    // A session log counts only when played before this play session began: today's copy of the log being
                    // written holds names added after this edit (spec 046 FR-002).
                    var met = MetWords.Build(texts, player, replies, DateOnly.FromDateTime(start.LocalDateTime));
                    var flags = LabelCheck.Unmet(labels, met, changes);
                    Count($"watched edits checked ({campaign})");
                    all.Add(new Checked(held, Path.GetFileNameWithoutExtension(path), time, campaign, relative, tool, changes, flags, unknown, LogFile.Text(block, "id")));
                }
            }
        }
        return all;
    }

    /// <summary>
    /// The checked edits with the held-out flags taken from the shadow log (spec 046 FR-008): a held-out edit is flagged
    /// with the shadow rows of its play session and tool call, and with none when the shadow log has none, whatever the
    /// replay found. Edits before the held-out day keep the replay's flags. The counts say where the two disagree, and how
    /// many shadow rows of a held-out session name no edit the replay read.
    /// </summary>
    /// <param name="all">The replay's checked edits.</param>
    /// <param name="shadowLog">The shadow log's text, with its header row.</param>
    /// <param name="counts">The summary's counts, which this adds to.</param>
    /// <exception cref="SlipTestException">The shadow log has no header row of <see cref="LabelCheck.ShadowHeader"/>.</exception>
    internal static List<Checked> FromShadow(IReadOnlyList<Checked> all, string shadowLog, IDictionary<string, int> counts)
    {
        var lines = shadowLog.Replace("\r\n", "\n").Split('\n').Where(l => l.Length > 0).ToList();
        if (lines.Count == 0 || lines[0] != LabelCheck.ShadowHeader)
            throw new SlipTestException($"the shadow log does not start with its header row: {LabelCheck.ShadowHeader.Replace('\t', ' ')}");
        // A header row past the first comes from two hooks that created the file at once: it is skipped, not a flag.
        var rows = lines.Skip(1).Where(l => l != LabelCheck.ShadowHeader).Select(l => l.Split('\t')).Where(c => c.Length >= 9).ToList();
        var byCall = rows.GroupBy(c => (Session: c[1], Call: c[2])).ToDictionary(g => g.Key, g => g.ToList());
        var heldSessions = all.Where(c => c.Held).Select(c => c.Log).ToHashSet(StringComparer.Ordinal);
        var used = new HashSet<(string, string)>();
        var result = new List<Checked>();
        int replayOnly = 0, shadowOnly = 0;
        foreach (var edit in all)
        {
            if (!edit.Held)
            {
                result.Add(edit);
                continue;
            }
            // An edit whose log gives no call id matches no shadow row, not the rows of every call with no id.
            var key = (edit.Log, edit.Call ?? "");
            List<string[]>? found = null;
            var flags = !string.IsNullOrEmpty(edit.Call) && byCall.TryGetValue(key, out found)
                ? found.Select(c => new LabelFlag(c[6], c[7].Split("; ", StringSplitOptions.RemoveEmptyEntries))).ToList()
                : [];
            if (found is not null)
                used.Add(key);
            if (edit.Flags.Count > 0 && flags.Count == 0)
                replayOnly++;
            if (edit.Flags.Count == 0 && flags.Count > 0)
                shadowOnly++;
            result.Add(edit with { Flags = flags });
        }
        counts["shadow log rows"] = rows.Count;
        counts["shadow log rows of a held-out session with no edit in its log"] = byCall
            .Where(g => heldSessions.Contains(g.Key.Session) && !used.Contains(g.Key)).Sum(g => g.Value.Count);
        counts["held-out edits flagged by the replay, not the shadow log"] = replayOnly;
        counts["held-out edits flagged by the shadow log, not the replay"] = shadowOnly;
        return result;
    }

    /// <summary>
    /// The file each Write in a log replaced, by its call's id: the <c>originalFile</c> of the result Claude Code logged
    /// (the empty text for a file the Write created, which logs <c>null</c>). A call with no logged result is missing.
    /// </summary>
    /// <param name="log">The log.</param>
    internal static Dictionary<string, string?> Originals(LogFile log)
    {
        var originals = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var record in log.Records.Where(r => LogFile.TypeOf(r) == "user"))
        {
            if (record["toolUseResult"] is not JsonObject result || (record["message"] as JsonObject)?["content"] is not JsonArray blocks)
                continue;
            string? id = blocks.OfType<JsonObject>().Where(b => LogFile.Text(b, "type") == "tool_result").Select(b => LogFile.Text(b, "tool_use_id")).FirstOrDefault();
            if (id is null || !result.ContainsKey("originalFile"))
                continue;
            originals[id] = result["originalFile"] is JsonValue v && v.TryGetValue(out string? text) ? text : "";
        }
        return originals;
    }

    /// <summary>
    /// The campaign and the path in it of a file a log names: under the log's <c>adventures/</c>, in a campaign that the
    /// DMC folder being tried or the folder its campaigns are read from holds (spec 043); null for any other file.
    /// </summary>
    /// <param name="dmc">The DMC folder.</param>
    /// <param name="campaigns">The folder the campaigns are read from: <c>--records-from</c>, else <paramref name="dmc"/>.</param>
    /// <param name="cwd">The log's working folder.</param>
    /// <param name="file">The file as the log names it.</param>
    internal static (string Campaign, string Relative)? Place(string dmc, string campaigns, string cwd, string file)
    {
        string full;
        try
        {
            full = Path.GetFullPath(Path.IsPathRooted(file) ? file : Path.Combine(cwd, file));
        }
        catch (ArgumentException)
        {
            return null;
        }
        string adventures = Path.Combine(Folders.Full(cwd), "adventures");
        if (!Folders.IsInside(full, adventures) || Folders.Full(full) == Folders.Full(adventures))
            return null;
        var parts = Path.GetRelativePath(adventures, full).Replace('\\', '/').Split('/');
        if (parts.Length < 2 || !(Directory.Exists(Path.Combine(dmc, "adventures", parts[0])) || Directory.Exists(Path.Combine(campaigns, "adventures", parts[0]))))
            return null;
        return (parts[0], string.Join('/', parts[1..]));
    }

    /// <summary>
    /// Writes <c>flags.tsv</c>, <c>sample.tsv</c> and <c>summary.txt</c> into the work folder (FR-007), and returns the
    /// summary.
    /// </summary>
    /// <param name="work">The work folder.</param>
    /// <param name="all">The checked edits.</param>
    /// <param name="counts">The counts so far.</param>
    /// <param name="since">The first held-out day.</param>
    /// <param name="sample">The size of the sample of unflagged edits.</param>
    /// <param name="check">The most flags the hand check takes.</param>
    /// <param name="seed">The seed of both samples.</param>
    /// <param name="campaigns">The DMC folder the campaigns were read from, which the summary names (spec 043 FR-005).</param>
    /// <param name="shadowLog">The shadow log the held-out flags came from, which the summary names (spec 046 FR-008); null when they are the replay's.</param>
    internal static string Write(string work, IReadOnlyList<Checked> all, IDictionary<string, int> counts, DateOnly since, int sample, int check, int seed, string campaigns, string? shadowLog = null)
    {
        var random = new Random(seed);
        var flagRows = all.SelectMany(c => c.Flags.Select(f => (Edit: c, Flag: f))).ToList();
        var heldFlags = Enumerable.Range(0, flagRows.Count).Where(i => flagRows[i].Edit.Held).ToList();
        var toCheck = (heldFlags.Count <= check ? heldFlags : heldFlags.OrderBy(_ => random.Next()).Take(check)).ToHashSet();
        var flags = new StringBuilder("id\theld\tcheck\tlog\ttime\tcampaign\tfile\ttool\tword\tpersons\tline\treal\tnote\n");
        for (int i = 0; i < flagRows.Count; i++)
        {
            var (edit, flag) = flagRows[i];
            flags.Append(string.Join('\t', $"F{i + 1:000}", YesNo(edit.Held), YesNo(toCheck.Contains(i)), edit.Log, edit.Time.ToString("O", CultureInfo.InvariantCulture),
                edit.Campaign, edit.File, edit.Tool, flag.Word, Cell(string.Join("; ", flag.Persons)), Cell(LineWith(edit.Changes, flag.Word)), "", "")).Append('\n');
        }
        var eligible = all.Where(c => c.Held && c.Flags.Count == 0 && Added(c.Changes).Any(l => Capitalised().IsMatch(l))).ToList();
        var picked = eligible.OrderBy(_ => random.Next()).Take(sample).OrderBy(c => c.Time).ToList();
        var rows = new StringBuilder("id\tlog\ttime\tcampaign\tfile\ttool\tadded\treal\tnote\n");
        for (int i = 0; i < picked.Count; i++)
        {
            var c = picked[i];
            rows.Append(string.Join('\t', $"S{i + 1:000}", c.Log, c.Time.ToString("O", CultureInfo.InvariantCulture), c.Campaign, c.File, c.Tool,
                Cell(string.Join(" / ", Added(c.Changes)), 1200), "", "")).Append('\n');
        }
        File.WriteAllText(Path.Combine(work, "flags.tsv"), flags.ToString());
        File.WriteAllText(Path.Combine(work, "sample.tsv"), rows.ToString());
        foreach (bool held in new[] { true, false })
        {
            string part = held ? "held out" : "before";
            var edits = all.Where(c => c.Held == held).ToList();
            counts[$"watched edits checked, {part}"] = edits.Count;
            counts[$"edits flagged, {part}"] = edits.Count(c => c.Flags.Count > 0);
            counts[$"flags, {part}"] = edits.Sum(c => c.Flags.Count);
            counts[$"writes with no original file, {part}"] = edits.Count(c => c.OldUnknown);
        }
        counts["eligible unflagged edits, held out"] = eligible.Count;
        counts["flags to check, held out"] = toCheck.Count;
        counts["sample of unflagged edits, held out"] = picked.Count;
        var summary = new StringBuilder($"held out: play sessions started on or after {since:yyyy-MM-dd}; seed {seed}\n");
        summary.Append("campaigns read from: ").Append(campaigns).Append('\n').Append(TodaysRecords).Append('\n');
        if (shadowLog is not null)
            summary.Append("held-out flags from the shadow log: ").Append(shadowLog).Append('\n');
        foreach (var (key, value) in counts)
            summary.Append(key).Append(": ").Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        File.WriteAllText(Path.Combine(work, "summary.txt"), summary.ToString());
        return summary.ToString();
    }

    /// <summary>The lines a change adds: each line of a new text that its old text does not hold, trimmed, non-empty.</summary>
    /// <param name="changes">The changes.</param>
    static IEnumerable<string> Added(IEnumerable<(string Old, string New)> changes)
    {
        foreach (var (oldText, newText) in changes)
        {
            var before = oldText.Split('\n').Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);
            foreach (string line in newText.Split('\n').Select(l => l.Trim()))
                if (line.Length > 0 && !before.Contains(line))
                    yield return line;
        }
    }

    /// <summary>The first line of the new texts that holds a word, for the hand check (<see cref="LabelCheck.LineWith"/>).</summary>
    /// <param name="changes">The changes.</param>
    /// <param name="word">The word.</param>
    static string LineWith(IEnumerable<(string Old, string New)> changes, string word) => LabelCheck.LineWith(changes, word);

    /// <summary>A text as one TSV cell (<see cref="LabelCheck.Cell"/>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The longest cell.</param>
    static string Cell(string text, int max = 600) => LabelCheck.Cell(text, max);

    /// <summary><c>yes</c> or <c>no</c>.</summary>
    /// <param name="value">The value.</param>
    static string YesNo(bool value) => value ? "yes" : "no";

    /// <summary>
    /// The score of a labelled work folder (FR-008): the held-out flags to check and their labels, the precision with a 90%
    /// Wilson interval and the pass line's verdict, and the misses in the sample with the estimated count.
    /// </summary>
    /// <param name="work">The work folder.</param>
    /// <exception cref="SlipTestException">A sheet or the summary is missing, or a label is not <c>yes</c> or <c>no</c>.</exception>
    internal static string Score(string work)
    {
        var flags = ReadTsv(Path.Combine(work, "flags.tsv"));
        var sample = ReadTsv(Path.Combine(work, "sample.tsv"));
        string summaryPath = Path.Combine(work, "summary.txt");
        if (!File.Exists(summaryPath))
            throw new SlipTestException($"no summary.txt in {work}: run slip-test labels first");
        int eligible = File.ReadLines(summaryPath).Select(l => l.Split(": ", 2)).Where(p => p.Length == 2 && p[0] == "eligible unflagged edits, held out")
            .Select(p => int.Parse(p[1], CultureInfo.InvariantCulture)).FirstOrDefault();
        var toCheck = flags.Where(r => r["held"] == "yes" && r["check"] == "yes").ToList();
        int real = Labelled(toCheck, "flags.tsv", "yes"), notReal = Labelled(toCheck, "flags.tsv", "no");
        int unlabelled = toCheck.Count - real - notReal;
        int n = real + notReal;
        var report = new StringBuilder();
        report.Append(CultureInfo.InvariantCulture, $"held-out flags to check: {toCheck.Count} (real {real}, not real {notReal}, unlabelled {unlabelled})\n");
        if (n > 0)
        {
            var (low, high) = Wilson(real, n);
            report.Append(CultureInfo.InvariantCulture, $"precision: {Percent(real / (double)n)} of {n} (90% interval {Percent(low)} to {Percent(high)})\n");
        }
        string verdict = unlabelled > 0 ? "not scored: label every flag to check"
            : n < MinChecked ? $"undecided: fewer than {MinChecked} checked flags; wait for more play"
            : real / (double)n >= PassPrecision ? "pass" : "fail";
        report.Append(CultureInfo.InvariantCulture, $"pass line, {Percent(PassPrecision)} or more real of at least {MinChecked} checked flags: {verdict}\n");
        int misses = Labelled(sample, "sample.tsv", "yes"), clean = Labelled(sample, "sample.tsv", "no");
        int m = misses + clean;
        if (m > 0)
        {
            var (low, high) = Wilson(misses, m);
            report.Append(CultureInfo.InvariantCulture,
                $"misses: {misses} of {m} sampled unflagged edits add an unmet name ({Percent(misses / (double)m)}, 90% interval {Percent(low)} to {Percent(high)}); "
                + $"about {Math.Round(misses / (double)m * eligible)} of {eligible} eligible edits ({Math.Round(low * eligible)} to {Math.Round(high * eligible)})\n");
        }
        if (sample.Count > m)
            report.Append(CultureInfo.InvariantCulture, $"sample: {sample.Count - m} of {sample.Count} rows unlabelled\n");
        File.WriteAllText(Path.Combine(work, "score.txt"), report.ToString());
        return report.ToString();
    }

    /// <summary>The rows labelled one way; a label other than <c>yes</c>, <c>no</c> or empty is refused.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="sheet">The sheet's name, for the error.</param>
    /// <param name="label">The label counted.</param>
    static int Labelled(IEnumerable<Dictionary<string, string>> rows, string sheet, string label)
    {
        int count = 0;
        foreach (var row in rows)
        {
            string value = row.GetValueOrDefault("real", "").Trim().ToLowerInvariant();
            if (value is not ("" or "yes" or "no"))
                throw new SlipTestException($"{sheet} {row["id"]}: real is \"{row["real"]}\": write yes, no, or leave it empty");
            if (value == label)
                count++;
        }
        return count;
    }

    /// <summary>The 90% Wilson score interval of a proportion.</summary>
    /// <param name="hits">The successes.</param>
    /// <param name="n">The trials, more than 0.</param>
    internal static (double Low, double High) Wilson(int hits, int n)
    {
        double p = hits / (double)n, z2 = Z * Z;
        double centre = (p + z2 / (2 * n)) / (1 + z2 / n);
        double half = Z * Math.Sqrt(p * (1 - p) / n + z2 / (4.0 * n * n)) / (1 + z2 / n);
        return (Math.Max(0, centre - half), Math.Min(1, centre + half));
    }

    /// <summary>A share as a percentage with one decimal.</summary>
    /// <param name="share">The share, 0 to 1.</param>
    static string Percent(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>The rows of a TSV sheet, each by its header's names.</summary>
    /// <param name="path">The sheet.</param>
    /// <exception cref="SlipTestException">The sheet is missing.</exception>
    static List<Dictionary<string, string>> ReadTsv(string path)
    {
        if (!File.Exists(path))
            throw new SlipTestException($"no {Path.GetFileName(path)} in {Path.GetDirectoryName(path)}: run slip-test labels first");
        var lines = File.ReadAllLines(path).Where(l => l.Length > 0).ToList();
        if (lines.Count == 0)
            return [];
        string[] header = lines[0].Split('\t');
        return lines.Skip(1).Select(l =>
        {
            string[] cells = l.Split('\t');
            var row = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < header.Length; i++)
                row[header[i]] = i < cells.Length ? cells[i] : "";
            return row;
        }).ToList();
    }
}
