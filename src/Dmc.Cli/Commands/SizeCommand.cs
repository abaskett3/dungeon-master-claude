using Dmc.Size;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc size [NAME] [--check | --arc] [--folder PATH]</c>: what a resume of a campaign reads, in tokens (estimated at 2 for 5 characters),
/// with what to trim. It lists the files <c>dmc-resume-campaign</c> step 2 reads, by that step's rules, and the part of
/// each; the full report adds the total, the largest sections and the flags, and <c>--check</c>, the form DMC runs in
/// play, prints only the flags, a <c>module:</c> line when its module fails <c>dmc module check</c> (spec 012), any
/// problem with the campaign's link lines and its legacy lines (spec 011), or nothing when all is well. <c>--arc</c>, the
/// form the full save runs, prints only the Arc plan's flags (<see cref="ArcFlags"/>, spec 016 FR-026), kept out of
/// <c>--check</c> so they never reach the player.
/// </summary>
/// <remarks>
/// It never writes, moves or deletes a file. A measured campaign exits 0 whatever the flags, because DMC acts on what it
/// reads and a non-zero exit would show as a tool error (research R7); a failure is one line and exit 1, a usage mistake
/// exit 2. The work is in <c>Dmc.Size</c>, which takes the DMC folder as a parameter; only this class finds it, from
/// <c>--folder</c> or <see cref="DmcFolder.Require"/>.
/// </remarks>
public sealed class SizeCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "size";

    /// <inheritdoc />
    public string Summary => "what a resume reads, in estimated tokens, with what to trim: dmc size [NAME] [--check | --arc] [--folder PATH]";

    /// <summary>The text <c>--help</c> prints: usage, the two forms and what the options mean.</summary>
    // A checkout with CRLF line endings makes the literal CRLF too; the program always prints "\n".
    static readonly string Help = """
usage: dmc size [NAME] [--check | --arc] [--folder PATH]

Measures what a resume of a campaign reads: each file dmc-resume-campaign reads, the part of it the resume reads, and
its size in tokens (estimated at 2 for 5 characters, which matches what Claude Code counts within a few percent), with
the total of what reading them costs, the largest sections and anything to trim (a file near the Read tool's cap, over
its budget, leftovers the full save should clear), and a line when the whole has grown very large. It changes nothing.

  NAME      a campaign folder in adventures/ (default: the active campaign)
  --check   print only what to act on, one line each, and nothing when all is well (the form DMC runs in play):
            the flags, then a "module:" line when the module of a module campaign fails dmc module check,
            then any problem with the links of this campaign or an open linked one (a "notice:"
            line each, at most three), then a "legacy:" line for each linked campaign's legacy.md this one
            has not folded in (never one after this campaign's story, such as its sequel), and "legacy due:"
            when a linked campaign is open whose story this one does not come after, with the lines to keep
  --arc     print only the Arc plan's flags, one "arc:" line each, and nothing when all is well (the form
            the full save runs; never shown to the player): a dead person the plan still names, no current
            stage, no budget on it or over it, an antagonist's next move or a stage's
            encounter with no in-world date, a date the calendar cannot place, two dangers a day
            or less apart
  --folder  the DMC folder (default: the one dmc folder prints)
""".Replace("\r\n", "\n");

    /// <summary>Parses the arguments, finds the DMC folder and the campaign, measures it and prints the chosen form.</summary>
    /// <param name="args">The arguments after <c>size</c>.</param>
    /// <param name="io">Standard output gets the report, or the flag lines with <c>--check</c>.</param>
    /// <returns>0 when the campaign was measured or for <c>--help</c>. A usage mistake throws <see cref="DmcException"/> with exit code 2; every other failure exits 1.</returns>
    public int Run(string[] args, Io io)
    {
        var request = SizeArguments.Parse(args);
        if (request is null)
        {
            io.Out.WriteLine(Help);
            return 0;
        }

        string folder = DmcFolder.FromOption(request.Folder);
        string campaign = SizeReport.Target(folder, request.Name);
        if (request.Arc)
        {
            foreach (string arcLine in ArcFlags.Find(folder, campaign))
                io.Out.WriteLine(arcLine);
            return 0;
        }
        var result = SizeReport.Measure(folder, campaign);
        var lines = request.Check ? Flags.CheckLines(result.Flags, campaign) : SizeReport.FullReport(result);
        if (request.Check && result.ModuleLine is { } module)
            lines.Add(module);
        if (request.Check)
            lines.AddRange(LinkLines(folder, campaign));
        foreach (string line in lines)
            io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>
    /// The link notices and legacy lines <c>--check</c> prints after the flags (spec 011 contracts/campaign-links.md):
    /// resume and the full save already run it, so play learns of a broken link or a linked campaign's legacy with no
    /// command of its own. Only the notices of campaigns that are not closed are named, since a closed campaign's file
    /// can no longer be changed. Each notice, the <c>(+N more)</c> line included, and each <c>legacy:</c> line end with
    /// the flags' "not the full save's to trim" mark; the legacy lines are not capped. A campaign alone gets none.
    /// </summary>
    /// <param name="folder">The DMC folder.</param>
    /// <param name="campaign">The campaign measured.</param>
    static List<string> LinkLines(string folder, string campaign)
    {
        var set = Dmc.Campaign.CampaignLinks.Build(folder, campaign);
        var lines = Dmc.Campaign.CampaignLinks.NoticeLines([.. set.Notices.Where(n => !n.InClosed)], "notice: ", " " + Flags.NotTheSaves);
        lines.AddRange(Dmc.Campaign.CampaignLinks.LegacyLines(set, " " + Flags.NotTheSaves));
        return lines;
    }
}
