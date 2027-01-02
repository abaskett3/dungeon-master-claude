using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>The closed campaign a sequel continues, checked against its closing backup.</summary>
/// <param name="Sequel">The sequel's folder name.</param>
/// <param name="SequelFolder">The sequel's folder.</param>
/// <param name="Name">The closed campaign's folder name.</param>
/// <param name="Folder">The closed campaign's folder.</param>
/// <param name="BackupFile">The closing backup's file name, as the closed campaign's mark names it.</param>
/// <param name="Sha256">The closing backup's SHA-256, 64 lower-case hex digits.</param>
/// <param name="Files">Every file the closing backup holds for the campaign, by path with <c>/</c> separators.</param>
internal sealed record ClosedSource(string Sequel, string SequelFolder, string Name, string Folder, string BackupFile, string Sha256,
    IReadOnlyDictionary<string, byte[]> Files)
{
    /// <summary>The digest's folder in the sequel, <c>digests/&lt;closed&gt;/</c>.</summary>
    public string DigestFolder => Path.Combine(SequelFolder, SequelDigest.FolderName, Name);

    /// <summary>The digest's folder as the output names it, <c>digests/&lt;closed&gt;/</c>.</summary>
    public string DigestLabel => $"{SequelDigest.FolderName}/{Name}/";
}

/// <summary>One accounted unit of the closed campaign (data-model.md § Accounted unit): a normalised line of an FR-021 source.</summary>
/// <param name="Id">Its id, as <see cref="ContentUnits.Id"/> gives it.</param>
/// <param name="Text">The normalised line.</param>
/// <param name="Path">The source file, with <c>/</c> separators.</param>
/// <param name="Line">Its 1-based line number in that file.</param>
internal sealed record AccountedUnit(string Id, string Text, string Path, int Line);

/// <summary>How an accounted unit stands in the digest.</summary>
internal enum UnitStatus
{
    /// <summary>Its text is in a digest file, alone or in a longer line.</summary>
    Copied,

    /// <summary>The accounting says it was merged into a line whose anchor is in the digest.</summary>
    Merged,

    /// <summary>The accounting drops it under a declared class.</summary>
    Dropped,

    /// <summary>Not in the digest and not validly accounted.</summary>
    Unaccounted,
}

/// <summary>
/// <c>dmc campaign sequel NAME --start|--list|--check</c> (spec 011 contracts/campaign-sequel.md; research R8 to R10): the exact
/// parts of a sequel's import of the closed campaign it continues. The refusals common to every form; <c>--start</c>, which
/// writes the digest's <c>index.md</c>, its <c>spine.md</c> and the copies of the digests the closed campaign holds, and prints
/// the parts plan; the accounted units, read from the closing backup, never the live folder; <c>--list</c>; and <c>--check</c>,
/// the whole proof. Two forms write: <c>--start</c>, under <c>adventures/NAME/digests/</c> and to the sequel's
/// <c>records/minor-npcs.json</c> when it has none (spec 055), its <c>story/promises.json</c> (plan 393) and its
/// <c>places/</c> (plan 397), and <c>--place</c> (<see cref="SequelPlacement"/>, plan 357),
/// which copies the lines a part names into the digest's subject and secrets files; nothing is ever written to the closed
/// campaign (FR-016). The judgments (what goes under which subject, what is merged or dropped) are DMC's.
/// </summary>
internal static partial class SequelDigest
{
    /// <summary>The folder of a campaign that holds its digests.</summary>
    public const string FolderName = "digests";

    /// <summary>The digest's index file.</summary>
    public const string IndexFile = "index.md";

    /// <summary>The digest's scene spine.</summary>
    public const string SpineFile = "spine.md";

    /// <summary>The digest's accounting file.</summary>
    public const string AccountingName = "accounting.tsv";

    /// <summary>The digest format <c>--start</c> writes.</summary>
    const string Format = "1";

    /// <summary>The size a part of the plan is filled to, in bytes (about 100 KB).</summary>
    const int PartBytes = 100_000;

    /// <summary>How many problem or unaccounted lines are printed without <c>--all</c>.</summary>
    const int Cap = 40;

    /// <summary>The files part 1 of the plan always holds whole: what only the brief needs (FR-007).</summary>
    static readonly string[] BriefFiles = ["player-options.md", "story/dm-notes.md"];

    /// <summary>The drop classes a digest's accounting may use (research R9).</summary>
    public static readonly string[] Classes = ["superseded", "not-canon", "structure", "bookkeeping", "stat-block"];

    /// <summary>The kinds of subject file whose headings must be unique across their parts (research R10).</summary>
    public static readonly string[] Kinds = ["people", "places", "factions", "items", "world"];

    /// <summary>The index lines <c>--check</c> requires, in the order <c>--start</c> writes them.</summary>
    static readonly string[] IndexLines = ["Format", "Campaign", "Closing backup", "Chain", "Carried", "Files"];

    /// <summary>The files the index's Files line names.</summary>
    const string FilesValue = "people.md, places.md, factions.md, items.md, world.md, spine.md, secrets.md, accounting.tsv";

    /// <summary>A session log's file name; group 1 is its number.</summary>
    [GeneratedRegex(@"^session-(\d+)\.md$", RegexOptions.CultureInvariant)]
    private static partial Regex SessionLog { get; }

    /// <summary>A scene heading of a session log; group 1 is its number, group 2 the text after <c>Scene M: </c>.</summary>
    [GeneratedRegex(@"^### Scene (\d+): (.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex SceneHeading { get; }

    /// <summary>A line of the digest's index; group 1 is its name, group 2 its value.</summary>
    [GeneratedRegex(@"^- \*\*([^*]+)\*\*:[ \t]*(.*?)[ \t]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexLine { get; }

    /// <summary>An HTML comment on one line.</summary>
    [GeneratedRegex(@"<!--.*?-->", RegexOptions.CultureInvariant)]
    private static partial Regex Comment { get; }

    /// <summary>A subject file of a kind: <c>people.md</c>, <c>people-2.md</c>; group 1 is the kind.</summary>
    [GeneratedRegex(@"^(people|places|factions|items|world)(?:-\d+)?\.md$", RegexOptions.CultureInvariant)]
    private static partial Regex KindFile { get; }

    /// <summary>
    /// Finds the closed campaign a sequel continues and checks it, with the contract's refusals in its order: the sequel is
    /// closed; it continues nothing; it continues an open campaign; the closing backup is missing; the backup fails the export
    /// check; the closed campaign differs from its backup.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name, as given.</param>
    /// <exception cref="DmcException">A refusal, or a campaign that is not in <c>adventures/</c>.</exception>
    public static ClosedSource Open(string root, string sequel) => Find(root, sequel, null, out _)!;

    /// <summary>
    /// <see cref="Open"/>, and what <c>--start</c> does when the closing backup is not where
    /// <see cref="BackupFolder.ClosingPath"/> looks (spec 062): with <paramref name="given"/>, the file the player pointed
    /// to is checked (a usable export, named as the mark names it) and copied into the closed campaign's backups folder,
    /// never over a file; without it, nothing is read further and <paramref name="ask"/> holds the question for the player.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name, as given.</param>
    /// <param name="given">What <c>--backup</c> named: where the player says the closing backup is; null when not given.</param>
    /// <param name="ask">Set to the <c>ask:</c> line when the closing backup is missing and the caller may ask; else null.</param>
    /// <param name="mayAsk">True for <c>--start</c>, which ends with the question instead of failing; the other forms fail.</param>
    /// <returns>The source, or null when <paramref name="ask"/> was set.</returns>
    /// <exception cref="DmcException">A refusal, or a campaign that is not in <c>adventures/</c>.</exception>
    static ClosedSource? Find(string root, string sequel, string? given, out string? ask, bool mayAsk = false)
    {
        ask = null;
        string adventures = Path.Combine(root, "adventures");
        string name = CampaignExporter.FindCampaign(adventures, sequel);
        string folder = Path.Combine(adventures, name);
        if (ClosedCampaign.IsClosed(folder))
            throw new DmcException(ClosedCampaign.Refusal(name));

        string options = Path.Combine(folder, "player-options.md");
        string text = File.Exists(options) ? File.ReadAllText(options, Encoding.UTF8) : "";
        string continues = CampaignLinks.ContinuesOf(text, name)
            ?? throw new DmcException($"{name} continues nothing: its Continues line is none");
        string other = CampaignExporter.FindCampaign(adventures, continues);
        string otherFolder = Path.Combine(adventures, other);
        if (!ClosedCampaign.IsClosed(otherFolder))
            throw new DmcException($"{name} continues {other}, which is not closed: close it first with dmc-close-campaign");

        string? file = ClosedCampaign.Read(otherFolder)?.Backup ?? BackupFolder.Closing(otherFolder, other).FirstOrDefault();
        string? path = file is null ? null : BackupFolder.ClosingPath(root, otherFolder, file);
        if (path is null && file is not null && given is not null)
            path = Adopt(given, other, otherFolder, file);
        if (path is null)
        {
            string missing = $"{other}'s closing backup is missing: {BackupFolder.Label(other)}{file} (it cannot be digested without it)";
            if (!mayAsk || file is null)
                throw new DmcException(missing);
            ask = $"ask: {missing}. Where is {file}? yes: --backup <its path>";
            return null;
        }

        SortedDictionary<string, byte[]> held;
        try
        {
            // Opened without the name check, as verify opens it: a closed campaign imported under another name (import --as)
            // keeps a backup that names the campaign it was taken of. The byte comparison below is the check.
            held = ExportSummary.Open(path).ReadCampaign();
        }
        catch (DmcException e)
        {
            throw new DmcException($"{other}'s closing backup fails its check: {e.Message}");
        }
        if (CampaignVerifier.ClosedDifferences(otherFolder, held, out _).Count > 0)
            throw new DmcException($"{other} has changed since it closed: run dmc campaign verify {other}");

        return new ClosedSource(name, folder, other, otherFolder, file!, HashFile(path), held);
    }

    /// <summary>The SHA-256 of a file as 64 lower-case hex digits, streamed: a closing backup with play logs can be large.</summary>
    /// <param name="path">The file.</param>
    static string HashFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream));
    }

    /// <summary>
    /// Takes the closing backup the player pointed to (spec 062): it must exist, carry the file name the mark names, and pass
    /// the export check; it is then copied into the closed campaign's backups folder, never over a file of that name.
    /// </summary>
    /// <param name="given">The path <c>--backup</c> named.</param>
    /// <param name="other">The closed campaign's name.</param>
    /// <param name="otherFolder">The closed campaign's folder.</param>
    /// <param name="file">The closing backup's file name, as the mark names it.</param>
    /// <returns>The copy's full path.</returns>
    /// <exception cref="DmcException">The file is missing, named otherwise, unusable, or could not be copied.</exception>
    static string Adopt(string given, string other, string otherFolder, string file)
    {
        string full = Path.GetFullPath(given);
        if (!File.Exists(full))
            throw new DmcException($"no file {given}: give the path of {other}'s closing backup, {file}");
        if (!string.Equals(Path.GetFileName(full), file, StringComparison.Ordinal))
            throw new DmcException($"{Path.GetFileName(full)} is not {other}'s closing backup: its mark names {file}");
        try
        {
            ExportSummary.Open(full).ReadCampaign();
        }
        catch (DmcException e)
        {
            throw new DmcException($"{other}'s closing backup fails its check: {e.Message}");
        }
        string target = Path.Combine(BackupFolder.Of(otherFolder), file);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string partial = target + ".partial-" + Guid.NewGuid().ToString("N")[..8];
            File.Copy(full, partial);
            try
            {
                File.Move(partial, target, overwrite: false);
            }
            finally
            {
                CampaignBackup.Remove(partial);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DmcException($"could not copy {given} to {BackupFolder.Label(other)}: {e.Message.TrimEnd('.', '\r', '\n', ' ')}");
        }
        return target;
    }

    /// <summary>
    /// <c>--start</c>: writes the digest's <c>index.md</c> (keeping a Carried line already there), its <c>spine.md</c> from the
    /// closing backup's session logs, and a byte-for-byte copy of each digest the closed campaign holds; copies the closed
    /// campaign's minor table into the sequel's <c>records/</c> when the sequel has none (<see cref="CopyMinor"/>) and its
    /// ledger of open-ended promises likewise (<see cref="CopyPromises"/>), and each place record the sequel lacks
    /// (<see cref="CopyPlaces"/>); then the carried characters' records and the secrets
    /// (<see cref="SequelCarry"/>, plan 399); then returns the started line, the parts plan and a line for each copy.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <param name="backup">Where the player says the closing backup is (<c>--backup</c>, spec 062); null when not given.</param>
    /// <param name="carry">The characters to carry over (<c>--carry</c>), written on the index's Carried line; null to keep that line.</param>
    /// <param name="history">How many sessions' history the carried sheets keep (<c>--history</c>).</param>
    /// <returns>The lines; only the <c>ask:</c> line when the closing backup is missing and <paramref name="backup"/> is null.</returns>
    /// <exception cref="DmcException">A refusal of <see cref="Open"/>, or the digest's folder holds another campaign's digest.</exception>
    public static List<string> Start(string root, string sequel, string? backup = null, IReadOnlyList<string>? carry = null, int history = SequelHistory.Kept)
    {
        if (Find(root, sequel, backup, out string? ask, mayAsk: true) is not { } source)
            return [ask!];
        ClosedCampaign.Refuse(root, source.SequelFolder);
        var people = SequelCarry.People(source, carry ?? []);
        string folder = source.DigestFolder;
        string index = Path.Combine(folder, IndexFile);
        string? carried = null;
        if (File.Exists(index))
        {
            var lines = ReadIndex(File.ReadAllText(index, Encoding.UTF8));
            if (lines.TryGetValue("Campaign", out var campaign) && !campaign.Value.Equals(source.Name, StringComparison.OrdinalIgnoreCase))
                throw new DmcException($"{source.DigestLabel} holds a digest of {campaign.Value}: it cannot be started over for {source.Name}");
            carried = lines.TryGetValue("Carried", out var line) ? line.Raw : null;
        }

        var chain = Chain(source);
        var (spine, sessions, scenes) = Spine(source);
        Directory.CreateDirectory(folder);
        WriteText(index, IndexText(source, chain, people.Count == 0 ? carried : CarriedLine(string.Join(", ", people.Select(p => p.Title)))));
        WriteText(Path.Combine(folder, SpineFile), spine);
        foreach (string held in chain)
        {
            string copy = Path.Combine(source.SequelFolder, FolderName, held);
            if (Directory.Exists(copy))
                Directory.Delete(copy, recursive: true);
            foreach (var (path, bytes) in HeldDigest(source, held))
            {
                string target = Path.Combine(copy, path.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, bytes);
            }
        }

        var output = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture,
                $"started {source.DigestLabel} (spine: {sessions} sessions, {scenes} scenes; chain: {(chain.Count == 0 ? "none" : string.Join(", ", chain))})"),
        };
        output.AddRange(Plan(source.Files));
        var links = SceneLinks.Of(root, source.SequelFolder);
        if (CopyMinor(source, links) is { } minor)
            output.Add(minor);
        if (CopyPromises(source, links) is { } promises)
            output.Add(promises);
        output.AddRange(CopyPlaces(source, links));
        var files = new SequelCarry(source, links);
        output.AddRange(files.Records(people, history));
        output.AddRange(files.Ledgers());
        return output;
    }

    /// <summary>The minor table's path in a campaign, with <c>/</c> separators.</summary>
    static readonly string MinorPath = $"{PersonRecords.RecordFiles.Folder}/{PersonRecords.RecordArchives.MinorFile}";

    /// <summary>
    /// Spec 055: copies the closed campaign's minor table, <c>records/minor-npcs.json</c> from its closing backup, into the
    /// sequel's <c>records/</c>, so the hook can print a returning minor NPC from the first session. Each row keeps its
    /// <c>met</c> and <c>source</c>, a scene of the closed campaign gaining its folder name (<c>s4.2</c> becomes
    /// <c>grey-tarn s4.2</c>) so the sequel's record check finds it through the Continues link. A sequel table with rows,
    /// or one that cannot be read, is kept; an empty one (the template that <c>dmc-new-campaign</c> copies first) is
    /// replaced. A closed campaign without a table copies nothing.
    /// </summary>
    /// <param name="source">The closed campaign and the sequel.</param>
    /// <param name="links">Names the campaign of each scene.</param>
    /// <returns>The line <c>--start</c> prints, or null when nothing was copied.</returns>
    static string? CopyMinor(ClosedSource source, SceneLinks links)
    {
        if (!source.Files.TryGetValue(MinorPath, out byte[]? bytes))
            return null;
        string target = Path.Combine(source.SequelFolder, PersonRecords.RecordFiles.Folder, PersonRecords.RecordArchives.MinorFile);
        if (File.Exists(target) && !IsEmptyTable(File.ReadAllText(target, Encoding.UTF8)))
            return $"{MinorPath} exists in {source.Sequel}: left as it is";
        if (links.Json(Text(bytes), source.Name, ["minor"], ["met"], sourced: false) is not { } linked)
            return null;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        WriteText(target, linked);
        return $"copied {source.Name}'s {MinorPath} to {source.Sequel}";
    }

    /// <summary>
    /// Plan 393: carries the closed campaign's ledger of open-ended promises, <c>story/promises.json</c> from its closing
    /// backup, into the sequel, so the hook prints a carried promise from the first session and the next sequel carries
    /// it on. Each <c>source</c> that names one of the closed campaign's own scenes gains its folder name, as
    /// <see cref="CopyMinor"/> does. An empty or missing sequel ledger is replaced; one with entries gains each closed
    /// entry whose text it does not hold, so a second <c>--start</c> adds nothing; one that does not read is kept. A closed
    /// ledger that does not read is not copied, and the line says why. A closed campaign without a ledger copies nothing.
    /// </summary>
    /// <param name="source">The closed campaign and the sequel.</param>
    /// <param name="links">Names the campaign of each scene.</param>
    /// <returns>The line <c>--start</c> prints, or null when nothing was copied.</returns>
    static string? CopyPromises(ClosedSource source, SceneLinks links)
    {
        string label = Retrieval.Promises.Label;
        if (!source.Files.TryGetValue(label, out byte[]? bytes))
            return null;
        if (Retrieval.Promises.Parse(Encoding.UTF8.GetString(bytes), out _) is { } bad)
            return $"{source.Name}'s {label} does not read, not copied: {bad}";
        if (links.Json(Text(bytes), source.Name, ["promises"], []) is not { } linked)
            return null;
        string target = Retrieval.Promises.PathIn(source.SequelFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (!File.Exists(target) || Retrieval.Promises.Parse(File.ReadAllText(target, Encoding.UTF8), out var held) is null && held.Count == 0)
        {
            WriteText(target, linked);
            return $"copied {source.Name}'s {label} to {source.Sequel}";
        }
        if (Retrieval.Promises.Parse(File.ReadAllText(target, Encoding.UTF8), out held) is not null)
            return $"{label} exists in {source.Sequel} and does not read: left as it is";
        var ledger = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(target, Encoding.UTF8))!;
        var list = (System.Text.Json.Nodes.JsonArray)ledger["promises"]!;
        var known = held.Select(e => e.Text).ToHashSet(StringComparer.Ordinal);
        int added = 0;
        foreach (var entry in ((System.Text.Json.Nodes.JsonArray)System.Text.Json.Nodes.JsonNode.Parse(linked)!["promises"]!).ToList())
        {
            if (entry is null || !known.Add(entry["text"]!.GetValue<string>().Trim()))
                continue;
            list.Add(entry.DeepClone());
            added++;
        }
        if (added == 0)
            return $"{label} in {source.Sequel} holds {source.Name}'s promises: left as it is";
        using var stream = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(stream, new System.Text.Json.JsonWriterOptions
               { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            ledger.WriteTo(writer);
        stream.WriteByte((byte)'\n');
        File.WriteAllBytes(target, stream.ToArray());
        return string.Create(CultureInfo.InvariantCulture, $"added {added} of {source.Name}'s promises to {label} in {source.Sequel}");
    }

    /// <summary>
    /// Plan 397: copies each of the closed campaign's place records, <c>places/*.json</c> from its closing backup, that the
    /// sequel lacks, so every place stays where play put it and the hook prints it from the first session. The sequel has
    /// one when either record's name is a name of the other's; a file name another place has gains a number. A copy is the same record with the closed
    /// campaign's name on its scenes (<see cref="LinkScenesIn"/>) and no <c>map</c>, since a sequel gets no maps. A
    /// closed campaign with no place record copies nothing.
    /// </summary>
    /// <param name="source">The closed campaign and the sequel.</param>
    /// <param name="links">Names the campaign of each scene.</param>
    /// <returns>The lines <c>--start</c> prints: one for each record that does not read, then the count; empty when there is no record.</returns>
    static List<string> CopyPlaces(ClosedSource source, SceneLinks links)
    {
        var lines = new List<string>();
        var held = Retrieval.PlaceRecords.Read(source.SequelFolder);
        string folder = Retrieval.PlaceRecords.PathIn(source.SequelFolder);
        string Source(string text) => links.Text(SetupPart().Replace(text, m => $"{m.Groups[1].Value}{source.Name} setup"), source.Name);
        Retrieval.PlaceRecords.Sourced Fact(Retrieval.PlaceRecords.Sourced fact) => new(links.Text(fact.Text, source.Name, fact.Source), Source(fact.Source));
        int copied = 0;
        var there = new List<string>();
        foreach (string path in source.Files.Keys.Where(Retrieval.PlaceRecords.IsRecordPath).Order(StringComparer.Ordinal))
        {
            string file = path[(Retrieval.PlaceRecords.Folder.Length + 1)..];
            if (Retrieval.PlaceRecords.Parse(file, Text(source.Files[path]), out var record) is { } bad)
            {
                lines.Add($"{source.Name}'s {path} does not read, not copied: {bad}");
                continue;
            }
            string target = Path.Combine(folder, file);
            // A file of that name that does not read may be this place's: it is DMC's to mend.
            if (held.Any(h => h.Record.IsNamed(record!.Name) || record.IsNamed(h.Record.Name))
                || File.Exists(target) && !held.Any(h => h.File.Equals(file, StringComparison.OrdinalIgnoreCase)))
            {
                there.Add(record!.Name);
                continue;
            }
            Directory.CreateDirectory(folder);
            for (int n = 2; File.Exists(target); n++)
                target = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{Path.GetFileNameWithoutExtension(file)}-{n}.json"));
            WriteText(target, Retrieval.PlaceRecords.Json(record! with
            {
                Kind = record.Kind is { } kind ? Fact(kind) : null,
                Neighbours = [.. record.Neighbours.Select(w => w with { Direction = links.Text(w.Direction, source.Name, w.Source), Travel = links.Text(w.Travel, source.Name, w.Source), Source = Source(w.Source) })],
                Here = [.. record.Here.Select(Fact)],
                NotHere = [.. record.NotHere.Select(Fact)],
                Map = null,
            }));
            copied++;
        }
        if (copied > 0)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"copied {copied} of {source.Name}'s place records to {source.Sequel}{(there.Count > 0 ? $" (already there: {string.Join(", ", there)})" : "")}"));
        else if (there.Count > 0)
            lines.Add($"{source.Sequel} has {source.Name}'s place records: left as they are");
        return lines;
    }

    /// <summary>A <c>;</c> part of a source that opens with <c>setup</c>; group 1 is what comes before the word.</summary>
    [GeneratedRegex(@"((?:^|;)\s*)setup\b", RegexOptions.CultureInvariant)]
    private static partial Regex SetupPart();

    /// <summary>A scene, <c>sN</c> or <c>sN.M</c>, inside a text; group 1 is its session.</summary>
    [GeneratedRegex(@"(?<![\p{L}\p{N}_-])s(\d+)(?:\.\d+)?(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant)]
    internal static partial Regex SceneInText();

    /// <summary>
    /// A text with the closed campaign's name before the first scene of its own in each <c>;</c> part, unless a campaign is
    /// named before that; the scenes after it in the part follow it. So <c>s1.3 (the gate book); rorns-landing s43.1,
    /// s44</c> gains the name once, at its start.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="closed">The closed campaign's folder name.</param>
    /// <param name="campaigns">Every campaign folder name a text may give.</param>
    /// <param name="sessions">The closed campaign's session numbers; a scene of another session is left alone.</param>
    internal static string LinkScenesIn(string text, string closed, IReadOnlyList<string> campaigns, IReadOnlySet<string> sessions) =>
        string.Join(';', text.Split(';').Select(part =>
        {
            foreach (Match scene in SceneInText().Matches(part))
            {
                if (campaigns.Any(c => EndsWithCampaign(part[..scene.Index], c)))
                    return part;
                if (sessions.Contains(scene.Groups[1].Value))
                    return part.Insert(scene.Index, closed + " ");
            }
            return part;
        }));

    /// <summary>
    /// Whether the text before a scene ends by naming a campaign: its folder name, with a comma or a bracket allowed after
    /// it, or its title right before the scene (<c>Rorn's Landing s43</c>). A title before a bracket may be the place
    /// (<c>the barn at Rorn's Landing (s12)</c>), so it does not count.
    /// </summary>
    /// <param name="text">The text before the scene.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    internal static bool EndsWithCampaign(string text, string campaign)
    {
        static bool EndsWithWord(string text, string word) => text.EndsWith(word, StringComparison.Ordinal)
            && (text.Length == word.Length || !char.IsLetterOrDigit(text[^(word.Length + 1)]) && text[^(word.Length + 1)] != '-');
        string title = text.TrimEnd().ToLowerInvariant().Replace("'", "").Replace("’", "").Replace(' ', '-');
        return EndsWithWord(text.TrimEnd(' ', ',', '('), campaign)
            || title.EndsWith(campaign.ToLowerInvariant(), StringComparison.Ordinal) && (title.Length == campaign.Length || !char.IsLetterOrDigit(title[^(campaign.Length + 1)]));
    }

    /// <summary>Whether a minor table reads and has no rows, as the template's has none.</summary>
    /// <param name="text">The table's text.</param>
    static bool IsEmptyTable(string text) =>
        PersonRecords.RecordArchives.ParseMinor(text, out var table) is null && table is { Rows.Count: 0 };

    /// <summary><c>--list</c>: each unaccounted unit, at most 40 without <paramref name="all"/>, or <c>nothing unaccounted</c>.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <param name="all">Print every unaccounted unit.</param>
    /// <exception cref="DmcException">A refusal of <see cref="Open"/>, an accounting file with a bad line, or two units sharing an id.</exception>
    public static List<string> List(string root, string sequel, bool all)
    {
        var source = Open(root, sequel);
        var (_, statuses, _) = Account(source);
        var open = statuses.Where(s => s.Status == UnitStatus.Unaccounted).Select(s => s.Unit).ToList();
        if (open.Count == 0)
            return ["nothing unaccounted"];
        var lines = (all ? open : open.Take(Cap)).Select(u => $"unaccounted: {u.Id} {u.Path}:{u.Line.ToString(CultureInfo.InvariantCulture)} | {u.Text}").ToList();
        if (!all && open.Count > Cap)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"(+{open.Count - Cap} more: --all)"));
        return lines;
    }

    /// <summary>
    /// <c>--gaps</c> (plan 399): what the sequel's own files leave out of the campaigns before it (<see cref="CarryOver"/>),
    /// at most 40 without <paramref name="all"/>, or <c>nothing left behind</c>. It reads the sequel's folder only, so it
    /// needs no closing backup.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <param name="all">Print every gap.</param>
    /// <exception cref="DmcException">No campaign has that name.</exception>
    public static List<string> Gaps(string root, string sequel, bool all)
    {
        string adventures = Path.Combine(root, "adventures");
        var found = CarryOver.Find(CarryOver.Files(Path.Combine(adventures, CampaignExporter.FindCampaign(adventures, sequel))));
        string[] open = [.. found.Problems, .. found.Open.Select(g => g.Line)];
        if (open.Length == 0)
            return [$"nothing left behind{SettledCount(found)}"];
        var lines = (all ? open : open.Take(Cap)).ToList();
        if (!all && open.Length > Cap)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"(+{open.Length - Cap} more: --all)"));
        return lines;
    }

    /// <summary>
    /// <c>--gaps --text</c> (plan 399): the first gaps with every line their addresses name, whole, as many as fit in one
    /// answer (<see cref="GapPage"/>). A gap leaves the list once it is filled or settled, so the next run prints the next
    /// ones, and none is judged from a cut line.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <exception cref="DmcException">No campaign has that name.</exception>
    public static List<string> GapTexts(string root, string sequel)
    {
        string adventures = Path.Combine(root, "adventures");
        var files = CarryOver.Files(Path.Combine(adventures, CampaignExporter.FindCampaign(adventures, sequel)));
        var found = CarryOver.Find(files);
        if (found.Problems.Count > 0 || found.Open.Count == 0)
            return found.Problems.Count > 0 ? [.. found.Problems] : [$"nothing left behind{SettledCount(found)}"];
        var lines = new List<string>();
        int printed = 0, room = GapPage;
        foreach (var gap in found.Open)
        {
            var texts = gap.At.SelectMany((address, index) =>
            {
                var (path, from, to) = SequelPlacement.ReadAddress(address)!.Value;
                return files[path].Split('\n').Skip(from - 1).Take(to - from + 1).Select((l, i) => (Path: path, Line: from + i, To: to, Index: index, Text: l.TrimEnd()));
            }).Where(l => l.Text.Length > 0).ToList();
            var written = texts.Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.Path}:{l.Line}: {l.Text}")).ToList();
            int size = written.Sum(t => t.Length + 1);
            if (printed > 0 && size > room)
                break;
            lines.Add($"{gap.Kind}: {gap.Names} ({gap.Why})");
            // Only a gap longer than a page by itself is cut, and it says where the rest is.
            int fits = 0;
            for (int left = room; fits < written.Count && (left -= written[fits].Length + 1) >= 0;)
                fits++;
            lines.AddRange(written.Take(fits));
            if (fits < texts.Count)
            {
                var (path, line, to, index, _) = texts[fits];
                string rest = string.Join(", ", gap.At.Skip(index + 1).Prepend(string.Create(CultureInfo.InvariantCulture, $"{path}:{line}-{to}")));
                lines.Add($"(the rest does not fit here: read {rest} with the Read tool)");
            }
            printed++;
            room -= size;
        }
        if (printed < found.Open.Count)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"({found.Open.Count - printed} more: place or settle these, then run it again)"));
        return lines;
    }

    /// <summary>The characters one <c>--gaps --text</c> prints at most: a longer answer of a command reaches DMC cut.</summary>
    const int GapPage = 25_000;

    /// <summary>The words that count the settled gaps, <c> (12 settled)</c>; empty for none.</summary>
    /// <param name="found">What <see cref="CarryOver.Find"/> found.</param>
    static string SettledCount(CarryOver.Result found) =>
        found.Settled == 0 ? "" : string.Create(CultureInfo.InvariantCulture, $" ({found.Settled} settled)");

    /// <summary>
    /// <c>--check</c>: the accounting is complete and valid, each chain copy is byte-identical to the closing backup's, the
    /// index's lines are there and its checksum is the backup's, no file is over the near-cap margin, no subject heading
    /// is twice in its kind, everyone who had a sheet and was not carried has a record or a minor row, each with
    /// pronouns (<see cref="RowProblems"/>), and the sequel's own files leave nothing behind (<see cref="CarryOver"/>).
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <returns>The lines to print, and null on a pass or the failure's summary.</returns>
    /// <exception cref="DmcException">A refusal of <see cref="Open"/>, an accounting file with a bad line, or two units sharing an id.</exception>
    public static (List<string> Lines, string? Failure) Check(string root, string sequel)
    {
        var source = Open(root, sequel);
        var (units, statuses, accountingProblems) = Account(source);
        string label = source.DigestLabel;
        var problems = new List<string>();
        int unaccounted = statuses.Count(s => s.Status == UnitStatus.Unaccounted && !s.HasEntry);
        if (unaccounted > 0)
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"unaccounted: {unaccounted} units (dmc campaign sequel {source.Sequel} --list)"));
        problems.AddRange(accountingProblems);
        problems.AddRange(ChainProblems(source));
        problems.AddRange(IndexProblems(source));

        var files = Directory.Exists(source.DigestFolder)
            ? new DirectoryInfo(source.DigestFolder).EnumerateFiles().OrderBy(f => f.Name, StringComparer.Ordinal).ToList()
            : [];
        long largest = 0;
        foreach (var file in files.Where(f => f.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)))
        {
            // What one Read of the file costs, in the measure dmc size flags with (spec 021): its characters, not its bytes.
            long tokens = Measurement.ReadCost(Measurement.ReadLines(file.FullName).Sum(l => (long)l.Characters), 1);
            largest = Math.Max(largest, tokens);
            if (tokens > Budgets.NearCapTokens)
                problems.Add($"too large: {label}{file.Name} {Measurement.FormatTokens(tokens)} tokens (split it by subject)");
        }
        problems.AddRange(HeadingProblems(source, files));
        problems.AddRange(RowProblems(source));
        var left = CarryOver.Find(CarryOver.Files(source.SequelFolder));
        problems.AddRange(left.Problems);
        if (left.Open.Count > 0)
            problems.Add(string.Create(CultureInfo.InvariantCulture, $"left behind: {left.Open.Count} places, people and links (dmc campaign sequel {source.Sequel} --gaps)"));

        if (problems.Count > 0)
        {
            var lines = problems.Take(Cap).ToList();
            if (problems.Count > Cap)
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"(+{problems.Count - Cap} more)"));
            return (lines, problems.Count == 1 ? "1 problem" : string.Create(CultureInfo.InvariantCulture, $"{problems.Count} problems"));
        }

        int copied = statuses.Count(s => s.Status == UnitStatus.Copied);
        int merged = statuses.Count(s => s.Status == UnitStatus.Merged);
        int dropped = statuses.Count(s => s.Status == UnitStatus.Dropped);
        return ([string.Create(CultureInfo.InvariantCulture,
            $"checked {label}: {units.Count:N0} units ({copied:N0} copied, {merged:N0} merged, {dropped:N0} dropped), {files.Count} files, largest {Measurement.FormatTokens(largest)} tokens; nothing left behind{SettledCount(left)}")], null);
    }

    /// <summary>
    /// The accounted units of a closed campaign's files (FR-021, research R9), in source order, each text once: every line of
    /// <c>story/canon.md</c>, <c>story/canon-archive.md</c>, <c>module-progress.md</c> and every file in <c>character-sheets/</c>;
    /// in <c>story/dm-notes.md</c> only § Secrets and in <c>story/summary.md</c> only § How it ended; and in a record that holds
    /// a person's sheet (spec 036), each fact and list entry (<see cref="RecordUnits"/>); and in a place record (plan 182), each
    /// line of its print (<see cref="Retrieval.PlaceRecords.Print"/>), on the file's line that holds its fact. A source the campaign lacks
    /// counts no units.
    /// </summary>
    /// <param name="files">The closed campaign's files, from its closing backup.</param>
    /// <exception cref="DmcException">Two different units share an id.</exception>
    public static List<AccountedUnit> Units(IReadOnlyDictionary<string, byte[]> files)
    {
        var units = new List<AccountedUnit>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Sources(files))
        {
            foreach (var (line, unit, _) in SourceUnits(path, Text(files[path])))
            {
                if (!seen.Add(unit))
                    continue;
                string id = ContentUnits.Id(unit);
                if (ids.TryGetValue(id, out string? other))
                    throw new DmcException($"cannot account: two different units share the id {id} (\"{other}\" and \"{unit}\")");
                ids[id] = unit;
                units.Add(new AccountedUnit(id, unit, path, line));
            }
        }
        return units;
    }

    /// <summary>
    /// The units of one accounted source, worded as <see cref="Units"/> words them, each with its line and duplicates kept:
    /// § Secrets of the DM notes and § How it ended of the summary only, a record's facts and entries
    /// (<see cref="RecordUnits"/>), a place record's print, and every line of any other source. A unit is a heading when
    /// its line is one (<see cref="ContentUnits.IsHeading"/>); a record's units never are. <see cref="Units"/> keeps each
    /// text once; <see cref="SequelPlacement"/> copies the units of the lines a placement names.
    /// </summary>
    /// <param name="path">The source's campaign path, with <c>/</c> separators.</param>
    /// <param name="text">Its text, without a byte-order mark.</param>
    internal static List<(int Line, string Unit, bool Heading)> SourceUnits(string path, string text)
    {
        if (IsRecord(path) || IsOtherRecord(path))
            return [.. RecordUnits(text, archive: path.EndsWith("-history.json", StringComparison.Ordinal)).Select(u => (u.Line, u.Unit, false))];
        if (Retrieval.PlaceRecords.IsRecordPath(path))
            return [.. Retrieval.PlaceRecords.PrintWithLines(path[(Retrieval.PlaceRecords.Folder.Length + 1)..], text)
                .SelectMany(p => ContentUnits.Lines(p.Text).Select(u => (p.Line, u.Unit, ContentUnits.IsHeading(p.Text.Split('\n')[u.Line - 1]))))];
        var units = path switch
        {
            "story/dm-notes.md" => SectionUnits(text, "Secrets"),
            "story/summary.md" => SectionUnits(text, "How it ended"),
            _ => ContentUnits.Lines(text),
        };
        string[] lines = ContentUnits.StripComments(text).Split('\n');
        return [.. units.Select(u => (u.Line, u.Unit, ContentUnits.IsHeading(lines[u.Line - 1])))];
    }

    /// <summary>
    /// The digest's subject files and its secrets, by name: every <c>.md</c> file in <c>digests/&lt;closed&gt;/</c> but the index
    /// and the spine, which <c>--start</c> writes and which hold no copied line.
    /// </summary>
    /// <param name="digestFolder">The digest's folder.</param>
    /// <returns>Each file's name and text, in name order; empty when the folder is missing.</returns>
    public static List<(string Name, string Text)> DigestFiles(string digestFolder) =>
        Directory.Exists(digestFolder)
            ? [.. new DirectoryInfo(digestFolder).EnumerateFiles("*.md")
                .Where(f => IsFactFile(f.Name))
                .OrderBy(f => f.Name, StringComparer.Ordinal)
                .Select(f => (f.Name, Text(File.ReadAllBytes(f.FullName))))]
            : [];

    /// <summary>
    /// True for a digest file that holds copied lines: any <c>.md</c> file but the index and the spine, which
    /// <c>--start</c> writes. A digest folder holds a digest once it has one (<see cref="CampaignLinks"/>).
    /// </summary>
    /// <param name="name">The file's name.</param>
    public static bool IsFactFile(string name) =>
        name.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        && !name.Equals(IndexFile, StringComparison.OrdinalIgnoreCase)
        && !name.Equals(SpineFile, StringComparison.OrdinalIgnoreCase);

    /// <summary>True for a digest file of one of the subject kinds (<see cref="Kinds"/>), parts included.</summary>
    /// <param name="name">The file's name.</param>
    public static bool IsSubjectFile(string name) => KindFile.IsMatch(name);

    /// <summary>True when a line is copied: the unit is a line of the digest, or is in a longer one at 20 characters or more, as <c>verify</c> allows.</summary>
    /// <param name="unit">The normalised unit.</param>
    /// <param name="digest">The digest's units.</param>
    /// <param name="longLines">The digest's units long enough to contain another.</param>
    public static bool IsCopied(string unit, HashSet<string> digest, IReadOnlyList<string> longLines) =>
        digest.Contains(unit) || (unit.Length >= CampaignVerifier.ContainedFloor && longLines.Any(l => Holds(l, unit)));

    /// <summary>
    /// The one test of a copy, from either side: a digest line holds a unit when it is the unit, or when the unit, at 20
    /// characters or more, is inside it. <see cref="IsCopied"/> asks it of a unit, and the sample of a digest line.
    /// </summary>
    /// <param name="line">A normalised digest line.</param>
    /// <param name="unit">A normalised accounted unit.</param>
    public static bool Holds(string line, string unit) =>
        line == unit
        || (unit.Length >= CampaignVerifier.ContainedFloor && line.Length > unit.Length && line.Contains(unit, StringComparison.Ordinal));

    /// <summary>
    /// Plan 384 (issue #382): the <c>no-row:</c> lines, one for each person of the closed campaign who had a sheet (a
    /// <c>character-sheets/</c> file other than the minor table and the archives, or a record that holds a sheet), is not
    /// on the index's Carried line, and has no record or minor row in the sequel; and the <c>no-pronouns:</c> lines, one
    /// for each record and minor row of the sequel that gives no pronouns. So the hook and the check of DMC's replies know
    /// how to speak of everyone who comes back. A person with no sheet is the import's to judge: <c>dmc</c> cannot tell a
    /// person's digest heading from a group's.
    /// </summary>
    /// <param name="source">The closed campaign and the sequel.</param>
    static IEnumerable<string> RowProblems(ClosedSource source)
    {
        var loaded = PersonRecords.RecordFiles.Read(source.SequelFolder);
        var minor = loaded.Minor?.Rows.Where(r => !string.IsNullOrWhiteSpace(r.Name)).ToList() ?? [];
        var known = loaded.Records.SelectMany(r => new[] { r.Person, r.SheetTitle }).Concat(minor.Select(r => r.Name!))
            .Select(PlainTitle).ToHashSet(StringComparer.OrdinalIgnoreCase);
        known.UnionWith(Carried(source.DigestFolder).Select(PlainTitle));
        foreach (string title in SheetPeople(source.Files).Where(t => !known.Contains(PlainTitle(t))))
            yield return $"no-row: {title} (give them a record, or a row of {MinorPath} in {source.Sequel}, with their pronouns)";
        foreach (var record in loaded.Records.Where(r => string.IsNullOrWhiteSpace(r.Pronouns)))
            yield return $"no-pronouns: {record.Label}";
        foreach (var row in minor.Where(r => string.IsNullOrWhiteSpace(r.Pronouns)))
            yield return $"no-pronouns: {MinorPath}: {row.Name!.Trim()}";
    }

    /// <summary>
    /// The titles of the people of a campaign who had a sheet, in path order: the <c># </c> line of each
    /// <c>character-sheets/</c> file a person's (not the minor table or an archive), and the sheet title of each record that
    /// holds a sheet.
    /// </summary>
    /// <param name="files">The campaign's files, from its closing backup.</param>
    internal static List<string> SheetPeople(IReadOnlyDictionary<string, byte[]> files)
    {
        var titles = new List<string>();
        foreach (var (path, bytes) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (IsSheet(path) && path.IndexOf('/', "character-sheets/".Length) < 0 && PersonRecords.RecordFiles.IsPersonSheet(path["character-sheets/".Length..]))
            {
                if (Text(bytes).Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal)) is { } heading)
                    titles.Add(heading[2..].Trim());
            }
            else if (IsRecord(path) && HoldsASheet(path, bytes)
                     && PersonRecords.RecordFiles.Parse("", path[(PersonRecords.RecordFiles.Folder.Length + 1)..], Text(bytes), out var record) is null)
                titles.Add(record!.SheetTitle);
        }
        return titles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>A title or name as two files may each give it: without a quoted nickname or a bracket, its spaces single.</summary>
    /// <param name="title">The title, such as <c>Shalefire "Shale" Stoutheart</c>.</param>
    internal static string PlainTitle(string title) =>
        string.Join(' ', NicknameOrBracket().Replace(title, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A quoted nickname or a bracketed part of a title.</summary>
    [GeneratedRegex(@"""[^""]*""|“[^”]*”|\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex NicknameOrBracket();

    /// <summary>The names on the index's Carried line, or none when it says <c>none</c> or is missing.</summary>
    /// <param name="digestFolder">The digest's folder.</param>
    public static List<string> Carried(string digestFolder)
    {
        string index = Path.Combine(digestFolder, IndexFile);
        if (!File.Exists(index) || !ReadIndex(File.ReadAllText(index, Encoding.UTF8)).TryGetValue("Carried", out var line))
            return [];
        return [.. line.Value.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0 && !n.Equals("none", StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>The status of each unit, with whether it has an accounting line, and the problems with the accounting.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <exception cref="DmcException">The accounting file has a bad line, or two units share an id.</exception>
    static (List<AccountedUnit> Units, List<(AccountedUnit Unit, UnitStatus Status, bool HasEntry)> Statuses, List<string> Problems) Account(ClosedSource source)
    {
        var units = Units(source.Files);
        var digestFiles = DigestFiles(source.DigestFolder);
        var digest = new HashSet<string>(digestFiles.SelectMany(f => ContentUnits.Split(f.Text)), StringComparer.Ordinal);
        var longLines = digest.Where(u => u.Length > CampaignVerifier.ContainedFloor).ToList();
        var accounting = AccountingFile.Read(Path.Combine(source.DigestFolder, AccountingName),
            source.DigestLabel + AccountingName, AccountingFile.Merged);

        var statuses = new List<(AccountedUnit, UnitStatus, bool)>();
        var problems = new List<string>();
        foreach (var unit in units)
        {
            bool has = accounting.Entries.TryGetValue(unit.Id, out var entry);
            if (IsCopied(unit.Text, digest, longLines))
            {
                statuses.Add((unit, UnitStatus.Copied, has));
                continue;
            }
            UnitStatus status = UnitStatus.Unaccounted;
            if (entry is { Disposition: Disposition.Reworded })
            {
                if (CampaignVerifier.AnchorFound(entry.Detail, digestFiles.Select(f => f.Text), digest))
                    status = UnitStatus.Merged;
                else
                    problems.Add($"accounting: {unit.Id}: anchor not found in the digest: {entry.Detail}");
            }
            else if (entry is not null)
            {
                if (Classes.Contains(entry.Class))
                    status = UnitStatus.Dropped;
                else
                    problems.Add($"accounting: {unit.Id}: dropped:{entry.Class} is not a declared class ({string.Join(", ", Classes)})");
            }
            statuses.Add((unit, status, has));
        }
        var known = units.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in accounting.Entries.Values.Where(e => !known.Contains(e.Id)).OrderBy(e => e.Line))
            problems.Add($"accounting: {entry.Id}: not a unit of {source.Name}'s accounted files");
        return (units, statuses, problems);
    }

    /// <summary>The accounted sources a closed campaign has, in the order the plan and the units take them; a placement may name only these.</summary>
    /// <param name="files">The closed campaign's files.</param>
    internal static IEnumerable<string> Sources(IReadOnlyDictionary<string, byte[]> files)
    {
        string[] fixedFirst = ["story/canon.md", "story/canon-archive.md"];
        foreach (string path in fixedFirst.Where(files.ContainsKey))
            yield return path;
        foreach (string path in files.Keys.Where(IsSheet).Order(StringComparer.Ordinal))
            yield return path;
        foreach (string path in files.Keys.Where(p => IsRecord(p) && HoldsASheet(p, files[p])).Order(StringComparer.Ordinal))
            yield return path;
        foreach (string path in files.Keys.Where(IsOtherRecord).Order(StringComparer.Ordinal))
            yield return path;
        foreach (string path in files.Keys.Where(Retrieval.PlaceRecords.IsRecordPath).Order(StringComparer.Ordinal))
            yield return path;
        foreach (string path in new[] { "story/dm-notes.md", "story/summary.md", "module-progress.md" }.Where(files.ContainsKey))
            yield return path;
    }

    /// <summary>True for a person's record, <c>records/&lt;name&gt;.json</c> (spec 032).</summary>
    /// <param name="path">A campaign path.</param>
    internal static bool IsRecord(string path) =>
        InRecords(path) && !PersonRecords.RecordArchives.IsOther(path[(PersonRecords.RecordFiles.Folder.Length + 1)..]);

    /// <summary>True for an archive or the minor table in <c>records/</c> (spec 036 T041, T042).</summary>
    /// <param name="path">A campaign path.</param>
    internal static bool IsOtherRecord(string path) =>
        InRecords(path) && PersonRecords.RecordArchives.IsOther(path[(PersonRecords.RecordFiles.Folder.Length + 1)..]);

    /// <summary>True for a <c>.json</c> file directly in <c>records/</c>.</summary>
    /// <param name="path">A campaign path.</param>
    static bool InRecords(string path) =>
        path.StartsWith(PersonRecords.RecordFiles.Folder + "/", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && path.IndexOf('/', PersonRecords.RecordFiles.Folder.Length + 1) < 0;

    /// <summary>
    /// Whether a record holds a person's sheet (spec 036): it reads as a record, names its <c>sheet</c>, and has a fact or a
    /// list entry. A record of rows and limits alone, as at standard 10, is not a source, as before.
    /// </summary>
    /// <param name="path">The record's campaign path.</param>
    /// <param name="bytes">Its bytes.</param>
    internal static bool HoldsASheet(string path, byte[] bytes) =>
        PersonRecords.RecordFiles.Parse("", path[(PersonRecords.RecordFiles.Folder.Length + 1)..], Text(bytes), out var record) is null
        && record!.Sheet is not null && record.HasSheetContent;

    /// <summary>The top-level lists of a file in <c>records/</c> whose entries are units: a record's facts and lists, an archive's lists, the minor table's rows.</summary>
    static readonly string[] UnitLists = ["facts", "lists", "minor"];

    /// <summary>
    /// The units of a record that holds a sheet: one for each fact and list entry, on the line of the file it starts on,
    /// however the file is laid out (plan 399: a campaign may hold an entry written over several lines), worded as the
    /// record's print words it (<see cref="PersonRecords.RecordSheet.Print"/>):
    /// <c>**Key**: value</c> for a fact, the text for an entry of a list named as its section, <c>**List**: text</c> for any
    /// other. So a digest line copied from the sheet matches its unit as a Markdown sheet's would. Rows and limits are not
    /// units, as they were not at standard 10.
    /// </summary>
    /// <param name="text">The record's text.</param>
    /// <param name="archive">True for an archive, whose entries print as bullets of their text (spec 036 T041).</param>
    /// <returns>Each unit with its line and its entry's own <c>source</c>; none when the text does not read.</returns>
    internal static List<(int Line, string Unit, string? Source)> RecordUnits(string text, bool archive = false)
    {
        var units = new List<(int Line, string, string?)>();
        foreach (var (line, json) in EntriesOf(text))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var item = doc.RootElement;
            if (item.ValueKind != System.Text.Json.JsonValueKind.Object)
                continue;
            string? Field(string name) => item.TryGetProperty(name, out var v)
                ? v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : v.ValueKind == System.Text.Json.JsonValueKind.Number ? v.GetRawText() : null
                : null;
            string? worded = null;
            if (Field("key") is { } key && Field("value") is { } value)
                worded = $"**{key.Trim()}**: {value.Trim()}";
            else if (Field("list") is { } name && Field("text") is { } entry)
                worded = Field("section") is { } section && section.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)
                    || Field("card") is null && Field("section") is null && archive
                    ? entry.Trim() : $"**{name.Trim()}**: {entry.Trim()}";
            else if (Field("name") is { } person)
                worded = "| " + string.Join(" | ", new[] { person, Field("role"), Field("where"), Field("trait"), Field("attitude"), Field("met") }.Select(c => (c ?? "").Trim())) + " |";
            if (worded is not null && ContentUnits.Split(worded) is [var unit])
                units.Add((line, unit, Field("source")));
        }
        units.AddRange(CombatUnits(text));
        return [.. units.OrderBy(u => u.Line)];
    }

    /// <summary>
    /// The units of a record's <c>combat</c> (plan 405): each label it prints, worded as the print words it, on the line its
    /// key starts on. Its numbers have no source, as its entries have none. None for a file that is no readable record.
    /// </summary>
    /// <param name="text">The record's text.</param>
    static IEnumerable<(int Line, string Unit, string? Source)> CombatUnits(string text)
    {
        if (PersonRecords.RecordFiles.Parse("", "", text, out var record) is not null || record!.Combat is null)
            return [];
        int line = Math.Max(0, text.Split('\n').ToList().FindIndex(l => l.Contains("\"combat\"", StringComparison.Ordinal))) + 1;
        return PersonRecords.Combat.Printed(record).Where(l => l.Text != "none")
            .Select(l => ContentUnits.Split(l.IsFact ? $"**{l.Label}**: {l.Text}" : $"| {l.Text} |")).OfType<List<string>>().Where(u => u.Count == 1).Select(u => (line, u[0], (string?)null));
    }

    /// <summary>
    /// The entries of the <see cref="UnitLists"/> of a file in <c>records/</c>, each with the line it starts on. A closed
    /// campaign's file is never mended, so of one that does not read (a comma too many) each entry on a line of its own still counts.
    /// </summary>
    /// <param name="text">The file's text.</param>
    static List<(int Line, string Json)> EntriesOf(string text)
    {
        static bool Reads(string json)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                return true;
            }
            catch (System.Text.Json.JsonException)
            {
                return false;
            }
        }
        if (Reads(text))
            return [.. UnitLists.SelectMany(list => PersonRecords.RecordSplice.Entries(text, list, out _) ?? [])
                .Select(span => (text.AsSpan(0, span.Start).Count('\n') + 1, PersonRecords.RecordSplice.Of(text, span)))];
        return [.. text.Split('\n').Select((l, i) => (Line: i + 1, Json: l.Trim().TrimEnd(',').TrimEnd())).Where(l => l.Json.StartsWith('{') && Reads(l.Json))];
    }

    /// <summary>True for a markdown file in <c>character-sheets/</c>, at any depth.</summary>
    /// <param name="path">A campaign path.</param>
    static bool IsSheet(string path) =>
        path.StartsWith("character-sheets/", StringComparison.Ordinal) && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The units of one <c>## </c> section of a text, with their line numbers in the whole text; none when there is no such
    /// section. Comments are removed first, so a heading inside one is not a section and a comment never spans the cut.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="heading">The section's heading, without <c>## </c>, compared ignoring case.</param>
    static List<(int Line, string Unit)> SectionUnits(string text, string heading)
    {
        string[] lines = ContentUnits.StripComments(text).Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        int start = Array.FindIndex(lines, l => Measurement.IsSectionHeading(l) && l[3..].Trim().Equals(heading, StringComparison.OrdinalIgnoreCase));
        if (start < 0)
            return [];
        int end = Array.FindIndex(lines, start + 1, l => Measurement.IsSectionHeading(l));
        if (end < 0)
            end = lines.Length;
        return [.. ContentUnits.Lines(string.Join('\n', lines[(start + 1)..end])).Select(u => (u.Line + start + 1, u.Unit))];
    }

    /// <summary>
    /// The digests the closed campaign holds, nearest first: the one of the campaign it continues, then that digest's own Chain,
    /// then any other by name.
    /// </summary>
    /// <param name="source">The closed campaign.</param>
    static List<string> Chain(ClosedSource source) => Nearest(
        [.. source.Files.Keys.Where(p => p.StartsWith(FolderName + "/", StringComparison.Ordinal) && p.Count(c => c == '/') >= 2).Select(p => p.Split('/')[1]).Distinct(StringComparer.Ordinal)],
        source.Name, path => source.Files.TryGetValue(path, out var bytes) ? Text(bytes) : null);

    /// <summary>The digests an open campaign's folder holds, nearest first, as <see cref="Chain"/> orders a closed one's.</summary>
    /// <param name="folder">The campaign's folder.</param>
    /// <param name="name">Its name.</param>
    internal static List<string> HeldDigests(string folder, string name)
    {
        string digests = Path.Combine(folder, FolderName);
        return !Directory.Exists(digests) ? [] : Nearest([.. new DirectoryInfo(digests).EnumerateDirectories().Select(d => d.Name)], name,
            path => File.Exists(Path.Combine(folder, path)) ? File.ReadAllText(Path.Combine(folder, path), Encoding.UTF8) : null);
    }

    /// <summary>A session log a digest's spine names; group 1 is its number without leading zeros.</summary>
    [GeneratedRegex(@"\(session-0*(\d+)\.md\)", RegexOptions.CultureInvariant)]
    private static partial Regex SpineSession { get; }

    /// <summary>The numbers of the sessions a digest's spine names, in play order; none when the campaign has no such digest.</summary>
    /// <param name="folder">The campaign's folder.</param>
    /// <param name="digest">The digested campaign.</param>
    internal static List<string> SpineSessions(string folder, string digest)
    {
        string spine = Path.Combine(folder, FolderName, digest, SpineFile);
        return File.Exists(spine) ? [.. SpineSession.Matches(File.ReadAllText(spine, Encoding.UTF8)).Select(m => m.Groups[1].Value)] : [];
    }

    /// <summary>The numbers of an open campaign's own session logs, in play order.</summary>
    /// <param name="folder">The campaign's folder.</param>
    internal static IEnumerable<string> OwnSessions(string folder)
    {
        string logs = Path.Combine(folder, "story", "sessions");
        return !Directory.Exists(logs) ? [] : new DirectoryInfo(logs).EnumerateFiles().Select(f => "story/sessions/" + f.Name).Where(IsLog)
            .Select(SessionNumber).OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal);
    }

    /// <summary>Puts a campaign's digests in order: the one of the campaign it continues, then that digest's own Chain, then any other by name.</summary>
    /// <param name="digests">The digested campaigns.</param>
    /// <param name="campaign">The campaign that holds them.</param>
    /// <param name="read">The text of a file of that campaign; null for one it lacks.</param>
    static List<string> Nearest(IEnumerable<string> digests, string campaign, Func<string, string?> read)
    {
        var held = digests.Order(StringComparer.Ordinal).ToList();
        var order = new List<string>();
        if (read("player-options.md") is { } options && CampaignLinks.ContinuesOf(options, campaign) is { } nearest
            && held.FirstOrDefault(h => h.Equals(nearest, StringComparison.OrdinalIgnoreCase)) is { } first)
        {
            order.Add(first);
            if (read($"{FolderName}/{first}/{IndexFile}") is { } index && ReadIndex(index).TryGetValue("Chain", out var chain))
            {
                foreach (string name in chain.Value.Split(',').Select(n => n.Trim()))
                {
                    if (held.FirstOrDefault(h => h.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } found && !order.Contains(found))
                        order.Add(found);
                }
            }
        }
        order.AddRange(held.Where(h => !order.Contains(h)));
        return order;
    }

    /// <summary>The files of one digest the closed campaign holds, by path inside that digest's folder.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="held">The digest's folder name.</param>
    static IEnumerable<(string Path, byte[] Bytes)> HeldDigest(ClosedSource source, string held)
    {
        string prefix = $"{FolderName}/{held}/";
        return source.Files.Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(f => f.Key, StringComparer.Ordinal)
            .Select(f => (f.Key[prefix.Length..], f.Value));
    }

    /// <summary>
    /// The scene spine (data-model.md § Digest): per session log of the closing backup, in order, <c>## &lt;its # title&gt;
    /// (session-NNN.md)</c>, then <c>- sN.M &lt;the heading's text after "Scene M: "&gt;</c> per scene heading, word for word.
    /// </summary>
    /// <param name="source">The closed campaign.</param>
    /// <returns>The file's text and how many sessions and scenes it holds.</returns>
    static (string Text, int Sessions, int Scenes) Spine(ClosedSource source)
    {
        var text = new StringBuilder($"# Spine of {source.Name}\n");
        int sessions = 0, scenes = 0;
        foreach (var (path, bytes) in Logs(source.Files))
        {
            string file = path["story/sessions/".Length..];
            string number = SessionNumber(path);
            string[] lines = Text(bytes).Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
            string title = lines.FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..].Trim()
                ?? string.Create(CultureInfo.InvariantCulture, $"Session {number}");
            text.Append('\n').Append("## ").Append(title).Append(" (").Append(file).Append(")\n");
            sessions++;
            var heads = lines.Select(l => SceneHeading.Match(l)).Where(m => m.Success).ToList();
            if (heads.Count > 0)
                text.Append('\n');
            foreach (var head in heads)
            {
                text.Append(CultureInfo.InvariantCulture, $"- s{number}.{head.Groups[1].Value} {head.Groups[2].Value}\n");
                scenes++;
            }
        }
        return (text.ToString(), sessions, scenes);
    }

    /// <summary>
    /// The session logs of the closed campaign in play order: by session number (<c>session-9.md</c> before
    /// <c>session-10.md</c>, however the numbers are padded), then by name.
    /// </summary>
    /// <param name="files">The closed campaign's files.</param>
    static IEnumerable<KeyValuePair<string, byte[]>> Logs(IReadOnlyDictionary<string, byte[]> files) =>
        files.Where(f => IsLog(f.Key))
            .OrderBy(f => SessionNumber(f.Key).Length)
            .ThenBy(f => SessionNumber(f.Key), StringComparer.Ordinal)
            .ThenBy(f => f.Key, StringComparer.Ordinal);

    /// <summary>A session log's number as written in its name, without leading zeros (<c>0</c> for all zeros); kept as digits, so no number is too long.</summary>
    /// <param name="path">The log's campaign path.</param>
    static string SessionNumber(string path) =>
        SessionLog.Match(path["story/sessions/".Length..]).Groups[1].Value.TrimStart('0') is { Length: > 0 } digits ? digits : "0";

    /// <summary>True for a session log of the closed campaign: <c>story/sessions/session-NNN.md</c>.</summary>
    /// <param name="path">A campaign path.</param>
    static bool IsLog(string path) =>
        path.StartsWith("story/sessions/", StringComparison.Ordinal) && SessionLog.IsMatch(path["story/sessions/".Length..]);

    /// <summary>The text of the digest's index.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="chain">The digests copied with it, nearest first.</param>
    /// <param name="carried">The Carried line already there, kept as it is; null for <c>none</c>.</param>
    static string IndexText(ClosedSource source, IReadOnlyList<string> chain, string? carried) =>
        $"# Digest of {source.Name}\n\n" +
        $"- **Format**: {Format}\n" +
        $"- **Campaign**: {source.Name}\n" +
        $"- **Closing backup**: {source.BackupFile} sha256:{source.Sha256}\n" +
        $"- **Chain**: {(chain.Count == 0 ? "none" : string.Join(", ", chain))} <!-- the digests copied with it, nearest first -->\n" +
        (carried ?? CarriedLine("none")) + "\n" +
        $"- **Files**: {FilesValue}\n";

    /// <summary>The index's Carried line.</summary>
    /// <param name="names">The names, or <c>none</c>.</param>
    static string CarriedLine(string names) => $"- **Carried**: {names} <!-- the characters this sequel carried over, as the closed campaign's sheets title them -->";

    /// <summary>The <c>- **Name**: value</c> lines of an index, the first of each name: the value without comments, and the raw line.</summary>
    /// <param name="text">The index's text.</param>
    static Dictionary<string, (string Value, string Raw)> ReadIndex(string text)
    {
        var lines = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in text.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (IndexLine.Match(raw) is { Success: true } match)
                lines.TryAdd(match.Groups[1].Value.Trim(), (Comment.Replace(match.Groups[2].Value, "").Trim(), raw));
        }
        return lines;
    }

    /// <summary>
    /// The <c>copy differs:</c> lines: each file of a held digest that the sequel's copy lacks, changes or adds to. A copy
    /// whose only difference is its line endings, as after a git checkout, matches (spec 018 FR-005).
    /// </summary>
    /// <param name="source">The closed campaign.</param>
    static IEnumerable<string> ChainProblems(ClosedSource source)
    {
        foreach (string held in Chain(source))
        {
            var want = HeldDigest(source, held).ToDictionary(f => f.Path, f => f.Bytes, StringComparer.Ordinal);
            string copy = Path.Combine(source.SequelFolder, FolderName, held);
            var have = Directory.Exists(copy)
                ? Directory.EnumerateFiles(copy, "*", SearchOption.AllDirectories)
                    .ToDictionary(f => Path.GetRelativePath(copy, f).Replace(Path.DirectorySeparatorChar, '/'), File.ReadAllBytes, StringComparer.Ordinal)
                : [];
            foreach (string path in want.Keys.Union(have.Keys).Order(StringComparer.Ordinal))
            {
                if (!want.TryGetValue(path, out var a) || !have.TryGetValue(path, out var b) || !CampaignFiles.SameContent(a, b))
                    yield return $"copy differs: {FolderName}/{held}/{path}";
            }
        }
    }

    /// <summary>The <c>index:</c> lines: the index missing, a required line missing, another campaign named, or a checksum that is not the closing backup's.</summary>
    /// <param name="source">The closed campaign.</param>
    static IEnumerable<string> IndexProblems(ClosedSource source)
    {
        string path = Path.Combine(source.DigestFolder, IndexFile);
        if (!File.Exists(path))
        {
            yield return $"index: {source.DigestLabel}{IndexFile} is missing (dmc campaign sequel {source.Sequel} --start writes it)";
            yield break;
        }
        var lines = ReadIndex(File.ReadAllText(path, Encoding.UTF8));
        foreach (string name in IndexLines.Where(n => !lines.ContainsKey(n)))
            yield return $"index: no {name} line";
        if (lines.TryGetValue("Campaign", out var campaign) && !campaign.Value.Equals(source.Name, StringComparison.OrdinalIgnoreCase))
            yield return $"index: Campaign names {campaign.Value}, not {source.Name}";
        if (lines.TryGetValue("Chain", out var chain))
        {
            var held = Chain(source);
            string want = held.Count == 0 ? "none" : string.Join(", ", held);
            if (!chain.Value.Equals(want, StringComparison.OrdinalIgnoreCase))
                yield return $"index: Chain names {(chain.Value.Length == 0 ? "nothing" : chain.Value)}, not {want}";
        }
        if (lines.TryGetValue("Closing backup", out var backup))
        {
            string[] parts = backup.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string? sha = parts.FirstOrDefault(p => p.StartsWith("sha256:", StringComparison.Ordinal))?["sha256:".Length..];
            if (parts.Length == 0 || parts[0] != source.BackupFile)
                yield return $"index: Closing backup names {(parts.Length == 0 ? "nothing" : parts[0])}, not {source.BackupFile}";
            else if (!string.Equals(sha, source.Sha256, StringComparison.OrdinalIgnoreCase))
                yield return $"index: Closing backup's checksum differs from {BackupFolder.Label(source.Name)}{source.BackupFile}";
        }
    }

    /// <summary>The <c>heading twice:</c> lines: a <c>## </c> subject heading found twice across the parts of one kind.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="files">The files of the digest's folder.</param>
    static IEnumerable<string> HeadingProblems(ClosedSource source, IReadOnlyList<FileInfo> files)
    {
        foreach (string kind in Kinds)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var twice = new List<string>();
            foreach (var file in files.Where(f => KindFile.Match(f.Name) is { Success: true } m && m.Groups[1].Value == kind))
            {
                string stripped = ContentUnits.StripComments(Text(File.ReadAllBytes(file.FullName)));
                foreach (string line in stripped.Split('\n').Select(l => l.TrimEnd('\r')).Where(Measurement.IsSectionHeading))
                {
                    string heading = line[3..].Trim();
                    if (!seen.Add(heading) && !twice.Contains(heading, StringComparer.OrdinalIgnoreCase))
                        twice.Add(heading);
                }
            }
            foreach (string heading in twice)
                yield return $"heading twice: {source.DigestLabel}{kind}: {heading}";
        }
    }

    /// <summary>One piece of the parts plan: a whole file, or a range of its lines split at <c>## </c> headings.</summary>
    /// <param name="Path">The campaign path.</param>
    /// <param name="From">The first line, 1-based; 0 for the whole file.</param>
    /// <param name="To">The last line.</param>
    /// <param name="Bytes">Its size.</param>
    sealed record Piece(string Path, int From, int To, long Bytes)
    {
        /// <summary>True when the piece is its whole file.</summary>
        public bool Whole => From == 0;
    }

    /// <summary>
    /// The parts plan: part 1, the files only the brief needs, whole; then the accounted sources but the DM notes, and the session
    /// logs, in parts of about 100 KB, a source split only at its <c>## </c> headings and a session log never split.
    /// </summary>
    /// <param name="files">The closed campaign's files.</param>
    static List<string> Plan(IReadOnlyDictionary<string, byte[]> files)
    {
        var lines = new List<string>();
        var brief = BriefFiles.Where(files.ContainsKey).ToList();
        lines.Add($"part 1: {(brief.Count == 0 ? "nothing" : string.Join(", ", brief))} (the brief)");

        var pieces = new List<Piece>();
        foreach (string path in Sources(files).Where(p => !BriefFiles.Contains(p)))
            pieces.AddRange(Pieces(path, files[path]));
        foreach (var (path, bytes) in Logs(files))
            pieces.Add(new Piece(path, 0, 0, bytes.LongLength));

        var parts = new List<List<Piece>>();
        long filled = 0;
        foreach (var piece in pieces)
        {
            if (parts.Count == 0 || filled + piece.Bytes > PartBytes)
            {
                parts.Add([]);
                filled = 0;
            }
            parts[^1].Add(piece);
            filled += piece.Bytes;
        }
        for (int i = 0; i < parts.Count; i++)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"part {i + 2}: {Describe(parts[i], pieces)}"));
        return lines;
    }

    /// <summary>A source as pieces: whole when it fits a part, else its <c>## </c> sections grouped up to a part's size.</summary>
    /// <param name="path">The campaign path.</param>
    /// <param name="bytes">Its bytes.</param>
    static IEnumerable<Piece> Pieces(string path, byte[] bytes)
    {
        if (bytes.LongLength <= PartBytes)
            return [new Piece(path, 0, 0, bytes.LongLength)];
        var lines = Measurement.Split(bytes);
        var pieces = new List<Piece>();
        int from = 1;
        long size = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (Measurement.IsSectionHeading(lines[i].Text) && size > 0 && size + SectionBytes(lines, i) > PartBytes)
            {
                pieces.Add(new Piece(path, from, i, size));
                from = i + 1;
                size = 0;
            }
            size += lines[i].Bytes;
        }
        pieces.Add(new Piece(path, from, lines.Count, size));
        return pieces;
    }

    /// <summary>The bytes of the <c>## </c> section starting at a line, up to the next one.</summary>
    /// <param name="lines">The file's lines.</param>
    /// <param name="start">The section's heading line, 0-based.</param>
    static long SectionBytes(IReadOnlyList<Line> lines, int start)
    {
        long size = lines[start].Bytes;
        for (int i = start + 1; i < lines.Count && !Measurement.IsSectionHeading(lines[i].Text); i++)
            size += lines[i].Bytes;
        return size;
    }

    /// <summary>The folders whose files a part names as a run: the sheets, the records that hold sheets (spec 036) and the session logs.</summary>
    static readonly string[] GroupedFolders = ["character-sheets", "records", "story/sessions"];

    /// <summary>
    /// How a part prints: a whole file by its path, a range as <c>path a-b</c>, and a run of two or more whole files of the
    /// sheets' or the logs' folder as <c>folder/ (N files)</c> when it is the whole folder, else <c>folder/first to last</c>.
    /// </summary>
    /// <param name="part">The part's pieces.</param>
    /// <param name="all">Every piece of the plan, to tell a whole folder.</param>
    static string Describe(IReadOnlyList<Piece> part, IReadOnlyList<Piece> all)
    {
        var said = new List<string>();
        for (int i = 0; i < part.Count;)
        {
            var piece = part[i];
            string folder = FolderOf(piece.Path);
            int end = i + 1;
            while (piece.Whole && end < part.Count && part[end].Whole && FolderOf(part[end].Path) == folder && GroupedFolders.Contains(folder))
                end++;
            if (end - i >= 2)
            {
                int inFolder = all.Count(p => FolderOf(p.Path) == folder);
                said.Add(end - i == inFolder
                    ? string.Create(CultureInfo.InvariantCulture, $"{folder}/ ({end - i} files)")
                    : $"{piece.Path} to {part[end - 1].Path[(folder.Length + 1)..]}");
            }
            else
            {
                said.Add(piece.Whole ? piece.Path : string.Create(CultureInfo.InvariantCulture, $"{piece.Path} {piece.From}-{piece.To}"));
            }
            i = end;
        }
        return string.Join(", ", said);
    }

    /// <summary>The folder part of a campaign path, or empty for a file at the top.</summary>
    /// <param name="path">A campaign path.</param>
    static string FolderOf(string path) => path.LastIndexOf('/') is var at and >= 0 ? path[..at] : "";

    /// <summary>A file's bytes as text, without a byte-order mark.</summary>
    /// <param name="bytes">The bytes.</param>
    internal static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes).TrimStart('﻿');

    /// <summary>Writes UTF-8 text with no byte-order mark.</summary>
    /// <param name="path">The file.</param>
    /// <param name="text">What it holds.</param>
    internal static void WriteText(string path, string text) => File.WriteAllBytes(path, new UTF8Encoding(false).GetBytes(text));
}
