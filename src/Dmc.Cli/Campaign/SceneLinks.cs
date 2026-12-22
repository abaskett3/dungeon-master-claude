using System.Text.Json;
using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.Campaign;

/// <summary>
/// Names the campaign of each scene in what a sequel takes from the campaigns before it, so <c>s4.2</c> of the old one is
/// never read as the sequel's own (specs 055 and 397, plan 399). A text's bare scenes are those of the campaign its own
/// source names, which may be one before the closed campaign, and of the closed campaign otherwise.
/// </summary>
/// <param name="campaigns">Every campaign folder name a text may give.</param>
/// <param name="sessions">The session numbers of a campaign; a scene of a session it lacks is left alone.</param>
internal sealed partial class SceneLinks(IReadOnlyList<string> campaigns, Func<string, IEnumerable<string>> sessions)
{
    /// <summary>The sessions of each campaign asked for so far. 0 is a campaign's setup.</summary>
    readonly Dictionary<string, HashSet<string>> _sessions = new(StringComparer.Ordinal);

    /// <summary>A scene of a campaign alone, <c>sN</c> or <c>sN.M</c>, with no campaign before it.</summary>
    [GeneratedRegex(@"^s\d+(\.\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex OwnScene();

    /// <summary>The links of a sequel: its digests' spines say which sessions each campaign had.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="sequelFolder">The sequel's folder, its digests in it.</param>
    public static SceneLinks Of(string root, string sequelFolder) => new(
        [.. new[] { Path.Combine(sequelFolder, SequelDigest.FolderName), Path.Combine(root, "adventures") }.Where(Directory.Exists)
            .SelectMany(f => new DirectoryInfo(f).EnumerateDirectories()).Select(d => d.Name).Distinct(StringComparer.Ordinal)],
        campaign => SequelDigest.SpineSessions(sequelFolder, campaign));

    /// <summary>The campaign a source's scene is of; null for a source that is no scene or names none.</summary>
    /// <param name="source">The source.</param>
    public static string? CampaignOf(string? source) => source is null ? null : RecordSource.Scene(source.Trim())?.Campaign;

    /// <summary>A text with its campaign's name on its scenes (<see cref="SequelDigest.LinkScenesIn"/>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="closed">The campaign it comes from.</param>
    /// <param name="source">The text's own source, which may name an earlier campaign; null for none.</param>
    public string Text(string text, string closed, string? source = null)
    {
        string owner = CampaignOf(source) ?? closed;
        return SequelDigest.LinkScenesIn(text, owner, campaigns, SessionsOf(owner));
    }

    /// <summary>A campaign's session numbers, read once.</summary>
    /// <param name="campaign">The campaign.</param>
    HashSet<string> SessionsOf(string campaign)
    {
        if (!_sessions.TryGetValue(campaign, out var known))
            _sessions[campaign] = known = [.. sessions(campaign), "0"];
        return known;
    }

    /// <summary>The first scene of a text that names no campaign and a session the closed campaign never had, such as the <c>s20</c> of <c>by s20</c>; null for none.</summary>
    /// <param name="text">The text.</param>
    /// <param name="closed">The closed campaign.</param>
    public string? Unplayed(string text, string closed) => SequelDigest.SceneInText().Matches(text)
        .FirstOrDefault(m => !SessionsOf(closed).Contains(m.Groups[1].Value) && !campaigns.Any(c => SequelDigest.EndsWithCampaign(text[..m.Index], c)))?.Value;

    /// <summary>A source with its campaign's name; one that names a campaign, the player's own words, <c>setup</c> and <c>inference</c> stay as they are.</summary>
    /// <param name="source">The source.</param>
    /// <param name="closed">The campaign it comes from.</param>
    public string Source(string source, string closed) =>
        OwnScene().IsMatch(source.Trim()) ? $"{closed} {source.Trim()}"
            : CampaignOf(source) is not null || source.TrimStart().StartsWith("player:", StringComparison.Ordinal) ? source : Text(source, closed);

    /// <summary>
    /// The scenes a linked text names, in order, each with its campaign. Only the first scene of a part has the name written
    /// before it (<see cref="SequelDigest.LinkScenesIn"/>), so a later one is of the campaign named last, when that one had the session.
    /// </summary>
    /// <param name="text">The text, its scenes linked.</param>
    public IEnumerable<string> Scenes(string text)
    {
        string? last = null;
        foreach (Match scene in SequelDigest.SceneInText().Matches(text))
        {
            string? named = campaigns.FirstOrDefault(c => SequelDigest.EndsWithCampaign(text[..scene.Index], c));
            last = named ?? last;
            if (named is not null || last is not null && SessionsOf(last).Contains(scene.Groups[1].Value))
                yield return $"{last} {scene.Value}";
        }
    }

    /// <summary>
    /// A JSON file of the closed campaign with its lists' texts and sources linked and every other character as it was:
    /// a record, the minor table, the promises and the secrets keep their one entry a line.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <param name="closed">The closed campaign.</param>
    /// <param name="lists">The file's lists.</param>
    /// <param name="texts">The fields of an entry that hold text; its <c>source</c> is always linked.</param>
    /// <param name="sourced">True when an entry is one fact, so its source says whose scenes its text names; false for a minor row, which play adds to and whose source stays.</param>
    /// <returns>The linked text; null when the file is no JSON object.</returns>
    public string? Json(string json, string closed, string[] lists, string[] texts, bool sourced = true)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return null;
            foreach (string list in lists)
            {
                if (!doc.RootElement.TryGetProperty(list, out var entries) || entries.ValueKind != JsonValueKind.Array)
                    continue;
                int at = -1;
                foreach (var entry in entries.EnumerateArray())
                {
                    at++;
                    if (entry.ValueKind != JsonValueKind.Object)
                        continue;
                    string? source = sourced ? RecordFiles.String(entry, "source") : null;
                    foreach (string field in (string[])[.. texts, "source"])
                    {
                        if (RecordFiles.String(entry, field) is not { } value)
                            continue;
                        string linked = field == "source" || OwnScene().IsMatch(value.Trim()) ? Source(value, closed) : Text(value, closed, source);
                        if (linked != value)
                            json = RecordSplice.Set(json, list, at, field, linked);
                    }
                }
            }
            return json;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
