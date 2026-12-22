using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Dmc.PersonRecords;

/// <summary>
/// Changes to a record's JSON text that touch one entry and leave every other character as it was (plan 399): the file
/// DMC reads keeps its one-entry-a-line layout, and an entry that moves to an archive and back is the same text. The
/// lists are the top-level ones of a file in <c>records/</c>: <c>rows</c>, <c>limits</c>, <c>facts</c>, <c>lists</c> and <c>minor</c>.
/// </summary>
internal static class RecordSplice
{
    /// <summary>What goes between two entries when the list has none to copy it from.</summary>
    const string Between = ",\n    ";

    /// <summary>Where one entry of a list stands in the text.</summary>
    /// <param name="Start">The index of its first character.</param>
    /// <param name="End">The index after its last.</param>
    public readonly record struct Span(int Start, int End);

    /// <summary>The entries of a top-level list, in order; null when the text is no JSON object or has no such list.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="list">The list's key.</param>
    /// <param name="array">Where the list stands, its brackets included.</param>
    public static List<Span>? Entries(string json, string list, out Span array)
    {
        array = default;
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            var reader = new Utf8JsonReader(bytes);
            int At(long offset) => Encoding.UTF8.GetCharCount(bytes, 0, checked((int)offset));
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return null;
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool wanted = reader.ValueTextEquals(list);
                reader.Read();
                if (!wanted || reader.TokenType != JsonTokenType.StartArray)
                {
                    reader.Skip();
                    continue;
                }
                int open = At(reader.TokenStartIndex);
                var entries = new List<Span>();
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    int start = At(reader.TokenStartIndex);
                    reader.Skip();
                    entries.Add(new Span(start, At(reader.BytesConsumed)));
                }
                array = new Span(open, At(reader.BytesConsumed));
                return entries;
            }
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The text of an entry.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="span">The entry.</param>
    public static string Of(string json, Span span) => json[span.Start..span.End];

    /// <summary>Puts entries into a list at an index, one a line, laid out as the list's others are; a list that is missing is added last.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="list">The list's key.</param>
    /// <param name="at">The index the first new entry gets, from 0 to the list's length.</param>
    /// <param name="entries">Each new entry's JSON.</param>
    public static string Insert(string json, string list, int at, IReadOnlyList<string> entries)
    {
        if (entries.Count == 0)
            return json;
        if (Entries(json, list, out var array) is not { } held)
        {
            int end = json.LastIndexOf('}');
            return $"{json[..end].TrimEnd()},\n  \"{list}\": [\n    {string.Join(Between, entries)}\n  ]\n{json[end..]}";
        }
        if (held.Count == 0)
            return $"{json[..array.Start]}[\n    {string.Join(Between, entries)}\n  ]{json[array.End..]}";
        string between = held.Count > 1 ? json[held[0].End..held[1].Start] : Between;
        string added = string.Join(between, entries);
        return at < held.Count
            ? json.Insert(held[at].Start, added + between)
            : json.Insert(held[^1].End, between + added);
    }

    /// <summary>Takes a run of entries out of a list, with what stood between them and the next.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="list">The list's key.</param>
    /// <param name="from">The index of the first entry to take.</param>
    /// <param name="count">How many to take.</param>
    public static string Remove(string json, string list, int from, int count)
    {
        if (count == 0 || Entries(json, list, out var array) is not { } held)
            return json;
        if (from == 0 && count == held.Count)
            return $"{json[..array.Start]}[]{json[array.End..]}";
        return from + count < held.Count
            ? json.Remove(held[from].Start, held[from + count].Start - held[from].Start)
            : json.Remove(held[from - 1].End, held[^1].End - held[from - 1].End);
    }

    /// <summary>Gives one text field of an entry a new value; the field is added at the entry's end when it has none.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="list">The list's key.</param>
    /// <param name="at">The entry's index.</param>
    /// <param name="field">The field.</param>
    /// <param name="value">Its new value.</param>
    public static string Set(string json, string list, int at, string field, string value)
    {
        var span = Entries(json, list, out _)![at];
        string entry = Of(json, span);
        byte[] bytes = Encoding.UTF8.GetBytes(entry);
        var reader = new Utf8JsonReader(bytes);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool wanted = reader.ValueTextEquals(field);
            reader.Read();
            int start = Encoding.UTF8.GetCharCount(bytes, 0, (int)reader.TokenStartIndex);
            reader.Skip();
            if (wanted)
                return json[..(span.Start + start)] + Quote(value) + json[(span.Start + Encoding.UTF8.GetCharCount(bytes, 0, (int)reader.BytesConsumed))..];
        }
        int close = entry.LastIndexOf('}');
        string body = entry[..close].TrimEnd();
        return $"{json[..span.Start]}{body}{(body == "{" ? " " : ", ")}{Quote(field)}: {Quote(value)}{entry[body.Length..]}{json[span.End..]}";
    }

    /// <summary>Adds a top-level text field on its own line after another; the text as it was when it has no field of that name.</summary>
    /// <param name="json">The file's text.</param>
    /// <param name="after">The field it goes after.</param>
    /// <param name="field">The new field.</param>
    /// <param name="value">Its value.</param>
    public static string Add(string json, string after, string field, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        var reader = new Utf8JsonReader(bytes);
        reader.Read();
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool wanted = reader.ValueTextEquals(after);
            reader.Read();
            reader.Skip();
            if (wanted)
                return json.Insert(Encoding.UTF8.GetCharCount(bytes, 0, (int)reader.BytesConsumed), $",\n  {Quote(field)}: {Quote(value)}");
        }
        return json;
    }

    /// <summary>An entry's JSON on one line, its fields in the order given; an empty value is left out.</summary>
    /// <param name="fields">Each field and its text.</param>
    public static string Entry(params (string Field, string Value)[] fields) =>
        "{ " + string.Join(", ", fields.Where(f => f.Value.Length > 0).Select(f => $"{Quote(f.Field)}: {Quote(f.Value)}")) + " }";

    /// <summary>A text as a JSON string, its letters and quotation marks kept readable.</summary>
    /// <param name="text">The text.</param>
    public static string Quote(string text) => $"\"{JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
}
