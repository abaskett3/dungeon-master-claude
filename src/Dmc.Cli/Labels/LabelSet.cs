using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.Labels;

/// <summary>One label: a name of one or more persons whom the check guards (spec 039 FR-002).</summary>
/// <param name="Word">The name as the records spell it.</param>
/// <param name="Persons">Every person it names, in the order the records give them.</param>
/// <param name="CaseSensitive">True when it is only ever a part of a full name, so it matches only with its capital ("Brook", not "the brook").</param>
internal sealed record Label(string Word, IReadOnlyList<string> Persons, bool CaseSensitive);

/// <summary>A label that a text holds.</summary>
/// <param name="Label">The label.</param>
/// <param name="At">Where the text holds it first.</param>
internal sealed record LabelMatch(Label Label, int At);

/// <summary>
/// The labels of a campaign (spec 039 FR-002, research R2): the names its records and the records of the campaigns it
/// continues give persons who are not the PC. A record's full name, each <c>name</c> row's word, and each part of the
/// full name that starts with a capital, has three letters or more and is not a title or common word; the same for each
/// row of the minor table. A <c>usage</c> row's word is a word someone uses ("Mama"), not a name, and is no label.
/// </summary>
internal sealed partial class LabelSet
{
    /// <summary>A run of characters that cannot be in a name's part: anything but letters, marks, apostrophes and hyphens.</summary>
    [GeneratedRegex(@"[^\p{L}\p{M}'’\-]+", RegexOptions.CultureInvariant)]
    private static partial Regex NotNamePart();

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
        var minor = new List<MinorRow>();
        var pcs = new List<string>();
        foreach (string folder in folders)
        {
            var loaded = RecordFiles.Read(folder);
            records.AddRange(loaded.Records);
            if (loaded.Minor is { } table)
                minor.AddRange(table.Rows);
            pcs.AddRange(PcsOf(folder, loaded.Records));
        }
        return From(records, minor, pcs.Distinct(StringComparer.Ordinal).ToList(), folders);
    }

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
            if (word.Length == 0 || pcNames.Contains(word) || Size.ReadSet.IsCommonNameWord(word))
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
        return new LabelSet(byWord.Values.Select(v => new Label(v.Word, v.Persons, v.Part)), pcs, pcWords, folders);
    }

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
