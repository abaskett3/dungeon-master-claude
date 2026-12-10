using System.Text.Json;

namespace Dmc.Calendar;

/// <summary>
/// A campaign's calendar and its weekday reference: what <c>dmc</c> reads and writes the campaign's dates with.
/// </summary>
/// <param name="System">The calendar.</param>
/// <param name="Reference">The weekday reference, for a week that runs through the year; else null.</param>
internal sealed record CampaignCalendar(CalendarSystem System, WeekdayReference? Reference)
{
    /// <summary>A text with each of its dates written full (<see cref="CalendarSystem.Full"/>).</summary>
    /// <param name="text">The text.</param>
    public string Full(string text) => System.Full(text, Reference);

    /// <summary>The calendar of a campaign that has no <c>calendar.json</c>: the default, with no reference.</summary>
    public static CampaignCalendar Default => new(CalendarSystem.Default, null);
}

/// <summary>
/// A campaign's <c>calendar.json</c> (spec 037 FR-010, FR-002; spec 056; <c>.docs/campaign-files.md</c>): the calendar
/// the campaign keeps (<c>calendar</c>: a shipped calendar's name, or a calendar of its own written out), a week of its
/// own that replaces the calendar's (<c>week</c>), the weekday reference a week that runs through the year is counted
/// from (<c>weekday</c>), and, in a campaign the calendar migration converts, the spans of its old calendar and the
/// holiday renames. A campaign without the file, or a file without <c>calendar</c>, keeps Harptos proper, which has no
/// week, so its dates have no weekday.
/// </summary>
internal static class CalendarFile
{
    /// <summary>The file's name, at the top of the campaign folder.</summary>
    public const string Name = "calendar.json";

    /// <summary>The file's path in a campaign folder.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Name);

    /// <summary>
    /// The campaign's calendar, for a command that returns what it can: a file that does not read gives the default
    /// calendar and no reference, so dates are returned as written (<c>records show</c>, <c>recall</c>, <c>lookup</c>,
    /// the record checks). <see cref="Load"/> names what is wrong.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static CampaignCalendar Of(string campaignFolder)
    {
        try
        {
            return Load(campaignFolder);
        }
        catch (DmcException)
        {
            return CampaignCalendar.Default;
        }
    }

    /// <summary>The campaign's calendar, or the reason it cannot be read.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <exception cref="DmcException">The file is not JSON, names no calendar the kit has, writes one that is no calendar, or gives a weekday reference that does not fit it.</exception>
    public static CampaignCalendar Load(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return CampaignCalendar.Default;
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DmcException($"{Name}: cannot be read ({e.Message})");
        }
        return Parse(text);
    }

    /// <summary>A calendar from the text of a <c>calendar.json</c>.</summary>
    /// <param name="text">The file's text.</param>
    /// <exception cref="DmcException">As <see cref="Load"/>.</exception>
    public static CampaignCalendar Parse(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return Of(doc.RootElement);
        }
        catch (JsonException e)
        {
            throw new DmcException($"{Name}: not JSON ({e.Message})");
        }
    }

    /// <summary>
    /// Whether the text of a <c>calendar.json</c> names its calendar (<c>calendar</c>), as a converted campaign's must, so a
    /// conversion never falls to the default calendar unseen. A text that is not a JSON object names none.
    /// </summary>
    /// <param name="text">The file's text.</param>
    public static bool NamesCalendar(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("calendar", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>A calendar from a parsed <c>calendar.json</c>.</summary>
    /// <param name="root">The file's root element.</param>
    /// <exception cref="DmcException">As <see cref="Load"/>.</exception>
    public static CampaignCalendar Of(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new DmcException($"{Name}: not an object");
        var system = CalendarSystem.Default;
        JsonElement? week = root.TryGetProperty("week", out var w) ? w : null;
        if (root.TryGetProperty("calendar", out var named))
        {
            try
            {
                system = named.ValueKind switch
                {
                    JsonValueKind.String => CalendarSystem.Shipped(named.GetString() ?? "")
                        ?? throw new DmcException($"no calendar \"{named.GetString()}\" in the kit ({string.Join(", ", CalendarSystem.ShippedNames)}); write a calendar of your own as an object"),
                    JsonValueKind.Object => CalendarSystem.Parse(named),
                    _ => throw new DmcException("\"calendar\" is a shipped calendar's name or a calendar of your own"),
                };
            }
            catch (DmcException e)
            {
                throw new DmcException($"{Name}: {e.Message}");
            }
        }
        if (week is { } replaced)
        {
            try
            {
                var (days, monthly) = CalendarSystem.ParseWeek(replaced, system.Name);
                system = system.WithWeek(days, monthly);
            }
            catch (DmcException e)
            {
                throw new DmcException($"{Name}: \"week\": {e.Message}");
            }
        }
        var reference = ReferenceOf(root, system, out string? error);
        if (error is not null)
            throw new DmcException($"{Name}: {error}");
        return new CampaignCalendar(system, reference);
    }

    /// <summary>
    /// The weekday reference in a parsed <c>calendar.json</c>, read with its calendar, or null with the reason: a
    /// reference that does not read, or one given for a calendar whose week needs none (no week, or a monthly one).
    /// </summary>
    /// <param name="root">The file's root element.</param>
    /// <param name="system">The campaign's calendar.</param>
    /// <param name="error">Why there is none, or null when the file has no <c>weekday</c>.</param>
    public static WeekdayReference? ReferenceOf(JsonElement root, CalendarSystem system, out string? error)
    {
        error = null;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("weekday", out var weekday))
            return null;
        if (!system.NeedsReference)
        {
            error = system.Weekdays.Count == 0
                ? $"\"weekday\" is given, but the {system.Name} calendar has no week: name the campaign's calendar in \"calendar\" (migration 015), or give it a \"week\""
                : $"\"weekday\" is given, but the {system.Name} calendar's week starts again each month and needs none";
            return null;
        }
        string? date = weekday.ValueKind == JsonValueKind.Object && weekday.TryGetProperty("date", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
        string? name = weekday.ValueKind == JsonValueKind.Object && weekday.TryGetProperty("is", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        if (system.First(date) is not { } at)
        {
            error = $"\"weekday\".\"date\" is not a {system.Name} date with its year: \"{date}\"";
            return null;
        }
        int index = name is null ? -1 : system.WeekdayIndex(name);
        if (index < 0)
        {
            error = $"\"weekday\".\"is\" is not a day of the week: \"{name}\"";
            return null;
        }
        return new WeekdayReference(at, index);
    }

    /// <summary>
    /// The calendar of the campaign a <c>dmc lookup</c> source names (<c>new-road</c>,
    /// <c>adventures/new-road/story/canon.md</c>), or null for a module, the rules, or no campaign.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="source">The source as given.</param>
    public static CampaignCalendar? ForSource(string dmcFolder, string source)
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
        return Directory.Exists(campaign) ? Of(campaign) : null;
    }
}
