using System.Text;

namespace Dmc.SlipTest;

/// <summary>
/// What a run changed in the copy's campaign files (spec 048, issue #315). The runner reads the copy's
/// <c>adventures/</c> after the restore and just before the call, and again after the call, and keeps the difference as
/// a unified diff beside the run's log, before the next restore wipes it. Paths in the diff are relative to the copy
/// (<c>a/adventures/...</c>, <c>b/adventures/...</c>), so the diff names no folder and no arm.
/// </summary>
internal static class RunChanges
{
    /// <summary>The lines of context around each change, as <c>diff -u</c> gives.</summary>
    const int Context = 3;

    /// <summary>
    /// The most cells the line comparison of one file's changed middle may take (lines before times lines after);
    /// past it the middle is shown as removed and added whole, which is still a correct diff.
    /// </summary>
    const long MaxCells = 4_000_000;

    /// <summary>The copy's campaign folder.</summary>
    /// <param name="copy">The copy folder.</param>
    public static string Adventures(string copy) => Path.Combine(copy, "adventures");

    /// <summary>Every file under a folder, by its path relative to the folder's parent with <c>/</c> separators (<c>adventures/c/a.md</c>), with its bytes; empty when the folder does not exist.</summary>
    /// <param name="folder">The folder (the copy's <c>adventures/</c>).</param>
    public static SortedDictionary<string, byte[]> Read(string folder)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        if (!Directory.Exists(folder))
            return files;
        string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)))!;
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            files[Path.GetRelativePath(parent, file).Replace('\\', '/')] = File.ReadAllBytes(file);
        return files;
    }

    /// <summary>
    /// The unified diff from one state of the files to another, file by file in path order: an added file from
    /// <c>/dev/null</c>, a deleted one to it, an empty file added or deleted and a file that is not UTF-8 text each as
    /// one line saying so. Empty when nothing changed.
    /// </summary>
    /// <param name="before">The files when the call started (<see cref="Read"/>).</param>
    /// <param name="after">The files when it ended.</param>
    public static string Diff(IReadOnlyDictionary<string, byte[]> before, IReadOnlyDictionary<string, byte[]> after)
    {
        var text = new StringBuilder();
        foreach (string path in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            byte[]? old = before.GetValueOrDefault(path), now = after.GetValueOrDefault(path);
            if (old is not null && now is not null && old.AsSpan().SequenceEqual(now))
                continue;
            string from = old is null ? "/dev/null" : "a/" + path, to = now is null ? "/dev/null" : "b/" + path;
            if (Text(old) is not { } oldText || Text(now) is not { } newText)
            {
                text.Append($"Binary files {from} and {to} differ\n");
                continue;
            }
            // An empty file added or deleted has no line to show, so it gets a line of its own instead of a bare header.
            if (oldText == newText)
            {
                text.Append(old is null ? $"Empty file {to} added\n" : $"Empty file {from} deleted\n");
                continue;
            }
            text.Append($"--- {from}\n+++ {to}\n");
            Hunks(Lines(oldText), Lines(newText), text);
        }
        return text.ToString();
    }

    /// <summary>A file's bytes as text: empty for a file that is not there, null when they are not UTF-8 or hold a NUL.</summary>
    /// <param name="bytes">The bytes, or null for no file.</param>
    static string? Text(byte[]? bytes)
    {
        if (bytes is null)
            return "";
        if (bytes.AsSpan().Contains((byte)0))
            return null;
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>A text's lines, each with its line end (<c>\n</c>, with any <c>\r</c> before it), so a last line with no line end differs from one with.</summary>
    /// <param name="text">The text.</param>
    static List<string> Lines(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
            if (text[i] == '\n')
            {
                lines.Add(text[start..(i + 1)]);
                start = i + 1;
            }
        if (start < text.Length)
            lines.Add(text[start..]);
        return lines;
    }

    /// <summary>
    /// The edit from one list of lines to another, line by line: <c>' '</c> kept, <c>'-'</c> removed, <c>'+'</c> added.
    /// The common start and end are kept; the middle between them is compared by longest common subsequence, or, past
    /// <see cref="MaxCells"/>, removed and added whole.
    /// </summary>
    /// <param name="a">The lines before.</param>
    /// <param name="b">The lines after.</param>
    static List<(char Kind, string Line)> Edit(List<string> a, List<string> b)
    {
        int head = 0;
        while (head < a.Count && head < b.Count && a[head] == b[head])
            head++;
        int tail = 0;
        while (tail < a.Count - head && tail < b.Count - head && a[^(tail + 1)] == b[^(tail + 1)])
            tail++;
        var ops = new List<(char, string)>();
        ops.AddRange(a.Take(head).Select(l => (' ', l)));
        int n = a.Count - head - tail, m = b.Count - head - tail;
        if ((long)n * m > MaxCells)
        {
            ops.AddRange(a.Skip(head).Take(n).Select(l => ('-', l)));
            ops.AddRange(b.Skip(head).Take(m).Select(l => ('+', l)));
        }
        else
        {
            // lcs[i, j]: the longest common subsequence of the middle's a[i..] and b[j..].
            var lcs = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    lcs[i, j] = a[head + i] == b[head + j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            int x = 0, y = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && a[head + x] == b[head + y])
                {
                    ops.Add((' ', a[head + x]));
                    x++;
                    y++;
                }
                // On a tie the removed line comes first, as diff -u shows a changed line.
                else if (x < n && (y == m || lcs[x + 1, y] >= lcs[x, y + 1]))
                    ops.Add(('-', a[head + x++]));
                else
                    ops.Add(('+', b[head + y++]));
            }
        }
        ops.AddRange(a.Skip(a.Count - tail).Select(l => (' ', l)));
        return ops;
    }

    /// <summary>Appends the hunks of one file's diff: each run of changes with up to <see cref="Context"/> kept lines around it, runs closer than twice that joined.</summary>
    /// <param name="a">The lines before.</param>
    /// <param name="b">The lines after.</param>
    /// <param name="text">Where to append.</param>
    static void Hunks(List<string> a, List<string> b, StringBuilder text)
    {
        var ops = Edit(a, b);
        var changed = Enumerable.Range(0, ops.Count).Where(i => ops[i].Kind != ' ').ToList();
        int c = 0;
        while (c < changed.Count)
        {
            int last = c;
            while (last + 1 < changed.Count && changed[last + 1] - changed[last] <= 2 * Context + 1)
                last++;
            int start = Math.Max(0, changed[c] - Context), end = Math.Min(ops.Count, changed[last] + Context + 1);
            int oldBefore = ops.Take(start).Count(o => o.Kind != '+'), newBefore = ops.Take(start).Count(o => o.Kind != '-');
            var hunk = ops.Skip(start).Take(end - start).ToList();
            int oldCount = hunk.Count(o => o.Kind != '+'), newCount = hunk.Count(o => o.Kind != '-');
            text.Append($"@@ -{Range(oldBefore, oldCount)} +{Range(newBefore, newCount)} @@\n");
            foreach (var (kind, line) in hunk)
            {
                text.Append(kind).Append(line.EndsWith('\n') ? line : line + "\n");
                if (!line.EndsWith('\n'))
                    text.Append("\\ No newline at end of file\n");
            }
            c = last + 1;
        }
    }

    /// <summary>A hunk's range as <c>diff -u</c> writes it: the first line and the count, the count left out when it is 1, and the line before when it is 0.</summary>
    /// <param name="before">The lines before the hunk.</param>
    /// <param name="count">The hunk's lines.</param>
    static string Range(int before, int count) => count switch
    {
        0 => $"{before},0",
        1 => $"{before + 1}",
        _ => $"{before + 1},{count}",
    };
}
