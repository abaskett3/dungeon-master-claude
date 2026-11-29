using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Retrieval;

/// <summary>
/// <c>dmc lookup</c>'s work: find one heading in a source and return its section exactly, or the list of headings that
/// match, or the line saying the section is too large to print (research R7 to R9; contracts/dmc-lookup.md). Reads
/// only; returns the lines to print, and throws <see cref="DmcException"/> for a failure.
/// </summary>
internal static partial class Lookup
{
    /// <summary>The most matches a list shows before <c>(+N more)</c>.</summary>
    const int MatchesListed = 8;

    /// <summary>The most nearby headings a "no heading" failure names.</summary>
    const int NearestListed = 5;

    /// <summary>The most pages the PDF rules path names.</summary>
    const int PagesListed = 10;

    /// <summary>Looks a heading up in a source.</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="sourceArgument">The <c>SOURCE</c> argument as typed.</param>
    /// <param name="heading">The heading's words.</param>
    /// <returns>The lines to print.</returns>
    /// <exception cref="DmcException">No heading matched, the source is not one, or a file cannot be read.</exception>
    public static List<string> Run(string dmcFolder, string sourceArgument, string heading)
    {
        var source = LookupSource.Resolve(dmcFolder, sourceArgument);
        var files = source.Files();
        // A rules reference with no markdown of its own (a PDF, or text) is reached through its index and pages.
        if (source.Kind == SourceKind.Rules && files.Count == 0)
            return PdfRules(dmcFolder, source, heading);

        var candidates = new List<(MarkdownFile File, int Index)>();
        foreach (string relative in files)
        {
            var file = Read(dmcFolder, Path.Combine(source.Folder, relative));
            for (int i = 0; i < file.Headings.Count; i++)
                candidates.Add((file, i));
        }
        // A campaign's sheets held in records (spec 036 T036): each print with its sources, under the sheet's path in
        // character-sheets/, so a person's title and sections are found as a Markdown sheet's are.
        var loaded = source.Kind == SourceKind.Campaign && source.File is null ? PersonRecords.RecordFiles.Read(source.Folder) : null;
        if (loaded is not null)
            foreach (var printed in PersonRecords.RecordSheet.Printed(source.Folder, loaded))
            {
                var file = MarkdownFile.FromText(Path.Combine(source.Folder, "character-sheets", printed.File),
                    string.Concat(PersonRecords.RecordSheet.Print(printed.Record!, sources: true).Select(l => l + "\n")));
                for (int i = 0; i < file.Headings.Count; i++)
                    candidates.Add((file, i));
            }
        // And the archives and the minor table held in records (T048), the same way.
        if (loaded is not null)
            foreach (var other in PersonRecords.RecordArchives.Printed(source.Folder, loaded))
            {
                var file = MarkdownFile.FromText(Path.Combine(source.Folder, "character-sheets", other.File), string.Concat(other.Sourced.Select(l => l + "\n")));
                for (int i = 0; i < file.Headings.Count; i++)
                    candidates.Add((file, i));
            }

        var matches = Exact(candidates, heading);
        // Markdown beside a rules PDF (house rules, say) wins only with an exact heading; otherwise the PDF's index and
        // pages come first, and only when they hold nothing do the markdown's looser matches and nearest headings follow.
        if (matches.Count == 0 && source.Kind == SourceKind.Rules && source.File is null && source.HasPdf)
        {
            try
            {
                return PdfRules(dmcFolder, source, heading);
            }
            catch (DmcException)
            {
                // Nothing in the PDF: fall through to the markdown.
            }
        }
        if (matches.Count == 0)
            matches = Loose(candidates, heading);

        if (matches.Count == 1)
            return Section(dmcFolder, matches[0].File, matches[0].Index);
        if (matches.Count > 1)
        {
            var lines = matches.Take(MatchesListed)
                .Select(m => $"{Shown(dmcFolder, m.File.Path)}:{m.File.Headings[m.Index].Line}: {m.File.Lines[m.File.Headings[m.Index].Line - 1].Trim()}")
                .ToList();
            if (matches.Count > MatchesListed)
                lines.Add($"(+{matches.Count - MatchesListed} more)");
            return lines;
        }

        var nearest = Nearest(candidates, heading);
        string near = nearest.Count > 0 ? $" (nearest: {string.Join("; ", nearest)})" : "";
        throw new DmcException($"no heading \"{heading}\" in {sourceArgument}{near}");
    }

    /// <summary>
    /// The headings of one file that a heading's words find, by the matcher <c>dmc lookup</c> uses (exact, then every
    /// word), and, when none does, the nearest headings its failure would name. <c>dmc size</c> resolves a module
    /// campaign's pointer with it, so that what it measures is what the resume's lookup prints (spec 012 research R8).
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="heading">The heading's words.</param>
    /// <returns>The indexes of the matching headings in <see cref="MarkdownFile.Headings"/>, and the nearest headings' texts when there is none.</returns>
    internal static (List<int> Matches, List<string> Nearest) FindSection(MarkdownFile file, string heading)
    {
        var candidates = Enumerable.Range(0, file.Headings.Count).Select(i => (file, i)).ToList();
        var matches = Exact(candidates, heading);
        if (matches.Count == 0)
            matches = Loose(candidates, heading);
        return (matches.Select(m => m.Index).ToList(), matches.Count == 0 ? Nearest(candidates, heading) : []);
    }

    /// <summary>The candidates whose heading has the same key as <paramref name="heading"/> (<see cref="MarkdownHeadings.Key"/>).</summary>
    /// <param name="candidates">Every heading searched, as a file and an index into its headings.</param>
    /// <param name="heading">The heading's words.</param>
    static List<(MarkdownFile File, int Index)> Exact(IReadOnlyList<(MarkdownFile File, int Index)> candidates, string heading)
    {
        string key = MarkdownHeadings.Key(heading);
        return candidates.Where(c => key.Length > 0 && MarkdownHeadings.Key(c.File.Headings[c.Index].Text) == key).ToList();
    }

    /// <summary>The candidates whose heading holds every word stem of <paramref name="heading"/>.</summary>
    /// <param name="candidates">Every heading searched, as a file and an index into its headings.</param>
    /// <param name="heading">The heading's words.</param>
    static List<(MarkdownFile File, int Index)> Loose(IReadOnlyList<(MarkdownFile File, int Index)> candidates, string heading)
    {
        var wanted = Words.Stems(heading).ToHashSet(StringComparer.Ordinal);
        return wanted.Count == 0 ? [] : candidates.Where(c => wanted.IsSubsetOf(Words.Stems(c.File.Headings[c.Index].Text))).ToList();
    }

    /// <summary>The texts of the headings sharing the most word stems with <paramref name="heading"/>, at most <see cref="NearestListed"/>, in order.</summary>
    /// <param name="candidates">Every heading searched, as a file and an index into its headings.</param>
    /// <param name="heading">The heading's words.</param>
    static List<string> Nearest(IReadOnlyList<(MarkdownFile File, int Index)> candidates, string heading)
    {
        var wanted = Words.Stems(heading).ToHashSet(StringComparer.Ordinal);
        return candidates
            .Select((c, order) => (Text: c.File.Headings[c.Index].Text, Shared: Words.Stems(c.File.Headings[c.Index].Text).Distinct().Count(wanted.Contains), order))
            .Where(n => n.Shared > 0)
            .OrderByDescending(n => n.Shared).ThenBy(n => n.order)
            .Select(n => n.Text).Distinct(StringComparer.Ordinal).Take(NearestListed).ToList();
    }

    /// <summary>
    /// The section a heading opens, under a header line <c>&lt;file&gt;:&lt;first&gt;-&lt;last&gt;</c>; or, when it is
    /// at the near-cap mark <c>dmc size</c> uses, the one line saying so (FR-007).
    /// </summary>
    /// <param name="dmcFolder">The DMC folder, which paths are shown relative to.</param>
    /// <param name="file">The file.</param>
    /// <param name="index">The heading's index in the file.</param>
    static List<string> Section(string dmcFolder, MarkdownFile file, int index)
    {
        var heading = file.Headings[index];
        int first = heading.Line;
        int last = MarkdownHeadings.SectionEnd(file.Headings, index, file.Lines.Length);
        var body = file.Lines[(first - 1)..last];
        // What one Read of the section costs, in the measure and against the mark dmc size flags with (spec 021 FR-003).
        long tokens = Measurement.ReadCost(file.LineCharacters[(first - 1)..last].Sum(c => (long)c), 1);
        string where = $"{Shown(dmcFolder, file.Path)}:{first}-{last}";
        if (tokens >= Budgets.NearCapTokens || body.Length >= Budgets.NearCapLines)
        {
            string lines = body.Length.ToString("N0", CultureInfo.InvariantCulture);
            return [$"{where}: section {file.Lines[first - 1].Trim()} is {Measurement.FormatTokens(tokens)} tokens, {lines} lines: read it in parts"];
        }
        return [where, .. body];
    }

    /// <summary>
    /// The rules reference kept as a PDF (research R9): the lines of <c>rules/index.md</c> that hold every word of the
    /// request, or, when none does, the pages of the extracted text that hold it as a phrase. Never any page text.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="source">The rules source.</param>
    /// <param name="request">The heading's words.</param>
    /// <exception cref="DmcException">Neither the index nor the pages hold the request.</exception>
    static List<string> PdfRules(string dmcFolder, LookupSource source, string request)
    {
        var wanted = Words.Stems(request).ToHashSet(StringComparer.Ordinal);
        string indexPath = Path.Combine(source.Folder, "index.md");
        if (wanted.Count > 0 && File.Exists(indexPath))
        {
            var index = Read(dmcFolder, indexPath);
            var hits = new List<string>();
            int total = 0;
            for (int i = 0; i < index.Lines.Length; i++)
            {
                string line = index.Visible[i].Trim();
                if (line.Length == 0 || index.Fenced[i] || MarkdownHeadings.Parse(line) is not null || TableSeparator().IsMatch(line))
                    continue;
                if (!wanted.IsSubsetOf(Words.Stems(line)))
                    continue;
                total++;
                if (hits.Count < MatchesListed)
                    hits.Add($"rules/index.md:{i + 1}: {Trim.Around(line, wanted)}");
            }
            if (total > MatchesListed)
                hits.Add($"(+{total - MatchesListed} more)");
            if (hits.Count > 0)
                return hits;
        }

        string phrase = MarkdownHeadings.Key(request);
        string pagesFolder = Path.Combine(source.Folder, "extracted", "text");
        if (phrase.Length > 0 && Directory.Exists(pagesFolder))
        {
            var pages = new List<int>();
            foreach (string page in Directory.EnumerateFiles(pagesFolder, "page-*.txt"))
            {
                var number = PageNumber().Match(Path.GetFileName(page));
                if (!number.Success)
                    continue;
                string text;
                try
                {
                    text = File.ReadAllText(page, Encoding.UTF8);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    throw new DmcException($"cannot read {Shown(dmcFolder, page)}: {e.Message}");
                }
                if ($" {MarkdownHeadings.Key(text)} ".Contains($" {phrase} ", StringComparison.Ordinal))
                    pages.Add(int.Parse(number.Groups[1].Value, CultureInfo.InvariantCulture));
            }
            if (pages.Count > 0)
            {
                pages.Sort();
                string listed = string.Join(", ", pages.Take(PagesListed));
                if (pages.Count > PagesListed)
                    listed += $" (+{pages.Count - PagesListed} more)";
                string pdf = Directory.EnumerateFiles(source.Folder, "*.pdf", SourceFiles.Listing).Select(p => Shown(dmcFolder, p)).Order(StringComparer.Ordinal).FirstOrDefault()
                    ?? "the rules PDF";
                return [$"rules: \"{request}\" is on PDF pages {listed} (read them in {pdf})"];
            }
        }
        throw new DmcException($"rules: no \"{request}\" in rules/index.md or its pages");
    }

    /// <summary>Reads a markdown file, turning a read failure into the one-line failure.</summary>
    /// <param name="dmcFolder">The DMC folder, for the message.</param>
    /// <param name="path">The file.</param>
    /// <exception cref="DmcException">The file cannot be read.</exception>
    static MarkdownFile Read(string dmcFolder, string path)
    {
        try
        {
            return MarkdownFile.Read(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DmcException($"cannot read {Shown(dmcFolder, path)}: {e.Message}");
        }
    }

    /// <summary>A path as output shows it: relative to the DMC folder, with <c>/</c>.</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="path">An absolute path inside it.</param>
    internal static string Shown(string dmcFolder, string path) => Path.GetRelativePath(dmcFolder, path).Replace('\\', '/');

    /// <summary>A markdown table's separator row, such as <c>|---|:---:|</c>.</summary>
    [GeneratedRegex(@"^\|[\s:|\-]+$")]
    private static partial Regex TableSeparator();

    /// <summary>An extracted page's file name, <c>page-NNN.txt</c>; group 1 is the number.</summary>
    [GeneratedRegex(@"^page-(\d+)\.txt$", RegexOptions.IgnoreCase)]
    private static partial Regex PageNumber();
}
