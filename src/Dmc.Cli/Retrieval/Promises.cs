using System.Text.Json;
using Dmc.PersonRecords;

namespace Dmc.Retrieval;

/// <summary>
/// A campaign's ledger of open-ended promises and debts, <c>story/promises.json</c> (plan 393, issue #387): each
/// promise with no end (a standing vow, a favour owed some day), once, with the people, places or things it is about.
/// The resume does not read it. The rows part of the hook prints an entry once a log part, when someone it is about
/// other than a PC is in the scene, or a place or thing it is about is named there (<see cref="RowsReminder.Lines"/>);
/// recall searches it as canon (<see cref="RecallScope.Build"/>); the edit hook refuses a ledger that does not read.
/// </summary>
internal static class Promises
{
    /// <summary>The file's path in a campaign folder, with forward slashes.</summary>
    public const string Label = "story/promises.json";

    /// <summary>The keys an entry may have.</summary>
    static readonly string[] EntryKeys = ["text", "about", "source"];

    /// <summary>One promise or debt.</summary>
    /// <param name="Text">Who owes what to whom, and on what condition.</param>
    /// <param name="About">The people, places or things whose presence brings it up, named as the records name them or in free text; at least one.</param>
    /// <param name="Source">Where it was set down: a scene (<c>s4.2</c>), a closed campaign's scene (<c>rorns-landing s41.2</c>), or the player's words.</param>
    internal sealed record Entry(string Text, IReadOnlyList<string> About, string Source);

    /// <summary>The ledger's path in a campaign folder.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, "story", "promises.json");

    /// <summary>A campaign's promises; none when the file is missing or does not pass <see cref="Parse"/>, so a bad file prints no hook lines.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static IReadOnlyList<Entry> Read(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return [];
        return Parse(File.ReadAllText(path), out var entries) is null ? entries : [];
    }

    /// <summary>
    /// Reads the ledger's text: an object with a <c>promises</c> list, each entry with a non-empty <c>text</c> and
    /// <c>source</c>, each on one line (the hook's log is matched line by line, so a line break would print it at every
    /// message), and an <c>about</c> list of at least one name.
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
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("promises", out var list) || list.ValueKind != JsonValueKind.Array)
                return $"{Label}: must be an object with a \"promises\" list";
            int n = 0;
            foreach (var item in list.EnumerateArray())
            {
                n++;
                if (item.ValueKind != JsonValueKind.Object)
                    return $"{Label}: promise {n} is not an object";
                foreach (var key in item.EnumerateObject())
                    if (!EntryKeys.Contains(key.Name, StringComparer.Ordinal))
                        return $"{Label}: promise {n} has an unknown key \"{key.Name}\" (a promise has text, about, source)";
                string? promise = Secrets.String(item, "text");
                string? source = Secrets.String(item, "source");
                if (string.IsNullOrWhiteSpace(promise))
                    return $"{Label}: promise {n} has no text";
                if (string.IsNullOrWhiteSpace(source))
                    return $"{Label}: promise {n} has no source";
                if (promise.Contains('\n') || promise.Contains('\r') || source.Contains('\n') || source.Contains('\r'))
                    return $"{Label}: promise {n} has a line break; keep its text and source on one line";
                if (Secrets.Names(item, "about") is not { Count: > 0 } about)
                    return $"{Label}: promise {n}'s \"about\" must be a list of at least one name";
                entries.Add(new Entry(promise.Trim(), about, source.Trim()));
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
    /// The promises a scene brings up: each whose <c>about</c> names someone in the scene who is not a PC (a PC is in
    /// every scene, so would bring up every promise), or names a place or thing that the scene's text holds as a whole
    /// word. A name is a person's when it is their full name or one of their words, whole (<see cref="Person"/>), so a
    /// place named for someone ("Rorn's lair") stays a place.
    /// </summary>
    /// <param name="index">The campaign's records.</param>
    /// <param name="promises">The ledger.</param>
    /// <param name="scene">Everyone present or named.</param>
    /// <param name="text">The game state's Scene section, the Present text without its bracketed notes, and the player's message.</param>
    public static List<Entry> About(RecordIndex index, IReadOnlyList<Entry> promises, IReadOnlyList<string> scene, string text) =>
        [.. promises.Where(p => p.About.Any(a => Person(index, a) is { Count: > 0 } people
            ? people.Any(person => scene.Contains(person, StringComparer.Ordinal) && !IsPc(index, person))
            : text.Length > 0 && Size.ReadSet.WholeWordAt(text, a) >= 0))];

    /// <summary>The persons whose full name, or one of whose name or usage words, is the whole of a name, ignoring case.</summary>
    /// <param name="index">The campaign's records.</param>
    /// <param name="name">The name.</param>
    static List<string> Person(RecordIndex index, string name) =>
        [.. index.Records.Where(r => string.Equals(r.Person, name, StringComparison.OrdinalIgnoreCase)
                || r.Rows.Any(w => w.Kind != RowKind.Relationship && string.Equals(w.Word, name, StringComparison.OrdinalIgnoreCase)))
            .Select(r => r.Person).Distinct(StringComparer.Ordinal)];

    /// <summary>One line per entry, <c>text (source)</c>, which recall searches as canon.</summary>
    /// <param name="promises">The ledger.</param>
    public static string Print(IReadOnlyList<Entry> promises) => string.Concat(promises.Select(p => $"{p.Text} ({p.Source})\n"));

    /// <summary>Whether a person is a PC: their record names a <c>pc-</c> sheet (<see cref="RecordSheet.IsPc"/>).</summary>
    /// <param name="index">The campaign's records.</param>
    /// <param name="person">The person.</param>
    static bool IsPc(RecordIndex index, string person) => index.Record(person)?.Sheet is { } sheet && RecordSheet.IsPc(sheet);
}
