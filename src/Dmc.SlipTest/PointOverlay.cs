namespace Dmc.SlipTest;

/// <summary>
/// An arm's overlay in fork mode (spec 050 plan R7): a folder with one <c>&lt;point id&gt;/</c> tree for each fork point,
/// laid over the copy after its <c>adventures/</c> is restored to the point, so an arm can play from campaign files a
/// migration changed (the treatment's <c>game-state.json</c>) while the restore still comes from play's file history.
/// A tree's files go to the same paths under the copy, all under <c>adventures/</c>; its <see cref="RemoveFile"/> names
/// the files the overlay takes away (the <c>game-state.md</c> a migration removes), one path a line.
/// </summary>
internal static class PointOverlay
{
    /// <summary>The file of a point's tree that lists the paths to remove; it is not laid over the copy.</summary>
    public const string RemoveFile = ".remove";

    /// <summary>The one folder of the copy an overlay may change.</summary>
    const string Adventures = "adventures";

    /// <summary>The files of a point's tree, each with its path relative to the tree with <c>/</c>, the remove list included.</summary>
    /// <param name="tree">The point's tree.</param>
    public static IEnumerable<(string Full, string Relative)> Files(string tree) =>
        Directory.EnumerateFiles(tree, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(f => (f, Path.GetRelativePath(tree, f).Replace('\\', '/')));

    /// <summary>The paths a point's tree removes, from its <see cref="RemoveFile"/>; blank lines and <c>#</c> lines skipped.</summary>
    /// <param name="tree">The point's tree.</param>
    public static List<string> Removed(string tree)
    {
        string list = Path.Combine(tree, RemoveFile);
        return File.Exists(list)
            ? [.. File.ReadAllLines(list).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).Select(l => l.Replace('\\', '/'))]
            : [];
    }

    /// <summary>
    /// Checks an arm's overlay before any run: a tree for every point, and every file and removed path under
    /// <c>adventures/</c>, relative and with no <c>..</c>.
    /// </summary>
    /// <param name="arm">The arm's name, for the message.</param>
    /// <param name="folder">The overlay folder.</param>
    /// <param name="points">The fork points.</param>
    /// <exception cref="SlipTestException">A point has no tree, or a path leaves <c>adventures/</c>.</exception>
    public static void Check(string arm, string folder, IReadOnlyList<ForkPoint> points)
    {
        foreach (var point in points)
        {
            string tree = Path.Combine(folder, point.Id);
            if (!Directory.Exists(tree))
                throw new SlipTestException($"trial.json: overlay of arm {arm}: no {point.Id}/ in {folder}");
            var paths = Files(tree).Select(f => f.Relative).Where(r => r != RemoveFile).Concat(Removed(tree));
            if (paths.FirstOrDefault(p => !Safe(p)) is { } bad)
                throw new SlipTestException($"trial.json: overlay of arm {arm}: {point.Id}/{bad} is not under adventures/");
        }
    }

    /// <summary>True when a relative path stays under <c>adventures/</c>: not rooted, no <c>..</c> or <c>.</c> part.</summary>
    /// <param name="relative">The path, with <c>/</c>.</param>
    static bool Safe(string relative)
    {
        if (Path.IsPathRooted(relative) || relative.Contains(':', StringComparison.Ordinal))
            return false;
        string[] parts = relative.Split('/');
        return parts.Length > 1 && parts[0] == Adventures && parts.All(p => p.Length > 0 && p is not ("." or ".."));
    }

    /// <summary>Lays a point's tree over the copy: each file copied to its path, then each removed path deleted.</summary>
    /// <param name="tree">The point's tree, already checked (<see cref="Check"/>).</param>
    /// <param name="copy">The copy folder.</param>
    public static void Lay(string tree, string copy)
    {
        foreach (var (full, relative) in Files(tree))
        {
            if (relative == RemoveFile)
                continue;
            string target = Path.Combine(copy, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(full, target, overwrite: true);
        }
        foreach (string relative in Removed(tree))
        {
            string target = Path.Combine(copy, relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(target))
                File.Delete(target);
        }
    }
}
