using System.Text.Json;
using Dmc.PersonRecords;

namespace Dmc.Labels;

/// <summary>One label an edit adds that the player has not met (spec 039 FR-005).</summary>
/// <param name="Word">The label's word.</param>
/// <param name="Persons">The persons it names.</param>
internal sealed record LabelFlag(string Word, IReadOnlyList<string> Persons);

/// <summary>What the check decided for an edit that adds unmet labels (spec 046 FR-006): enough to refuse it or to log it.</summary>
/// <param name="Folder">The DMC folder.</param>
/// <param name="Campaign">The campaign's folder name.</param>
/// <param name="File">The file, relative to the campaign folder, with forward slashes.</param>
/// <param name="Tool">The tool: Edit, Write or MultiEdit.</param>
/// <param name="Flags">The unmet labels, at least one.</param>
/// <param name="Changes">The edit's old and new texts.</param>
/// <param name="Pcs">The campaign's PCs.</param>
internal sealed record LabelDecision(string Folder, string Campaign, string File, string Tool, IReadOnlyList<LabelFlag> Flags,
    IReadOnlyList<(string Old, string New)> Changes, IReadOnlyList<string> Pcs);

/// <summary>
/// The check for DM labels in changes the player can see (spec 039, issue #258): what <c>dmc labels check</c> decides for
/// one <c>PreToolUse</c> hook input, and the parts the backtest (<c>slip-test labels</c>) runs on past edits. An Edit,
/// Write or MultiEdit of a watched file that adds a label the player has not met is refused in one line. Anything else
/// is let through. With <c>--shadow</c> (spec 046) it refuses nothing and logs each flag to <see cref="ShadowFile"/>.
/// </summary>
internal static class LabelCheck
{
    /// <summary>The shadow log, relative to the DMC folder (spec 046 FR-006).</summary>
    public static readonly string ShadowFile = Path.Combine(".dmc", "labels-shadow.tsv");

    /// <summary>The shadow log's header row; the trial reads its columns by these names (spec 046 FR-008).</summary>
    public const string ShadowHeader = "time\tsession\ttool_use_id\tcampaign\tfile\ttool\tword\tpersons\tline";

    /// <summary>The tools whose calls the check reads.</summary>
    public static readonly string[] Tools = ["Edit", "Write", "MultiEdit"];

    /// <summary>
    /// Whether a file, by its path relative to the campaign folder with forward slashes, is one the check watches
    /// (FR-001): <c>game-state.md</c> or <c>game-state.json</c> (spec 050), <c>story/canon.md</c>, <c>story/summary.md</c>
    /// or a file in <c>story/sessions/</c>.
    /// </summary>
    /// <param name="relative">The path relative to the campaign folder.</param>
    public static bool Watched(string relative) =>
        relative is "game-state.md" or "game-state.json" or "story/canon.md" or "story/summary.md"
        || (relative.StartsWith("story/sessions/", StringComparison.Ordinal) && relative.EndsWith(".md", StringComparison.Ordinal)
            && relative.IndexOf('/', "story/sessions/".Length) < 0);

    /// <summary>
    /// The texts an edit replaces and puts in their place (FR-003): Edit's one pair, each pair of MultiEdit's
    /// <c>edits</c>, and for a Write the file as it was and the new content. Empty for a tool input of another shape.
    /// </summary>
    /// <param name="toolName">The tool's name.</param>
    /// <param name="tool">The tool's input.</param>
    /// <param name="before">The file as it is before the edit, for a Write; empty when it does not exist.</param>
    public static List<(string Old, string New)> Changes(string toolName, JsonElement tool, Func<string> before)
    {
        var changes = new List<(string, string)>();
        if (tool.ValueKind != JsonValueKind.Object)
            return changes;
        switch (toolName)
        {
            case "Edit" when RecordFiles.String(tool, "new_string") is { } added:
                changes.Add((RecordFiles.String(tool, "old_string") ?? "", added));
                break;
            case "MultiEdit" when tool.TryGetProperty("edits", out var edits) && edits.ValueKind == JsonValueKind.Array:
                foreach (var edit in edits.EnumerateArray())
                    if (edit.ValueKind == JsonValueKind.Object && RecordFiles.String(edit, "new_string") is { } text)
                        changes.Add((RecordFiles.String(edit, "old_string") ?? "", text));
                break;
            case "Write" when RecordFiles.String(tool, "content") is { } content:
                changes.Add((before(), content));
                break;
        }
        return changes;
    }

    /// <summary>
    /// The labels some changes add that the player has not met, each once, in the order the new texts hold them: a label
    /// in a new text whose old text does not hold it (FR-003), not met (FR-004).
    /// </summary>
    /// <param name="labels">The campaign's labels.</param>
    /// <param name="met">What the player has met.</param>
    /// <param name="changes">The changes (<see cref="Changes"/>).</param>
    public static List<LabelFlag> Unmet(LabelSet labels, MetWords met, IEnumerable<(string Old, string New)> changes)
    {
        var flags = new List<LabelFlag>();
        foreach (var (oldText, newText) in changes)
        {
            var before = labels.In(oldText).Select(m => m.Label).ToHashSet();
            foreach (var match in labels.In(newText))
            {
                if (before.Contains(match.Label) || flags.Any(f => f.Word == match.Label.Word) || met.Has(match.Label))
                    continue;
                flags.Add(new LabelFlag(match.Label.Word, match.Label.Persons));
            }
        }
        return flags;
    }

    /// <summary>
    /// The refusal's one line (FR-005): the file, the first unmet word and its persons, how many more, and the two ways
    /// on.
    /// </summary>
    /// <param name="file">The file, relative to the campaign folder.</param>
    /// <param name="flags">The unmet labels, at least one.</param>
    /// <param name="pcs">The PCs; the first names the character, "the PC" when there is none.</param>
    public static string Refusal(string file, IReadOnlyList<LabelFlag> flags, IReadOnlyList<string> pcs)
    {
        string pc = pcs.Count > 0 ? pcs[0] : "the PC";
        var first = flags[0];
        string who = first.Persons.Count == 1 ? first.Persons[0] : "any of " + string.Join(", ", first.Persons);
        string more = flags.Count > 1 ? $" (also: {string.Join(", ", flags.Skip(1).Select(f => $"\"{f.Word}\""))})" : "";
        return $"dmc labels: {file}: \"{first.Word}\" is your label for {who}{more}, and the player has not met that name: no row from {pc} has it, "
            + $"and no player message, reply or session log does. Describe the person as {pc} knows them; if {pc} has learned the name in play, first add the row from {pc} with its source.";
    }

    /// <summary>
    /// Decides one <c>PreToolUse</c> hook input (FR-001 to FR-006): what the check found, or null when the edit stands.
    /// Only an edit of a watched file of the active campaign, open and with records, is checked.
    /// </summary>
    /// <param name="input">The hook's JSON.</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with; null for none.</param>
    public static LabelDecision? Decide(string input, string? projectFolder)
    {
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null || Retrieval.CanonReminder.ActiveCampaign(folder) is not { } campaign)
            return null;
        using var doc = JsonDocument.Parse(input);
        var root = doc.RootElement;
        string toolName = RecordFiles.String(root, "tool_name") ?? "";
        if (!Tools.Contains(toolName) || !root.TryGetProperty("tool_input", out var tool) || tool.ValueKind != JsonValueKind.Object
            || RecordFiles.String(tool, "file_path") is not { } filePath)
            return null;
        string campaignFolder = Path.GetFullPath(Path.Combine(folder, "adventures", campaign));
        string path = Path.GetFullPath(Path.IsPathRooted(filePath) ? filePath : Path.Combine(folder, filePath));
        if (!path.StartsWith(campaignFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || Campaign.ClosedCampaign.IsClosed(campaignFolder))
            return null;
        string relative = Path.GetRelativePath(campaignFolder, path).Replace('\\', '/');
        if (!Watched(relative) || LabelSet.Build(folder, campaign) is not { } labels)
            return null;
        var changes = Changes(toolName, tool, () => File.Exists(path) ? File.ReadAllText(path) : "");
        if (changes.All(c => labels.In(c.New).Count == 0))
            return null;
        string? log = RecordFiles.String(root, "transcript_path") is { Length: > 0 } t ? Commands.ContextCheckCommand.ExpandUser(t, OperatingSystem.IsWindows()) : null;
        bool hasLog = log is not null && File.Exists(log);
        var met = MetWords.Build(MetWords.Read(labels), hasLog ? RecordEdit.PlayerMessages(log!) : [], hasLog ? MetWords.Replies(log!) : [],
            hasLog ? MetWords.SessionStart(log!) : null);
        var flags = Unmet(labels, met, changes);
        return flags.Count > 0 ? new LabelDecision(folder, campaign, relative, toolName, flags, changes, labels.Pcs) : null;
    }

    /// <summary>
    /// Appends a decision's flags to the shadow log, one row a flag, with the header row when it creates the file (spec
    /// 046 FR-006): the time in UTC, the play session, the tool call's id, the campaign, the file, the tool, the word,
    /// its persons and the line that holds it.
    /// </summary>
    /// <param name="decision">The decision.</param>
    /// <param name="input">The hook's JSON, for the session's and the call's ids.</param>
    /// <param name="now">The time to log.</param>
    public static void Shadow(LabelDecision decision, string input, DateTimeOffset now)
    {
        var (_, session) = HookInput.Field(input, "session_id");
        var (_, call) = HookInput.Field(input, "tool_use_id");
        string path = Path.Combine(decision.Folder, ShadowFile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var rows = new System.Text.StringBuilder();
        foreach (var flag in decision.Flags)
            rows.Append(string.Join('\t', now.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture), Cell(session ?? ""), Cell(call ?? ""),
                decision.Campaign, decision.File, decision.Tool, Cell(flag.Word), Cell(string.Join("; ", flag.Persons)), Cell(LineWith(decision.Changes, flag.Word)))).Append('\n');
        // Hooks of parallel tool calls run at once: the file is opened alone, retried while another hook holds it, and
        // the header written only into an empty file.
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.None);
                string text = (stream.Length == 0 ? ShadowHeader + "\n" : "") + rows;
                byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                return;
            }
            catch (IOException) when (attempt < 20)
            {
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>
    /// The first line of the new texts that holds a word, trimmed, preferring one that holds it with its own capitals
    /// ("Brook", not "the brook"); empty when none does.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="word">The word.</param>
    public static string LineWith(IEnumerable<(string Old, string New)> changes, string word)
    {
        var lines = changes.SelectMany(c => c.New.Split('\n')).ToList();
        return (lines.FirstOrDefault(l => Size.ReadSet.WholeWordAt(l, word) is >= 0 and var at && string.CompareOrdinal(l, at, word, 0, word.Length) == 0)
            ?? lines.FirstOrDefault(l => Size.ReadSet.WholeWordAt(l, word) >= 0))?.Trim() ?? "";
    }

    /// <summary>A text as one TSV cell: tabs and line breaks as spaces, cut to a length with an ellipsis.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The longest cell.</param>
    public static string Cell(string text, int max = 600)
    {
        string flat = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        return flat.Length <= max ? flat : flat[..max] + "…";
    }
}
