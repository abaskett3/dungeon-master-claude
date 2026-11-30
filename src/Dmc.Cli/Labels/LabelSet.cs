using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.Labels;

/// <summary>One label: a name of one or more persons whom the check guards (spec 039 FR-002).</summary>
/// <param name="Word">The name as the records spell it.</param>
/// <param name="Persons">Every person it names, in the order the records give them.</param>
/// <param name="CaseSensitive">True for one word with a capital: a part of a full name, or a one-word name, which match only with their capital ("Brook", not "the brook"), as text and as met.</param>
/// <param name="Bare">The name without its leading title words ("Tull" for "Watchman Tull"), which the player may have seen on its own (spec 046 FR-003); null when the label starts with none.</param>
internal sealed record Label(string Word, IReadOnlyList<string> Persons, bool CaseSensitive, string? Bare = null);

/// <summary>A label that a text holds.</summary>
/// <param name="Label">The label.</param>
/// <param name="At">Where the text holds it first.</param>
internal sealed record LabelMatch(Label Label, int At);

/// <summary>
/// The labels of a campaign (spec 039 FR-002, research R2): the names its records and the records of the campaigns it
/// continues give persons who are not the PC. A record's full name, each <c>name</c> row's word, and each part of the
/// full name that starts with a capital, has three letters or more and is not a title or common word; the same for each
/// row of the minor table. A <c>usage</c> row's word is a word someone uses ("Mama"), not a name, and is no label; nor is
/// a description such as "the miller's widow", though a part of one that is a name ("Brackley" in "The Brackley twins") is
/// (spec 046 FR-004). Each label carries its name without
/// leading titles (<see cref="Label.Bare"/>, spec 046 FR-003).
/// </summary>
internal sealed partial class LabelSet
{
    /// <summary>A run of characters that cannot be in a name's part: anything but letters, marks, apostrophes and hyphens.</summary>
    [GeneratedRegex(@"[^\p{L}\p{M}'’\-]+", RegexOptions.CultureInvariant)]
    private static partial Regex NotNamePart();

    /// <summary>
    /// Title words stripped from the start of a label besides <see cref="Size.ReadSet.IsCommonNameWord"/>'s, from the
    /// ranks the trial of #258 met (spec 046 Edge Cases). Kept here, not in that list, which the size count and the
    /// register share.
    /// </summary>
    static readonly HashSet<string> MoreTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "recruit", "ironmaster", "mr", "mrs", "ms", "lt", "1st", "2nd", "3rd", "class",
    };

    /// <summary>The articles that start a description ("the miller's widow"), not a name (spec 046 FR-004).</summary>
    static readonly HashSet<string> Articles = new(StringComparer.OrdinalIgnoreCase) { "the", "a", "an" };

    /// <summary>The labels, longest first so a longer one is matched before one it holds.</summary>
    public IReadOnlyList<Label> Labels { get; }

    /// <summary>The PCs' full names, as their records or sheets give them.</summary>
    public IReadOnlyList<string> Pcs { get; }

    /// <summary>The words of every row whose speaker is a PC: the PCs' words for anyone (met source 1 of spec 039).</summary>
    public IReadOnlyList<string> PcWords { get; }

    /// <summary>The campaign folders the labels were read from: the campaign's, then each it continues.</summary>
    public IReadOnlyList<string> Folders { get; }

    /// <summary>A label set from its parts.</summary>
    /// <param name="labels">The labels, in any order.</param>
    /// <param name="pcs">The PCs.</param>
    /// <param name="pcWords">The PCs' words for others.</param>
    /// <param name="folders">The campaign folders read.</param>
    LabelSet(IEnumerable<Label> labels, IReadOnlyList<string> pcs, IReadOnlyList<string> pcWords, IReadOnlyList<string> folders)
    {
        Labels = labels.OrderByDescending(l => l.Word.Length).ThenBy(l => l.Word, StringComparer.Ordinal).ToList();
        Pcs = pcs;
        PcWords = pcWords;
        Folders = folders;
    }

    /// <summary>
    /// The labels of a campaign in a DMC folder; null when the campaign has no <c>records/</c>, so a campaign before
    /// standard 10 is never checked.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name.</param>
    public static LabelSet? Build(string dmcFolder, string campaign)
    {
        string root = Path.Combine(dmcFolder, "adventures", campaign);
        if (!RecordFiles.Has(root))
            return null;
        var folders = new List<string> { root };
        folders.AddRange(RecordIndex.Earlier(dmcFolder, campaign).Values.Where(RecordFiles.Has));
        var records = new List<PersonRecord>();
        var archives = new List<ArchiveRecord>();
        var minor = new List<MinorRow>();
        List<string>? pcs = null;
        foreach (string folder in folders)
        {
            var loaded = RecordFiles.Read(folder);
            records.AddRange(loaded.Records);
            archives.AddRange(loaded.Archives);
            if (loaded.Minor is { } table)
                minor.AddRange(table.Rows);
            // The PCs are the active campaign's only: an earlier campaign's PC is an ordinary person to a new one.
            pcs ??= PcsOf(folder, loaded.Records).Distinct(StringComparer.Ordinal).ToList();
        }
        var set = From(records, minor, pcs!, folders);
        set.PcTexts = ReadPcTexts(folders, records, archives, pcs!);
        return set;
    }

    /// <summary>
    /// The texts of the PCs' own files (met source 1 of spec 039): from each PC's record its names, its facts' keys and
    /// values and its list entries, never a row's speaker (an NPC who calls the PC something is not met by that); the
    /// entries of the PC's archive; and each <c>character-sheets/pc-*.md</c> whose title is a PC, in any of the folders.
    /// </summary>
    /// <param name="folders">The campaign folders.</param>
    /// <param name="records">Their records.</param>
    /// <param name="archives">Their archives.</param>
    /// <param name="pcs">The PCs.</param>
    static List<string> ReadPcTexts(IReadOnlyList<string> folders, IReadOnlyList<PersonRecord> records, IReadOnlyList<ArchiveRecord> archives, IReadOnlyList<string> pcs)
    {
        var pcSet = pcs.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var texts = new List<string>();
        foreach (var record in records.Where(r => pcSet.Contains(r.Person)))
        {
            texts.Add(record.Person);
            texts.AddRange(record.Rows.Where(r => r.Kind != RowKind.Relationship).Select(r => r.Word ?? ""));
            texts.AddRange(record.Facts.Select(f => $"{f.Key}: {f.Value}"));
            texts.AddRange(record.Lists.Select(e => e.Text ?? ""));
        }
        foreach (var archive in archives.Where(a => a.Person is { } person && pcSet.Contains(person)))
            texts.AddRange(archive.Entries.Select(e => e.Text ?? ""));
        foreach (string folder in folders)
        {
            string sheets = Path.Combine(folder, "character-sheets");
            if (!Directory.Exists(sheets))
                continue;
            foreach (string path in Directory.EnumerateFiles(sheets, "pc-*.md").Order(StringComparer.Ordinal))
            {
                string text = File.ReadAllText(path);
                string? title = text.Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
                if (title is not null && pcSet.Contains(RecordFiles.SheetPerson(title[2..].Trim())))
                    texts.Add(text);
            }
        }
        return texts;
    }

    /// <summary>The texts of the PCs' own files (<see cref="ReadPcTexts"/>); empty for a set made by <see cref="From"/> alone.</summary>
    public IReadOnlyList<string> PcTexts { get; private set; } = [];

    /// <summary>The label set of some records, for <see cref="Build"/> and the tests.</summary>
    /// <param name="records">The records.</param>
    /// <param name="minor">The minor table's rows.</param>
    /// <param name="pcs">The PCs' full names.</param>
    /// <param name="folders">The campaign folders read.</param>
    internal static LabelSet From(IReadOnlyList<PersonRecord> records, IReadOnlyList<MinorRow> minor, IReadOnlyList<string> pcs, IReadOnlyList<string> folders)
    {
        var pcSet = pcs.ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A word that names a PC, in full or in part, is never a label, even where an NPC shares it.
        var pcNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in records.Where(r => pcSet.Contains(r.Person)))
        {
            pcNames.Add(record.Person);
            pcNames.UnionWith(Parts(record.Person));
            pcNames.UnionWith(record.Rows.Where(r => r.Kind == RowKind.Name && !string.IsNullOrWhiteSpace(r.Word)).Select(r => r.Word!.Trim()));
        }
        foreach (string pc in pcs)
        {
            pcNames.Add(pc);
            pcNames.UnionWith(Parts(pc));
        }
        var byWord = new Dictionary<string, (string Word, List<string> Persons, bool Part)>(StringComparer.OrdinalIgnoreCase);
        void Add(string word, string person, bool part)
        {
            word = word.Trim();
            // A pronoun row is no one's name (spec 047), so it is never a label.
            if (word.Length == 0 || pcNames.Contains(word) || Size.ReadSet.IsCommonNameWord(word) || IsDescription(word) || Pronouns.Is(word))
                return;
            if (byWord.TryGetValue(word, out var entry))
            {
                if (!entry.Persons.Contains(person, StringComparer.Ordinal))
                    entry.Persons.Add(person);
                byWord[word] = (entry.Word, entry.Persons, entry.Part && part);
            }
            else
                byWord[word] = (word, [person], part);
        }
        void AddPerson(string person)
        {
            // A description ("The Brackley twins") is no label, but a name among its parts ("Brackley") still is, so a
            // surname the player has not seen is not let through (spec 046 FR-004). Add skips the description itself.
            Add(person, person, false);
            foreach (string part in Parts(person))
                Add(part, person, true);
        }
        foreach (var record in records.Where(r => !pcSet.Contains(r.Person)))
        {
            AddPerson(record.Person);
            foreach (var row in record.Rows.Where(r => r.Kind == RowKind.Name && !string.IsNullOrWhiteSpace(r.Word)))
                Add(row.Word!, record.Person, false);
        }
        foreach (var row in minor.Where(r => !string.IsNullOrWhiteSpace(r.Name) && !pcSet.Contains(r.Name!.Trim())))
            AddPerson(RecordFiles.SheetPerson(row.Name!.Trim()));
        var pcWords = records
            .SelectMany(r => r.Rows)
            .Where(r => r.From is { } from && pcSet.Contains(from) && !string.IsNullOrWhiteSpace(r.Word))
            .Select(r => r.Word!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        // A part of a full name, and a one-word name that starts with a capital ("Brook", "Red"), matches only with its
        // capital, so the ordinary word ("the brook", "a red cloak") does not; a name of several words matches in any case.
        return new LabelSet(byWord.Values.Select(v => new Label(v.Word, v.Persons, v.Part || (char.IsUpper(v.Word[0]) && !v.Word.Contains(' ')), Bare(v.Word))), pcs, pcWords, folders);
    }

    /// <summary>
    /// Whether a name is a description, not a name (spec 046 FR-004): it starts with an article and a later word starts
    /// in lower case ("the miller's widow", "The Brackley twins"). An epithet in capitals ("the Grey Widow") is a name.
    /// </summary>
    /// <param name="name">The name, trimmed.</param>
    internal static bool IsDescription(string name)
    {
        string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1 && Articles.Contains(words[0]) && words.Skip(1).Any(w => char.IsLower(w[0]));
    }

    /// <summary>
    /// A label without its leading title words (spec 046 FR-003): "Tull" for "Watchman Tull", "Dole" for "Private 1st
    /// Class Dole". Null when it starts with none, or is nothing but titles, or what is left is one title, common word or
    /// word of under three letters ("King" in "The Old King"), which would let the label through on an ordinary word.
    /// </summary>
    /// <param name="word">The label's word.</param>
    internal static string? Bare(string word)
    {
        string[] words = word.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int skip = 0;
        while (skip < words.Length - 1 && IsTitle(words[skip].TrimEnd('.')))
            skip++;
        if (skip == 0)
            return null;
        if (words.Length - skip == 1)
        {
            string last = words[^1].TrimEnd('.');
            if (last.Length < 3 || IsTitle(last))
                return null;
        }
        return string.Join(' ', words.Skip(skip));
    }

    /// <summary>Whether a word is a title that <see cref="Bare"/> strips.</summary>
    /// <param name="word">The word, with no trailing full stop.</param>
    static bool IsTitle(string word) => Size.ReadSet.IsCommonNameWord(word) || MoreTitles.Contains(word);

    /// <summary>
    /// The parts of a full name that can stand for it alone: each run of letters, apostrophes and hyphens that starts with
    /// a capital, has three letters or more and is not a title or common word.
    /// </summary>
    /// <param name="person">The full name.</param>
    internal static IEnumerable<string> Parts(string person)
    {
        string[] parts = NotNamePart().Split(person).Select(p => p.Trim('\'', '’', '-')).Where(p => p.Length > 0).ToArray();
        if (parts.Length < 2)
            yield break;
        foreach (string part in parts)
            if (part.Length >= 3 && char.IsUpper(part[0]) && !Size.ReadSet.IsCommonNameWord(part))
                yield return part;
    }

    /// <summary>
    /// The PCs of one campaign folder: the person of each record whose sheet is a <c>pc-</c> file (standard 11), and the
    /// title of each <c>character-sheets/pc-*.md</c> (before it).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="records">Its records.</param>
    internal static IEnumerable<string> PcsOf(string campaignFolder, IReadOnlyList<PersonRecord> records)
    {
        foreach (var record in records.Where(r => r.Sheet is { } s && RecordSheet.IsPc(s)))
            yield return record.Person;
        string sheets = Path.Combine(campaignFolder, "character-sheets");
        if (!Directory.Exists(sheets))
            yield break;
        foreach (string path in Directory.EnumerateFiles(sheets, "pc-*.md").Order(StringComparer.Ordinal))
        {
            if (!RecordFiles.IsPersonSheet(Path.GetFileName(path)))
                continue;
            string? title = File.ReadLines(path).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
            if (title is not null)
                yield return RecordFiles.SheetPerson(title[2..]);
        }
    }

    /// <summary>
    /// The labels a text holds, each whole and longest first, a part of the text matched once ("Sabbe Ruul" over
    /// "Sabbe"); in the order the text holds them, each label once.
    /// </summary>
    /// <param name="text">The text.</param>
    public List<LabelMatch> In(string text)
    {
        var taken = new bool[text.Length];
        var found = new List<LabelMatch>();
        foreach (var label in Labels)
        {
            var options = RegexOptions.CultureInvariant | (label.CaseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase);
            foreach (Match m in Regex.Matches(text, $@"(?<![\w'’-]){Regex.Escape(label.Word)}(?!\w|-\w)", options))
            {
                if (Enumerable.Range(m.Index, m.Length).Any(i => taken[i]))
                    continue;
                for (int i = m.Index; i < m.Index + m.Length; i++)
                    taken[i] = true;
                if (!found.Any(f => f.Label == label))
                    found.Add(new LabelMatch(label, m.Index));
            }
        }
        return found.OrderBy(f => f.At).ToList();
    }
}
