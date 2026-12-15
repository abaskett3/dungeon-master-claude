using Dmc.Size;

namespace Dmc.Campaign;

/// <summary>
/// The shared reader of a player option (plan 382): a <c>- **Label**: value</c> line of a <c>player-options.md</c>, outside
/// comments. (<c>CampaignLinks</c> keeps its own reader for the Continuity lines; <c>BreakReminder</c> reads the Break
/// offer line through it, file by file.) A campaign's own file overrides the general <c>adventures/player-options.md</c> line by line
/// (<c>kit/dm-rules.md</c> § Player options), so a value is looked for in the campaign's file first.
/// </summary>
internal static class PlayerOptions
{
    /// <summary>The name of a player options file, the general one and each campaign's.</summary>
    public const string FileName = "player-options.md";

    /// <summary>The heading, without <c>## </c>, of a campaign file's section of free-text overrides of the general file.</summary>
    public const string OverridesHeading = "Overrides for this campaign";

    /// <summary>
    /// The player options files of a DMC folder in the order a value is looked for: the campaign's own, when a campaign is
    /// given, then the general one. A file may not exist.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>, or null for the general file alone.</param>
    public static IReadOnlyList<string> Files(string dmcFolder, string? campaign)
    {
        string adventures = Path.Combine(dmcFolder, "adventures");
        return campaign is null
            ? [Path.Combine(adventures, FileName)]
            : [Path.Combine(adventures, campaign, FileName), Path.Combine(adventures, FileName)];
    }

    /// <summary>The value of an option: the campaign's line, else the general file's; null when neither file has the line.</summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name, or null for the general file alone.</param>
    /// <param name="label">The option's bold label, without the stars or the colon, compared ignoring case.</param>
    /// <exception cref="DmcException">A file exists and cannot be read (<see cref="Measurement.ReadLines"/>); a caller that must never fail catches it.</exception>
    public static string? Value(string dmcFolder, string? campaign, string label) =>
        Files(dmcFolder, campaign).Select(file => ValueIn(file, label)).FirstOrDefault(value => value is not null);

    /// <summary>The value of an option in one file; null when the file or the line is missing.</summary>
    /// <param name="path">The options file.</param>
    /// <param name="label">The option's bold label, compared ignoring case.</param>
    /// <exception cref="DmcException">The file exists and cannot be read.</exception>
    public static string? ValueIn(string path, string label) =>
        File.Exists(path) ? ValueIn(Measurement.ReadLines(path), label) : null;

    /// <summary>
    /// The value of the first line outside comments (<see cref="ReadSet.OutsideComments"/>, a comment within the line
    /// removed) that, trimmed, is a list item starting <c>**Label**:</c>, ignoring case; the rest of the line, trimmed.
    /// Null when there is none.
    /// </summary>
    /// <param name="lines">The lines of an options file.</param>
    /// <param name="label">The option's bold label.</param>
    public static string? ValueIn(IReadOnlyList<Line> lines, string label)
    {
        string head = $"**{label}**:";
        foreach (string text in ReadSet.OutsideComments(lines))
        {
            string item = text.TrimStart();
            if (!item.StartsWith('-'))
                continue;
            item = item[1..].TrimStart();
            if (item.StartsWith(head, StringComparison.OrdinalIgnoreCase))
                return item[head.Length..].Trim();
        }
        return null;
    }

    /// <summary>The texts of a section's lines outside comments, heading included; none when the file or the section is missing.</summary>
    /// <param name="path">The options file.</param>
    /// <param name="heading">The section's heading, without <c>## </c>, compared ignoring case.</param>
    /// <exception cref="DmcException">The file exists and cannot be read.</exception>
    public static IEnumerable<string> Section(string path, string heading) =>
        File.Exists(path) ? ReadSet.OutsideComments(Measurement.SectionLines(Measurement.ReadLines(path), heading)) : [];
}
