using System.Globalization;
using Dmc.Calendar;
using Dmc.Campaign;
using Dmc.States;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc calendar</c> (spec 037): the Harptos calendar. <c>today</c> and <c>day</c> return a date full, weekday and
/// year, counted from the campaign's weekday reference (FR-010: the model writes a date, <c>dmc</c> returns it full and
/// decides nothing); <c>draft</c> writes the change list of a campaign's old-calendar dates for the player's review
/// (FR-004), and <c>apply --yes</c> rewrites the lines of an approved list (FR-005), the one writer allowed in a closed
/// campaign.
/// </summary>
public sealed class CalendarCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "calendar";

    /// <inheritdoc />
    public string Summary => "the Harptos calendar: dmc calendar today|day|draft|apply <campaign>";

    /// <summary>The text <c>--help</c> prints.</summary>
    static readonly string Help = """
usage: dmc calendar today <campaign> [--folder PATH]
       dmc calendar day <campaign> DATE [--folder PATH]
       dmc calendar draft <campaign> [--calendar FILE] [--folder PATH]
       dmc calendar apply <campaign> --yes [--folder PATH]

The Harptos calendar: twelve months of 30 days, five festival days and Shieldmeet, seven-day weeks that run
through festival days, years in DR.
  today   the in-world date of the game state, with its weekday: "Sunday the 30th of Eleint, 1493 DR"
  day     a date with its weekday ("the 30th of Eleint, 1493 DR", "Highharvestide, 1493 DR"), counted from the
          weekday reference in the campaign's calendar.json
  draft   the change list of the campaign's old-calendar dates, by the spans in its calendar.json (or in FILE,
          kept beside the list for the run to install), written to backups/<campaign>.calendar-draft.md;
          changes nothing else
  apply   rewrites the lines of the approved change list; in a closed campaign, checks it against its closing
          backup, backs it up, and closes it again with a new closing backup
""".Replace("\r\n", "\n");

    /// <summary>Runs a subcommand.</summary>
    /// <param name="args">The arguments after <c>calendar</c>.</param>
    /// <param name="io">Standard output gets the lines.</param>
    /// <returns>0.</returns>
    /// <exception cref="DmcException">A usage mistake (exit 2), or a campaign, date or list that cannot be used (exit 1).</exception>
    public int Run(string[] args, Io io)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            io.Out.WriteLine(Help);
            return 0;
        }
        string sub = args[0];
        if (sub is not ("today" or "day" or "draft" or "apply"))
            throw new DmcException($"unknown subcommand \"{sub}\" (today, day, draft, apply)", 2);
        var given = args[1..].ToList();
        string? folderOption = null;
        int at = given.IndexOf("--folder");
        if (at >= 0)
        {
            if (at + 1 >= given.Count)
                throw new DmcException("--folder needs a path", 2);
            folderOption = given[at + 1];
            given.RemoveRange(at, 2);
        }
        bool yes = given.Remove("--yes");
        string? calendarOption = null;
        int c = given.IndexOf("--calendar");
        if (c >= 0)
        {
            if (c + 1 >= given.Count || sub != "draft")
                throw new DmcException(sub != "draft" ? "--calendar is for draft" : "--calendar needs a file", 2);
            calendarOption = given[c + 1];
            given.RemoveRange(c, 2);
        }
        if (given.Count == 0 || given[0].StartsWith("--", StringComparison.Ordinal))
            throw new DmcException($"{sub} needs a campaign: dmc calendar {sub} <campaign>", 2);
        string folder = DmcFolder.FromOption(folderOption);
        string adventures = Path.Combine(folder, "adventures");
        string campaign = CampaignExporter.FindCampaign(adventures, given[0]);
        string root = Path.Combine(adventures, campaign);
        switch (sub)
        {
            case "today":
            {
                Only(given, 1, "today <campaign>");
                string? date = StateFile.Has(root) ? StateFile.Read(root, out _)?.Date : TodayFromMarkdown(root);
                if (Harptos.First(date) is not { } today)
                    throw new DmcException($"{campaign}'s game state has no in-world date with its year");
                io.Out.WriteLine(Full(root, campaign, today));
                return 0;
            }
            case "day":
            {
                if (given.Count < 2)
                    throw new DmcException("day needs a date: dmc calendar day <campaign> \"the 30th of Eleint, 1493 DR\"", 2);
                string text = string.Join(' ', given.Skip(1));
                var found = Harptos.Find(text).FirstOrDefault();
                if (found.Length == 0)
                    throw new DmcException($"\"{text}\" is not a Harptos date (the 30th of Eleint, 1493 DR; Highharvestide, 1493 DR)");
                if (found.Date is not { } date)
                    throw new DmcException(found.HasYear || (found.Festival is null && found.Day > 30)
                        ? $"\"{text}\" is not a day of the Harptos calendar (a month has thirty days; Shieldmeet comes only in a year divisible by four)"
                        : $"\"{text}\" has no year: write it with its year (<year> DR)");
                io.Out.WriteLine(Full(root, campaign, date));
                return 0;
            }
            case "draft":
            {
                Only(given, 1, "draft <campaign>");
                string kept = CalendarDraft.CalendarPathFor(root, campaign);
                if (calendarOption is not null)
                {
                    if (!File.Exists(calendarOption))
                        throw new DmcException($"no file {calendarOption}");
                    string given2 = File.ReadAllText(calendarOption);
                    using (var doc = System.Text.Json.JsonDocument.Parse(given2))
                        if (CalendarFile.ReferenceOf(doc.RootElement, out string? refError) is null)
                            throw new DmcException($"{calendarOption}: {refError ?? "no \"weekday\" reference"}");
                    Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                    File.WriteAllText(kept, given2);
                }
                // A calendar given now, or kept from an earlier --calendar not yet installed; else the campaign's own.
                var old = (calendarOption is not null || (File.Exists(kept) && !File.Exists(CalendarFile.PathIn(root))) ? OldCalendar.ReadFile(kept) : OldCalendar.Read(root))
                    ?? throw new DmcException($"{campaign}'s {CalendarFile.Name} has no old calendar to convert from");
                var changes = CalendarDraft.Scan(root, old);
                string path = CalendarDraft.PathFor(root, campaign);
                CalendarDraft.Write(path, campaign, changes);
                int ask = changes.Count(c => c.New == CalendarDraft.Ask);
                int keep = changes.Count(c => c.New == CalendarDraft.Keep);
                io.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"draft: {Path.GetRelativePath(folder, path).Replace('\\', '/')}, {changes.Count} lines: {changes.Count - ask - keep} dates, {keep} holiday words to review, {ask} to rule on"));
                return 0;
            }
            default:
            {
                Only(given, 1, "apply <campaign> --yes");
                if (!yes)
                    throw new DmcException("apply rewrites campaign files: add --yes once the player has approved the change list", 2);
                foreach (string line in CalendarApply.Report(campaign, CalendarApply.Run(folder, campaign)))
                    io.Out.WriteLine(line);
                return 0;
            }
        }
    }

    /// <summary>A date written full, or as the kit writes it with a note when the campaign has no weekday reference.</summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="date">The date.</param>
    static string Full(string root, string campaign, HarptosDate date) =>
        CalendarFile.Reference(root) is { } reference
            ? Harptos.FullText(date, reference)
            : $"{Harptos.Text(date)} (no weekday: {campaign} has no weekday reference in {CalendarFile.Name})";

    /// <summary>The in-world date line of a <c>game-state.md</c>, for a campaign before the game-state migration.</summary>
    /// <param name="root">The campaign folder.</param>
    static string? TodayFromMarkdown(string root)
    {
        string path = Path.Combine(root, StateFile.MarkdownName);
        return File.Exists(path)
            ? File.ReadLines(path).FirstOrDefault(l => l.Contains("In-world date", StringComparison.OrdinalIgnoreCase))
            : null;
    }

    /// <summary>Refuses arguments past the expected count.</summary>
    /// <param name="given">The arguments.</param>
    /// <param name="count">How many are expected.</param>
    /// <param name="usage">The usage to name.</param>
    static void Only(List<string> given, int count, string usage)
    {
        if (given.Count > count)
            throw new DmcException($"unexpected \"{given[count]}\": dmc calendar {usage}", 2);
    }
}
