using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// <c>dmc campaign sequel NAME --place FILE</c> (plan 357, issue #198, option A): copies the lines a part of a sequel's import
/// names into the digest, word for word from the closing backup, so the part writes one short line per source line or range
/// instead of retyping it. FILE, relative to the sequel's folder (<c>import/part-&lt;N&gt;.tsv</c>), holds one tab-separated
/// placement a line: <c>&lt;path&gt;:&lt;n&gt;[-&lt;m&gt;]</c> (an accounted source of the closed campaign, in the closing
/// backup's line numbers) or <c>text</c>; then a kind (<c>people</c>, <c>places</c>, <c>factions</c>, <c>items</c>,
/// <c>world</c>, <c>secrets</c>) and the subject's heading; for <c>text</c>, the line to write; and, for <c>secrets</c> only,
/// the outcome, written after the line as <c> Outcome: &lt;o&gt;</c>. Three more kinds write to the sequel's own files
/// (<see cref="LivePlacement"/>, plan 399). Blank lines and lines starting with <c>#</c> are skipped.
/// </summary>
/// <remarks>
/// Every line is checked first; a bad one is refused with its reason and nothing is written. Then each unit goes at the end
/// of its subject's <c>## </c> section, found case-blind in the kind's files, or in a new section at the end of the kind's
/// last file; a unit the section already holds (<see cref="SequelDigest.Holds"/>) is skipped, so a rerun changes nothing.
/// A section that would take its file past <see cref="Budgets.NearCapTokens"/> moves, whole, to the kind's last file or a new
/// one, so files keep whole subjects; a section over the cap alone keeps a file to itself, and <c>--check</c>'s
/// <c>too large:</c> line sends it back to DMC. It only adds and moves sections: it never changes or removes a line.
/// </remarks>
internal static partial class SequelPlacement
{
    /// <summary>The kinds a placement may name: the subject kinds, the secrets, then the kinds of the sequel's own files.</summary>
    public static readonly string[] PlaceKinds = [.. SequelDigest.Kinds, Secrets, .. LivePlacement.Kinds];

    /// <summary>The secrets' kind, whose lines carry an outcome.</summary>
    const string Secrets = "secrets";

    /// <summary>The address of a line DMC writes itself.</summary>
    const string TextAddress = "text";

    /// <summary>What goes between a secret and its outcome.</summary>
    const string OutcomeLabel = " Outcome: ";

    /// <summary>How many refusals, or new and moved subjects, are printed.</summary>
    const int Cap = 40;

    /// <summary>A source address; group 1 is the path, 2 the first line, 3 the last line of a range.</summary>
    [GeneratedRegex(@"^(.+):(\d+)(?:-(\d+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Address { get; }

    /// <summary>A run of whitespace.</summary>
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace { get; }

    /// <summary>One line to place.</summary>
    /// <param name="Written">The line as it is written: <c>- &lt;unit&gt;</c>, with the outcome for a secret, or <c>### &lt;unit&gt;</c> for a heading.</param>
    /// <param name="Unit">The unit it places: a section that holds it (<see cref="SequelDigest.Holds"/>), or holds the written line, skips it.</param>
    /// <param name="Copied">True for a unit copied from a source, false for a <c>text</c> line.</param>
    /// <param name="Heading">True for a heading copied in a range, written <c>### </c>.</param>
    sealed record PlacedLine(string Written, string Unit, bool Copied, bool Heading = false)
    {
        /// <summary>The written line as a unit, as the digest's check reads it.</summary>
        public string WrittenUnit { get; } = ContentUnits.Normalise(Written)!;
    }

    /// <summary>One line of the placement file, checked.</summary>
    /// <param name="Kind">The kind.</param>
    /// <param name="Heading">The subject's heading, its whitespace collapsed.</param>
    /// <param name="Lines">The lines it places, in order.</param>
    sealed record Placement(string Kind, string Heading, List<PlacedLine> Lines);

    /// <summary>A <c>## </c> section of a digest file: its heading line and the lines under it.</summary>
    sealed class Section
    {
        /// <summary>The heading line as written.</summary>
        public required string HeadingLine { get; init; }

        /// <summary>The heading's text, without <c>## </c>.</summary>
        public string Heading => HeadingLine[3..].Trim();

        /// <summary>The lines under the heading, up to the next section.</summary>
        public required List<string> Body { get; init; }

        /// <summary>The file it was in before this run; null for a section this run made.</summary>
        public string? Origin { get; init; }

        /// <summary>The normalised units of its lines, comments left out, for the skip test.</summary>
        public HashSet<string> Units { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>One file of a kind: what is above its first section, and its sections.</summary>
    sealed class KindFile
    {
        /// <summary>The file's name, <c>people.md</c> or <c>people-N.md</c>.</summary>
        public required string Name { get; init; }

        /// <summary>Its number: 1 for <c>people.md</c>, N for <c>people-N.md</c>.</summary>
        public required int Number { get; init; }

        /// <summary>The lines above its first <c>## </c> heading, kept as they are.</summary>
        public required List<string> Top { get; init; }

        /// <summary>Its sections, in order.</summary>
        public List<Section> Sections { get; } = [];

        /// <summary>True when this run changed it, so it is written.</summary>
        public bool Changed { get; set; }

        /// <summary>The file's text as it is written: LF line ends, a blank line before each section.</summary>
        public string Render()
        {
            var lines = new List<string>(TrimBlankEnd(Top));
            foreach (var section in Sections)
            {
                if (lines.Count > 0)
                    lines.Add("");
                lines.Add(section.HeadingLine);
                lines.AddRange(TrimBlankEnd(section.Body));
            }
            return string.Join('\n', lines) + "\n";
        }

        /// <summary>What one Read of the file costs, as <c>--check</c> measures it.</summary>
        public long Tokens() => Measurement.ReadCost(Render().Length, 1);
    }

    /// <summary>
    /// Runs <c>--place</c>: checks every line of the file, then places them and writes the files that changed. A file whose
    /// lines all copy from a digest into the sequel's own files needs no closing backup, so an open campaign can take them.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequel">The sequel's name.</param>
    /// <param name="file">The placement file, relative to the sequel's folder.</param>
    /// <returns>The lines to print, and null when the file was placed or the refusal's summary (<c>N lines</c>) when nothing was written.</returns>
    /// <exception cref="DmcException">A refusal of <see cref="SequelDigest.Open"/>; the digest has no index; the file is missing.</exception>
    public static (List<string> Lines, string? Failure) Place(string root, string sequel, string file)
    {
        string adventures = Path.Combine(root, "adventures");
        string name = CampaignExporter.FindCampaign(adventures, sequel);
        string folder = Path.Combine(adventures, name);
        string path = Path.Combine(folder, file);
        string? text = File.Exists(path) ? SequelDigest.Text(File.ReadAllBytes(path)) : null;
        ClosedSource? source = null;
        if (text is null || !Lines(text).Any() || !Lines(text).All(l => LivePlacement.IsFromDigest(l.Text)))
        {
            source = SequelDigest.Open(root, sequel);
            if (!File.Exists(Path.Combine(source.DigestFolder, SequelDigest.IndexFile)))
                throw new DmcException($"{source.DigestLabel}{SequelDigest.IndexFile} is missing (dmc campaign sequel {source.Sequel} --start writes it)");
        }
        ClosedCampaign.Refuse(root, folder);
        if (text is null)
            throw new DmcException($"no placement file {file} in adventures/{name}/");

        var live = new LivePlacement(root, name, folder, source);
        var (placements, refusals) = Read(source, live, text);
        if (refusals.Count == 0)
            refusals = live.Prepare();
        if (refusals.Count > 0)
        {
            var lines = refusals.Take(Cap).ToList();
            if (refusals.Count > Cap)
                lines.Add(string.Create(CultureInfo.InvariantCulture, $"(+{refusals.Count - Cap} more)"));
            return (lines, refusals.Count == 1 ? "1 line" : string.Create(CultureInfo.InvariantCulture, $"{refusals.Count} lines"));
        }
        return ([.. placements.Count > 0 || live.IsEmpty ? Apply(source!, placements) : [], .. live.Write()], null);
    }

    /// <summary>The lines of a placement file that name something to place, with their numbers: not a blank one, nor one that opens with <c>#</c>.</summary>
    /// <param name="text">The file's text.</param>
    static IEnumerable<(int Number, string Text)> Lines(string text) =>
        text.Split('\n').Select((l, i) => (Number: i + 1, Text: l.TrimEnd('\r'))).Where(l => l.Text.Trim().Length > 0 && !l.Text.StartsWith('#'));

    /// <summary>An address of the placement file, <c>path:N</c> or <c>path:N-M</c>, its slashes forward; null when it is none.</summary>
    /// <param name="address">The first column.</param>
    internal static (string Path, int From, int To)? ReadAddress(string address)
    {
        var match = Address.Match(address);
        return match.Success
            && int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int from)
            && int.TryParse(match.Groups[3].Success ? match.Groups[3].Value : match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int to)
            ? (match.Groups[1].Value.Replace('\\', '/'), from, to) : null;
    }

    /// <summary>Reads and checks the placement file: each placement, or each line's refusal.</summary>
    /// <param name="source">The closed campaign; null when every line copies from a digest into the sequel's own files.</param>
    /// <param name="live">Takes the lines for the sequel's own files.</param>
    /// <param name="text">The file's text.</param>
    static (List<Placement> Placements, List<string> Refusals) Read(ClosedSource? source, LivePlacement live, string text)
    {
        var sources = source is null ? [] : SequelDigest.Sources(source.Files).ToHashSet(StringComparer.Ordinal);
        var cache = new Dictionary<string, (List<(int Line, string Unit, bool Heading)> Units, int Lines)>(StringComparer.Ordinal);
        var placements = new List<Placement>();
        var refusals = new List<string>();
        foreach (var (number, line) in Lines(text))
        {
            if (Check(number, line, source, live, sources, cache, out var placement) is { } reason)
                refusals.Add(string.Create(CultureInfo.InvariantCulture, $"refused: line {number}: {reason}"));
            else if (placement is not null)
                placements.Add(placement);
        }
        return (placements, refusals);
    }

    /// <summary>Checks one line of the placement file and reads its units.</summary>
    /// <param name="number">The line's number.</param>
    /// <param name="line">The line, without its line end.</param>
    /// <param name="source">The closed campaign; null when no line needs it.</param>
    /// <param name="live">Takes a line for the sequel's own files.</param>
    /// <param name="sources">Its accounted sources.</param>
    /// <param name="cache">Each source's units and line count, read once.</param>
    /// <param name="placement">The placement, when the line is good; null for a line <paramref name="live"/> took.</param>
    /// <returns>Null for a good line, else the reason it is refused.</returns>
    static string? Check(int number, string line, ClosedSource? source, LivePlacement live, HashSet<string> sources,
        Dictionary<string, (List<(int Line, string Unit, bool Heading)> Units, int Lines)> cache, out Placement? placement)
    {
        placement = null;
        // Empty columns at the end, as a spreadsheet's trailing tab leaves, are no columns.
        var split = line.Split('\t').ToList();
        while (split.Count > 3 && split[^1].Trim().Length == 0)
            split.RemoveAt(split.Count - 1);
        string[] columns = [.. split];
        if (columns.Length < 3)
            return "give an address or text, a kind and a heading, separated by tabs";
        string address = columns[0].Trim();
        string kind = columns[1].Trim();
        string heading = Whitespace.Replace(columns[2], " ").Trim();
        bool isText = address == TextAddress;
        int outcomeAt = isText ? 4 : 3;
        if (!PlaceKinds.Contains(kind))
            return $"{(kind.Length == 0 ? "no kind" : kind + " is not a kind")} (give {string.Join(", ", PlaceKinds)})";
        if (heading.Length == 0)
            return "no heading";
        if (heading.StartsWith('#'))
            return "give the heading without its #";
        if (LivePlacement.Kinds.Contains(kind))
            return columns.Length > 4 ? "too many columns" : live.Read(number, address, kind, heading, columns.Length > 3 ? columns[3] : null);
        if (isText && (columns.Length < 4 || ContentUnits.Normalise(columns[3]) is null))
            return "no text to write";
        if (columns.Length > outcomeAt + 1)
            return "too many columns";
        string? outcome = columns.Length > outcomeAt ? Whitespace.Replace(columns[outcomeAt], " ").Trim() : null;
        if (kind == Secrets && string.IsNullOrEmpty(outcome))
            return "a secret needs its outcome in the last column (revealed sN, never revealed, abandoned)";
        if (kind != Secrets && outcome is not null)
            return "only a secret takes an outcome";
        string tail = outcome is null ? "" : OutcomeLabel + outcome;

        if (isText)
        {
            string unit = ContentUnits.Normalise(columns[3])!;
            placement = new Placement(kind, heading, [new PlacedLine("- " + unit + tail, unit, false)]);
            return null;
        }

        var match = Address.Match(address);
        if (!match.Success)
            return $"not an address: {address} (give path:N, path:N-M or text)";
        string path = match.Groups[1].Value.Replace('\\', '/');
        if (!sources.Contains(path))
            return $"{path} is not an accounted file of {source!.Name}";
        if (!int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int from)
            || !int.TryParse(match.Groups[3].Success ? match.Groups[3].Value : match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int to))
            return $"{address}: no such line";
        if (!cache.TryGetValue(path, out var read))
        {
            string text = SequelDigest.Text(source!.Files[path]);
            read = (SequelDigest.SourceUnits(path, text), text.TrimEnd('\n').Split('\n').Length);
            cache[path] = read;
        }
        if (from < 1)
            return $"{address}: lines start at 1";
        if (to < from)
            return $"{address}: the range runs backwards";
        if (to > read.Lines)
            return string.Create(CultureInfo.InvariantCulture, $"{address}: past the end of {path} ({read.Lines} lines)");
        var units = read.Units.Where(u => u.Line >= from && u.Line <= to).ToList();
        bool range = match.Groups[3].Success;
        if (units.Count == 0)
            return range ? $"{address}: no line to copy in the range" : $"{address}: no line to copy there";
        if (!range && units.Any(u => u.Heading))
            return $"{address} is a heading: copy it in a range with its lines, or account it";
        if (kind == Secrets && units.FirstOrDefault(u => !u.Heading && u.Unit.Length < CampaignVerifier.ContainedFloor) is { Unit: { } shortOne })
            return $"{address}: a secret under {CampaignVerifier.ContainedFloor} characters is not found once its outcome follows (\"{shortOne}\"): place it as text and account it merged";
        placement = new Placement(kind, heading,
            [.. units.Select(u => new PlacedLine(u.Heading ? "### " + u.Unit : "- " + u.Unit + tail, u.Unit, true, u.Heading))]);
        return null;
    }

    /// <summary>Places every unit, moves sections for size, writes the files that changed, and returns the lines to print.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="placements">The checked placements, in the file's order.</param>
    static List<string> Apply(ClosedSource source, List<Placement> placements)
    {
        var kinds = new Dictionary<string, List<KindFile>>(StringComparer.Ordinal);
        int copied = 0, written = 0, skipped = 0;
        foreach (var placement in placements)
        {
            if (!kinds.TryGetValue(placement.Kind, out var files))
                kinds[placement.Kind] = files = Load(source.DigestFolder, placement.Kind);
            var (file, section) = Find(files, placement.Heading) ?? NewSection(source, files, placement);
            for (int i = 0; i < placement.Lines.Count; i++)
            {
                var line = placement.Lines[i];
                // A range's heading is skipped only when its lines are too, so lines written are never left under
                // another heading that happens to come last in the section.
                var group = line.Heading ? placement.Lines.Skip(i + 1).TakeWhile(l => !l.Heading).ToList() : [];
                if (Held(section, line) && group.All(l => Held(section, l)))
                {
                    skipped++;
                    continue;
                }
                // At the end of the section's lines, its blank lines after them dropped; a blank line under a bare heading.
                int end = section.Body.FindLastIndex(l => l.Trim().Length > 0);
                section.Body.RemoveRange(end + 1, section.Body.Count - end - 1);
                if (end < 0)
                    section.Body.Add("");
                section.Body.Add(line.Written);
                section.Units.Add(line.WrittenUnit);
                file.Changed = true;
                if (line.Copied)
                    copied++;
                else
                    written++;
                file = Fit(source, placement.Kind, files, file, section);
            }
        }

        foreach (var file in kinds.Values.SelectMany(f => f).Where(f => f.Changed))
            File.WriteAllBytes(Path.Combine(source.DigestFolder, file.Name), new UTF8Encoding(false).GetBytes(file.Render()));

        var lines = new List<string>
        {
            string.Create(CultureInfo.InvariantCulture,
                $"placed {source.DigestLabel}: {copied + written + skipped} lines ({copied} copied, {written} written, {skipped} already there)"),
        };
        var notes = new List<string>();
        foreach (var file in kinds.Values.SelectMany(f => f))
        {
            foreach (var section in file.Sections)
            {
                if (section.Origin is null)
                    notes.Add($"new: {file.Name}: {section.Heading}");
                else if (section.Origin != file.Name)
                    notes.Add($"moved: {section.Origin} to {file.Name}: {section.Heading}");
            }
        }
        lines.AddRange(notes.Take(Cap));
        if (notes.Count > Cap)
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"(+{notes.Count - Cap} more)"));
        return lines;
    }

    /// <summary>True when a section already holds a line: its written form, or its unit as <see cref="SequelDigest.Holds"/> tests a copy.</summary>
    /// <param name="section">The subject's section.</param>
    /// <param name="line">The line to place.</param>
    static bool Held(Section section, PlacedLine line) =>
        section.Units.Contains(line.WrittenUnit) || section.Units.Any(u => SequelDigest.Holds(u, line.Unit));

    /// <summary>The section of a subject in a kind's files, its heading compared ignoring case; the first when there are two.</summary>
    /// <param name="files">The kind's files, by number.</param>
    /// <param name="heading">The subject's heading.</param>
    static (KindFile File, Section Section)? Find(List<KindFile> files, string heading)
    {
        foreach (var file in files)
            foreach (var section in file.Sections)
                if (section.Heading.Equals(heading, StringComparison.OrdinalIgnoreCase))
                    return (file, section);
        return null;
    }

    /// <summary>Adds a subject's section at the end of its kind's last file, making the kind's first file when it has none.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="files">The kind's files, by number.</param>
    /// <param name="placement">The placement that names the subject.</param>
    static (KindFile File, Section Section) NewSection(ClosedSource source, List<KindFile> files, Placement placement)
    {
        if (files.Count == 0)
            files.Add(NewFile(source, placement.Kind, 1));
        var file = files[^1];
        var section = new Section { HeadingLine = "## " + placement.Heading, Body = [""] };
        file.Sections.Add(section);
        file.Changed = true;
        return (file, section);
    }

    /// <summary>
    /// Keeps a file under the cap after a line went into one of its sections: when the file is past
    /// <see cref="Budgets.NearCapTokens"/> and holds other sections, that section moves, whole, to the end of the kind's last
    /// file if it fits there, else to a new file. A section alone in its file stays, however large.
    /// </summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="files">The kind's files, by number.</param>
    /// <param name="file">The file the section is in.</param>
    /// <param name="section">The section that grew.</param>
    /// <returns>The file the section is in afterwards.</returns>
    static KindFile Fit(ClosedSource source, string kind, List<KindFile> files, KindFile file, Section section)
    {
        if (file.Sections.Count < 2 || file.Tokens() <= Budgets.NearCapTokens)
            return file;
        file.Sections.Remove(section);
        var last = files[^1];
        if (last != file)
        {
            last.Sections.Add(section);
            if (last.Tokens() <= Budgets.NearCapTokens)
            {
                last.Changed = true;
                return last;
            }
            last.Sections.Remove(section);
        }
        var added = NewFile(source, kind, files[^1].Number + 1);
        added.Sections.Add(section);
        added.Changed = true;
        files.Add(added);
        return added;
    }

    /// <summary>A new, empty file of a kind, opening <c># &lt;Kind&gt; of &lt;closed&gt;</c>.</summary>
    /// <param name="source">The closed campaign.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="number">Its number: 1 for <c>people.md</c>.</param>
    static KindFile NewFile(ClosedSource source, string kind, int number) => new()
    {
        Name = number == 1 ? kind + ".md" : string.Create(CultureInfo.InvariantCulture, $"{kind}-{number}.md"),
        Number = number,
        Top = [$"# {char.ToUpperInvariant(kind[0])}{kind[1..]} of {source.Name}"],
        Changed = true,
    };

    /// <summary>
    /// Reads a kind's files from the digest's folder, by number (<c>people.md</c>, <c>people-2.md</c>, ... <c>people-10.md</c>):
    /// each file's top and its <c>## </c> sections, a heading inside a comment being no section, as <c>--check</c> reads them.
    /// </summary>
    /// <param name="folder">The digest's folder.</param>
    /// <param name="kind">The kind.</param>
    static List<KindFile> Load(string folder, string kind)
    {
        var files = new List<KindFile>();
        if (!Directory.Exists(folder))
            return files;
        foreach (var info in new DirectoryInfo(folder).EnumerateFiles("*.md"))
        {
            if (NumberOf(info.Name, kind) is not { } number)
                continue;
            string text = SequelDigest.Text(File.ReadAllBytes(info.FullName));
            // A comment keeps its line breaks when stripped, so the two have the same lines; the empty one after a final
            // line end is dropped from both by the raw text, since a file can end inside a comment's last line.
            var raw = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            var visible = ContentUnits.StripComments(text).Split('\n').Select(l => l.TrimEnd('\r')).ToList();
            if (raw[^1].Length == 0)
            {
                raw.RemoveAt(raw.Count - 1);
                visible.RemoveAt(visible.Count - 1);
            }
            var file = new KindFile { Name = info.Name, Number = number, Top = [] };
            Section? current = null;
            for (int i = 0; i < raw.Count; i++)
            {
                if (Measurement.IsSectionHeading(visible[i]))
                {
                    current = new Section { HeadingLine = raw[i], Body = [], Origin = info.Name };
                    file.Sections.Add(current);
                    continue;
                }
                (current?.Body ?? file.Top).Add(raw[i]);
                if (current is not null && ContentUnits.Normalise(visible[i]) is { } unit)
                    current.Units.Add(unit);
            }
            files.Add(file);
        }
        return [.. files.OrderBy(f => f.Number).ThenBy(f => f.Name, StringComparer.Ordinal)];
    }

    /// <summary>A kind's file's number: 1 for <c>people.md</c>, N for <c>people-N.md</c>; null for a file of another kind or name.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="kind">The kind.</param>
    static int? NumberOf(string name, string kind)
    {
        if (name == kind + ".md")
            return 1;
        if (!name.StartsWith(kind + "-", StringComparison.Ordinal) || !name.EndsWith(".md", StringComparison.Ordinal))
            return null;
        string digits = name[(kind.Length + 1)..^3];
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
    }

    /// <summary>Lines without the blank lines at their end.</summary>
    /// <param name="lines">The lines.</param>
    static IEnumerable<string> TrimBlankEnd(List<string> lines)
    {
        int end = lines.Count;
        while (end > 0 && lines[end - 1].Trim().Length == 0)
            end--;
        return lines.Take(end);
    }
}
