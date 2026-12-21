using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dmc.PersonRecords;

/// <summary>
/// The check after each edit (spec 032 FR-006 and FR-007 class 4, research R3, contracts/dmc-records.md § edited): what
/// <c>dmc records edited</c> decides for one <c>PostToolUse</c> hook input. A record edit is refused when any record of
/// the campaign breaks a rule, or when it adds a quotation of the player that is not in the player's typed messages; an
/// Edit of a campaign Markdown file is refused when it changes the text and credits the player in the same edit. A new
/// usage that gives one speaker one word for two persons stands, with a note. Anything else is let through.
/// </summary>
internal static partial class RecordEdit
{
    /// <summary>The outcome of one edit.</summary>
    /// <param name="Refusal">The one line for standard error, or null when the edit stands.</param>
    /// <param name="Note">The note for DMC's context, or null for none.</param>
    internal sealed record Outcome(string? Refusal, string? Note)
    {
        /// <summary>The edit stands, with nothing to say.</summary>
        public static Outcome Pass => new(null, null);
    }

    /// <summary>A credit to the player: the phrases DMC writes when it marks a line as the player's (#237, #242).</summary>
    [GeneratedRegex(@"\(the player\b|\bby the player\b|\bthe player's (?:words|wording|ruling|own)\b|\bplayer, (?:sheet audit|ruling)\b|\bthe player (?:ruled|said|chose|picked|wrote)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Credit();

    /// <summary>A bracket that holds a credit, removed whole when the text without credits is compared.</summary>
    [GeneratedRegex(@"\([^()]*\bplayer\b[^()]*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditBracket();

    /// <summary>Quotes and runs of white space, folded when a quotation is looked for.</summary>
    [GeneratedRegex(@"[\s""'“”‘’]+", RegexOptions.CultureInvariant)]
    private static partial Regex Fold();

    /// <summary>Decides one hook input. A write of a feedback entry writes the entry's trace instead (<see cref="Feedback.FeedbackTrace"/>) and always stands.</summary>
    /// <param name="input">The hook's JSON.</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with; null for none.</param>
    public static Outcome Decide(string input, string? projectFolder)
    {
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null)
            return Outcome.Pass;
        // A feedback entry gets its trace beside it (issue #357); the edit always stands and nothing is printed.
        if (Feedback.FeedbackTrace.EntryPath(folder, input) is { } entry)
        {
            try
            {
                Feedback.FeedbackTrace.FromHook(entry, input);
            }
            catch (Exception)
            {
                // A failed trace costs the trace, never the edit.
            }
            return Outcome.Pass;
        }
        if (Retrieval.CanonReminder.ActiveCampaign(folder) is not { } campaign)
            return Outcome.Pass;
        using var doc = JsonDocument.Parse(input);
        var root = doc.RootElement;
        if (!root.TryGetProperty("tool_input", out var tool) || tool.ValueKind != JsonValueKind.Object || RecordFiles.String(tool, "file_path") is not { } filePath)
            return Outcome.Pass;
        string campaignFolder = Path.GetFullPath(Path.Combine(folder, "adventures", campaign));
        string path = Path.GetFullPath(Path.IsPathRooted(filePath) ? filePath : Path.Combine(folder, filePath));
        if (!path.StartsWith(campaignFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return Outcome.Pass;
        string toolName = RecordFiles.String(root, "tool_name") ?? "";
        string? oldText = RecordFiles.String(tool, "old_string");
        string? newText = RecordFiles.String(tool, "new_string");
        string records = Path.Combine(campaignFolder, RecordFiles.Folder) + Path.DirectorySeparatorChar;

        if (path.StartsWith(records, StringComparison.OrdinalIgnoreCase) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return Record(folder, campaign, campaignFolder, path, tool, toolName, root.TryGetProperty("tool_response", out var response) ? response : null, RecordFiles.String(root, "transcript_path"));
        // The ledger of who knows each secret (plan 058): the file reads, and no one leaves a secret's knownBy.
        if (string.Equals(path, Retrieval.Secrets.PathIn(campaignFolder), StringComparison.OrdinalIgnoreCase) && File.Exists(path)
            && Retrieval.Secrets.CheckEdit(File.ReadAllText(path), OriginalFile(root.TryGetProperty("tool_response", out var asItWas) ? asItWas : null)) is { } refusal)
            return new Outcome($"dmc records: {refusal}. Fix it now, or put it back as it was.", null);
        // The ledger of open-ended promises (plan 393) must read.
        if (string.Equals(path, Retrieval.Promises.PathIn(campaignFolder), StringComparison.OrdinalIgnoreCase) && File.Exists(path)
            && Retrieval.Promises.Parse(File.ReadAllText(path), out _) is { } badPromises)
            return new Outcome($"dmc records: {badPromises}. Fix it now, or put it back as it was.", null);
        // A place record (plan 182) must read, and its ways must agree with the other places' (plan 397).
        if (Retrieval.PlaceRecords.IsRecordPath(Relative(campaignFolder, path)) && File.Exists(path)
            && Place(campaignFolder, path, tool, toolName, root.TryGetProperty("tool_response", out var was) ? was : null, RecordFiles.String(root, "transcript_path")) is { } badPlace)
            return new Outcome($"dmc records: {badPlace}. Fix it now, or put it back as it was.", null);
        if (toolName == "Edit" && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && oldText is not null && newText is not null
            && CreditsInEdit(oldText, newText)
            && !CopiesCredits(OriginalFile(root.TryGetProperty("tool_response", out var given) ? given : null), oldText, newText))
            return new Outcome($"dmc records: {Relative(campaignFolder, path)}: this edit changes the text and credits the player in the same edit; credit only words the player wrote, quoted.", null);
        return Outcome.Pass;
    }

    /// <summary>
    /// The refusal for an edit of a place record: the record does not read, or the edit brings a finding about the ways
    /// between places (<see cref="Retrieval.PlaceWays.CheckEdit"/>). The record as it was is the file the hook is given,
    /// or else the edit undone, as for a person's notes. When that did not read, what the edit brings cannot be told, and
    /// the ways are left to the full save.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="path">The record's full path.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    /// <param name="response">The hook's <c>tool_response</c>, or null.</param>
    /// <param name="transcript">The session's log, or null.</param>
    static string? Place(string campaignFolder, string path, JsonElement tool, string toolName, JsonElement? response, string? transcript)
    {
        string now = File.ReadAllText(path), label = Path.GetFileName(path);
        if (Retrieval.PlaceRecords.Parse(label, now, out _) is { } bad)
            return bad;
        var places = Retrieval.PlaceRecords.Read(campaignFolder);
        // The file's name as the folder spells it, which an edit on Windows may not.
        string file = places.Select(p => p.File).FirstOrDefault(f => f.Equals(label, StringComparison.OrdinalIgnoreCase)) ?? label;
        string asItWas = OriginalFile(response) ?? Undone(now, tool, toolName);
        if (Retrieval.PlaceRecords.Parse(file, asItWas, out var before) is not null && asItWas.Length > 0)
            return null;
        return Retrieval.PlaceWays.CheckEdit(places, file, before, change => Refused(transcript, change));
    }

    /// <summary>
    /// Whether the session's log holds a refusal of this hook with a text: Claude Code logs each as a
    /// <c>hook_blocking_error</c> attachment, seen in the play logs of 2.1.317. False when there is no log to read.
    /// </summary>
    /// <param name="transcript">The session's log, or null.</param>
    /// <param name="text">The text.</param>
    static bool Refused(string? transcript, string text)
    {
        if (string.IsNullOrEmpty(transcript))
            return false;
        string log = Commands.ContextCheckCommand.ExpandUser(transcript, OperatingSystem.IsWindows());
        string escaped = JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString();
        return File.Exists(log) && File.ReadLines(log).Any(l => l.Contains("hook_blocking_error", StringComparison.Ordinal) && l.Contains(escaped, StringComparison.Ordinal));
    }

    /// <summary>A record edit: the campaign's records checked, the new quotations of the player looked for, and any new note.</summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="path">The record's full path.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    /// <param name="response">The hook's <c>tool_response</c>, or null.</param>
    /// <param name="transcript">The session's log, or null.</param>
    static Outcome Record(string folder, string campaign, string campaignFolder, string path, JsonElement tool, string toolName, JsonElement? response, string? transcript)
    {
        var loaded = RecordFiles.Read(campaignFolder);
        // A person with a sheet and no record yet is a note here, not a refusal (T059), so two records that name each
        // other can be written one at a time; the full save's check still refuses the row until the record exists.
        var scenes = SceneBook.For(folder, campaign);
        var pending = RecordCheck.SheetTitles(campaignFolder).ToList();
        var outcome = RecordRules.Check(scenes, loaded.Records, pending);
        var errors = loaded.Errors.Concat(outcome.Errors).Concat(RecordCheck.OtherErrors(scenes, loaded)).ToList();
        if (errors.Count > 0)
            return new Outcome($"dmc records: {errors[0]}. Fix the record now, or put it back as it was.", null);

        string fileName = Path.GetFileName(path);
        // An archive or the minor table has no rows, keys or notes: only its new quotations of the player are looked
        // for, against the file as it was (spec 036 T041, T042, T045).
        if (RecordArchives.IsOther(fileName))
        {
            // Without the file as it was, an old quotation cannot be told from a new one: none is looked for.
            if (OriginalFile(response) is not { } asItWas)
                return Outcome.Pass;
            var was = OtherQuotations(fileName, asItWas).Select(q => q.Words).ToHashSet(StringComparer.Ordinal);
            var quoted = OtherQuotations(fileName, File.Exists(path) ? File.ReadAllText(path) : "").Where(q => !was.Contains(q.Words)).ToList();
            return UnsaidQuotation(fileName, quoted, transcript) ?? Outcome.Pass;
        }
        string now = File.Exists(path) ? File.ReadAllText(path) : "";
        var current = loaded.Records.FirstOrDefault(r => r.FileName.Equals(fileName, StringComparison.Ordinal));
        string? original = OriginalFile(response);
        // The new quotations: exact against the file as it was, when the hook is given it and it was a record; else
        // counted in the edit's own text, so a record left broken by the edit before can still be fixed (T073).
        PersonRecord? exact = null;
        bool known = original is not null && (original.Length == 0 || RecordFiles.Parse(campaign, fileName, original, out exact) is null);
        var added = known ? NewQuotations(current, exact) : CountedQuotations(current, tool, toolName);
        if (UnsaidQuotation(fileName, added, transcript) is { } unsaid)
            return unsaid;

        // The notes: only those the edit brings, against the records as they were (the file as it was, or the edit
        // undone; a wrong guess here costs a repeated or a missed note, never a refusal). A note on a person with no
        // record yet is given for the record edited only, and once, whatever its row's number now (T068, T078, T082).
        RecordFiles.Parse(campaign, fileName, original ?? Undone(now, tool, toolName), out var previous);
        var others = loaded.Records.Where(r => !r.FileName.Equals(fileName, StringComparison.Ordinal)).ToList();
        var notesBefore = RecordRules.Check(scenes, previous is null ? others : [.. others, previous], pending).Notes;
        string label = $"{RecordFiles.Folder}/{fileName} ";
        var before = notesBefore.Select(Unnumbered).ToHashSet(StringComparer.Ordinal);
        var fresh = outcome.Notes.Distinct(StringComparer.Ordinal).Where(n => !before.Contains(Unnumbered(n)))
            .Where(n => !RecordRules.IsWaitingNote(n) || n.StartsWith(label, StringComparison.Ordinal)).ToList();
        if (KeysNote(current, previous) is { } keys)
            fresh.Add(keys);
        return fresh.Count > 0 ? new Outcome(null, "dmc records: " + string.Join(" ", fresh)) : Outcome.Pass;
    }

    /// <summary>
    /// The refusal for the first new quotation of the player that is not in this session's messages, or null when each
    /// is there, there is none, or the session's log cannot be read.
    /// </summary>
    /// <param name="fileName">The file's name in <c>records/</c>.</param>
    /// <param name="added">Each new quotation: where it is (<c>row 2</c>) and the words.</param>
    /// <param name="transcript">The session's log, or null.</param>
    static Outcome? UnsaidQuotation(string fileName, IReadOnlyList<(string Where, string Words)> added, string? transcript)
    {
        if (added.Count == 0 || string.IsNullOrEmpty(transcript))
            return null;
        string log = Commands.ContextCheckCommand.ExpandUser(transcript, OperatingSystem.IsWindows());
        if (!File.Exists(log))
            return null;
        var said = PlayerMessages(log).Select(FoldText).ToList();
        foreach (var (where, words) in added)
            if (!said.Any(m => m.Contains(FoldText(words), StringComparison.Ordinal)))
                return new Outcome($"dmc records: {RecordFiles.Folder}/{fileName} {where}: the player's words \"{words}\" are not in this session's messages; quote them exactly, or use another source.", null);
        return null;
    }

    /// <summary>The quotations of the player in an archive's entries or the minor table's, each with where it is; none when the text does not read.</summary>
    /// <param name="fileName">The file's name in <c>records/</c>.</param>
    /// <param name="text">The file's text.</param>
    internal static List<(string Where, string Words)> OtherQuotations(string fileName, string text)
    {
        var found = new List<(string, string)>();
        if (text.Length == 0)
            return found;
        if (fileName == RecordArchives.MinorFile)
        {
            if (RecordArchives.ParseMinor(text, out var table) is null)
                for (int i = 0; i < table!.Rows.Count; i++)
                    if (table.Rows[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                        found.Add(($"entry {i + 1}", w));
        }
        else if (RecordArchives.ParseArchive(fileName, text, out var archive) is null)
            for (int i = 0; i < archive!.Entries.Count; i++)
                if (archive.Entries[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                    found.Add(($"list {i + 1}", w));
        return found;
    }

    /// <summary>
    /// The keys note (spec 036 FR-006, research R6): when an edit adds a fact key or a list name that the record did not
    /// have, one line naming them, any of the record's other keys or lists that shares a word with one (so "Hair colour"
    /// meets "Hair"), and the record's other keys and lists. Null when nothing new was added, or the record is new: a
    /// record written for the first time has no keys to show.
    /// </summary>
    /// <param name="current">The record now.</param>
    /// <param name="previous">The record before the edit, or null for a new one.</param>
    internal static string? KeysNote(PersonRecord? current, PersonRecord? previous)
    {
        if (current is null || previous is null)
            return null;
        static List<string> Names(IEnumerable<string?> names) =>
            names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var oldKeys = Names(previous.Facts.Select(f => f.Key));
        var oldLists = Names(previous.Lists.Select(e => e.List));
        var newKeys = Names(current.Facts.Select(f => f.Key)).Where(k => !oldKeys.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();
        var newLists = Names(current.Lists.Select(e => e.List)).Where(l => !oldLists.Contains(l, StringComparer.OrdinalIgnoreCase)).ToList();
        if (newKeys.Count == 0 && newLists.Count == 0)
            return null;
        var others = oldKeys.Concat(oldLists).ToList();
        string Added(string what, string name)
        {
            var close = others.Where(o => SharesAWord(o, name)).ToList();
            return $"the {what} \"{name}\"" + (close.Count > 0 ? $" (close to {string.Join(", ", close.Select(c => $"\"{c}\""))})" : "");
        }
        var added = newKeys.Select(k => Added("key", k)).Concat(newLists.Select(l => Added("list", l)));
        string keys = oldKeys.Count > 0 ? string.Join(", ", oldKeys) : "none";
        string lists = oldLists.Count > 0 ? string.Join(", ", oldLists) : "none";
        return $"{current.Label} adds {string.Join(" and ", added)}; its keys: {keys}; its lists: {lists}. Merge any that say the same.";
    }

    /// <summary>A word of three letters or more, for the keys note.</summary>
    [GeneratedRegex(@"\p{L}{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex LongWord();

    /// <summary>Whether two names share a word of three letters or more, ignoring case.</summary>
    /// <param name="a">One name.</param>
    /// <param name="b">The other.</param>
    static bool SharesAWord(string a, string b)
    {
        var words = LongWord().Matches(a).Select(m => m.Value.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        return LongWord().Matches(b).Any(m => words.Contains(m.Value.ToLowerInvariant()));
    }

    /// <summary>
    /// The file as it was before the edit, from Claude Code's <c>tool_response.originalFile</c>: empty when that is null
    /// (a new file), null when the hook is not given it. The play logs' tool results hold it for Edit and Write; that
    /// the hook's input does too is unverified, so everything here works without it.
    /// </summary>
    /// <param name="response">The hook's <c>tool_response</c>, if any.</param>
    static string? OriginalFile(JsonElement? response) =>
        response is { ValueKind: JsonValueKind.Object } r && r.TryGetProperty("originalFile", out var original)
            ? original.ValueKind switch { JsonValueKind.String => original.GetString(), JsonValueKind.Null => "", _ => null }
            : null;

    /// <summary>A note without its row's number, so a row that moves keeps its note (T082).</summary>
    /// <param name="note">The note.</param>
    static string Unnumbered(string note) => RowNumber().Replace(note, "$1", 1);

    /// <summary>The row number after a note's record label: <c>records/x.json row 2</c>.</summary>
    [GeneratedRegex(@"^(\S+) row \d+", RegexOptions.CultureInvariant)]
    private static partial Regex RowNumber();

    /// <summary>
    /// The file with an Edit or MultiEdit undone, for the notes and a place's ways: each new text put back as its old text, the first
    /// match (every match for <c>replace_all</c>). Empty for a Write, a new record. It may be wrong where a new text
    /// occurs more than once, and an edit whose new text is empty (a deletion) is not undone; a note may then print once
    /// more, or not at all (T085).
    /// </summary>
    /// <param name="now">The file's text now.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    static string Undone(string now, JsonElement tool, string toolName)
    {
        if (Edits(tool, toolName) is not { } edits)
            return "";
        string text = now;
        foreach (var (old, @new, all) in Enumerable.Reverse(edits))
            if (@new.Length > 0)
                text = all ? text.Replace(@new, old, StringComparison.Ordinal) : ReplaceFirst(text, @new, old);
        return text;
    }

    /// <summary>An Edit's or a MultiEdit's edits, in order; null for another tool.</summary>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    static List<(string Old, string New, bool All)>? Edits(JsonElement tool, string toolName)
    {
        static (string, string, bool) One(JsonElement e) => (RecordFiles.String(e, "old_string") ?? "", RecordFiles.String(e, "new_string") ?? "",
            e.TryGetProperty("replace_all", out var all) && all.ValueKind == JsonValueKind.True);
        return toolName switch
        {
            "Edit" => [One(tool)],
            "MultiEdit" => tool.TryGetProperty("edits", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).Select(One).ToList()
                : [],
            _ => null,
        };
    }

    /// <summary>
    /// The quotations of the player this edit adds, against the file as it was (T066): by their words, not by where
    /// they are, so a row that moves keeps its quotation and a quotation whose words the edit changed is new; each of
    /// the record's quotations whose words were not a quotation of the record before, counted as often as they occur.
    /// </summary>
    /// <param name="current">The record as it is now, or null.</param>
    /// <param name="previous">The record before the edit, or null for none.</param>
    static List<(string Where, string Words)> NewQuotations(PersonRecord? current, PersonRecord? previous)
    {
        var old = Quotations(previous).Select(q => FoldText(q.Words)).ToList();
        var added = new List<(string, string)>();
        foreach (var q in Quotations(current))
            if (!old.Remove(FoldText(q.Words)))
                added.Add(q);
        return added;
    }

    /// <summary>
    /// The quotations an edit adds when the file as it was is not given or was not a record (T058, T073): for an Edit or
    /// a MultiEdit, those whose words the edit's new texts hold more often than its old texts, so a row that moves or a
    /// deleting edit adds none; for a Write, every quotation. An edit of part of a quotation's words, or a deletion
    /// inside them, is not caught this way; with <c>originalFile</c> it is.
    /// </summary>
    /// <param name="current">The record as it is now, or null.</param>
    /// <param name="tool">The hook's <c>tool_input</c>.</param>
    /// <param name="toolName">The tool's name.</param>
    static List<(string Where, string Words)> CountedQuotations(PersonRecord? current, JsonElement tool, string toolName)
    {
        if (Edits(tool, toolName) is not { } edits)
            return Quotations(current).ToList();
        string oldText = FoldText(string.Join(" ", edits.Select(e => JsonUnescape(e.Old))));
        string newText = FoldText(string.Join(" ", edits.Select(e => JsonUnescape(e.New))));
        return Quotations(current).Where(q => Count(newText, FoldText(q.Words)) > Count(oldText, FoldText(q.Words))).ToList();
    }

    /// <summary>How many times a text holds some words, not overlapping; none for empty words.</summary>
    /// <param name="text">The text.</param>
    /// <param name="words">The words.</param>
    static int Count(string text, string words)
    {
        if (words.Length == 0)
            return 0;
        int n = 0;
        for (int at = text.IndexOf(words, StringComparison.Ordinal); at >= 0; at = text.IndexOf(words, at + words.Length, StringComparison.Ordinal))
            n++;
        return n;
    }

    /// <summary>A piece of a JSON file's text with its string escapes undone (<c>\"</c>, <c>\\</c>, <c>\n</c>, <c>\u2019</c>), so it reads as the values do.</summary>
    /// <param name="text">The raw text, such as an Edit's <c>new_string</c>.</param>
    static string JsonUnescape(string text) => JsonEscape().Replace(text, m => m.Groups[1].Value switch
    {
        { Length: 5 } hex => ((char)Convert.ToInt32(hex[1..], 16)).ToString(),
        "n" or "r" or "t" => " ",
        var c => c,
    });

    /// <summary>A JSON string escape: a backslash and the character, or <c>u</c> and four hex digits.</summary>
    [GeneratedRegex(@"\\(u[0-9a-fA-F]{4}|.)", RegexOptions.CultureInvariant)]
    private static partial Regex JsonEscape();

    /// <summary>Each quotation of the player a record's rows, limits, facts and list entries give as their source, with where it is.</summary>
    /// <param name="record">The record, or null for none.</param>
    static IEnumerable<(string Where, string Words)> Quotations(PersonRecord? record)
    {
        if (record is null)
            yield break;
        for (int i = 0; i < record.Rows.Count; i++)
            if (record.Rows[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                yield return ($"row {i + 1}", w);
        for (int i = 0; i < record.Limits.Count; i++)
            if (record.Limits[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                yield return ($"limit {i + 1}", w);
        for (int i = 0; i < record.Facts.Count; i++)
            if (record.Facts[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                yield return ($"fact {i + 1}", w);
        for (int i = 0; i < record.Lists.Count; i++)
            if (record.Lists[i].Source is { } s && RecordSource.PlayerWords(s) is { } w)
                yield return ($"list {i + 1}", w);
    }

    /// <summary>Whether an Edit both changes the text and adds a credit to the player.</summary>
    /// <param name="oldText">The text replaced.</param>
    /// <param name="newText">The text it became.</param>
    internal static bool CreditsInEdit(string oldText, string newText)
    {
        if (Credit().Matches(newText).Count <= Credit().Matches(oldText).Count)
            return false;
        static string Bare(string text) => Fold().Replace(Credit().Replace(CreditBracket().Replace(text, ""), ""), " ").Trim();
        return !string.Equals(Bare(oldText), Bare(newText), StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether every credited line an Edit adds was in the file already, word for word: a line moved to another section
    /// (migration 009's wardrobe, T043), not a new credit. False when the hook was not given the file as it was.
    /// </summary>
    /// <param name="original">The file before the edit, or null.</param>
    /// <param name="oldText">The text replaced.</param>
    /// <param name="newText">The text it became.</param>
    internal static bool CopiesCredits(string? original, string oldText, string newText)
    {
        if (string.IsNullOrEmpty(original))
            return false;
        var before = oldText.Split('\n').Select(l => l.Trim()).ToHashSet(StringComparer.Ordinal);
        var added = newText.Split('\n').Select(l => l.Trim()).Where(l => Credit().IsMatch(l) && !before.Contains(l)).ToList();
        return added.Count > 0 && added.All(l => original.Contains(l, StringComparison.Ordinal));
    }

    /// <summary>The player's typed messages in a session's log: every user record whose text the player wrote.</summary>
    /// <param name="log">The session's log, a JSON-lines file.</param>
    internal static IEnumerable<string> PlayerMessages(string log)
    {
        foreach (string line in File.ReadLines(log))
        {
            if (!line.Contains("\"type\":\"user\"", StringComparison.Ordinal))
                continue;
            JsonDocument record;
            try
            {
                record = JsonDocument.Parse(line);
            }
            catch (JsonException)
            {
                continue;
            }
            using (record)
            {
                if (!record.RootElement.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("content", out var content))
                    continue;
                var texts = content.ValueKind == JsonValueKind.String
                    ? [content.GetString()!]
                    : content.ValueKind == JsonValueKind.Array
                        ? content.EnumerateArray().Where(b => b.ValueKind == JsonValueKind.Object && RecordFiles.String(b, "type") == "text").Select(b => RecordFiles.String(b, "text") ?? "").ToList()
                        : [];
                foreach (string text in texts)
                    if (SessionLog.UserText.IsTyped(text))
                        yield return text;
            }
        }
    }

    /// <summary>A text with quotes and white space folded and in lower case, for looking a quotation up.</summary>
    /// <param name="text">The text.</param>
    static string FoldText(string text) => Fold().Replace(text, " ").Trim().ToLowerInvariant();

    /// <summary>A text with its first occurrence of one string replaced by another.</summary>
    /// <param name="text">The text.</param>
    /// <param name="find">What to find.</param>
    /// <param name="replace">What to put in its place.</param>
    static string ReplaceFirst(string text, string find, string replace)
    {
        int at = text.IndexOf(find, StringComparison.Ordinal);
        return at < 0 ? text : text[..at] + replace + text[(at + find.Length)..];
    }

    /// <summary>A path relative to the campaign folder, with forward slashes.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="path">The full path.</param>
    static string Relative(string campaignFolder, string path) => Path.GetRelativePath(campaignFolder, path).Replace('\\', '/');
}
