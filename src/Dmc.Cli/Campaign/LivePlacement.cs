using System.Globalization;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;
using Dmc.Retrieval;
using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// The kinds of <c>--place</c> that write to the sequel's own files, which every resume reads, and not to its digest
/// (plan 399, issue #405): <c>here</c>, a fact on a place's record, made when it is missing; <c>met</c>, added to what a
/// person's minor row says of how they were met; and <c>knows</c>, a <c>Relationships</c> entry on a person's record. A fact is
/// copied word for word from a digest of this campaign or from the closed campaign, inside “ ”, its scene named with its
/// campaign; a fourth column may name the part of the line to copy, and then the whole sentences around it are. What the words are about stands before them when it
/// is not the place or person they go to (<see cref="Subject"/>). DMC chooses the line and never words the fact.
/// </summary>
/// <remarks>
/// <see cref="Read"/> takes each line of the placement file; <see cref="Prepare"/> makes every change in memory and runs
/// the checks the edit hook runs; only <see cref="Write"/> writes, so a refused file changes nothing. A fact already
/// there is skipped, so a rerun changes nothing.
/// </remarks>
/// <param name="root">The DMC folder.</param>
/// <param name="sequel">The sequel's name.</param>
/// <param name="folder">The sequel's folder.</param>
/// <param name="source">The closed campaign; null when every line comes from a digest, which needs no closing backup.</param>
internal sealed partial class LivePlacement(string root, string sequel, string folder, ClosedSource? source)
{
    /// <summary>A bracketed part of a heading, with the space before it.</summary>
    [GeneratedRegex(@"\s*\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex Bracketed();

    /// <summary>The number of an entry of a record's list in a rule's message.</summary>
    [GeneratedRegex(@" list \d+(?= )", RegexOptions.CultureInvariant)]
    private static partial Regex EntryNumber();

    /// <summary>A fact on a place's record.</summary>
    const string Here = "here";

    /// <summary>A fact added to the <c>met</c> of a person's minor row.</summary>
    const string Met = "met";

    /// <summary>A <c>Relationships</c> entry on a person's record.</summary>
    const string Knows = "knows";

    /// <summary>The list and the section a <see cref="Knows"/> fact goes in.</summary>
    const string Relationships = "Relationships";

    /// <summary>The kinds, as the placement file writes them.</summary>
    public static readonly string[] Kinds = [Here, Met, Knows];

    /// <summary>One fact to place.</summary>
    /// <param name="Line">The placement file's line number.</param>
    /// <param name="Kind">One of <see cref="Kinds"/>.</param>
    /// <param name="Name">The place or the person.</param>
    /// <param name="Text">The copied words inside “ ”, their scenes named with their campaign, after what they are about.</param>
    /// <param name="Campaign">The campaign the words come from.</param>
    /// <param name="Scene">The scene they come from, <c>grey-tarn s4.2</c>; null when nothing gives one.</param>
    sealed record Fact(int Line, string Kind, string Name, string Text, string Campaign, string? Scene);

    /// <summary>The facts read so far, in the file's order.</summary>
    readonly List<Fact> _facts = [];

    /// <summary>The new text of each file that changes, by campaign path.</summary>
    readonly SortedDictionary<string, string> _changed = new(StringComparer.Ordinal);

    /// <summary>The files this run makes.</summary>
    readonly List<string> _made = [];

    /// <summary>How many facts of each kind went in, in the order of <see cref="Kinds"/>.</summary>
    readonly int[] _placed = new int[Kinds.Length];

    /// <summary>How many facts were there already.</summary>
    int _skipped;

    /// <summary>The characters added to the files.</summary>
    long _added;

    /// <summary>Names the campaign of the scenes in a copied text.</summary>
    readonly SceneLinks _links = SceneLinks.Of(root, folder);

    /// <summary>The source of each unit of a campaign's records, by campaign: what a record says of the line a digest copied from it.</summary>
    readonly Dictionary<string, Dictionary<string, string>> _recorded = new(StringComparer.Ordinal);

    /// <summary>True when no line of the placement file was one of these kinds.</summary>
    public bool IsEmpty => _facts.Count == 0;

    /// <summary>Whether a line of the placement file is one of these kinds and takes its words from a digest of this campaign, so nothing of the closed campaign is needed.</summary>
    /// <param name="line">The line.</param>
    public static bool IsFromDigest(string line) =>
        line.Split('\t') is [var address, var kind, ..] && Kinds.Contains(kind.Trim(), StringComparer.Ordinal)
        && address.TrimStart().Replace('\\', '/').StartsWith(SequelDigest.FolderName + "/", StringComparison.Ordinal);

    /// <summary>Checks one line of the placement file and keeps its facts.</summary>
    /// <param name="number">Its line number.</param>
    /// <param name="address">The first column.</param>
    /// <param name="kind">One of <see cref="Kinds"/>.</param>
    /// <param name="name">The place or the person.</param>
    /// <param name="words">Words of the line, whose whole sentences are copied; null for all of it.</param>
    /// <returns>Null for a good line, else the reason it is refused.</returns>
    public string? Read(int number, string address, string kind, string name, string? words)
    {
        if (SequelPlacement.ReadAddress(address) is not var (path, from, to))
            return $"not an address: {address} (give path:N or path:N-M; a fact in {kind} is copied, never written)";
        string text, campaign;
        if (path.Split('/') is [SequelDigest.FolderName, var held, var file])
        {
            if (!SequelDigest.IsSubjectFile(file))
                return $"{path} is no subject's file of a digest (people, places, factions, items or world; a secret goes in story/secrets.json)";
            string full = Path.Combine(folder, SequelDigest.FolderName, held, file);
            if (!File.Exists(full))
                return $"no file {path} in {sequel}";
            (text, campaign) = (SequelDigest.Text(File.ReadAllBytes(full)), held);
        }
        else if (source is null || !SequelDigest.Sources(source.Files).Contains(path))
            return $"{path} is not a digest's file{(source is null ? "" : $" or an accounted file of {source.Name}")}";
        else
            (text, campaign) = (SequelDigest.Text(source.Files[path]), source.Name);

        var units = SequelDigest.SourceUnits(path, text).Where(u => u.Line >= from && u.Line <= to && !u.Heading).ToList();
        if (units.Count == 0)
            return $"{address}: no line to copy there";
        if (words is not null)
        {
            if (units.Count > 1)
                return $"{address}: give one line when you name the words to copy";
            string part = ContentUnits.Normalise(words) ?? "";
            if (part.Length < CampaignVerifier.ContainedFloor)
                return $"the words to copy are too few: give {CampaignVerifier.ContainedFloor} characters or more";
            if (!units[0].Unit.Contains(part, StringComparison.Ordinal))
                return $"{address} does not say \"{part}\": copy its words as they are";
            return Keep(number, kind, name, path, text, campaign, address, units[0], part);
        }
        return units.Select(unit => Keep(number, kind, name, path, text, campaign, address, unit, null)).FirstOrDefault(r => r is not null);
    }

    /// <summary>
    /// Keeps the fact of a checked line: the line, or the whole sentences around the words named. Sentences too long for a
    /// line of a file give way to the clauses between their semicolons, and those to the words alone, with “…” where they
    /// are cut.
    /// </summary>
    /// <param name="number">The placement file's line number.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The place or the person.</param>
    /// <param name="path">The file the words come from.</param>
    /// <param name="text">Its text.</param>
    /// <param name="campaign">Its campaign.</param>
    /// <param name="address">The address, for a refusal.</param>
    /// <param name="unit">The line, normalised, with its number.</param>
    /// <param name="words">The words named; null to copy the line.</param>
    /// <returns>Null, or the reason the line is refused.</returns>
    string? Keep(int number, string kind, string name, string path, string text, string campaign, string address, (int Line, string Unit, bool Heading) unit, string? words)
    {
        string whole = unit.Unit;
        string? source = RecordedSource(path, text, unit.Line, whole, campaign);
        // The quotation marks around the copy are curly, so those inside it are straight: the date check skips a quotation (RecordDates).
        string Copy(int start, int end) => _links.Text(whole[start..end], campaign, source).Replace('“', '"').Replace('”', '"');
        int at = words is null ? 0 : whole.IndexOf(words, StringComparison.Ordinal);
        var (from, to) = words is null ? (0, whole.Length) : CopiedWords.Around(whole, at, words.Length, clauses: false);
        string copy = Copy(from, to);
        if (words is not null && copy.Length > Budgets.LongLineCharacters)
        {
            (from, to) = CopiedWords.Around(whole, at, words.Length, clauses: true);
            copy = Copy(from, to);
        }
        if (words is not null && copy.Length > Budgets.LongLineCharacters)
        {
            copy = (from < at ? "…" : "") + Copy(at, at + words.Length) + (at + words.Length < to ? "…" : "");
            from = at;
        }
        if (copy.Length > Budgets.LongLineCharacters)
            return string.Create(CultureInfo.InvariantCulture, $"{path}:{unit.Line} is {copy.Length} characters: name the words to copy in a fourth column, {Budgets.LongLineCharacters} at most");
        // The scene nearest before a part is its own: a line that tells several sessions names each before what happened.
        string? scene = source ?? _links.Scenes(copy).FirstOrDefault() ?? _links.Scenes(Copy(0, from)).LastOrDefault() ?? _links.Scenes(Copy(0, whole.Length)).FirstOrDefault();
        if (kind == Knows && scene is null)
            return $"{address}: no scene is known for it, and an entry of a record needs one: place it as {Met} on the other person's row, or choose another line";
        string about = _links.Text(Subject(path, text, unit.Line, whole, from, name), campaign, source);
        _facts.Add(new Fact(number, kind, name, (about.Length == 0 ? "" : about + ": ") + $"“{copy}”", campaign, scene));
        return null;
    }

    /// <summary>
    /// What the copied words are about, as the file they come from says it: whose sheet, record or digest heading they are
    /// under, unless it is the place or person they go to; then the name the line opens with, unless it is copied too. Without
    /// it, "broke the rope with one pull" on another person's row says that they did.
    /// </summary>
    /// <param name="path">The file the words come from.</param>
    /// <param name="text">Its text.</param>
    /// <param name="line">The line.</param>
    /// <param name="unit">The whole line, normalised.</param>
    /// <param name="from">Where the copied words start in it.</param>
    /// <param name="name">The place or the person they go to.</param>
    /// <returns>The names, a comma between them; empty when the words need none.</returns>
    static string Subject(string path, string text, int line, string unit, int from, string name)
    {
        string? owner = null;
        if (SequelDigest.IsRecord(path))
            owner = RecordFiles.Parse("", path[(RecordFiles.Folder.Length + 1)..], text, out var record) is null ? record!.Person : null;
        else if (path.StartsWith(SequelDigest.FolderName + "/", StringComparison.Ordinal))
            owner = text.Split('\n').Take(line).LastOrDefault(Measurement.IsSectionHeading)?[3..];
        else if (path.StartsWith("character-sheets/", StringComparison.Ordinal))
            owner = text.Split('\n').FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal))?[2..];
        static string Plain(string? heading) => Bracketed().Replace(heading ?? "", "").Trim();
        (owner, name) = (Plain(owner), Plain(name));
        // "The bakery, Baker's Row" is the bakery; a name that is only part of another is not the same person.
        if (PlaceWays.SameName(owner.Split(',')[0], name.Split(',')[0]))
            owner = "";
        string opening = from > 0 ? Plain(CopiedWords.Opening(unit).Name) : "";
        return string.Join(", ", new[] { owner, opening }.Where(p => p.Length > 0 && !Same(p, name)).Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The scene a record gives as the source of a line: the entry's own for a line of a record, else that of the entry of
    /// its campaign's records with the same words, which a digest copies without it. It may be of an earlier campaign.
    /// </summary>
    /// <param name="path">The file the words come from.</param>
    /// <param name="text">Its text.</param>
    /// <param name="line">The line.</param>
    /// <param name="unit">The whole line, normalised.</param>
    /// <param name="campaign">Its campaign.</param>
    /// <returns>The scene with its campaign's name; null when no record gives one.</returns>
    string? RecordedSource(string path, string text, int line, string unit, string campaign)
    {
        // A row of the minor table gathers what play adds and keeps its first source, so its source does not say whose scenes it names.
        if (unit.StartsWith('|'))
            return null;
        string? given;
        if (SequelDigest.IsRecord(path) || SequelDigest.IsOtherRecord(path))
            given = SequelDigest.RecordUnits(text).FirstOrDefault(u => u.Line == line && u.Unit == unit).Source;
        else
        {
            if (!_recorded.TryGetValue(campaign, out var units))
            {
                _recorded[campaign] = units = new Dictionary<string, string>(StringComparer.Ordinal);
                string records = Path.Combine(root, "adventures", campaign, RecordFiles.Folder);
                foreach (string file in Directory.Exists(records) ? Directory.EnumerateFiles(records, "*.json").Order(StringComparer.Ordinal) : Enumerable.Empty<string>())
                    foreach (var (_, held, source) in SequelDigest.RecordUnits(SequelDigest.Text(File.ReadAllBytes(file))))
                        if (source is not null)
                            units.TryAdd(held, source);
            }
            given = units.GetValueOrDefault(unit);
        }
        return given is not null && RecordSource.Scene(given.Trim()) is not null ? _links.Source(given.Trim(), campaign) : null;
    }

    /// <summary>
    /// Makes every change in memory and checks it as an edit is checked: the names exist, and no record, row or place breaks
    /// a rule it kept before.
    /// </summary>
    /// <returns>The refusals; none when <see cref="Write"/> may run.</returns>
    public List<string> Prepare()
    {
        var refusals = new List<string>();
        if (_facts.Count == 0)
            return refusals;
        var before = RecordFiles.Read(folder);
        var places = PlaceRecords.Read(folder);
        foreach (var fact in _facts)
        {
            string? reason = fact.Kind switch
            {
                Here => PlaceHere(fact, places),
                Met => AddMet(fact, before),
                _ => AddKnows(fact, before),
            };
            if (reason is not null)
                refusals.Add(string.Create(CultureInfo.InvariantCulture, $"refused: line {fact.Line}: {reason}"));
        }
        if (refusals.Count == 0)
            refusals.AddRange(Broken(before).Select(e => "refused: " + e));
        return refusals;
    }

    /// <summary>The text a file has now, with this run's changes.</summary>
    /// <param name="path">Its campaign path.</param>
    string Now(string path) => _changed.TryGetValue(path, out string? text) ? text : SequelDigest.Text(File.ReadAllBytes(Path.Combine(folder, path)));

    /// <summary>Keeps a file's new text and counts what it adds.</summary>
    /// <param name="fact">The fact that went in.</param>
    /// <param name="path">The file's campaign path.</param>
    /// <param name="text">Its new text.</param>
    /// <param name="was">Its length before.</param>
    void Change(Fact fact, string path, string text, int was)
    {
        _changed[path] = text;
        _added += text.Length - was;
        _placed[Array.IndexOf(Kinds, fact.Kind)]++;
    }

    /// <summary>Puts a fact on its place's record, made when no record has that name.</summary>
    /// <param name="fact">The fact.</param>
    /// <param name="places">The sequel's place records, kept up to date.</param>
    string? PlaceHere(Fact fact, List<(string File, PlaceRecords.Record Record)> places)
    {
        int at = places.FindIndex(p => p.Record.IsNamed(fact.Name));
        if (at < 0)
        {
            string file = RecordFiles.Slug(fact.Name);
            if (file == ".json" || File.Exists(Path.Combine(folder, PlaceRecords.Folder, file)))
                return $"cannot make a record for {fact.Name}: {PlaceRecords.Folder}/{file} is there and is not this place's, or does not read";
            places.Add((file, new PlaceRecords.Record(fact.Name, [], null, null, [], [], [], null)));
            _made.Add($"{PlaceRecords.Folder}/{file}");
            at = places.Count - 1;
        }
        var (name, record) = places[at];
        if (record.Here.Any(h => h.Text == fact.Text))
        {
            _skipped++;
            return null;
        }
        string path = $"{PlaceRecords.Folder}/{name}";
        var changed = record with { Here = [.. record.Here, new PlaceRecords.Sourced(fact.Text, fact.Scene ?? fact.Campaign)] };
        string json = PlaceRecords.Json(changed);
        if (PlaceRecords.Parse(name, json, out _) is { } bad)
            return bad;
        places[at] = (name, changed);
        Change(fact, path, json, _made.Contains(path) && record.Here.Count == 0 ? 0 : PlaceRecords.Json(record).Length);
        return null;
    }

    /// <summary>Adds a fact to the <c>met</c> of a person's minor row; its <c>source</c> stays.</summary>
    /// <param name="fact">The fact.</param>
    /// <param name="before">The sequel's records as they were.</param>
    string? AddMet(Fact fact, RecordFiles.Loaded before)
    {
        int at = before.Minor?.Rows.ToList().FindIndex(r => Same(r.Name, fact.Name)) ?? -1;
        if (at < 0)
            return before.Records.Any(r => IsPerson(r, fact.Name)) ? $"{fact.Name} has a record, not a row: use {Knows}" : $"no row for {fact.Name} in {MinorTable.Label}: add one first, as records-format.md says";
        string text = Now(MinorTable.Label);
        RecordArchives.ParseMinor(text, out var table);
        string met = table!.Rows[at].Met?.Trim() ?? "";
        if (met.Contains(fact.Text, StringComparison.Ordinal))
        {
            _skipped++;
            return null;
        }
        string scene = fact.Scene ?? fact.Campaign;
        string added = fact.Text.Contains(scene, StringComparison.Ordinal) ? fact.Text : $"{fact.Text} ({scene})";
        Change(fact, MinorTable.Label, RecordSplice.Set(text, "minor", at, "met", met.Length == 0 ? added : $"{met}; {added}"), text.Length);
        return null;
    }

    /// <summary>Adds a fact to a person's record as a <c>Relationships</c> entry: after the last there, else before their history, which stays last.</summary>
    /// <param name="fact">The fact.</param>
    /// <param name="before">The sequel's records as they were.</param>
    string? AddKnows(Fact fact, RecordFiles.Loaded before)
    {
        if (before.Records.FirstOrDefault(r => IsPerson(r, fact.Name)) is not { } person)
            return before.Minor?.Rows.Any(r => Same(r.Name, fact.Name)) == true ? $"{fact.Name} has a row, not a record: use {Met}" : $"no record for {fact.Name} in {RecordFiles.Folder}/";
        if (person.Sheet is null)
            return $"{person.Label} holds no sheet: {fact.Name}'s relationships have no place there";
        string text = Now(person.Label);
        RecordFiles.Parse(sequel, person.FileName, text, out var record);
        var lists = record!.Lists.ToList();
        if (lists.Any(e => e.Text == fact.Text))
        {
            _skipped++;
            return null;
        }
        int last = lists.FindLastIndex(e => Same(e.List, Relationships));
        int history = lists.FindIndex(e => RecordHistory.IsHistory(e.List));
        int at = last >= 0 ? last + 1 : history >= 0 ? history : lists.Count;
        Change(fact, person.Label, RecordSplice.Insert(text, "lists", at,
            [RecordSplice.Entry(("list", Relationships), ("text", fact.Text), ("section", Relationships), ("source", fact.Scene!))]), text.Length);
        return null;
    }

    /// <summary>
    /// The rules this run's changes break: the breaks of the records and the minor table that were not there before. An entry
    /// that goes in moves those after it, so an old break is known without its number in the list.
    /// </summary>
    /// <param name="before">The sequel's records as they were.</param>
    IEnumerable<string> Broken(RecordFiles.Loaded before)
    {
        var scenes = SceneBook.For(root, sequel);
        List<string> Errors(List<PersonRecord> records, MinorTable? minor) =>
            [.. RecordRules.Check(scenes, records).Errors, .. minor is null ? [] : RecordArchives.Errors(scenes, minor, records)];
        var after = before.Records.Select(r =>
        {
            if (!_changed.TryGetValue(r.Label, out string? text))
                return r;
            RecordFiles.Parse(sequel, r.FileName, text, out var changed);
            return changed!;
        }).ToList();
        var table = before.Minor;
        if (_changed.TryGetValue(MinorTable.Label, out string? rows))
            RecordArchives.ParseMinor(rows, out table);
        return Errors(after, table).ExceptBy(Errors(before.Records, before.Minor).Select(Unnumbered), Unnumbered);
    }

    /// <summary>A rule's message without the entry's number in its list, <c>list 12 ("History")</c>.</summary>
    /// <param name="error">The message.</param>
    static string Unnumbered(string error) => EntryNumber().Replace(error, " list ");

    /// <summary>Whether a name is a record's person, by their name or their sheet's title.</summary>
    /// <param name="record">The record.</param>
    /// <param name="name">The name.</param>
    static bool IsPerson(PersonRecord record, string name) => Same(record.Person, name) || Same(record.SheetTitle, name);

    /// <summary>Whether two names are the same, their spaces trimmed and their case ignored.</summary>
    /// <param name="one">A name.</param>
    /// <param name="other">Another.</param>
    static bool Same(string? one, string? other) => string.Equals(one?.Trim(), other?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes the files that changed.</summary>
    /// <returns>The lines to print: the count with what it adds to every resume, then each file made; none when no fact was read.</returns>
    public List<string> Write()
    {
        if (_facts.Count == 0)
            return [];
        foreach (var (path, text) in _changed)
        {
            string full = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            SequelDigest.WriteText(full, text);
        }
        return
        [
            string.Create(CultureInfo.InvariantCulture,
                $"placed in {sequel}'s own files: {_facts.Count} facts ({string.Join(", ", Kinds.Select((k, i) => $"{_placed[i]} {k}"))}, {_skipped} already there), {Measurement.FormatTokens(Measurement.Tokens(_added))} tokens more at each resume"),
            .. _made.Select(m => $"new: {m}"),
        ];
    }
}
