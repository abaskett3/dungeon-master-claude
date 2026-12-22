using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;
using Dmc.Retrieval;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// What a sequel's own files leave out of the campaigns before it (plan 399, issue #405): a pure function over the
/// sequel's records, places and digests that lists each place, person and pair the digests say much about and the files a
/// resume reads say nothing of. <c>dmc campaign sequel NAME --gaps</c> prints the list, <c>--check</c> fails while it holds
/// anything, and migration 020's check reads the same function. DMC fills each with <c>--place</c>
/// (<see cref="SequelPlacement"/>), or settles it in <see cref="SettledPath"/> when the world no longer needs it.
/// </summary>
internal static partial class CarryOver
{
    /// <summary>A place the digests name in <see cref="PlaceSessions"/> sessions or more, with no place record.</summary>
    public const string NoPlace = "no-place";

    /// <summary>A minor row whose <c>met</c> gives a campaign or a scene and nothing that happened.</summary>
    public const string ThinRow = "thin-row";

    /// <summary>A person with a record and one with a row, together on many digest lines, neither one's file naming the other.</summary>
    public const string NoLink = "no-link";

    /// <summary>The kinds of gap, in the order they are listed; <see cref="SettledPath"/> may name only these.</summary>
    public static readonly string[] Kinds = [NoPlace, ThinRow, NoLink];

    /// <summary>The file that names the gaps the world no longer needs filled: <c>kind</c>, <c>names</c> and <c>reason</c>, separated by tabs.</summary>
    public const string SettledPath = SequelDigest.FolderName + "/settled.tsv";

    /// <summary>In how many sessions the digests must cite a place before it needs a record.</summary>
    const int PlaceSessions = 3;

    /// <summary>How many digest lines must name two people before their files must name each other.</summary>
    const int SharedLines = 20;

    /// <summary>The most words a <c>met</c> may hold besides its campaigns and scenes and still say nothing (<c>named only</c>, <c>told of</c>).</summary>
    const int ThinWords = 3;

    /// <summary>The most addresses a gap's line gives.</summary>
    const int Addresses = 5;

    /// <summary>What joins the two names of a <see cref="NoLink"/> pair, in a gap's line and in <see cref="SettledPath"/>.</summary>
    const string Joint = " + ";

    /// <summary>A session or scene, <c>s12</c> or <c>s12.3</c>; group 1 is the session.</summary>
    [GeneratedRegex(@"(?<![\p{L}\p{N}_-])s(\d+)(?:\.\d+)?(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant)]
    private static partial Regex Scene();

    /// <summary>A bracketed part of a heading, <c>(Hysvearorn)</c>.</summary>
    [GeneratedRegex(@"\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex Bracket();

    /// <summary>A quoted nickname in a title, <c>"Shale"</c>; group 1 is the name.</summary>
    [GeneratedRegex("[\"“]([^\"”]+)[\"”]", RegexOptions.CultureInvariant)]
    private static partial Regex Nickname();

    /// <summary>A word: letters with their marks, apostrophes and hyphens.</summary>
    [GeneratedRegex(@"\p{L}[\p{L}\p{Mn}'’-]*", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>One thing the sequel's own files leave out.</summary>
    /// <param name="Kind">One of <see cref="Kinds"/>.</param>
    /// <param name="Names">The place, the person, or the pair joined by <see cref="Joint"/>.</param>
    /// <param name="Why">How much the digests say of it, or what the row says.</param>
    /// <param name="At">The digest lines that say it, <c>digests/&lt;campaign&gt;/&lt;file&gt;.md:&lt;n&gt;[-&lt;m&gt;]</c>.</param>
    public sealed record Gap(string Kind, string Names, string Why, IReadOnlyList<string> At)
    {
        /// <summary>The line <c>--gaps</c> prints.</summary>
        public string Line => $"{Kind}: {Names} ({Why}): {string.Join(", ", At)}";
    }

    /// <summary>What <see cref="Find"/> found.</summary>
    /// <param name="Open">The gaps nothing settles, by kind.</param>
    /// <param name="Settled">How many gaps <see cref="SettledPath"/> settles.</param>
    /// <param name="Problems">The bad lines of <see cref="SettledPath"/>.</param>
    public sealed record Result(IReadOnlyList<Gap> Open, int Settled, IReadOnlyList<string> Problems);

    /// <summary>A line of a digest's file, under its subject.</summary>
    /// <param name="Campaign">The digest's campaign.</param>
    /// <param name="Path">The file's campaign path.</param>
    /// <param name="Number">Its 1-based line number.</param>
    /// <param name="Heading">The <c>## </c> heading it is under.</param>
    /// <param name="Text">The line.</param>
    sealed record DigestLine(string Campaign, string Path, int Number, string Heading, string Text)
    {
        /// <summary>The line as <c>--place</c> takes it.</summary>
        public string Address => $"{Path}:{Number.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>A subject of a digest: a <c>## </c> heading and the lines under it.</summary>
    /// <param name="Heading">The heading's text.</param>
    /// <param name="Lines">Its lines.</param>
    sealed record Subject(string Heading, IReadOnlyList<DigestLine> Lines)
    {
        /// <summary>The range of the subject's lines as <c>--place</c> takes it.</summary>
        public string Address => Lines.Count == 1 ? Lines[0].Address
            : $"{Lines[0].Address}-{Lines[^1].Number.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>A person of the sequel: who they are, the text of their own file, and how a digest line names them.</summary>
    /// <param name="Name">Their name.</param>
    /// <param name="File">The text of their record, or of their row.</param>
    /// <param name="Names">Matches a line that names them.</param>
    sealed record Person(string Name, string File, Regex Names);

    /// <summary>The files of a campaign that <see cref="Find"/> reads, as text by path: its records, places and digests.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static Dictionary<string, string> Files(string campaignFolder)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string folder in new[] { RecordFiles.Folder, PlaceRecords.Folder, SequelDigest.FolderName })
        {
            string path = Path.Combine(campaignFolder, folder);
            if (!Directory.Exists(path))
                continue;
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                files[Path.GetRelativePath(campaignFolder, file).Replace(Path.DirectorySeparatorChar, '/')] = SequelDigest.Text(File.ReadAllBytes(file));
        }
        return files;
    }

    /// <summary>
    /// The gaps of a campaign: <see cref="NoPlace"/>, <see cref="ThinRow"/> and <see cref="NoLink"/>, less those
    /// <see cref="SettledPath"/> settles. None for a campaign with no digest.
    /// </summary>
    /// <param name="files">The campaign's files as text by path, as <see cref="Files"/> reads them.</param>
    public static Result Find(IReadOnlyDictionary<string, string> files)
    {
        var subjects = Subjects(files);
        var gaps = new List<Gap>();
        if (subjects.Count > 0)
        {
            var (records, rows) = People(files);
            gaps.AddRange(Places(files, subjects));
            gaps.AddRange(Rows(files, subjects, rows));
            gaps.AddRange(Links(subjects, records, rows));
        }
        var (settled, problems) = Settled(files);
        var open = gaps.Where(g => !settled.Contains(Key(g.Kind, g.Names))).ToList();
        return new Result(open, gaps.Count - open.Count, problems);
    }

    /// <summary>The subjects of every digest, in path order, those with no line left out. The index, the spine and any file at the digests' root are no subjects' files.</summary>
    /// <param name="files">The campaign's files.</param>
    static List<Subject> Subjects(IReadOnlyDictionary<string, string> files)
    {
        var subjects = new List<Subject>();
        foreach (var (path, text) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (path.Split('/') is not [SequelDigest.FolderName, var campaign, var name] || !name.EndsWith(".md", StringComparison.Ordinal) || !SequelDigest.IsFactFile(name))
                continue;
            string[] lines = ContentUnits.StripComments(text).Split('\n');
            string? heading = null;
            var under = new List<DigestLine>();
            void Close()
            {
                if (heading is not null && under.Count > 0)
                    subjects.Add(new Subject(heading, [.. under]));
                under.Clear();
            }
            for (int i = 0; i < lines.Length; i++)
            {
                if (Measurement.IsSectionHeading(lines[i]))
                {
                    Close();
                    heading = lines[i].TrimEnd()[3..].Trim();
                }
                else if (heading is not null && !ContentUnits.IsHeading(lines[i]) && ContentUnits.Normalise(lines[i]) is not null)
                    under.Add(new DigestLine(campaign, path, i + 1, heading, lines[i]));
            }
            Close();
        }
        return subjects;
    }

    /// <summary>True for a subject in a digest's file of one kind, its parts included (<c>people.md</c>, <c>people-2.md</c>).</summary>
    /// <param name="subject">The subject.</param>
    /// <param name="kind">The kind, one of <see cref="SequelDigest.Kinds"/>.</param>
    static bool IsOf(Subject subject, string kind)
    {
        string name = subject.Lines[0].Path.Split('/')[^1];
        return SequelDigest.IsSubjectFile(name) && (name == kind + ".md" || name.StartsWith(kind + "-", StringComparison.Ordinal));
    }

    /// <summary>
    /// The <see cref="NoPlace"/> gaps: each heading of the digests' places files, the same place in several digests taken
    /// together, whose lines cite <see cref="PlaceSessions"/> sessions or more, when no place record has that name or alias.
    /// A heading that adds where the place is after a comma (<c>The bakery, Baker's Row</c>) is also met by the name before it.
    /// </summary>
    /// <param name="files">The campaign's files.</param>
    /// <param name="subjects">The digests' subjects.</param>
    static IEnumerable<Gap> Places(IReadOnlyDictionary<string, string> files, List<Subject> subjects)
    {
        var records = files.Where(f => PlaceRecords.IsRecordPath(f.Key))
            .Select(f => PlaceRecords.Parse(f.Key[(PlaceRecords.Folder.Length + 1)..], f.Value, out var record) is null ? record : null)
            .OfType<PlaceRecords.Record>().ToList();
        var places = new List<(string Name, List<Subject> Subjects)>();
        foreach (var subject in subjects.Where(s => IsOf(s, "places")))
        {
            string name = Bracket().Replace(subject.Heading, " ").Trim();
            if (places.FirstOrDefault(p => PlaceWays.SameName(p.Name, name)) is { Subjects: { } same })
                same.Add(subject);
            else
                places.Add((name, [subject]));
        }
        foreach (var (name, of) in places)
        {
            int sessions = of.SelectMany(s => s.Lines).SelectMany(l => Scene().Matches(l.Text).Select(m => (l.Campaign, m.Groups[1].Value))).Distinct().Count();
            if (sessions >= PlaceSessions && !records.Any(r => r.IsNamed(name) || r.IsNamed(name.Split(',')[0].Trim())))
                yield return new Gap(NoPlace, name, string.Create(CultureInfo.InvariantCulture, $"{sessions} sessions, no place record"), [.. of.Take(Addresses).Select(s => s.Address)]);
        }
    }

    /// <summary>
    /// The <see cref="ThinRow"/> gaps: each minor row whose <c>met</c> names a campaign or a scene and says at most
    /// <see cref="ThinWords"/> words more, for a person with a digest heading.
    /// </summary>
    /// <param name="files">The campaign's files.</param>
    /// <param name="subjects">The digests' subjects.</param>
    /// <param name="people">The people with a row.</param>
    static IEnumerable<Gap> Rows(IReadOnlyDictionary<string, string> files, List<Subject> subjects, List<Person> people)
    {
        string[] campaigns = [.. subjects.Select(s => s.Lines[0].Campaign).Distinct(StringComparer.Ordinal).OrderByDescending(c => c.Length)];
        var headings = subjects.Where(s => IsOf(s, "people")).ToList();
        foreach (var row in Minor(files))
        {
            string met = row.Met ?? "";
            foreach (string campaign in campaigns)
                met = met.Replace(campaign, " ", StringComparison.OrdinalIgnoreCase);
            if (Word().Count(Scene().Replace(met, " ")) > ThinWords)
                continue;
            var person = people.First(p => p.Name == row.Name!.Trim());
            var at = headings.Where(s => person.Names.IsMatch(s.Heading)).Take(Addresses).Select(s => s.Address).ToList();
            if (at.Count > 0)
                yield return new Gap(ThinRow, person.Name, $"met: {(string.IsNullOrWhiteSpace(row.Met) ? "nothing" : row.Met.Trim())}", at);
        }
    }

    /// <summary>
    /// The <see cref="NoLink"/> gaps: each person with a record and each with a row whom <see cref="SharedLines"/> digest
    /// lines or more name together (a line's heading counts as part of it), when neither one's file names the other. The
    /// lines given are first those under the heading of one of the two, the shortest first: a short line that names both is
    /// more often about both.
    /// </summary>
    /// <param name="subjects">The digests' subjects.</param>
    /// <param name="records">The people with a record.</param>
    /// <param name="rows">The people with a row.</param>
    static IEnumerable<Gap> Links(List<Subject> subjects, List<Person> records, List<Person> rows)
    {
        var lines = subjects.SelectMany(s => s.Lines).ToList();
        HashSet<int> Naming(Person person)
        {
            var headed = subjects.Select(s => s.Heading).Distinct(StringComparer.Ordinal).Where(h => person.Names.IsMatch(h)).ToHashSet(StringComparer.Ordinal);
            return [.. Enumerable.Range(0, lines.Count).Where(i => headed.Contains(lines[i].Heading) || person.Names.IsMatch(lines[i].Text))];
        }
        var byRow = rows.Select(r => (Person: r, Lines: Naming(r))).ToList();
        foreach (var record in records)
        {
            var mine = Naming(record);
            foreach (var (row, theirs) in byRow)
            {
                var shared = mine.Where(theirs.Contains).Order().ToList();
                if (shared.Count < SharedLines || row.Names.IsMatch(record.File) || record.Names.IsMatch(row.File))
                    continue;
                yield return new Gap(NoLink, record.Name + Joint + row.Name, string.Create(CultureInfo.InvariantCulture, $"{shared.Count} lines name both, neither file does"),
                    [.. shared.OrderBy(i => row.Names.IsMatch(lines[i].Heading) || record.Names.IsMatch(lines[i].Heading) ? 0 : 1).ThenBy(i => lines[i].Text.Length)
                        .Take(Addresses).Select(i => lines[i].Address)]);
            }
        }
    }

    /// <summary>
    /// The sequel's people: those with a record that holds a sheet, and those with a minor row. A person is named by their
    /// whole name, by a quoted nickname, by a word anyone calls them (a record's <c>name</c> rows), and by the first or last
    /// word of their name; but never by a word that two of them share, such as a family's surname, or by a title
    /// (<see cref="ReadSet.IsCommonNameWord"/>). Case counts, so <c>Rose</c> is not <c>rose</c>.
    /// </summary>
    /// <param name="files">The campaign's files.</param>
    static (List<Person> Records, List<Person> Rows) People(IReadOnlyDictionary<string, string> files)
    {
        var people = new List<(string Name, string File, bool Row, List<string> Words)>();
        static List<string> Ends(string name)
        {
            string[] words = Nickname().Replace(Bracket().Replace(name, " "), " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1 ? [words[0], words[^1]] : [];
        }
        foreach (var (path, text) in files.Where(f => SequelDigest.IsRecord(f.Key)).OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            if (RecordFiles.Parse("", path[(RecordFiles.Folder.Length + 1)..], text, out var record) is not null || !record!.HasSheetContent)
                continue;
            people.Add((record.Person, text, false, [record.Person, .. Nickname().Matches(record.SheetTitle).Select(m => m.Groups[1].Value),
                .. record.Rows.Where(r => r.Kind == RowKind.Name && r.Word is not null && !Pronouns.Is(r.Word)).Select(r => r.Word!.Trim()), .. Ends(record.Person)]));
        }
        foreach (var row in Minor(files))
        {
            string name = row.Name!.Trim();
            people.Add((name, string.Join(' ', new[] { row.Role, row.Where, row.Trait, row.Attitude, row.Met }), true, [name, .. Nickname().Matches(name).Select(m => m.Groups[1].Value), .. Ends(name)]));
        }
        // A word of two people's names names neither: "Larkin" is a family, "Recruit" a rank.
        var shared = people.SelectMany(p => p.Words.SelectMany(w => w.Split(' ')).Distinct(StringComparer.Ordinal)).GroupBy(w => w, StringComparer.Ordinal)
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        Person Of((string Name, string File, bool Row, List<string> Words) p)
        {
            var words = p.Words.Where(w => w == p.Name || w.Length >= 3 && char.IsUpper(w[0]) && !shared.Contains(w) && !ReadSet.IsCommonNameWord(w)).Distinct(StringComparer.Ordinal);
            return new Person(p.Name, p.File, new Regex($@"(?<!\w)(?:{string.Join('|', words.OrderByDescending(w => w.Length).Select(Regex.Escape))})(?!\w)", RegexOptions.CultureInvariant));
        }
        return ([.. people.Where(p => !p.Row).Select(Of)], [.. people.Where(p => p.Row).Select(Of)]);
    }

    /// <summary>The named rows of the sequel's minor table; none when it is missing or does not read.</summary>
    /// <param name="files">The campaign's files.</param>
    static IEnumerable<MinorRow> Minor(IReadOnlyDictionary<string, string> files) =>
        files.TryGetValue(MinorTable.Label, out string? text) && RecordArchives.ParseMinor(text, out var table) is null
            ? table!.Rows.Where(r => !string.IsNullOrWhiteSpace(r.Name)).DistinctBy(r => r.Name!.Trim())
            : [];

    /// <summary>What a settled line and a gap are compared by: the kind and the names, ignoring case.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="names">The names.</param>
    static string Key(string kind, string names) => $"{kind}\t{names}".ToLowerInvariant();

    /// <summary>
    /// The gaps <see cref="SettledPath"/> settles, and its bad lines. Blank lines and lines that open with <c>#</c> are
    /// skipped. A line that settles nothing any more is no problem: the gap may have been filled since.
    /// </summary>
    /// <param name="files">The campaign's files.</param>
    static (HashSet<string> Keys, List<string> Problems) Settled(IReadOnlyDictionary<string, string> files)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        string[] lines = files.GetValueOrDefault(SettledPath, "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim().Length == 0 || lines[i].StartsWith('#'))
                continue;
            string[] columns = [.. lines[i].Split('\t').Select(c => c.Trim())];
            if (columns.Length != 3 || columns.Any(c => c.Length == 0) || !Kinds.Contains(columns[0], StringComparer.Ordinal))
                problems.Add(string.Create(CultureInfo.InvariantCulture, $"{SettledPath} line {i + 1}: give a kind ({string.Join(", ", Kinds)}), the names and the reason, separated by tabs"));
            else
                keys.Add(Key(columns[0], columns[1]));
        }
        return (keys, problems);
    }
}
