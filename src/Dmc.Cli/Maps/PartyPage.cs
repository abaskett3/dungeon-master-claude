using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dmc.Sheets;

namespace Dmc.Maps;

/// <summary>
/// The map page's party strip, the combat sheet under it and the Sheets tab (plan 394, issue #395; plan 396, issue #401;
/// plan 405, issue #417): <c>maps/live-party.js</c>, one <c>dmcParty({...})</c> call that <c>live.html</c> polls beside
/// <c>live-data.js</c>. Built by <c>dmc</c> from <c>game-state.md</c> § Party status and the <c>combat</c> of the party's
/// records (<see cref="SheetExport.Party"/>, <see cref="CombatSheet"/>), never by the model. Nothing else of a record but
/// its scores and passive Perception is read into it, so no secret and nothing that is not combat can reach the page. The
/// Combat tracker and "With the party, not in it" are never read.
/// </summary>
internal static class PartyPage
{
    /// <summary>The data file, in the campaign's <c>maps/</c> folder beside <see cref="MapRedraw.PageFile"/>.</summary>
    public const string DataFile = "live-party.js";

    /// <summary>The standard from which every party member's record has a <c>combat</c> (migration 023), so a gap is reported.</summary>
    public const int CombatStandard = 23;

    /// <summary>How the data file starts: the version of the page it is for.</summary>
    static string Opening { get; } = "dmcParty({\"page\": \"" + MapPage.Version + "\", ";

    /// <summary>The Party status fields a card shows as text: what matters in a fight and is neither HP nor a resource.</summary>
    static readonly string[] CardLabels = ["Hit dice left", "Conditions", "Concentrating on", "Exhaustion", "Death saves", "Inspiration"];

    /// <summary>A Party status HP value that starts with "current / max", and its temporary HP when written as "temp N".</summary>
    static readonly Regex HpPattern = new(@"^\s*(\d+)\s*/\s*(\d+)(?:.*?\btemp\s*(\d+))?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>
    /// Whether the data file must be built again: it is missing or for another version of the page (<see cref="MapPage.Version"/>), or <c>game-state.md</c>, a file in
    /// <c>character-sheets/</c> or one in <c>records/</c> is newer (a strictly later modification time, as
    /// <see cref="MapRedraw.Pending"/> compares). The records of a campaign this one continues are not watched.
    /// </summary>
    /// <param name="campaign">The campaign folder.</param>
    public static bool Stale(string campaign)
    {
        string data = Path.Combine(campaign, "maps", DataFile);
        if (!File.Exists(data))
            return true;
        using (var reader = new StreamReader(data, Encoding.UTF8))
            if (reader.ReadLine() is not { } text || !text.StartsWith(Opening, StringComparison.Ordinal))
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
    /// The data file's text: <c>dmcParty({"page", "stamp", "asOf", "party"});</c>. <c>page</c> is the version of the page
    /// the data is for; a page of another version reloads itself. <c>party</c> holds one entry per Party status block that
    /// has a field of the template, a member of the party:
    /// <list type="bullet">
    /// <item><c>name</c>, and <c>names</c>, the block's name, its sheet's title and file name, for linking a map token to the member;</item>
    /// <item><c>pc</c>, whether its sheet is a player character's;</item>
    /// <item><c>hp</c>: current, max and temporary HP, or null when HP does not start "N / M"; <c>hpText</c>, the field as written, then only;</item>
    /// <item><c>maxHp</c> and <c>ac</c> from <c>combat</c>, or null;</item>
    /// <item><c>fields</c>: each field of <see cref="CardLabels"/> the block has, as its label and its value, for the card;</item>
    /// <item><c>parts</c>: Spell slots left and Class resources cut into their parts (<see cref="Parts"/>), for the card;</item>
    /// <item><c>sheet</c>: the combat sheet (<see cref="CombatSheet.Of"/>).</item>
    /// </list>
    /// Every text is escaped HTML. Gold, consumables and the notes under a field are not combat and are left out. The
    /// stamp is a hash of the rest, so the same party gives the same file.
    /// </summary>
    /// <param name="party">The party, read.</param>
    public static string Data(PartyRead party)
    {
        var members = new List<object?>();
        foreach (var (name, fields, sheet) in party.Blocks.Where(b => IsMember(b.Fields)))
        {
            SheetField? Field(string label) => fields.FirstOrDefault(f => string.Equals(f.Label, label, StringComparison.OrdinalIgnoreCase));
            List<object?>? hp = null;
            if (HpPattern.Match(Field("HP")?.Value ?? "") is { Success: true } m)
                hp = [Number(m.Groups[1].Value), Number(m.Groups[2].Value), m.Groups[3].Success ? Number(m.Groups[3].Value) : 0L];
            var names = new List<object?> { SheetMarkdown.Inline(name.Trim()) };
            if (sheet is not null)
            {
                names.Add(SheetMarkdown.Inline(sheet.Title));
                names.Add(SheetMarkdown.Inline(Path.GetFileNameWithoutExtension(sheet.File)));
            }
            var combat = CombatSheet.Written(sheet);
            members.Add(new PyDict
            {
                ["name"] = SheetMarkdown.Inline(name.Trim()),
                ["names"] = names,
                ["pc"] = sheet?.Kind == SheetKind.Pc,
                ["hp"] = hp,
                ["hpText"] = hp is null && Field("HP") is { } written ? SheetMarkdown.Inline(written.Value) : null,
                ["maxHp"] = (long?)combat?.MaxHp,
                ["ac"] = (long?)combat?.Ac,
                ["fields"] = CardLabels.Where(l => Field(l) is { Value.Length: > 0 }).Select(l => (object?)new List<object?> { l, SheetMarkdown.Inline(Field(l)!.Value) }).ToList(),
                ["parts"] = Parts(fields),
                ["sheet"] = CombatSheet.Of(sheet, fields),
            });
        }
        string body = PyJson.Dumps(new PyDict { ["asOf"] = SheetHtml.AsOfLine(party.AsOf), ["party"] = members });
        string stamp = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))[..16];
        return Opening + "\"stamp\": \"" + stamp + "\", " + body[1..] + ");\n";
    }

    /// <summary>Whether a Party status block is a member's: it has a field of the template. One without (shared supplies) has nothing to show.</summary>
    /// <param name="fields">The block's fields.</param>
    public static bool IsMember(IReadOnlyList<SheetField> fields) =>
        fields.Any(f => SheetLayouts.PartyLabels.Contains(f.Label, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// The spell slots and class resources for a card: an entry for each field that has any, with its <c>field</c> and its
    /// <c>items</c>, each a <c>text</c> and the squares <c>left</c> and <c>max</c>, both null for a part with no count, or
    /// one too long for squares, whose text is the whole part. Nothing of the value is dropped.
    /// </summary>
    /// <param name="fields">The block's fields.</param>
    static List<object?> Parts(IReadOnlyList<SheetField> fields) =>
        [.. Resource.Of(fields).GroupBy(r => r.Field).Select(g => new PyDict
        {
            ["field"] = g.Key,
            ["items"] = g.Select(r => (object?)new PyDict
            {
                ["text"] = SheetMarkdown.Inline(r.Text), ["left"] = r.Squares ? r.Left : null, ["max"] = r.Squares ? r.Max : null,
            }).ToList(),
        })];

    /// <summary>
    /// The party members whose sheet the page cannot draw in full, each with the reason (<see cref="CombatSheet.Gap"/>);
    /// none in a campaign below <see cref="CombatStandard"/>, whose records have no <c>combat</c> until the player accepts
    /// its migration.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A campaign file cannot be read.</exception>
    public static List<string> Gaps(string dmcFolder, string campaign) =>
        Campaign.StandardRecord.Read(Path.Combine(dmcFolder, "adventures", campaign), campaign) < CombatStandard ? []
            : [.. SheetExport.Party(dmcFolder, campaign).Blocks.Where(b => IsMember(b.Fields))
                .Select(b => (b.Name, Gap: CombatSheet.Gap(b.Sheet))).Where(b => b.Gap is not null).Select(b => $"{b.Name.Trim()}: {b.Gap}")];

    /// <summary>
    /// What <c>dmc records check</c> says of the page's sheets (plan 405): <c>no-combat</c> for each of <see cref="Gaps"/>,
    /// and <c>uses-nothing</c> for each <c>uses</c> that names no resource of its member, whose count the page cannot show.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="campaign">The campaign's folder name under <c>adventures/</c>.</param>
    /// <exception cref="DmcException">A campaign file cannot be read.</exception>
    public static List<string> Findings(string dmcFolder, string campaign) =>
        [.. Gaps(dmcFolder, campaign).Select(g => $"no-combat: {g}"),
         .. SheetExport.Party(dmcFolder, campaign).Blocks.Where(b => CombatSheet.Written(b.Sheet) is not null)
             .SelectMany(b => CombatSheet.UnnamedUses(CombatSheet.Written(b.Sheet)!, b.Fields).Select(uses => UsesNothing(b.Sheet!.Record!.Label, uses, b.Name)))];

    /// <summary>The line for a <c>uses</c> that names nothing.</summary>
    /// <param name="record">The record's label.</param>
    /// <param name="uses">What it names.</param>
    /// <param name="block">The member's Party status block.</param>
    public static string UsesNothing(string record, string uses, string block) =>
        $"uses-nothing: {record} combat uses \"{uses}\", which is not in {block.Trim()}'s Class resources or Spell slots left: give both the same name";

    /// <summary>A run of digits as a number, capped so an absurd value cannot overflow.</summary>
    /// <param name="digits">The digits.</param>
    internal static long Number(string digits) =>
        long.TryParse(digits.Length > 9 ? digits[..9] : digits, NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : 0;
}
