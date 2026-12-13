using System.Globalization;
using Dmc.Calendar;
using Dmc.Campaign;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc calendar</c> (spec 037, spec 056): the campaign's calendar. <c>today</c> and <c>day</c> return a date full,
/// with its year and, where the calendar's week gives one, its weekday (FR-010: the model writes a date, <c>dmc</c>
/// returns it full and decides nothing), and refuse a <c>calendar.json</c> that does not read; <c>draft</c> writes the change list of a campaign's old-calendar dates for the player's review
/// (FR-004), and <c>apply --yes</c> rewrites the lines of an approved list (FR-005), the one writer allowed in a closed
/// campaign.
/// </summary>
public sealed class CalendarCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "calendar";

    /// <inheritdoc />
    public string Summary => "the campaign's calendar: dmc calendar today|day|draft|apply <campaign>";

    /// <summary>The text <c>--help</c> prints.</summary>
    static readonly string Help = """
usage: dmc calendar today <campaign> [--folder PATH]
       dmc calendar day <campaign> DATE [--folder PATH]
       dmc calendar draft <campaign> [--calendar FILE] [--folder PATH]
       dmc calendar apply <campaign> --yes [--folder PATH]

The campaign's calendar, as its calendar.json names it: a calendar of the kit (harptos, the default, or
greyhawk) or one of its own, with any week of its own.
  today   the in-world date of the game state, with its weekday when the calendar has a week
  day     a date ("the 30th of <month>, <year> <era>", or a named day: "<name>, <year> <era>") with its
          weekday when the calendar has a week; a week that runs through the year is counted from the weekday
          reference in calendar.json
  draft   the change list of the campaign's old-calendar dates, by the spans in its calendar.json (or in FILE,
          kept beside the list for the run to install), written to
          exports/backups/<campaign>/<campaign>.calendar-draft.md; changes nothing else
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
        // Spec 062: backups from before it move to exports/backups/ first; said on standard error, so the output stays as it was.
        foreach (string moved in BackupFolder.MoveLegacy(folder))
            io.Err.WriteLine(moved);
        string adventures = Path.Combine(folder, "adventures");
        string campaign = CampaignExporter.FindCampaign(adventures, given[0]);
        string root = Path.Combine(adventures, campaign);
        switch (sub)
        {
            case "today":
            {
                Only(given, 1, "today <campaign>");
                var calendar = CalendarFile.Load(root);
                string? date = TodayFromMarkdown(root);
                if (calendar.System.First(date) is not { } today)
                    throw new DmcException($"{campaign}'s game state has no in-world date with its year");
                io.Out.WriteLine(Full(calendar, campaign, today));
                return 0;
            }
            case "day":
            {
                if (given.Count < 2)
                    throw new DmcException("day needs a date: dmc calendar day <campaign> \"<date>\"", 2);
                string text = string.Join(' ', given.Skip(1));
                var calendar = CalendarFile.Load(root);
                var system = calendar.System;
                var found = system.Find(text).FirstOrDefault();
                if (found.Length == 0)
                    throw new DmcException($"\"{text}\" is not a {system.Name} date ({Examples(system)})");
                if (found.Date is not { } date)
                    throw new DmcException(found.HasYear || (found.Festival is null && found.Day > system.DaysOfMonth(found.Month))
                        ? $"\"{text}\" is not a day of the {system.Name} calendar ({Rule(system, found.Festival is null ? found.Month : 0)})"
                        : $"\"{text}\" has no year: write it with its year (<year> {system.Era})");
                io.Out.WriteLine(Full(calendar, campaign, date));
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
                    try
                    {
                        if (!CalendarFile.NamesCalendar(given2))
                            throw new DmcException("no \"calendar\": name the calendar the campaign converts into (migration 012 step 3)");
                        if (CalendarFile.Parse(given2) is { Reference: null, System.NeedsReference: true })
                            throw new DmcException("no \"weekday\" reference");
                    }
                    catch (DmcException e)
                    {
                        throw new DmcException($"{calendarOption}: {e.Message}");
                    }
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

    /// <summary>
    /// A date written full; with a note when the calendar's week runs through the year and the campaign has no weekday
    /// reference to count it from. A calendar with no week, or a festival a monthly week leaves out, has no weekday.
    /// </summary>
    /// <param name="calendar">The campaign's calendar.</param>
    /// <param name="campaign">The campaign's name.</param>
    /// <param name="date">The date.</param>
    static string Full(CampaignCalendar calendar, string campaign, CalendarDate date) =>
        calendar.System.NeedsReference && calendar.Reference is null
            ? $"{calendar.System.Text(date)} (no weekday: {campaign} has no weekday reference in {CalendarFile.Name})"
            : calendar.System.FullText(date, calendar.Reference);

    /// <summary>Two dates of a calendar as examples: the last day of its last full month, and its first named day.</summary>
    /// <param name="system">The calendar.</param>
    static string Examples(CalendarSystem system)
    {
        string month = $"the {CalendarSystem.Ordinal(system.DaysOfMonth(system.Months.Count))} of {system.Months[^1]}, <year> {system.Era}";
        return system.NamedDays.Count > 0 ? $"{month}; {system.NamedDays[0]}, <year> {system.Era}" : month;
    }

    /// <summary>
    /// What days a calendar has, in words: <c>a month has thirty days; Shieldmeet comes only in a year divisible by
    /// four</c>. In a calendar whose months differ in length, the month the date names is given its own: <c>Needfest
    /// has six days</c>.
    /// </summary>
    /// <param name="system">The calendar.</param>
    /// <param name="month">The month the refused date names, from 1, or 0 for none.</param>
    static string Rule(CalendarSystem system, int month)
    {
        string months = system.EvenMonths ? $"a month has {CalendarSystem.Words(system.LongestMonth)} days"
            : month > 0 ? $"{system.Months[month - 1]} has {CalendarSystem.Words(system.DaysOfMonth(month))} days"
            : $"no month has more than {CalendarSystem.Words(system.LongestMonth)} days";
        return system.LeapName is { } leap ? $"{months}; {leap} comes only in a year divisible by {CalendarSystem.Words(system.LeapEvery)}" : months;
    }


    /// <summary>The in-world date line of the campaign's <c>game-state.md</c>, or null when it has none.</summary>
    /// <param name="root">The campaign folder.</param>
    static string? TodayFromMarkdown(string root)
    {
        string path = Path.Combine(root, "game-state.md");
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
