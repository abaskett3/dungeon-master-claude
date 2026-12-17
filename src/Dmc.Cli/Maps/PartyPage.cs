using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Sheets;

namespace Dmc.Maps;

/// <summary>
/// The map page's Party and Sheets tabs (plan 394, issue #395): <c>maps/live-party.js</c>, one <c>dmcParty({...})</c>
/// call that <c>live.html</c> polls beside <c>live-data.js</c>. Built by <c>dmc</c> from <c>game-state.md</c> § Party
/// status and the party's sheets, never by the model, through the reader and allow-list of <c>dmc sheet</c>
/// (<see cref="SheetExport.Party"/>, <see cref="SheetLayouts"/>), so nothing a printed sheet leaves out reaches the page.
/// The Combat tracker and "With the party, not in it" are never read.
/// </summary>
internal static class PartyPage
{
    /// <summary>The data file, in the campaign's <c>maps/</c> folder beside <see cref="MapRedraw.PageFile"/>.</summary>
    public const string DataFile = "live-party.js";

    /// <summary>A Party status HP value that starts with "current / max", and its temporary HP when written as "temp N".</summary>
    static readonly Regex HpPattern = new(@"^\s*(\d+)\s*/\s*(\d+)(?:.*?\btemp\s*(\d+))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// Whether the data file must be built again: it is missing, or <c>game-state.md</c>, a file in
    /// <c>character-sheets/</c> or one in <c>records/</c> is newer (a strictly later modification time, as
    /// <see cref="MapRedraw.Pending"/> compares). The records of a campaign this one continues are not watched.
    /// </summary>
    /// <param name="campaign">The campaign folder.</param>
    public static bool Stale(string campaign)
    {
        string data = Path.Combine(campaign, "maps", DataFile);
        if (!File.Exists(data))
            return true;
        DateTime built = File.GetLastWriteTimeUtc(data);
        bool Newer(string path) => File.GetLastWriteTimeUtc(path) > built;
        if (File.Exists(Path.Combine(campaign, "game-state.md")) && Newer(Path.Combine(campaign, "game-state.md")))
            return true;
        foreach (string folder in new[] { "character-sheets", "records" })
        {
            string path = Path.Combine(campaign, folder);
            if (Directory.Exists(path) && Directory.EnumerateFiles(path).Any(Newer))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Builds the data file and writes it when its text differs from the file's; otherwise only marks the file as new,
    /// so <see cref="Stale"/> is false again and the page, which redraws on a new stamp, is left alone.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A campaign file cannot be read.</exception>
    public static void Write(string dmcFolder, string campaign)
    {
        string path = Path.Combine(dmcFolder, "adventures", campaign, "maps", DataFile);
        string text = Data(SheetExport.Party(dmcFolder, campaign));
        if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text)
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        else
            MapPage.WriteText(path, text);
    }

    /// <summary>
    /// The data file's text: <c>dmcParty({"stamp", "asOf", "party", "sheets", "notShown"});</c>. <c>party</c> holds one
    /// entry per Party status block that has a field of the template: its name, <c>hp</c> (current, max and temporary HP, or null when HP does not start
    /// "N / M") and its fields, only those of the template (<see cref="SheetLayouts.PartyLabels"/>), each value as HTML.
    /// <c>sheets</c> is the HTML of each member's sheet that passes <c>dmc sheet</c>'s check on its own;
    /// <c>notShown</c> names the members whose sheet does not. Every text is escaped (<see cref="SheetMarkdown"/>). The
    /// stamp is a hash of the rest, so the same party gives the same file.
    /// </summary>
    /// <param name="party">The party, read.</param>
    public static string Data(PartyRead party)
    {
        var members = new List<object?>();
        foreach (var (name, fields) in party.Blocks)
        {
            var shown = new List<object?>();
            List<object?>? hp = null;
            foreach (string label in SheetLayouts.PartyLabels)
            {
                if (fields.FirstOrDefault(f => string.Equals(f.Label, label, StringComparison.OrdinalIgnoreCase)) is not { } field)
                    continue;
                shown.Add(new List<object?> { label, SheetHtml.Field(field) });
                if (label == "HP" && HpPattern.Match(field.Value) is { Success: true } m)
                    hp = [Number(m.Groups[1].Value), Number(m.Groups[2].Value), m.Groups[3].Success ? Number(m.Groups[3].Value) : 0L];
            }
            if (shown.Count > 0) // a block with none of the template's fields (shared supplies) has nothing to show
                members.Add(new PyDict { ["name"] = SheetMarkdown.Inline(name.Trim()), ["hp"] = hp, ["fields"] = shown });
        }
        var passed = party.Sheets.Where(s => SheetCheck.Run([s]).Findings.Count == 0).ToList();
        var payload = new PyDict
        {
            ["asOf"] = SheetHtml.AsOfLine(party.AsOf),
            ["party"] = members,
            ["sheets"] = SheetHtml.Sections(passed, SheetHtml.AsOfLine(party.AsOf), history: false),
            ["notShown"] = party.Sheets.Except(passed).Select(s => (object?)SheetMarkdown.Inline(s.Title)).ToList(),
        };
        string body = PyJson.Dumps(payload);
        string stamp = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))[..16];
        return "dmcParty({\"stamp\": \"" + stamp + "\", " + body[1..] + ");\n";
    }

    /// <summary>A run of digits as a number, capped so an absurd value cannot overflow.</summary>
    /// <param name="digits">The digits.</param>
    static long Number(string digits) =>
        long.TryParse(digits.Length > 9 ? digits[..9] : digits, NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : 0;
}
