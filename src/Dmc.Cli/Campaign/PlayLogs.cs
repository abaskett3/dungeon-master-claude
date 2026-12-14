using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.Digest;

namespace Dmc.Campaign;

/// <summary>One file of a play session: where it goes in an archive (under <c>play-logs/</c>) and where it is on disk.</summary>
/// <param name="Path">Its path under <c>play-logs/</c>: <c>projects/&lt;session&gt;.jsonl</c>, <c>projects/&lt;session&gt;/...</c> or <c>file-history/&lt;session&gt;/...</c>.</param>
/// <param name="Source">Its full path on disk.</param>
/// <param name="Length">Its length when the session was found: the archive holds exactly this many bytes of it.</param>
internal sealed record PlayLogFile(string Path, string Source, long Length);

/// <summary>One Claude Code session of a DMC folder and the campaigns it belongs to.</summary>
/// <param name="Id">The session id: the log's file name without <c>.jsonl</c>.</param>
/// <param name="Campaigns">The campaign folders it wrote to; or, when it wrote to none, the one it read far more than any other; else none.</param>
/// <param name="Files">Its log, the files under its own folder (subagent logs) and its file history.</param>
/// <param name="Recent">True when any of its files was written in the last <see cref="PlayLogs.RecentMinutes"/> minutes: it may still be running.</param>
internal sealed record PlaySession(string Id, IReadOnlyList<string> Campaigns, IReadOnlyList<PlayLogFile> Files, bool Recent);

/// <summary>
/// A campaign's Claude Code play logs in its backups (spec 062, issue #353). Claude Code keeps one folder of session logs for
/// the whole DMC folder (<see cref="LogFolder"/>), every campaign's mixed; this class tells them apart, adds a campaign's to a
/// backup under <c>play-logs/</c>, checks them there, removes the originals once a closing backup holds them, and puts them
/// back on a restore. The logs are never read whole into memory: a long campaign's are about a gigabyte.
/// </summary>
internal static partial class PlayLogs
{
    /// <summary>The folder of an archive that holds the play logs, with its trailing slash.</summary>
    public const string Prefix = "play-logs/";

    /// <summary>How recently a session's file must have been written for the session to count as possibly running.</summary>
    public const int RecentMinutes = 10;

    /// <summary>How many reads of one campaign make a session that wrote nothing that campaign's.</summary>
    const int MinReads = 20;

    /// <summary>How many times the next campaign's reads the most-read campaign must have.</summary>
    const int ReadMargin = 5;

    /// <summary>The tools whose <c>file_path</c> is a write.</summary>
    static readonly HashSet<string> Writers = ["Write", "Edit", "MultiEdit", "NotebookEdit"];

    /// <summary>A Git Bash drive path, <c>/d/...</c>; group 1 is the drive letter, group 2 the rest.</summary>
    [GeneratedRegex(@"^/([A-Za-z])(/.*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex BashDrive { get; }

    /// <summary>How paths compare on this system.</summary>
    static StringComparison Comparison => OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <summary>Every session of a DMC folder that belongs to a campaign, in log file name order.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="environment">Reads an environment variable (<c>CLAUDE_CONFIG_DIR</c>, the home folder); a test passes its own.</param>
    /// <param name="now">The moment to measure <see cref="PlaySession.Recent"/> from.</param>
    /// <returns>The sessions, each with at least one campaign; empty when there is no log folder.</returns>
    public static IReadOnlyList<PlaySession> Sessions(string root, Func<string, string?> environment, DateTime now)
    {
        string projects = LogFolder.Of(root, environment);
        if (!Directory.Exists(projects))
            return [];
        string history = Path.Combine(LogFolder.Config(environment), "file-history");
        string adventures = Path.Combine(root, "adventures");
        var names = Directory.Exists(adventures)
            ? new DirectoryInfo(adventures).EnumerateDirectories().Select(d => d.Name).Where(n => !n.StartsWith('.')).ToList()
            : [];
        string prefix = Normal(adventures, null) + "/";
        var sessions = new List<PlaySession>();
        foreach (var log in new DirectoryInfo(projects).EnumerateFiles("*.jsonl").OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            string id = log.Name[..^".jsonl".Length];
            string own = Path.Combine(projects, id);
            var logs = new List<string> { log.FullName };
            if (Directory.Exists(own))
                logs.AddRange(Directory.EnumerateFiles(own, "*.jsonl", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
            var campaigns = Belongs(logs, prefix, names);
            if (campaigns.Count == 0)
                continue;

            var files = new List<PlayLogFile> { Found("projects/" + log.Name, log) };
            if (Directory.Exists(own))
                files.AddRange(Under(own, "projects/" + id));
            string snapshots = Path.Combine(history, id);
            if (Directory.Exists(snapshots))
                files.AddRange(Under(snapshots, "file-history/" + id));
            bool recent = files.Any(f => File.GetLastWriteTimeUtc(f.Source) > now.ToUniversalTime().AddMinutes(-RecentMinutes));
            sessions.Add(new PlaySession(id, campaigns, files, recent));
        }
        return sessions;
    }

    /// <summary>The sessions of one campaign, from <see cref="Sessions"/>.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's folder name.</param>
    /// <param name="environment">Reads an environment variable.</param>
    /// <param name="now">The moment to measure recency from.</param>
    public static IReadOnlyList<PlaySession> Of(string root, string name, Func<string, string?> environment, DateTime now) =>
        [.. Sessions(root, environment, now).Where(s => s.Campaigns.Contains(name, StringComparer.Ordinal))];

    /// <summary>
    /// The manifest entries of a campaign's play log files: each file hashed for exactly the length it had when its session
    /// was found, so that the bytes <see cref="Add"/> copies later are the ones described, even while a running session's log
    /// grows. Files are opened for reading while Claude Code may write or delete them.
    /// </summary>
    /// <param name="files">The files, from the sessions.</param>
    /// <returns>One entry each, in the order given.</returns>
    /// <exception cref="IOException">A file could not be read, or is shorter than when it was found.</exception>
    public static List<FileEntry> Describe(IEnumerable<PlayLogFile> files)
    {
        var entries = new List<FileEntry>();
        foreach (var file in files)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Copy(file, bytes => hash.AppendData(bytes));
            entries.Add(new FileEntry { Path = file.Path, Size = file.Length, Sha256 = Convert.ToHexStringLower(hash.GetHashAndReset()) });
        }
        return entries;
    }

    /// <summary>Writes each file into the archive under <see cref="Prefix"/>, exactly the length it was described at.</summary>
    /// <param name="zip">The archive, being written.</param>
    /// <param name="files">The files, as <see cref="Describe"/> described them.</param>
    /// <param name="stamp">The entries' modification time.</param>
    public static void Add(ZipArchive zip, IEnumerable<PlayLogFile> files, DateTimeOffset stamp)
    {
        foreach (var file in files)
        {
            var entry = zip.CreateEntry(Prefix + file.Path, CompressionLevel.Optimal);
            entry.LastWriteTime = stamp;
            using var target = entry.Open();
            Copy(file, bytes => target.Write(bytes));
        }
    }

    /// <summary>Reads every play log of an archive against its size and SHA-256 in the manifest, streamed. An archive with none passes.</summary>
    /// <param name="summary">The archive, opened.</param>
    /// <exception cref="DmcException">An entry is missing, of another size, or does not match its checksum.</exception>
    public static void Check(ExportSummary summary)
    {
        if (summary.Manifest.PlayLogs is not { Count: > 0 } logs)
            return;
        try
        {
            using var zip = ZipFile.Open(summary.Path, ZipArchiveMode.Read, System.Text.Encoding.UTF8);
            foreach (var log in logs)
            {
                var entry = zip.GetEntry(Prefix + log.Path) ?? throw new DmcException($"{summary.Path} is damaged: {Prefix + log.Path} is missing");
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long size = 0;
                using (var input = entry.Open())
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        size += read;
                        if (size > log.Size)
                            break;
                        hash.AppendData(buffer, 0, read);
                    }
                }
                if (size != log.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != log.Sha256)
                    throw new DmcException($"{summary.Path} is damaged: {Prefix + log.Path} does not match its manifest");
            }
        }
        catch (InvalidDataException e)
        {
            throw new DmcException($"{summary.Path} is damaged: {e.Message.TrimEnd('.')}");
        }
    }

    /// <summary>
    /// Removes the originals of a closed campaign's sessions, once its closing backup holds them and is checked: every file of
    /// each session, its own log last, then its emptied folders. A session that may still be running (<see cref="PlaySession.Recent"/>),
    /// that changed since it was found (<see cref="Unchanged"/>) or that also belongs to a campaign still open is kept.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sessions">The sessions the closing backup holds.</param>
    /// <param name="closed">The campaign just closed.</param>
    /// <param name="environment">Reads an environment variable.</param>
    /// <returns>How many sessions were removed, and how many of those it should remove are still there.</returns>
    public static (int Removed, int Left) Remove(string root, IReadOnlyList<PlaySession> sessions, string closed, Func<string, string?> environment)
    {
        string projects = LogFolder.Of(root, environment);
        string history = Path.Combine(LogFolder.Config(environment), "file-history");
        int removed = 0, left = 0;
        foreach (var session in sessions)
        {
            if (!Removable(root, session, closed))
                continue;
            if (!Unchanged(session, DateTime.Now))
            {
                left++;
                continue;
            }
            try
            {
                // The logs go last, so a failure part-way leaves the session's own log where Claude Code finds it.
                foreach (var file in session.Files.OrderBy(f => f.Source.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) ? 1 : 0))
                    File.Delete(file.Source);
                foreach (string folder in new[] { Path.Combine(projects, session.Id), Path.Combine(history, session.Id) })
                {
                    if (Directory.Exists(folder) && !Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any())
                        Directory.Delete(folder, recursive: true);
                }
                removed++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                left++;
            }
        }
        return (removed, left);
    }

    /// <summary>
    /// Whether a session's files are still as the backup holds them, checked just before they are removed: each is no longer
    /// than when it was found (a missing one is fine) and none was written in the last <see cref="RecentMinutes"/> minutes. A
    /// session that wrote again while the close ran, as one left open in another terminal can, is kept.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <param name="now">The local time now.</param>
    static bool Unchanged(PlaySession session, DateTime now)
    {
        foreach (var file in session.Files)
        {
            var info = new FileInfo(file.Source);
            if (info.Exists && (info.Length != file.Length || info.LastWriteTime > now.AddMinutes(-RecentMinutes)))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Whether a close removes a session's originals: not when it may still be running, nor when it also belongs to another
    /// campaign that is still open, whose own closing backup will want it.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="session">The session.</param>
    /// <param name="closed">The campaign being closed.</param>
    public static bool Removable(string root, PlaySession session, string closed)
    {
        string adventures = Path.Combine(root, "adventures");
        return !session.Recent && !session.Campaigns.Any(c => c != closed && Directory.Exists(Path.Combine(adventures, c))
            && !ClosedCampaign.IsClosed(Path.Combine(adventures, c)));
    }

    /// <summary>
    /// Puts back the play logs a backup holds (spec 062): a session log (<c>.jsonl</c>) that is missing or shorter on disk,
    /// since a log only grows, and any other file only when it is missing. Nothing on disk is removed.
    /// </summary>
    /// <param name="summary">The backup, opened and checked.</param>
    /// <param name="root">The DMC folder.</param>
    /// <param name="environment">Reads an environment variable.</param>
    /// <returns>How many files were written.</returns>
    public static int PutBack(ExportSummary summary, string root, Func<string, string?> environment)
    {
        if (summary.Manifest.PlayLogs is not { Count: > 0 } logs)
            return 0;
        string projects = LogFolder.Of(root, environment);
        string config = LogFolder.Config(environment);
        int written = 0;
        using var zip = ZipFile.Open(summary.Path, ZipArchiveMode.Read, System.Text.Encoding.UTF8);
        foreach (var log in logs)
        {
            string target = log.Path.StartsWith("projects/", StringComparison.Ordinal)
                ? ArchivePaths.Combine(projects, log.Path["projects/".Length..])
                : ArchivePaths.Combine(config, log.Path);
            bool missing = !File.Exists(target);
            if (!missing && !(log.Path.EndsWith(".jsonl", StringComparison.Ordinal) && new FileInfo(target).Length < log.Size))
                continue;
            var entry = zip.GetEntry(Prefix + log.Path) ?? throw new DmcException($"{summary.Path} is damaged: {Prefix + log.Path} is missing");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            string partial = target + ".partial-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                using (var input = entry.Open())
                using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
                    input.CopyTo(output);
                File.Move(partial, target, overwrite: true);
            }
            finally
            {
                CampaignBackup.Remove(partial);
            }
            written++;
        }
        return written;
    }

    /// <summary>The campaigns a session's logs belong to: those it wrote to, else the one it read far more than any other.</summary>
    /// <param name="logs">The session's log and its subagents' logs.</param>
    /// <param name="prefix">The DMC folder's <c>adventures/</c>, as <see cref="Normal"/> gives it, with a trailing <c>/</c>.</param>
    /// <param name="names">The campaign folders' names.</param>
    static List<string> Belongs(List<string> logs, string prefix, List<string> names)
    {
        var writes = new Dictionary<string, int>(StringComparer.Ordinal);
        var reads = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string log in logs)
        {
            string? cwd = null;
            foreach (string line in ReadLines(log))
            {
                if (!line.Contains("\"tool_use\"", StringComparison.Ordinal) && cwd is not null)
                    continue;
                JsonDocument document;
                try
                {
                    document = JsonDocument.Parse(line);
                }
                catch (JsonException)
                {
                    continue;
                }
                using (document)
                {
                    var top = document.RootElement;
                    if (top.ValueKind != JsonValueKind.Object)
                        continue;
                    if (top.TryGetProperty("cwd", out var c) && c.ValueKind == JsonValueKind.String)
                        cwd = c.GetString();
                    if (!top.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object
                        || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
                        continue;
                    foreach (var block in content.EnumerateArray())
                    {
                        if (block.ValueKind != JsonValueKind.Object || !block.TryGetProperty("type", out var type)
                            || type.ValueKind != JsonValueKind.String || type.GetString() != "tool_use"
                            || !block.TryGetProperty("name", out var tool) || tool.ValueKind != JsonValueKind.String
                            || !block.TryGetProperty("input", out var input)
                            || input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("file_path", out var path) || path.ValueKind != JsonValueKind.String)
                            continue;
                        string? name = tool.GetString();
                        var counts = name is not null && Writers.Contains(name) ? writes : name == "Read" ? reads : null;
                        if (counts is not null && CampaignOf(Normal(path.GetString()!, cwd), prefix, names) is { } campaign)
                            counts[campaign] = counts.GetValueOrDefault(campaign) + 1;
                    }
                }
            }
        }
        if (writes.Count > 0)
            return [.. writes.Keys.Order(StringComparer.Ordinal)];
        var ranked = reads.OrderByDescending(r => r.Value).ToList();
        return ranked.Count > 0 && ranked[0].Value >= MinReads && (ranked.Count == 1 || ranked[0].Value >= ReadMargin * ranked[1].Value)
            ? [ranked[0].Key]
            : [];
    }

    /// <summary>The campaign folder a normalised path lies in, by the folder's own spelling; null when it lies in none.</summary>
    /// <param name="path">A path, as <see cref="Normal"/> gives it.</param>
    /// <param name="prefix">The <c>adventures/</c> folder, normalised, with a trailing <c>/</c>.</param>
    /// <param name="names">The campaign folders' names.</param>
    static string? CampaignOf(string path, string prefix, List<string> names)
    {
        if (!path.StartsWith(prefix, Comparison))
            return null;
        string rest = path[prefix.Length..];
        int slash = rest.IndexOf('/');
        if (slash <= 0)
            return null;
        string segment = rest[..slash];
        return names.FirstOrDefault(n => string.Equals(n, segment, StringComparison.Ordinal))
            ?? names.FirstOrDefault(n => string.Equals(n, segment, Comparison));
    }

    /// <summary>
    /// A path from a log, made comparable: <c>/</c> separators; a Git Bash drive path (<c>/d/Claude</c>) read as <c>D:/Claude</c>
    /// on Windows; a relative path resolved against the session's <c>cwd</c>; <c>.</c> and <c>..</c> resolved.
    /// </summary>
    /// <param name="path">The path as the log spells it.</param>
    /// <param name="cwd">The session's current folder, as the log spells it; null when unknown.</param>
    internal static string Normal(string path, string? cwd)
    {
        string p = path.Replace('\\', '/');
        if (OperatingSystem.IsWindows() && BashDrive.Match(p) is { Success: true } drive)
            p = char.ToUpperInvariant(drive.Groups[1].Value[0]) + ":" + (drive.Groups[2].Success ? drive.Groups[2].Value : "/");
        bool rooted = p.StartsWith('/') || (p.Length >= 2 && p[1] == ':' && char.IsAsciiLetter(p[0]));
        if (!rooted)
        {
            if (cwd is null)
                return p;
            p = Normal(cwd, null).TrimEnd('/') + "/" + p;
        }
        try
        {
            return Path.GetFullPath(p).Replace('\\', '/');
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return p;
        }
    }

    /// <summary>Every file under a folder as a play log file, its archive path under <paramref name="label"/>.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="label">Its path under <see cref="Prefix"/>.</param>
    static IEnumerable<PlayLogFile> Under(string folder, string label) =>
        new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories)
            .Select(f => Found(label + "/" + Path.GetRelativePath(folder, f.FullName).Replace('\\', '/'), f))
            .OrderBy(f => f.Path, StringComparer.Ordinal);

    /// <summary>A file as a play log file, with its length now.</summary>
    /// <param name="path">Its archive path under <see cref="Prefix"/>.</param>
    /// <param name="file">The file.</param>
    static PlayLogFile Found(string path, FileInfo file) => new(path, file.FullName, file.Length);

    /// <summary>Reads exactly a file's recorded length, in pieces, while Claude Code may still write or delete it.</summary>
    /// <param name="file">The file.</param>
    /// <param name="sink">Takes each piece.</param>
    /// <exception cref="IOException">The file is shorter than its recorded length.</exception>
    static void Copy(PlayLogFile file, Action<ReadOnlySpan<byte>> sink)
    {
        using var input = new FileStream(file.Source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new byte[81920];
        long left = file.Length;
        while (left > 0)
        {
            int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read == 0)
                throw new IOException($"{file.Source} is shorter than when it was found");
            sink(buffer.AsSpan(0, read));
            left -= read;
        }
    }

    /// <summary>The lines of a log, read while Claude Code may still be writing it.</summary>
    /// <param name="path">The log.</param>
    static IEnumerable<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        while (reader.ReadLine() is { } line)
            yield return line;
    }
}
