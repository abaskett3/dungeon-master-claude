using System.Globalization;
using Dmc.Campaign;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc campaign export|import|show|standard|backups|backup|verify|compare|restore|close|links|check|sequel NAME-or-FILE</c>: moves a whole campaign in and out
/// of one file. <c>export</c> writes a campaign folder (and the general player options) to a ZIP with a manifest of sizes
/// and checksums; <c>import</c> checks such a file completely, then creates the campaign all or nothing under a name that
/// is free; <c>show</c> says what a file holds and writes nothing. <c>standard</c>, <c>backups</c>, <c>backup</c>, <c>verify</c> and <c>restore</c> are the exact steps of bringing a campaign's files up to the kit's standard (spec 005): where it stands, a checked backup, the no-loss check, and the way back. <c>compare</c> checks a campaign against any export of it and writes nothing (spec 033). <c>close</c> closes a finished campaign for good (spec 010): the mark and a permanent closing backup holding its play logs, which then leave Claude Code's folder (spec 062); every writing verb then refuses the campaign. Backups live in <c>exports/backups/NAME/</c> (spec 062). <c>links</c> lists the campaigns linked to one, through the Continuity sections of their <c>player-options.md</c> (spec 011), with their modules and any problem with a link line; it writes nothing. <c>check</c> says whether the campaign's story is moving, counted from its session logs (plan 063); it writes nothing. <c>sequel</c> is the exact parts of a sequel's import of the closed campaign it continues (spec 011): the digest's start, the copying of the lines each part places (plan 357), its accounting, its check and the sample draw.
/// </summary>
/// <remarks>
/// Arguments are read the way Python's <c>argparse</c> reads them (see <see cref="CampaignArguments"/>), with its messages,
/// but a mistake is one line and exit code 2, never the usage text. The work is in <c>Dmc.Campaign</c>, which takes the
/// DMC folder as a parameter so a test can aim it at a temporary folder; only this class finds the folder, with <see cref="DmcFolder.Require"/> (a command run where there is no DMC folder fails with <c>no DMC folder: run dmc install</c>).
/// </remarks>
public sealed class CampaignCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "campaign";

    /// <inheritdoc />
    public string Summary => "export or import a whole campaign as one file, bring its files up to date, close it for good, check it against any export, list its links, check its story is moving, or import a closed one into its sequel: dmc campaign export|import|show|standard|backups|backup|verify|compare|restore|close|links|check|sequel NAME-or-FILE";

    /// <summary>The text <c>--help</c> prints: usage, what each verb does and what the options mean.</summary>
    // A checkout with CRLF line endings makes the literal CRLF too; the program always prints "\n".
    static readonly string Help = """
usage: dmc campaign export NAME [--out PATH] [--force]
       dmc campaign import FILE [--as NAME]
       dmc campaign show FILE
       dmc campaign standard [NAME] [--init]
       dmc campaign backups NAME
       dmc campaign backup NAME [--prune oldest|old] [--play-logs]
       dmc campaign verify NAME [--backup FILE] [--accounting FILE] [--list] [--all]
       dmc campaign compare NAME [--with FILE] [--all]
       dmc campaign restore NAME [--from FILE] [--yes]
       dmc campaign close NAME [--yes]
       dmc campaign links [NAME]
       dmc campaign check [NAME]
       dmc campaign sequel NAME --start [--backup FILE] [--carry NAMES [--split]] [--history all|N]
       dmc campaign sequel NAME --list [--all]
       dmc campaign sequel NAME --check
       dmc campaign sequel NAME --sample [--round N]
       dmc campaign sequel NAME --place FILE
       dmc campaign sequel NAME --gaps [--all | --text]
       dmc campaign sequel NAME --history all|N

Moves a whole campaign in and out of one ZIP file: a backup, a copy under another name, or a move to another computer.
Brings a campaign's files up to the kit's standard with DMC, safely: a backup first, a check that nothing was lost, and
a way back. Checks a campaign against any export of it. Closes a finished campaign for good. Lists the campaigns linked to one. Proves a sequel's import of the
closed campaign it continues.

  export    writes adventures/NAME, and the general adventures/player-options.md if there is one, to a file. Nothing in
            adventures/ is changed. The file name is NAME-YYYYMMDDHHmm.zip (local time) in exports/ in the DMC folder.
            The campaign's backups are never in it.
  import    checks the whole file, then creates adventures/<name> from it, all or nothing. It never changes an existing
            campaign, never replaces an existing adventures/player-options.md and never changes the active campaign.
  show      prints what a file holds (name, date, files, module) and writes nothing.
  standard  says whether the campaign is closed, or whether its files are current, behind the kit's standard (and
            which migrations are pending), ahead of it, or in the middle of an unfinished migration. Changes nothing,
            except --init.
  backups   lists the campaign's backups, oldest first, and ends with the question to ask the player when it is time
            to remove old ones.
  backup    writes a checked backup to exports/backups/NAME/ and, when a migration is pending, marks it as under way.
            With --play-logs it holds the campaign's Claude Code play logs too.
  verify    checks that every line of the backup is in the migrated campaign or accounted for, and that each pending
            migration's checks pass; then records the new standard. Changes nothing when it fails.
  compare   checks every file of the campaign against an export of it (the latest backup, a closed campaign's
            closing backup, or the file --with names) by path and content, and names each file changed, added or
            missing. Line endings and the map page are no change. Writes nothing, pass or fail.
  restore   puts the campaign back as a backup holds it; the backups are not touched. Play logs the backup holds that
            Claude Code's folder lacks are put back; none there is removed. Without --yes, prints the plan only.
  close     closes a current campaign for good: marks it closed, and writes a checked closing backup that is never
            pruned to exports/backups/NAME/, holding the campaign's play logs; then removes those logs from Claude
            Code's folder, except a session that may still be running or that belongs to another open campaign too.
            Nothing changes a closed campaign again; a sequel continues its story. Without --yes, prints the plan only.
  links     lists the campaigns linked to this one through the Continuity sections of their player-options.md (the
            links it names and those that name it, followed on), nearest first: name, link (continues, sequel, side or
            world), steps away, and open, closed or missing, with "digest" when a nearer campaign holds its digest;
            then the modules they reach, then any problem with a link line. "no links" for a campaign alone. Writes
            nothing.
  check     says whether the story is moving, from the session logs alone: for each of the last 6, its scenes and its
            Beat, Encounter and Slip lines; the sessions since the last beat and encounter; the slips of the last 3
            against the earlier average; then "check: steady" or "check: drifting (...)". Drifting is no beat moved in
            the last 3 sessions, or slips of at least 1 a session there and twice the earlier average. Encounters are
            never a reason. Logs from before Beat lines are not judged on beats. Writes nothing.
  sequel    the exact parts of importing the closed campaign NAME's Continues line names into NAME, checked against its
            closing backup. --start writes adventures/NAME/digests/<closed>/ with its index and scene spine, copies the
            digests the closed campaign holds, gives NAME its minor NPCs, promises, secrets, place records and the
            records of the characters --carry names, and prints the parts to give DMC's subagents. --list prints the lines of the closed campaign not yet in the digest or its
            accounting.tsv. --check proves the digest: every line accounted, the copies unchanged, each file under the
            read limit, each subject heading once, and nothing on the --gaps list. --sample draws the facts and people of the sample test. --place
            copies the lines FILE names into the digest, word for word from the closing backup, each under its subject,
            moving whole subjects to keep each file under the read limit; it refuses the whole file, writing nothing,
            if any line is wrong. Lines of kind here, met and knows go into NAME's own places and records instead, which
            every resume reads. --gaps lists what those files leave out of the earlier campaigns: a place seen in 3 or
            more sessions with no record (no-place), a person whose row says only when they were met (thin-row), two
            people often together whose files never name each other (no-link), each with the digest lines that say it.
            --history moves the sheets' dated history to each person's archive, which no resume reads, except the last N
            sessions' (counted over the whole story); --history all puts every entry back, at any time. Only --start,
            --place and --history write, and never to the closed campaign. When the closing
            backup is not found, --start asks where it is; --backup FILE gives it, and it is copied in.

  NAME          a folder under adventures/ (standard, links, check: default the active campaign)
  FILE          an export file; its name does not matter, the campaign name is read from inside it
  --out         export: an existing folder (the default file name is used inside it), or a file path ending in .zip
                (default: exports/ in the DMC folder, made when needed; never inside adventures/)
  --force       export: replace an existing file named by --out; the default name is never replaced, the next free -2, -3 ... is used
  --as          import: the folder name to import under (lowercase letters, digits and hyphens; default: the name inside the file)
  --init        standard: record the kit's standard for a new campaign that has no record
  --prune       backup: after the backup, remove the oldest backup (oldest) or all but the latest two older ones (old);
                only on the player's yes to the question backups asks
  --play-logs   backup: add the campaign's Claude Code play logs (a close always adds them)
  --backup      verify: the backup to compare with (default: the one of the unfinished migration, else the latest);
                sequel --start: where the closed campaign's closing backup is, when it is not in exports/backups/
  --accounting  verify: the accounting file (default: exports/backups/NAME/<backup file>.accounting.tsv)
  --list        verify, sequel: print what is still to account for, and write nothing
  --with        compare: the export to compare with, a file in exports/backups/NAME/ or a path (default: a closed
                campaign's closing backup, in exports/backups/ or exports/; else the latest backup)
  --all         verify, sequel --list and --gaps: print every line, not the first 40; compare: every difference
  --start, --check, --sample, --gaps
                sequel: start the digest, check it, draw the sample test, or list what was left behind
  --text        sequel --gaps: print the digest lines themselves, whole, for as many as fit; place or settle those, then run
                it again for the next
  --carry       sequel --start: the characters who carry over, "Name; Name", as the closed campaign titles their sheets
  --split       sequel --start: the story goes on where the closed campaign stopped, so its game state, DM notes, module
                progress, calendar and the map on screen are copied too
  --history     sequel: how many sessions' dated history the sheets keep, or all; with --start, for the characters it
                copies (default 10)
  --round       sequel --sample: the round to draw, 1 or more (default 1); a new round is a new draw
  --place       sequel: the placement file, relative to adventures/NAME/ (import/part-N.tsv). One line each, tab-separated:
                path:N or path:N-M (closing backup line numbers) or text; a kind (people, places, factions, items,
                world, secrets); the subject's heading; for text, the line to write; for secrets, its outcome last.
                For NAME's own files: an address there or in digests/<campaign>/<file>.md; here, met or knows; the
                place or person; and, to copy part of the line, those words exactly
                The full format: .docs/dmc-reference.md in the DMC repository, § A sequel's import
  --from        restore: the backup to restore (default: the one of the unfinished migration, else the latest)
  --yes         restore, close: do it; without it nothing changes

An export holds the whole campaign, spoilers included (story/dm-notes.md): do not open it before you have played the story.
A published module is not exported; ingest it again from your own copy.
""".Replace("\r\n", "\n");

    /// <summary>Parses the arguments with <see cref="CampaignArguments.Parse"/> and hands the request to its verb; <c>--help</c> prints <see cref="Help"/> instead.</summary>
    /// <param name="args">The arguments after <c>campaign</c>.</param>
    /// <param name="io">Standard output gets the result lines, or the help text.</param>
    /// <returns>0 on success or <c>--help</c>. A usage mistake throws <see cref="DmcException"/> with exit code 2; every other failure exits 1.</returns>
    public int Run(string[] args, Io io)
    {
        switch (CampaignArguments.Parse(args))
        {
            case null:
                io.Out.WriteLine(Help);
                return 0;
            case ExportRequest export:
                return RunExport(export, io);
            case ImportRequest import:
                return RunImport(import, io);
            case ShowRequest show:
                return RunShow(show, io);
            case StandardRequest standard:
                return RunStandard(standard, io);
            case BackupsRequest backups:
                return RunBackups(backups, io);
            case BackupRequest backup:
                return RunBackup(backup, io);
            case VerifyRequest verify:
                return RunVerify(verify, io);
            case CompareRequest compare:
                return RunCompare(compare, io);
            case RestoreRequest restore:
                return RunRestore(restore, io);
            case CloseRequest close:
                return RunClose(close, io);
            case LinksRequest links:
                return RunLinks(links, io);
            case CheckRequest check:
                return RunCheck(check, io);
            case SequelRequest sequel:
                return RunSequel(sequel, io);
            default:
                throw new InvalidOperationException("unknown campaign request");
        }
    }

    /// <summary>Writes the campaign to a file and prints the contract's one line.</summary>
    /// <param name="request">The parsed <c>export</c> request.</param>
    /// <param name="io">Standard output gets the result line.</param>
    static int RunExport(ExportRequest request, Io io)
    {
        var result = CampaignExporter.Export(Root(io), request);
        string options = result.GeneralOptions ? " and the general player options" : "";
        io.Out.WriteLine($"exported {request.Name}: {result.Files} files{options} to {result.Archive}");
        return 0;
    }

    /// <summary>Creates a campaign from a file and prints the contract's lines.</summary>
    /// <param name="request">The parsed <c>import</c> request.</param>
    /// <param name="io">Standard output gets the result lines.</param>
    static int RunImport(ImportRequest request, Io io)
    {
        var result = CampaignImporter.Import(Root(io), request, io.Err);
        io.Out.WriteLine($"imported {result.Name}: {result.Files} files to {result.Folder}");
        if (result.LeftOut > 0)
            io.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"left out backups/ ({result.LeftOut} files): an export made by an older dmc held it, and backups stay with their campaign"));
        switch (result.Options)
        {
            case OptionsOutcome.Written:
                io.Out.WriteLine("general player options: written to adventures/player-options.md");
                break;
            case OptionsOutcome.Kept:
                io.Out.WriteLine("general player options: kept your existing adventures/player-options.md");
                break;
        }
        // The same module state that "show" prints, so the two commands cannot disagree about it.
        if (result.Module is { Kind: ModuleKind.Named, Installed: false } missing)
            io.Out.WriteLine($"module {missing.Folder} is not in modules/: ingest it from your own copy before play");
        else if (result.Module.Kind == ModuleKind.Unnamed)
            io.Out.WriteLine("this is a module campaign, but its module-progress.md names no module folder");
        io.Out.WriteLine($"to play it, start a session and ask DMC to resume {result.Name}");
        if (ImportStandardLine(DmcFolder.Require(), result.Name) is { } standard)
            io.Out.WriteLine(standard);
        return 0;
    }

    /// <summary>The extra line an import prints when the new campaign is not on the kit's standard (research R12), or is closed (spec 010 FR-018); null when it is current.</summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The imported campaign.</param>
    internal static string? ImportStandardLine(string root, string name)
    {
        StandardStatus status;
        try
        {
            status = StandardRecord.Status(root, name);
        }
        catch (DmcException)
        {
            return null; // the import itself succeeded; resume reports an unreadable record or migration
        }
        return status.State switch
        {
            StandardState.Closed => ClosedCampaign.Refusal(name),
            StandardState.Behind => string.Create(CultureInfo.InvariantCulture,
                $"{name} is behind (standard {status.Campaign}, kit {status.Kit}): ask DMC to bring it up to date"),
            StandardState.Ahead => string.Create(CultureInfo.InvariantCulture,
                $"{name} is ahead (standard {status.Campaign}, kit {status.Kit}): update dmc"),
            _ => null,
        };
    }

    /// <summary>Prints where a campaign stands, or records the kit's standard with <c>--init</c>.</summary>
    /// <param name="request">The parsed <c>standard</c> request.</param>
    /// <param name="io">Standard output gets the one line.</param>
    static int RunStandard(StandardRequest request, Io io)
    {
        string root = Root(io);
        string adventures = Path.Combine(root, "adventures");
        string named = request.Name ?? Dmc.Size.SizeReport.ActiveName(adventures)
            ?? throw new DmcException("no active campaign: name one (dmc campaign standard NAME)");
        Recover(root, named, io);
        string name = CampaignExporter.FindCampaign(adventures, named);
        string campaign = Path.Combine(adventures, name);
        if (request.Init)
        {
            ClosedCampaign.Refuse(root, campaign);
            if (File.Exists(Path.Combine(campaign, StandardRecord.FileName)))
                throw new DmcException($"{name} already has a standard: only dmc campaign verify changes it");
            int kit = MigrationSet.Read(root).Kit;
            StandardRecord.Write(campaign, kit);
            io.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"initialised {name} at standard {kit}"));
            return 0;
        }
        io.Out.WriteLine(StandardRecord.Status(root, name).Line);
        return 0;
    }

    /// <summary>
    /// The DMC folder of this run (<see cref="DmcFolder.Require"/>), after moving every campaign's backups from before spec 062
    /// to <c>exports/backups/</c> (<see cref="BackupFolder.MoveLegacy"/>), so that every verb reads and writes them there.
    /// </summary>
    /// <param name="io">Standard error gets a line for each campaign whose backups moved, so standard output stays each verb's own.</param>
    /// <exception cref="DmcException">There is no DMC folder, or a backup could not be moved.</exception>
    static string Root(Io io)
    {
        string root = DmcFolder.Require();
        foreach (string line in BackupFolder.MoveLegacy(root))
            io.Err.WriteLine(line);
        return root;
    }

    /// <summary>
    /// Puts back what an interrupted restore of the campaign left (<see cref="CampaignRestorer.Recover"/>), and prints what it
    /// did. Every migration verb runs it first, so a campaign never reads as current while its backups or its mark sit in a
    /// restore's staging folder.
    /// </summary>
    /// <param name="root">The DMC folder.</param>
    /// <param name="name">The campaign's name, as given.</param>
    /// <param name="io">Standard output gets the line, if there is one.</param>
    static void Recover(string root, string name, Io io)
    {
        if (CampaignRestorer.Recover(root, name) is { } line)
            io.Out.WriteLine(line);
    }

    /// <summary>
    /// Lists a campaign's backups and, when it is due, the removal question. For a closed campaign the list ends with its
    /// closing backup instead (spec 010), and no question is asked: nothing may be removed from a closed campaign.
    /// </summary>
    /// <param name="request">The parsed <c>backups</c> request.</param>
    /// <param name="io">Standard output gets the count, the file names and the question or the closing backup.</param>
    static int RunBackups(BackupsRequest request, Io io)
    {
        string root = Root(io);
        Recover(root, request.Name, io);
        string adventures = Path.Combine(root, "adventures");
        string campaign = Path.Combine(adventures, CampaignExporter.FindCampaign(adventures, request.Name));
        var backups = BackupFolder.List(campaign, request.Name);
        io.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{backups.Count} backups"));
        foreach (var backup in backups)
            io.Out.WriteLine(backup.FileName);
        if (ClosedCampaign.IsClosed(campaign))
        {
            // The mark's name only when the file is there: an imported closed campaign's mark names a backup its folder never got.
            string? named = ClosedCampaign.Read(campaign)?.Backup;
            string? closing = named is not null && File.Exists(Path.Combine(BackupFolder.Of(campaign), named))
                ? named
                : BackupFolder.Closing(campaign, request.Name).FirstOrDefault();
            string label = BackupFolder.Label(Path.GetFileName(campaign));
            io.Out.WriteLine(closing is null ? $"closed: no closing backup in {label}" : $"closed: {label}{closing}");
            return 0;
        }
        if (BackupFolder.AskLine(backups, BackupFolder.Marked(campaign, request.Name) is not null) is { } ask)
            io.Out.WriteLine(ask);
        return 0;
    }

    /// <summary>Takes a backup, pruning on the flag, and prints the contract's one line.</summary>
    /// <param name="request">The parsed <c>backup</c> request.</param>
    /// <param name="io">Standard output gets the result line.</param>
    static int RunBackup(BackupRequest request, Io io)
    {
        string root = Root(io);
        Recover(root, request.Name, io);
        var result = CampaignBackup.Take(root, request.Name, request.Prune, playLogs: request.PlayLogs);
        string logs = request.PlayLogs ? string.Create(CultureInfo.InvariantCulture, $" and {result.PlayLogs} play logs") : "";
        string line = string.Create(CultureInfo.InvariantCulture,
            $"backed up {request.Name}: {result.Files} files{logs} to {BackupFolder.Label(request.Name)}{result.FileName}");
        if (request.Prune != PruneMode.None)
            line += string.Create(CultureInfo.InvariantCulture, $"; removed {result.Removed} older");
        if (result.NotRemoved.Count > 0)
            line += "; could not remove " + string.Join(", ", result.NotRemoved);
        io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>Verifies a migration and prints the list, pass or fail lines.</summary>
    /// <param name="request">The parsed <c>verify</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    /// <exception cref="DmcException">The verification failed (after its lines are printed), or cannot run.</exception>
    static int RunVerify(VerifyRequest request, Io io)
    {
        string root = Root(io);
        Recover(root, request.Name, io);
        var outcome = CampaignVerifier.Run(root, request.Name, request.Options);
        foreach (string line in outcome.Lines)
            io.Out.WriteLine(line);
        return outcome.Failure is null ? 0 : throw new DmcException("verification failed: " + outcome.Failure);
    }

    /// <summary>Compares a campaign with an export of it, after putting back an interrupted restore, and prints the lines (spec 033).</summary>
    /// <param name="request">The parsed <c>compare</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    /// <exception cref="DmcException">A file differs (after the lines are printed), or the comparison cannot run.</exception>
    static int RunCompare(CompareRequest request, Io io)
    {
        string root = Root(io);
        Recover(root, request.Name, io);
        var outcome = CampaignComparer.Run(root, request.Name, request.With, request.All);
        foreach (string line in outcome.Lines)
            io.Out.WriteLine(line);
        return outcome.Failure is null ? 0 : throw new DmcException(outcome.Failure);
    }

    /// <summary>Plans or makes a restore and prints its lines.</summary>
    /// <param name="request">The parsed <c>restore</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    static int RunRestore(RestoreRequest request, Io io)
    {
        foreach (string line in CampaignRestorer.Run(Root(io), request.Name, request.From, request.Yes))
            io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>Plans or makes a close, after putting back an interrupted restore, and prints the contract's one line.</summary>
    /// <param name="request">The parsed <c>close</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    static int RunClose(CloseRequest request, Io io)
    {
        string root = Root(io);
        Recover(root, request.Name, io);
        var plan = request.Yes ? CampaignCloser.Close(root, request.Name) : CampaignCloser.Plan(root, request.Name);
        string line = string.Create(CultureInfo.InvariantCulture,
            $"{(request.Yes ? "closed" : "would close")} {plan.Name}: {plan.Files} files and {plan.PlayLogs} play logs to {BackupFolder.Label(plan.Name)}{plan.Backup}");
        if (!request.Yes)
            line += string.Create(CultureInfo.InvariantCulture, $" ({plan.ToRemove} play logs to remove)");
        else if (plan.NotRemoved == 0)
            line += string.Create(CultureInfo.InvariantCulture, $"; removed {plan.Removed} play logs");
        else
            line += string.Create(CultureInfo.InvariantCulture,
                $"; removed {plan.Removed} play logs; could not remove {plan.NotRemoved} play logs: what is left of them stays in Claude Code's folder");
        io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>Lists a campaign's linked set (contracts/campaign-links.md). Writes nothing.</summary>
    /// <param name="request">The parsed <c>links</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    static int RunLinks(LinksRequest request, Io io)
    {
        string root = Root(io);
        string adventures = Path.Combine(root, "adventures");
        string named = request.Name ?? Dmc.Size.SizeReport.ActiveName(adventures)
            ?? throw new DmcException("no active campaign: name one (dmc campaign links NAME)");
        string name = CampaignExporter.FindCampaign(adventures, named);
        foreach (string line in CampaignLinks.ListLines(CampaignLinks.Build(root, name)))
            io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>Prints <see cref="CampaignCheck.Report"/> for the named or active campaign (plan 063); writes nothing.</summary>
    /// <param name="request">The parsed <c>check</c> request.</param>
    /// <param name="io">Standard output gets the report.</param>
    /// <exception cref="DmcException">No campaign named and none active, or the campaign is missing.</exception>
    static int RunCheck(CheckRequest request, Io io)
    {
        string adventures = Path.Combine(Root(io), "adventures");
        string named = request.Name ?? Dmc.Size.SizeReport.ActiveName(adventures)
            ?? throw new DmcException("no active campaign: name one (dmc campaign check NAME)");
        string name = CampaignExporter.FindCampaign(adventures, named);
        foreach (string line in CampaignCheck.Report(name, CampaignCheck.Logs(Path.Combine(adventures, name))))
            io.Out.WriteLine(line);
        return 0;
    }

    /// <summary>Runs one form of <c>sequel</c> (contracts/campaign-sequel.md; plan 357) and prints its lines.</summary>
    /// <param name="request">The parsed <c>sequel</c> request.</param>
    /// <param name="io">Standard output gets the lines.</param>
    /// <exception cref="DmcException">A refusal; or <c>--check</c> failed, or <c>--place</c> refused lines, after its lines are printed.</exception>
    static int RunSequel(SequelRequest request, Io io)
    {
        string root = Root(io);
        List<string> lines;
        string? failure = null;
        switch (request.Form)
        {
            case SequelForm.Start:
                lines = SequelDigest.Start(root, request.Name, request.Backup, request.Carry, request.Split, request.History);
                break;
            case SequelForm.List:
                lines = SequelDigest.List(root, request.Name, request.All);
                break;
            case SequelForm.Check:
                (lines, failure) = SequelDigest.Check(root, request.Name);
                break;
            case SequelForm.Place:
                (lines, failure) = SequelPlacement.Place(root, request.Name, request.File!);
                break;
            case SequelForm.History:
                lines = SequelHistory.Run(root, request.Name, request.History);
                break;
            case SequelForm.Gaps:
                lines = request.Text ? SequelDigest.GapTexts(root, request.Name) : SequelDigest.Gaps(root, request.Name, request.All);
                break;
            default:
                lines = SampleDraw.Run(root, request.Name, request.Round);
                break;
        }
        foreach (string line in lines)
            io.Out.WriteLine(line);
        return failure is null ? 0 : throw new DmcException((request.Form == SequelForm.Place ? "place refused: " : "check failed: ") + failure);
    }

    /// <summary>Prints what a file holds.</summary>
    /// <param name="request">The parsed <c>show</c> request.</param>
    /// <param name="io">Standard output gets the summary lines.</param>
    static int RunShow(ShowRequest request, Io io)
    {
        // Every line is built before any is printed, so a file that is refused prints only the refusal.
        foreach (string line in ExportSummary.Open(request.File).ShowLines(Root(io)).ToList())
            io.Out.WriteLine(line);
        return 0;
    }
}
