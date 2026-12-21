using System.Text;
using System.Text.Json;

namespace Dmc.Retrieval;

/// <summary>
/// A campaign's place records, <c>places/&lt;name&gt;.json</c> (plan 182, issue #182): for each place that matters, where it
/// sits, what kind of place it is, what play has fixed there and what play has ruled out, each with its source. The edit
/// hook refuses a record that does not read (<see cref="Parse"/>) or whose ways disagree with the others' (<see
/// cref="PlaceWays"/>); a sequel starts with the closed campaign's (<c>SequelDigest</c>); the prompt hook prints the record of a place the scene
/// or the message names (<see cref="PlaceReminder"/>); recall and the sequel digest read it as its <see cref="Print"/>.
/// The folder is not <c>records/</c>, which reads every JSON file as a person.
/// </summary>
internal static class PlaceRecords
{
    /// <summary>The folder in a campaign, with no slash.</summary>
    public const string Folder = "places";

    /// <summary>The keys a record may have.</summary>
    static readonly string[] Keys = ["name", "aliases", "parent", "kind", "neighbours", "here", "notHere", "map"];

    /// <summary>A line with its source: what play or lore fixed, and where.</summary>
    /// <param name="Text">The fact.</param>
    /// <param name="Source">Where it was set down: a scene (<c>s4.2</c>), <c>setup</c>, the module or the player's words.</param>
    internal sealed record Sourced(string Text, string Source);

    /// <summary>The way to a neighbouring place, stated on one of the two records only.</summary>
    /// <param name="Place">The neighbour's name.</param>
    /// <param name="Direction">Which way it lies from this place; empty when not stated.</param>
    /// <param name="Travel">How far or how long; empty when not stated.</param>
    /// <param name="Source">Where it was set down.</param>
    internal sealed record Neighbour(string Place, string Direction, string Travel, string Source);

    /// <summary>One place's record.</summary>
    /// <param name="Name">The place's name.</param>
    /// <param name="Aliases">Other names play uses for it.</param>
    /// <param name="Parent">The place it is inside; null for none.</param>
    /// <param name="Kind">What kind of place it is; null when not yet set down.</param>
    /// <param name="Neighbours">The ways to its neighbours.</param>
    /// <param name="Here">What play has fixed as here.</param>
    /// <param name="NotHere">What play asked for here and was refused, or lore rules out.</param>
    /// <param name="Map">Its saved map's campaign path; null for none.</param>
    internal sealed record Record(string Name, IReadOnlyList<string> Aliases, string? Parent, Sourced? Kind,
        IReadOnlyList<Neighbour> Neighbours, IReadOnlyList<Sourced> Here, IReadOnlyList<Sourced> NotHere, string? Map)
    {
        /// <summary>The name and the aliases.</summary>
        public IEnumerable<string> Names => Aliases.Prepend(Name);

        /// <summary>Whether a name is the place's name or an alias, whole, ignoring case and a leading "the" (<see cref="PlaceWays.SameName"/>).</summary>
        /// <param name="name">The name.</param>
        public bool IsNamed(string name) => Names.Any(n => PlaceWays.SameName(n, name));
    }

    /// <summary>The folder's path in a campaign folder.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Folder);

    /// <summary>True for a campaign path (forward slashes) that is a place record: a <c>.json</c> file directly in <c>places/</c>.</summary>
    /// <param name="path">A campaign path.</param>
    public static bool IsRecordPath(string path) =>
        path.StartsWith(Folder + "/", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && path.IndexOf('/', Folder.Length + 1) < 0;

    /// <summary>
    /// A campaign's place records that read, by file name in name order. A record that does not read is left out, so a bad
    /// file prints nothing; the edit hook and the migration check report it.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<(string File, Record Record)> Read(string campaignFolder)
    {
        string folder = PathIn(campaignFolder);
        if (!Directory.Exists(folder))
            return [];
        var records = new List<(string, Record)>();
        foreach (string path in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            string file = Path.GetFileName(path);
            if (Parse(file, File.ReadAllText(path), out var record) is null)
                records.Add((file, record!));
        }
        return records;
    }

    /// <summary>
    /// Reads a record's text: an object with a non-empty <c>name</c>; <c>aliases</c> a list of names; <c>parent</c> and
    /// <c>map</c> a string or null; <c>kind</c> an object with <c>text</c> and <c>source</c>, or null; <c>here</c> and
    /// <c>notHere</c> lists of such objects (null counts as missing, as for every list); <c>neighbours</c> a list of objects with <c>place</c>, <c>source</c> and a
    /// <c>direction</c>, a <c>travel</c> or both. Every key but <c>name</c> may be missing. No other key is allowed.
    /// </summary>
    /// <param name="file">The file's name, for the message.</param>
    /// <param name="text">The file's text.</param>
    /// <param name="record">The record; null when it does not read.</param>
    /// <returns>The first problem, in one line; null when the text is a good record.</returns>
    public static string? Parse(string file, string text, out Record? record)
    {
        record = null;
        string label = $"{Folder}/{file}";
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return $"{label}: must be an object";
            foreach (var key in root.EnumerateObject())
                if (!Keys.Contains(key.Name, StringComparer.Ordinal))
                    return $"{label}: unknown key \"{key.Name}\" (a place has {string.Join(", ", Keys)})";
            if (String(root, "name") is not { } name || string.IsNullOrWhiteSpace(name))
                return $"{label}: has no name";
            var aliases = root.TryGetProperty("aliases", out var given) && given.ValueKind != JsonValueKind.Null ? Names(root, "aliases") : [];
            if (aliases is null)
                return $"{label}: \"aliases\" must be a list of names";
            if (Optional(root, "parent", out string? parent) is { } badParent)
                return $"{label}: {badParent}";
            if (Optional(root, "map", out string? map) is { } badMap)
                return $"{label}: {badMap}";
            Sourced? kind = null;
            if (root.TryGetProperty("kind", out var kindValue) && kindValue.ValueKind != JsonValueKind.Null
                && Fact(kindValue, out kind) is { } badKind)
                return $"{label}: \"kind\" {badKind}";
            if (Facts(root, "here", out var here) is { } badHere)
                return $"{label}: {badHere}";
            if (Facts(root, "notHere", out var notHere) is { } badNotHere)
                return $"{label}: {badNotHere}";
            var neighbours = new List<Neighbour>();
            if (root.TryGetProperty("neighbours", out var list) && list.ValueKind != JsonValueKind.Null)
            {
                if (list.ValueKind != JsonValueKind.Array)
                    return $"{label}: \"neighbours\" must be a list";
                int n = 0;
                foreach (var item in list.EnumerateArray())
                {
                    n++;
                    if (item.ValueKind != JsonValueKind.Object)
                        return $"{label}: neighbour {n} is not an object";
                    foreach (var key in item.EnumerateObject())
                        if (key.Name is not ("place" or "direction" or "travel" or "source"))
                            return $"{label}: neighbour {n} has an unknown key \"{key.Name}\" (a neighbour has place, direction, travel, source)";
                    string place = String(item, "place")?.Trim() ?? "";
                    string direction = String(item, "direction")?.Trim() ?? "";
                    string travel = String(item, "travel")?.Trim() ?? "";
                    string source = String(item, "source")?.Trim() ?? "";
                    if (place.Length == 0)
                        return $"{label}: neighbour {n} has no place";
                    if (direction.Length == 0 && travel.Length == 0)
                        return $"{label}: neighbour {n} ({place}) has neither a direction nor a travel";
                    if (source.Length == 0)
                        return $"{label}: neighbour {n} ({place}) has no source";
                    neighbours.Add(new Neighbour(place, direction, travel, source));
                }
            }
            record = new Record(name.Trim(), aliases, parent, kind, neighbours, here, notHere, map);
            return null;
        }
        catch (JsonException e)
        {
            return $"{label}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
        }
    }

    /// <summary>
    /// A record as text, one fact a line with its source: a first line with the name, the parent and the kind; then each
    /// neighbour, each thing here, each thing not here, and the map.
    /// </summary>
    /// <param name="record">The record.</param>
    public static List<string> Print(Record record)
    {
        var lines = new List<string> { FirstLine(record) };
        lines.AddRange(record.Neighbours.Select(WayLine));
        lines.AddRange(record.Here.Select(HereLine));
        lines.AddRange(record.NotHere.Select(NotHereLine));
        if (MapLine(record) is { } map)
            lines.Add(map);
        return lines;
    }

    /// <summary>A record's first line: its name, aliases, parent and kind.</summary>
    /// <param name="record">The record.</param>
    public static string FirstLine(Record record)
    {
        var first = new StringBuilder(record.Name);
        if (record.Aliases.Count > 0)
            first.Append($" (also: {string.Join(", ", record.Aliases)})");
        if (record.Parent is { Length: > 0 } parent)
            first.Append($", in {parent}");
        if (record.Kind is { } kind)
            first.Append($": {kind.Text} ({kind.Source})");
        return first.ToString();
    }

    /// <summary>The line of a way to a neighbour, as seen from the record that holds it.</summary>
    /// <param name="way">The way.</param>
    public static string WayLine(Neighbour way) => $"- to {way.Place}: {Way(way)} ({way.Source})";

    /// <summary>A way's direction and travel, joined.</summary>
    /// <param name="way">The way.</param>
    public static string Way(Neighbour way) => string.Join(", ", new[] { way.Direction, way.Travel }.Where(t => t.Length > 0));

    /// <summary>The line of a thing here.</summary>
    /// <param name="fact">The fact.</param>
    public static string HereLine(Sourced fact) => $"- here: {fact.Text} ({fact.Source})";

    /// <summary>The line of a thing not here.</summary>
    /// <param name="fact">The fact.</param>
    public static string NotHereLine(Sourced fact) => $"- not here: {fact.Text} ({fact.Source})";

    /// <summary>The map's line; null for none.</summary>
    /// <param name="record">The record.</param>
    public static string? MapLine(Record record) => record.Map is { Length: > 0 } map ? $"- map: {map}" : null;

    /// <summary>
    /// A record as the JSON of its file, laid out as the <c>dmc-update-place</c> skill's example is, one fact a line, so it
    /// costs no more to read than one DMC wrote. A key with nothing under it is left out.
    /// </summary>
    /// <param name="record">The record.</param>
    public static string Json(Record record)
    {
        static string Quoted(string text) =>
            $"\"{JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
        static string Object(params (string Key, string Value)[] pairs) =>
            "{ " + string.Join(", ", pairs.Where(p => p.Value.Length > 0).Select(p => $"\"{p.Key}\": {Quoted(p.Value)}")) + " }";
        static string Fact(Sourced fact) => Object(("text", fact.Text), ("source", fact.Source));
        static string List(IEnumerable<string> items) => "[\n    " + string.Join(",\n    ", items) + "\n  ]";
        var keys = new List<string> { $"\"name\": {Quoted(record.Name)}" };
        if (record.Aliases.Count > 0)
            keys.Add($"\"aliases\": [{string.Join(", ", record.Aliases.Select(Quoted))}]");
        if (record.Parent is { } parent)
            keys.Add($"\"parent\": {Quoted(parent)}");
        if (record.Kind is { } kind)
            keys.Add($"\"kind\": {Fact(kind)}");
        if (record.Neighbours.Count > 0)
            keys.Add("\"neighbours\": " + List(record.Neighbours.Select(w =>
                Object(("place", w.Place), ("direction", w.Direction), ("travel", w.Travel), ("source", w.Source)))));
        if (record.Here.Count > 0)
            keys.Add("\"here\": " + List(record.Here.Select(Fact)));
        if (record.NotHere.Count > 0)
            keys.Add("\"notHere\": " + List(record.NotHere.Select(Fact)));
        if (record.Map is { } map)
            keys.Add($"\"map\": {Quoted(map)}");
        return "{\n  " + string.Join(",\n  ", keys) + "\n}\n";
    }

    /// <summary>
    /// The print's lines of a record's text, each with the line of the file that holds its fact: the line with
    /// <c>"name"</c> for the first, the line that holds a neighbour's place, a fact's text or <c>"map"</c> for the rest
    /// (1 when none does, as in a record written on one line). None when the text does not read.
    /// </summary>
    /// <param name="file">The file's name.</param>
    /// <param name="text">The file's text.</param>
    public static List<(int Line, string Text)> PrintWithLines(string file, string text)
    {
        if (Parse(file, text, out var record) is not null)
            return [];
        string[] raw = text.Replace("\r\n", "\n").Split('\n');
        int LineOf(string needle)
        {
            string encoded = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping.Encode(needle);
            int at = Array.FindIndex(raw, l => l.Contains(encoded, StringComparison.Ordinal));
            return at < 0 ? 1 : at + 1;
        }
        var lines = new List<(int, string)> { (LineOf("name"), FirstLine(record!)) };
        lines.AddRange(record!.Neighbours.Select(w => (LineOf(w.Place), WayLine(w))));
        lines.AddRange(record.Here.Select(h => (LineOf(h.Text), HereLine(h))));
        lines.AddRange(record.NotHere.Select(h => (LineOf(h.Text), NotHereLine(h))));
        if (MapLine(record) is { } map)
            lines.Add((LineOf("map"), map));
        return lines;
    }

    /// <summary>
    /// The full save's findings about places, for <c>dmc records check</c>: <c>invalid</c>, a place record that does not
    /// read; <c>way-conflict</c> and <c>way-twice</c>, ways that cannot all be true or are written on two records
    /// (<see cref="PlaceWays.Findings"/>, plan 397); and <c>place-in-canon</c>, a line of canon's § Places that opens with
    /// the name or an alias of a place with a record, a fact with two homes, to move into the record.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<string> Findings(string campaignFolder)
    {
        var findings = new List<string>();
        string folder = PathIn(campaignFolder);
        if (!Directory.Exists(folder))
            return findings;
        foreach (string path in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
            if (Parse(Path.GetFileName(path), File.ReadAllText(path), out _) is { } bad)
                findings.Add("invalid: " + bad);
        var places = Read(campaignFolder);
        findings.AddRange(PlaceWays.Findings(places));
        string canon = Path.Combine(campaignFolder, "story", "canon.md");
        if (File.Exists(canon))
            findings.AddRange(CanonLinesToMove(places, File.ReadAllText(canon)));
        return findings;
    }

    /// <summary>
    /// The <c>place-in-canon</c> findings: each line of canon's § Places, outside comments, whose subject is a place
    /// with a record: the line opens with its name or an alias (<see cref="IsSubject"/>). A line about another place
    /// that only names it ("Millbrook, two hours east of Pinebrook") is not one.
    /// </summary>
    /// <param name="places">The campaign's place records.</param>
    /// <param name="canon">The text of <c>story/canon.md</c>.</param>
    public static List<string> CanonLinesToMove(IReadOnlyList<(string File, Record Record)> places, string canon)
    {
        var findings = new List<string>();
        if (places.Count == 0)
            return findings;
        var lines = canon.Replace("\r\n", "\n").Split('\n').Select(t => new Size.Line(t, 0, 0)).ToList();
        foreach (string line in Size.ReadSet.OutsideComments(Size.Measurement.SectionLines(lines, "Places")))
        {
            if (!line.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                continue;
            foreach (var (file, record) in places)
            {
                if (!record.Names.Any(n => IsSubject(line, n)))
                    continue;
                string shown = line.Trim().Length > 80 ? line.Trim()[..77] + "..." : line.Trim();
                findings.Add($"place-in-canon: story/canon.md § Places: \"{shown}\" names {record.Name}, which has a record: move it into {Folder}/{file}");
                break;
            }
        }
        return findings;
    }

    /// <summary>
    /// Whether a canon line opens with a name: after its <c>- </c>, any bold marks and a leading "the", the name (its own
    /// "the" left out too), ignoring case, followed by no letter or digit.
    /// </summary>
    /// <param name="line">A canon line.</param>
    /// <param name="name">A place's name or alias.</param>
    internal static bool IsSubject(string line, string name)
    {
        static string Bare(string text)
        {
            text = text.TrimStart().TrimStart('-').TrimStart().TrimStart('*').TrimStart();
            return text.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? text[4..].TrimStart() : text;
        }
        string body = Bare(line), bare = Bare(name);
        return bare.Length > 0 && body.StartsWith(bare, StringComparison.OrdinalIgnoreCase)
            && (body.Length == bare.Length || !char.IsLetterOrDigit(body[bare.Length]));
    }

    /// <summary>A string property, or null.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>A property that may be missing, null or a string; the string trimmed, or null for blank.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    /// <param name="value">The value.</param>
    /// <returns>The problem; null when the property is good.</returns>
    static string? Optional(JsonElement element, string name, out string? value)
    {
        value = null;
        if (!element.TryGetProperty(name, out var given) || given.ValueKind == JsonValueKind.Null)
            return null;
        if (given.ValueKind != JsonValueKind.String)
            return $"\"{name}\" must be a name or null";
        value = string.IsNullOrWhiteSpace(given.GetString()) ? null : given.GetString()!.Trim();
        return null;
    }

    /// <summary>A <c>{text, source}</c> object, both non-blank and nothing else.</summary>
    /// <param name="item">The object.</param>
    /// <param name="fact">The fact; null when it does not read.</param>
    /// <returns>The problem, worded to follow the field's name; null when the object is good.</returns>
    static string? Fact(JsonElement item, out Sourced? fact)
    {
        fact = null;
        if (item.ValueKind != JsonValueKind.Object)
            return "must be an object with text and source";
        foreach (var key in item.EnumerateObject())
            if (key.Name is not ("text" or "source"))
                return $"has an unknown key \"{key.Name}\" (text, source)";
        if (String(item, "text") is not { } text || string.IsNullOrWhiteSpace(text))
            return "has no text";
        if (String(item, "source") is not { } source || string.IsNullOrWhiteSpace(source))
            return $"(\"{text.Trim()}\") has no source";
        fact = new Sourced(text.Trim(), source.Trim());
        return null;
    }

    /// <summary>A list of <c>{text, source}</c> objects; missing is empty.</summary>
    /// <param name="element">The record.</param>
    /// <param name="name">The list's key.</param>
    /// <param name="facts">The facts.</param>
    /// <returns>The problem; null when the list is good.</returns>
    static string? Facts(JsonElement element, string name, out List<Sourced> facts)
    {
        facts = [];
        if (!element.TryGetProperty(name, out var list) || list.ValueKind == JsonValueKind.Null)
            return null;
        if (list.ValueKind != JsonValueKind.Array)
            return $"\"{name}\" must be a list";
        int n = 0;
        foreach (var item in list.EnumerateArray())
        {
            n++;
            if (Fact(item, out var fact) is { } bad)
                return $"{name} {n} {bad}";
            facts.Add(fact!);
        }
        return null;
    }

    /// <summary>A list of non-blank names, trimmed; null when it is not a list of strings.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    static List<string>? Names(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return null;
        var names = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
                return null;
            if (item.GetString() is { } s && !string.IsNullOrWhiteSpace(s))
                names.Add(s.Trim());
        }
        return names;
    }
}
