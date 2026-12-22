namespace Dmc.Retrieval;

/// <summary>
/// The checks of the ways between places (plan 397, issue #182): each <c>neighbours</c> entry of the place records
/// (<see cref="PlaceRecords"/>) against the others, so a town does not end up on the wrong side of another. Two findings,
/// for <c>dmc records check</c>: <c>way-conflict</c>, plain directions that cannot all be true, and <c>way-twice</c>, a
/// way written on both records of a pair. The edit hook refuses an edit that brings either, or that changes a plain
/// direction without noting the old one (<see cref="CheckEdit"/>). <c>dmc</c> never says which direction is true.
/// </summary>
internal static class PlaceWays
{
    /// <summary>The longest direction or travel text a <c>way-twice</c> line shows.</summary>
    const int ShownLength = 60;

    /// <summary>What a source holds when it notes the fact it replaced, as the <c>dmc-update-place</c> skill asks: <c>s15 (was s3)</c>.</summary>
    const string Was = "(was ";

    /// <summary>
    /// The plain directions, with no hyphen or space: how far each goes north, east and up. Any other text may tell of an
    /// exit ("by the south door"), and exits can loop where bearings cannot, so it is not compared.
    /// </summary>
    static readonly Dictionary<string, int[]> PlainDirections = new(StringComparer.OrdinalIgnoreCase)
    {
        ["north"] = [1, 0, 0], ["south"] = [-1, 0, 0], ["east"] = [0, 1, 0], ["west"] = [0, -1, 0],
        ["northeast"] = [1, 1, 0], ["northwest"] = [1, -1, 0], ["southeast"] = [-1, 1, 0], ["southwest"] = [-1, -1, 0],
        ["up"] = [0, 0, 1], ["down"] = [0, 0, -1],
    };

    /// <summary>How many axes a plain direction has: north, east and up.</summary>
    const int Axes = 3;

    /// <summary>A way to a place that has a record.</summary>
    /// <param name="File">The file name of the record that holds the way.</param>
    /// <param name="From">The name of that record's place.</param>
    /// <param name="ToFile">The file name of the neighbour's record.</param>
    /// <param name="To">The neighbour's name.</param>
    /// <param name="Way">The entry.</param>
    sealed record Stated(string File, string From, string ToFile, string To, PlaceRecords.Neighbour Way)
    {
        /// <summary>The way's step on an axis: 1, -1, or 0 when its direction is not plain or does not go that way.</summary>
        /// <param name="axis">The axis.</param>
        public int Step(int axis) => PlainDirections.TryGetValue(Bare(Way.Direction), out int[]? steps) ? steps[axis] : 0;

        /// <summary>What names a part of the way, whatever its wording: its two records and the part.</summary>
        /// <param name="part">The part: <c>direction</c>, <c>travel</c>, or an axis and a step.</param>
        public string Key(string part) => $"{File}|{ToFile}|{part}";

        /// <summary>The key of the way's step on an axis.</summary>
        /// <param name="axis">The axis.</param>
        public string StepKey(int axis) => Key($"{axis}:{Step(axis)}");

        /// <summary>The key of each part the way gives.</summary>
        public IEnumerable<string> Keys
        {
            get
            {
                if (Way.Direction.Length > 0)
                    yield return Key("direction");
                if (Way.Travel.Length > 0)
                    yield return Key("travel");
                for (int axis = 0; axis < Axes; axis++)
                    if (Step(axis) != 0)
                        yield return StepKey(axis);
            }
        }
    }

    /// <summary>One finding.</summary>
    /// <param name="Text">Its line.</param>
    /// <param name="Keys">The keys of the parts of ways it rests on.</param>
    sealed record Finding(string Text, IReadOnlyList<string> Keys);

    /// <summary>The findings' lines for a campaign's place records: each <c>way-conflict</c>, then each <c>way-twice</c>.</summary>
    /// <param name="places">The place records, by file name.</param>
    public static List<string> Findings(IReadOnlyList<(string File, PlaceRecords.Record Record)> places) =>
        [.. Find(Ways(places)).Select(f => f.Text)];

    /// <summary>
    /// Checks an edit of one place record against the records as they were: the first finding the edit brings, or else a
    /// plain direction it changed without noting the old one (<see cref="Unnoted"/>). A finding that was there before is
    /// the full save's, so it never blocks an edit in play. Each refusal names every direction the edit changed, so
    /// putting them back, which the hook sees as one more change, is known by the refusal in the session's log.
    /// </summary>
    /// <param name="places">The campaign's place records now.</param>
    /// <param name="file">The edited record's file name.</param>
    /// <param name="before">The edited record before the edit; null for a new one.</param>
    /// <param name="refused">Whether the hook has refused an edit in this session with a line that holds the given text.</param>
    /// <returns>The refusal, in one line with no full stop; null when the edit stands.</returns>
    public static string? CheckEdit(IReadOnlyList<(string File, PlaceRecords.Record Record)> places, string file, PlaceRecords.Record? before, Func<string, bool> refused)
    {
        var asItWas = places.Where(p => p.File != file).ToList();
        if (before is not null)
            asItWas.Add((file, before));
        var known = Ways(asItWas).SelectMany(w => w.Keys).ToHashSet(StringComparer.Ordinal);
        string Change(PlaceRecords.Neighbour from, PlaceRecords.Neighbour to) =>
            $"{PlaceRecords.Folder}/{file}: {from.Place} was {from.Direction} ({from.Source}) and is now {to.Direction} ({to.Source})";
        var changes = before is null ? [] : Changes(places, before, places.First(p => p.File == file).Record);
        if (Find(Ways(places)).FirstOrDefault(f => f.Keys.Any(k => !known.Contains(k))) is { } fresh)
            return fresh.Text + (changes.Count > 0 ? $" ({string.Join("; ", changes.Select(c => Change(c.Old, c.New)))})" : "");
        return changes.Any(c => Unnoted(c.Old, c.New) && !refused(Change(c.New, c.Old)))
            ? string.Join("; ", changes.Select(c => Change(c.Old, c.New)))
                + ": a place stays where play put it, and a change the player agreed to notes the old one in its source, \"s15 (was s3)\""
            : null;
    }

    /// <summary>
    /// The ways whose direction an edit replaced with another, the old and the new. A way is the same one when it goes to
    /// the same record or gives the same name. One the edit removed, or left with no direction, is not in the list: that
    /// is how a way written twice is fixed.
    /// </summary>
    /// <param name="places">The campaign's place records now.</param>
    /// <param name="before">The edited record before the edit.</param>
    /// <param name="now">The record now.</param>
    static List<(PlaceRecords.Neighbour Old, PlaceRecords.Neighbour New)> Changes(IReadOnlyList<(string File, PlaceRecords.Record Record)> places, PlaceRecords.Record before, PlaceRecords.Record now)
    {
        var changes = new List<(PlaceRecords.Neighbour, PlaceRecords.Neighbour)>();
        foreach (var old in before.Neighbours.Where(w => w.Direction.Length > 0))
        {
            string? file = Named(places, old.Place)?.File;
            var same = now.Neighbours.Where(w => w.Direction.Length > 0
                && (SameName(w.Place, old.Place) || file is not null && Named(places, w.Place)?.File == file)).ToList();
            if (same.Count > 0 && !same.Any(w => w.Direction.Equals(old.Direction, StringComparison.OrdinalIgnoreCase)))
                changes.Add((old, same[0]));
        }
        return changes;
    }

    /// <summary>
    /// Whether a changed way lost a plain direction with no note of it: the new direction does not keep the old one, the
    /// source did not change to one that notes the old fact (<see cref="Was"/>), and it did not go back to the source the
    /// old one's note names, as a rewind puts it.
    /// </summary>
    /// <param name="old">The way before the edit.</param>
    /// <param name="now">The way now.</param>
    static bool Unnoted(PlaceRecords.Neighbour old, PlaceRecords.Neighbour now)
    {
        if (!PlainDirections.ContainsKey(Bare(old.Direction)) || Keeps(old.Direction, now.Direction))
            return false;
        int note = old.Source.IndexOf(Was, StringComparison.Ordinal);
        return !(now.Source != old.Source
            && (now.Source.Contains(Was, StringComparison.Ordinal) || note >= 0 && Size.ReadSet.WholeWordAt(old.Source[note..], now.Source) >= 0));
    }

    /// <summary>Whether a direction keeps a plain one and only adds to it: a finer compass word (north, now north-east), or the same word first (<c>north, along the river</c>).</summary>
    /// <param name="old">The plain direction.</param>
    /// <param name="now">The new direction.</param>
    static bool Keeps(string old, string now)
    {
        string word = Bare(old), text = Bare(now);
        if (PlainDirections.ContainsKey(text))
            return text.Contains(word, StringComparison.OrdinalIgnoreCase);
        string opening = WithoutDue(now).Replace("-", "");
        return opening.StartsWith(word, StringComparison.OrdinalIgnoreCase) && !char.IsLetterOrDigit(opening[word.Length]);
    }

    /// <summary>
    /// The ways whose neighbour has a record. A neighbour's name is matched whole, by name or alias
    /// (<see cref="SameName"/>); one that fits no record, or more than one, is left out: "the mill" may be two mills.
    /// </summary>
    /// <param name="places">The place records, by file name.</param>
    static List<Stated> Ways(IReadOnlyList<(string File, PlaceRecords.Record Record)> places)
    {
        var ways = new List<Stated>();
        foreach (var (file, record) in places)
            foreach (var way in record.Neighbours)
                if (Named(places, way.Place) is { } to && to.File != file)
                    ways.Add(new Stated(file, record.Name, to.File, to.Record.Name, way));
        return ways;
    }

    /// <summary>The one record whose place has a name; null when none has it, or more than one.</summary>
    /// <param name="places">The place records, by file name.</param>
    /// <param name="name">The name.</param>
    static (string File, PlaceRecords.Record Record)? Named(IReadOnlyList<(string File, PlaceRecords.Record Record)> places, string name)
    {
        var named = places.Where(p => p.Record.IsNamed(name)).Take(2).ToList();
        return named.Count == 1 ? named[0] : null;
    }

    /// <summary>The findings of some ways: the conflicts on each axis, then the ways written twice.</summary>
    /// <param name="ways">The ways.</param>
    static List<Finding> Find(List<Stated> ways)
    {
        var findings = new List<Finding>();
        var loops = new HashSet<string>(StringComparer.Ordinal);
        for (int axis = 0; axis < Axes; axis++)
            foreach (var way in ways.Where(w => w.Step(axis) != 0))
                if (Loop(ways, way, axis) is { } loop && loops.Add(string.Join('\n', loop.Select(w => w.StepKey(axis)).Order(StringComparer.Ordinal))))
                    findings.Add(new Finding("way-conflict: these cannot all be true: "
                        + string.Join("; ", loop.Select(w => $"{w.To} is {w.Way.Direction} from {w.From} ({PlaceRecords.Folder}/{w.File}, {w.Way.Source})"))
                        + ": what play set down first stands; if play said both, ask the player",
                        [.. loop.Select(w => w.StepKey(axis))]));
        foreach (var one in ways)
            foreach (var other in ways.Where(w => w.File == one.ToFile && w.ToFile == one.File && string.CompareOrdinal(one.File, w.File) < 0))
            {
                bool directions = one.Way.Direction.Length > 0 && other.Way.Direction.Length > 0;
                if (!directions && (one.Way.Travel.Length == 0 || other.Way.Travel.Length == 0))
                    continue;
                string Shown(Stated w) => $"{PlaceRecords.Folder}/{w.File} (\"{Cut(directions ? w.Way.Direction : w.Way.Travel)}\", {w.Way.Source})";
                string part = directions ? "direction" : "travel";
                findings.Add(new Finding($"way-twice: the way between {one.From} and {one.To} is in {Shown(one)} and in {Shown(other)}: keep one, the older if they differ, and delete the other",
                    [one.Key(part), other.Key(part)]));
            }
        return findings;
    }

    /// <summary>
    /// The shortest loop on an axis that holds a way: places each further along the axis than the last, back to the first,
    /// which cannot be. Found by a breadth-first search from the way's far place back to its near one.
    /// </summary>
    /// <param name="ways">Every way.</param>
    /// <param name="start">The way the loop holds.</param>
    /// <param name="axis">The axis.</param>
    /// <returns>The loop's ways, the given one first; null when there is none.</returns>
    static List<Stated>? Loop(List<Stated> ways, Stated start, int axis)
    {
        // Each way runs from its lower place on the axis to its higher one.
        string Low(Stated w) => w.Step(axis) > 0 ? w.File : w.ToFile;
        string High(Stated w) => w.Step(axis) > 0 ? w.ToFile : w.File;
        var paths = new Queue<List<Stated>>([[start]]);
        var reached = new HashSet<string>(StringComparer.Ordinal) { High(start) };
        while (paths.TryDequeue(out var path))
            foreach (var next in ways.Where(w => w.Step(axis) != 0 && Low(w) == High(path[^1])))
            {
                if (High(next) == Low(start))
                    return [.. path, next];
                if (reached.Add(High(next)))
                    paths.Enqueue([.. path, next]);
            }
        return null;
    }

    /// <summary>Whether two names are one, ignoring case and a leading "the".</summary>
    /// <param name="one">A name.</param>
    /// <param name="other">Another.</param>
    internal static bool SameName(string one, string other)
    {
        static string WithoutThe(string name) => name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name[4..].TrimStart() : name;
        return WithoutThe(one).Equals(WithoutThe(other), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A direction without a leading "due", its hyphens and its spaces, as <see cref="PlainDirections"/> spells them.</summary>
    /// <param name="direction">The direction.</param>
    static string Bare(string direction) => WithoutDue(direction).Replace("-", "").Replace(" ", "");

    /// <summary>A direction without a leading "due".</summary>
    /// <param name="direction">The direction.</param>
    static string WithoutDue(string direction) => direction.StartsWith("due ", StringComparison.OrdinalIgnoreCase) ? direction[4..] : direction;

    /// <summary>A text cut to <see cref="ShownLength"/>.</summary>
    /// <param name="text">The text.</param>
    static string Cut(string text) => text.Length > ShownLength ? text[..(ShownLength - 3)] + "..." : text;
}
