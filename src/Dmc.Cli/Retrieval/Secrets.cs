using System.Text.Json;
using Dmc.PersonRecords;

namespace Dmc.Retrieval;

/// <summary>
/// A campaign's ledger of who knows each secret, <c>story/secrets.json</c> (plan 058, issue #253): each secret once,
/// with the people it is about and the people who know it. Anyone not in <c>knownBy</c> does not know it. The rows part
/// of the hook prints, for each person in the scene, the secrets about someone there that they do not know
/// (<see cref="RowsReminder.Block"/>); <see cref="CheckEdit"/> checks each edit of the file.
/// </summary>
internal static class Secrets
{
    /// <summary>The file's path in a campaign folder, with forward slashes.</summary>
    public const string Label = "story/secrets.json";

    /// <summary>The keys an entry may have.</summary>
    static readonly string[] EntryKeys = ["text", "about", "knownBy", "source"];

    /// <summary>One secret.</summary>
    /// <param name="Text">What the secret is.</param>
    /// <param name="About">The people, places or things it is about, named as the records name them or in free text; empty for none.</param>
    /// <param name="KnownBy">The people who know it.</param>
    /// <param name="Source">Where it was set down: a scene (<c>s4.2</c>), <c>setup</c>, <c>brief</c>, or the player's words.</param>
    internal sealed record Entry(string Text, IReadOnlyList<string> About, IReadOnlyList<string> KnownBy, string Source);

    /// <summary>The ledger's path in a campaign folder.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, "story", "secrets.json");

    /// <summary>A campaign's secrets; none when the file is missing or does not pass <see cref="Parse"/>, so a bad file prints no hook lines.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static IReadOnlyList<Entry> Read(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return [];
        return Parse(File.ReadAllText(path), out var entries) is null ? entries : [];
    }

    /// <summary>
    /// Reads the ledger's text: an object with a <c>secrets</c> list, each entry with a non-empty <c>text</c> and
    /// <c>source</c>, <c>about</c> a list of names or missing or null (a secret about no one and nothing, such as a
    /// dungeon's trap, the maintainer's ruling of 2026-12-10), and <c>knownBy</c> a list of names (empty when no one knows it).
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="entries">The entries; empty when it does not read.</param>
    /// <returns>The first problem, in one line; null when the text is a good ledger.</returns>
    public static string? Parse(string text, out List<Entry> entries)
    {
        entries = [];
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("secrets", out var list) || list.ValueKind != JsonValueKind.Array)
                return $"{Label}: must be an object with a \"secrets\" list";
            int n = 0;
            foreach (var item in list.EnumerateArray())
            {
                n++;
                if (item.ValueKind != JsonValueKind.Object)
                    return $"{Label}: secret {n} is not an object";
                foreach (var key in item.EnumerateObject())
                    if (!EntryKeys.Contains(key.Name, StringComparer.Ordinal))
                        return $"{Label}: secret {n} has an unknown key \"{key.Name}\" (a secret has text, about, knownBy, source)";
                string? secret = String(item, "text");
                string? source = String(item, "source");
                if (string.IsNullOrWhiteSpace(secret))
                    return $"{Label}: secret {n} has no text";
                if (string.IsNullOrWhiteSpace(source))
                    return $"{Label}: secret {n} has no source";
                var about = item.TryGetProperty("about", out var given) && given.ValueKind != JsonValueKind.Null ? Names(item, "about") : [];
                if (about is null)
                    return $"{Label}: secret {n}'s \"about\" must be a list of names";
                if (Names(item, "knownBy") is not { } knownBy)
                    return $"{Label}: secret {n}'s \"knownBy\" must be a list of names";
                entries.Add(new Entry(secret.Trim(), about, knownBy, source.Trim()));
            }
            return null;
        }
        catch (JsonException e)
        {
            entries = [];
            return $"{Label}: not valid JSON (line {(e.LineNumber ?? 0) + 1})";
        }
    }

    /// <summary>
    /// Checks an edit of the ledger: the new file reads (<see cref="Parse"/>), and no one has left the <c>knownBy</c> of a
    /// secret, found in the new file by its text, or else at the same place in the list (so rewording a secret in the
    /// same edit does not hide a dropped name). Whole entries may go (plan 407), but not in an edit that also rewords one:
    /// which entry was reworded cannot be told then, so a dropped name could hide. A name dropped by an edit is more likely a slip than a person forgetting.
    /// Without the file as it was, or when it did not read, only the new file is checked.
    /// </summary>
    /// <param name="newText">The file after the edit.</param>
    /// <param name="oldText">The file before it; null or empty for a new file or none given.</param>
    /// <returns>The refusal, in one line; null when the edit stands.</returns>
    public static string? CheckEdit(string newText, string? oldText)
    {
        if (Parse(newText, out var now) is { } bad)
            return bad;
        if (string.IsNullOrEmpty(oldText) || Parse(oldText, out var before) is not null)
            return null;
        bool fewer = now.Count < before.Count;
        if (fewer && now.Any(e => before.All(b => !string.Equals(b.Text, e.Text, StringComparison.Ordinal))))
            return $"{Label}: this edit deletes a secret and rewords or adds another; put the file back first, then delete in one edit, reword or add in a second, with everyone who knew it still in knownBy";
        for (int i = 0; i < before.Count; i++)
        {
            var old = before[i];
            var same = now.FirstOrDefault(e => string.Equals(e.Text, old.Text, StringComparison.Ordinal)) ?? (!fewer && i < now.Count ? now[i] : null);
            if (same is null)
                continue;
            if (old.KnownBy.FirstOrDefault(k => !same.KnownBy.Contains(k, StringComparer.OrdinalIgnoreCase)) is { } gone)
                return $"{Label}: \"{gone}\" left the knownBy of \"{old.Text}\"; a person who learned a secret keeps it";
        }
        return null;
    }

    /// <summary>
    /// The secrets a person in a scene does not know: each whose <c>about</c> names someone in the scene, or a place or
    /// thing (a name that means no person with a record) that the scene's text names as a whole word, and whose
    /// <c>knownBy</c> does not name the person. A secret about nothing is never printed. Names of people match as the
    /// rows part matches a message (<see cref="RecordIndex.Named"/>: in full, or by a word whose rows all mean one
    /// person), exactly, ignoring case, or by a record's own name row (every person whose record has that name).
    /// </summary>
    /// <param name="index">The campaign's records.</param>
    /// <param name="secrets">The ledger.</param>
    /// <param name="person">The person.</param>
    /// <param name="scene">Everyone present or named.</param>
    /// <param name="text">The game state's Scene section, the Present text without its bracketed notes, and the player's message, searched for places and things.</param>
    public static List<Entry> NotKnownBy(RecordIndex index, IReadOnlyList<Entry> secrets, string person, IReadOnlyList<string> scene, string text = "") =>
        [.. secrets.Where(s => (Means(index, s.About).Any(p => scene.Contains(p, StringComparer.Ordinal))
                                || s.About.Any(a => text.Length > 0 && Means(index, [a]).Count == 0 && Size.ReadSet.WholeWordAt(text, a) >= 0))
                               && !Means(index, s.KnownBy).Contains(person, StringComparer.Ordinal))];

    /// <summary>The persons with records that a list of names means.</summary>
    /// <param name="index">The campaign's records.</param>
    /// <param name="names">The names.</param>
    static List<string> Means(RecordIndex index, IReadOnlyList<string> names) =>
        [.. names.SelectMany(n => index.Named(n)
                .Concat(index.Records.Select(r => r.Person).Where(p => string.Equals(p, n.Trim(), StringComparison.OrdinalIgnoreCase)))
                .Concat(index.Records.Where(r => r.Rows.Any(w => w.Kind == "name" && string.Equals(w.Word, n.Trim(), StringComparison.OrdinalIgnoreCase))).Select(r => r.Person)))
            .Distinct(StringComparer.Ordinal)];

    /// <summary>A string property, or null.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    internal static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>A list of non-blank names, trimmed; null when the property is missing or not a list of strings.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The property.</param>
    internal static List<string>? Names(JsonElement element, string name)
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
