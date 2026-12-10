using System.Text.Json;

namespace Dmc.Calendar;

/// <summary>
/// A campaign's <c>calendar.json</c> (spec 037 FR-010, FR-002; <c>.docs/campaign-files.md</c>): the weekday reference
/// every weekday is counted from, and, in a campaign the calendar migration converts, the spans of its old calendar and
/// the holiday renames. A campaign without the file has no reference, and <c>dmc</c> prints its dates without a weekday.
/// </summary>
internal static class CalendarFile
{
    /// <summary>The file's name, at the top of the campaign folder.</summary>
    public const string Name = "calendar.json";

    /// <summary>The file's path in a campaign folder.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Name);

    /// <summary>
    /// The campaign's weekday reference, or null when it has no <c>calendar.json</c> or the file gives none that reads
    /// (<c>{"weekday": {"date": "the 1st of Hammer, 1494 DR", "is": "Tuesday"}}</c>).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static WeekdayReference? Reference(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return ReferenceOf(doc.RootElement, out _);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The weekday reference of the campaign a <c>dmc lookup</c> source names (<c>new-road</c>,
    /// <c>adventures/new-road/story/canon.md</c>), or null for a module, the rules, or a campaign with none.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="source">The source as given.</param>
    public static WeekdayReference? ReferenceForSource(string dmcFolder, string source)
    {
        string s = source.Replace('\\', '/').TrimStart('/');
        if (s.StartsWith("modules/", StringComparison.Ordinal) || s == "rules" || s.StartsWith("rules/", StringComparison.Ordinal))
            return null;
        if (s.StartsWith("adventures/", StringComparison.Ordinal))
            s = s["adventures/".Length..];
        string name = s.Split('/')[0];
        if (name.Length == 0 || name is "." or "..")
            return null;
        string campaign = Path.Combine(dmcFolder, "adventures", name);
        return Directory.Exists(campaign) ? Reference(campaign) : null;
    }

    /// <summary>The weekday reference in a parsed <c>calendar.json</c>, or null with the reason.</summary>
    /// <param name="root">The file's root element.</param>
    /// <param name="error">Why there is none, or null when the file has no <c>weekday</c>.</param>
    public static WeekdayReference? ReferenceOf(JsonElement root, out string? error)
    {
        error = null;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("weekday", out var weekday))
            return null;
        string? date = weekday.ValueKind == JsonValueKind.Object && weekday.TryGetProperty("date", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
        string? name = weekday.ValueKind == JsonValueKind.Object && weekday.TryGetProperty("is", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        if (Harptos.First(date) is not { } at)
        {
            error = $"\"weekday\".\"date\" is not a Harptos date with its year: \"{date}\"";
            return null;
        }
        int index = name is null ? -1 : Harptos.WeekdayIndex(name);
        if (index < 0)
        {
            error = $"\"weekday\".\"is\" is not a day of the week: \"{name}\"";
            return null;
        }
        return new WeekdayReference(at, index);
    }

    /// <summary>What is wrong with a campaign's <c>calendar.json</c>, one line each; none when it is absent or well formed.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static List<string> Check(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return [];
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            ReferenceOf(doc.RootElement, out string? error);
            return error is null ? [] : [$"{Name}: {error}"];
        }
        catch (JsonException e)
        {
            return [$"{Name}: not JSON ({e.Message})"];
        }
    }

    /// <summary>The text of a <c>calendar.json</c> holding only a weekday reference, as <c>dmc-new-campaign</c> writes it.</summary>
    /// <param name="reference">The reference.</param>
    public static string Write(WeekdayReference reference) =>
        "{\n  \"weekday\": { \"date\": \"" + Harptos.Text(reference.Date) + "\", \"is\": \"" + Harptos.Weekdays[reference.Weekday] + "\" }\n}\n";
}
