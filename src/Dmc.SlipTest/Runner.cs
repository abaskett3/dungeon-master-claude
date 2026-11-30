using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Dmc.SlipTest;

/// <summary>A fork point found in its log (FR-002).</summary>
/// <param name="Point">The point.</param>
/// <param name="Log">The play log that holds it.</param>
/// <param name="Index">The fork message's index in the log.</param>
/// <param name="Text">The message as the player typed it.</param>
/// <param name="Time">When the player wrote it.</param>
internal sealed record ResolvedPoint(ForkPoint Point, LogFile Log, int Index, string Text, DateTimeOffset Time);

/// <summary>One row of <c>runs.tsv</c> (contract).</summary>
/// <param name="Point">The point id, or <c>base</c> for a fresh-mode base session.</param>
/// <param name="Arm">The arm.</param>
/// <param name="Run">The run number, from 1; 0 for a base session.</param>
/// <param name="Session">The session id of the log the run wrote.</param>
/// <param name="Model">The model passed to Claude Code, or "".</param>
/// <param name="Effort">The effort passed, or "".</param>
/// <param name="Permission">The permission mode passed, or "".</param>
/// <param name="Claude">Claude Code's version.</param>
/// <param name="Kind">The original session's kind, or "".</param>
/// <param name="Result">The tokens and cost.</param>
/// <param name="Seconds">How long the run took.</param>
internal sealed record RunRow(string Point, string Arm, int Run, string Session, string Model, string Effort, string Permission,
    string Claude, string Kind, ClaudeResult Result, double Seconds)
{
    /// <summary>The header of <c>runs.tsv</c>.</summary>
    public const string Header = "point\tarm\trun\tsession\tmodel\teffort\tpermission\tclaude\tkind\tinput\toutput\tcache_read\tcache_write\tcost_usd\tseconds";

    /// <summary>The row as a line of <c>runs.tsv</c>.</summary>
    public string Line() => string.Join('\t', Point, Arm, Run.ToString(CultureInfo.InvariantCulture), Session, Model, Effort, Permission, Claude, Kind,
        Result.Input.ToString(CultureInfo.InvariantCulture), Result.Output.ToString(CultureInfo.InvariantCulture),
        Result.CacheRead.ToString(CultureInfo.InvariantCulture), Result.CacheWrite.ToString(CultureInfo.InvariantCulture),
        Result.CostUsd.ToString("0.######", CultureInfo.InvariantCulture), Seconds.ToString("0.0", CultureInfo.InvariantCulture));

    /// <summary>Reads every row of a work folder's <c>runs.tsv</c>; none when it does not exist.</summary>
    /// <param name="work">The work folder.</param>
    /// <exception cref="SlipTestException">A row is malformed.</exception>
    public static List<RunRow> ReadAll(string work)
    {
        string path = Path.Combine(work, "runs.tsv");
        var rows = new List<RunRow>();
        if (!File.Exists(path))
            return rows;
        int n = 0;
        foreach (string line in File.ReadLines(path))
        {
            n++;
            if (n == 1 || line.Trim().Length == 0)
                continue;
            string[] c = line.Split('\t');
            if (c.Length != 15 || !int.TryParse(c[2], CultureInfo.InvariantCulture, out int run))
                throw new SlipTestException($"runs.tsv line {n} is malformed");
            var result = new ClaudeResult(c[3], L(c[9]), L(c[10]), L(c[11]), L(c[12]), D(c[13]), false);
            rows.Add(new RunRow(c[0], c[1], run, c[3], c[4], c[5], c[6], c[7], c[8], result, D(c[14])));
        }
        return rows;

        static long L(string s) => long.TryParse(s, CultureInfo.InvariantCulture, out long v) ? v : 0;
        static double D(string s) => double.TryParse(s, CultureInfo.InvariantCulture, out double v) ? v : 0;
    }
}

/// <summary>
/// <c>prepare</c> and <c>run</c> (FR-002 to FR-006, FR-010): finds the fork points, makes the copy folder, and runs
/// each replay with the copy restored to its moment.
/// </summary>
/// <param name="trial">The trial.</param>
/// <param name="claudeHome">Claude Code's folder (<c>~/.claude</c>).</param>
/// <param name="claude">How to start Claude Code.</param>
/// <param name="output">Where to print one line per run.</param>
/// <param name="hookCommand">The context hook's command line with <c>{file}</c> (spec 029), or null for this process's (<see cref="ContextHook.ThisCommandLine"/>).</param>
/// <param name="trustConfig">Claude Code's global config, which records the folders it trusts (<see cref="Trust"/>), or null for <c>.claude.json</c> beside <paramref name="claudeHome"/>.</param>
internal sealed class Runner(Trial trial, string claudeHome, IClaude? claude, TextWriter output, string? hookCommand = null, string? trustConfig = null)
{
    /// <summary>The global config <see cref="Trust"/> reads.</summary>
    string TrustConfig => trustConfig ?? Trust.ConfigFile(claudeHome, configDirSet: false);

    /// <summary>The marker <c>prepare</c> leaves in a copy folder it made, so a second <c>prepare</c> may reuse it.</summary>
    public const string Marker = ".slip-test";

    /// <summary>How to start Claude Code; only <c>run</c> needs it.</summary>
    IClaude Launcher => claude ?? throw new SlipTestException("no claude program to run");

    /// <summary>How many point-and-arm pairs a pilot runs (#249: about four runs).</summary>
    public const int PilotPairs = 4;

    /// <summary>Finds every fork point in its log and checks it is a message the player typed.</summary>
    /// <exception cref="SlipTestException">A log or message is missing, or the message is not typed text.</exception>
    public List<ResolvedPoint> Resolve()
    {
        string project = Folders.Project(claudeHome, trial.Folder);
        var logs = new Dictionary<string, LogFile>();
        var resolved = new List<ResolvedPoint>();
        foreach (var point in trial.Points)
        {
            if (!logs.TryGetValue(point.Session, out var log))
                logs[point.Session] = log = LogFile.Read(Path.Combine(project, point.Session + ".jsonl"));
            int index = log.IndexOf(point.Message);
            if (index < 0)
                throw new SlipTestException($"point {point.Id}: no message {point.Message} in session {point.Session}");
            if (!LogFile.IsTyped(log.Records[index]))
                throw new SlipTestException($"point {point.Id}: message {point.Message} is not text the player typed");
            if (LogFile.TimeOf(log.Records[index]) is not { } time)
                throw new SlipTestException($"point {point.Id}: message {point.Message} has no timestamp");
            resolved.Add(new ResolvedPoint(point, log, index, LogFile.MessageText(log.Records[index])!, time));
        }
        return resolved;
    }

    /// <summary>
    /// <c>prepare</c>: resolves the points, makes the copy folder from the DMC folder, checks Claude Code trusts it, and
    /// locks the trial. A copy that is not trusted is left in place, unlocked, so the maintainer can open it in Claude
    /// Code, accept the trust dialog and run <c>prepare</c> again (spec 040 FR-003). A copy an earlier <c>prepare</c> made
    /// is made again from nothing, and the logs of its project folder are deleted, so what that session left there
    /// (files, logs, file history) is gone before the trial is locked.
    /// </summary>
    /// <param name="now">The time the lock records.</param>
    /// <exception cref="SlipTestException">A point does not resolve, the copy folder holds files <c>prepare</c> did not put there, or Claude Code does not trust it.</exception>
    public void Prepare(DateTimeOffset now)
    {
        Resolve();
        ContextHook.Check(trial);
        if (Directory.Exists(trial.Copy) && Directory.EnumerateFileSystemEntries(trial.Copy).Any() && !File.Exists(Path.Combine(trial.Copy, Marker)))
            throw new SlipTestException($"the copy folder {trial.Copy} is not empty: name an empty or new folder");
        if (File.Exists(Path.Combine(trial.Copy, Marker)))
        {
            Directory.Delete(trial.Copy, recursive: true);
            ClearCopyLogs();
        }
        Folders.CopyTree(trial.Folder, trial.Copy, skip: trial.Work);
        File.WriteAllText(Path.Combine(trial.Copy, Marker), "made by slip-test prepare (spec 024); safe to delete with the folder\n");
        Trust.Guard(TrustConfig, trial.Copy);
        trial.WriteLock(now);
        output.WriteLine($"prepared {trial.Points.Count} points, {trial.Arms.Count} arms, {trial.Runs} runs each: {trial.Points.Count * trial.Arms.Count * trial.Runs} runs");
    }

    /// <summary>
    /// The runs in the order they happen: for each point and run number, every arm in a random order, so the arms run at
    /// the same time (#240 rule 5). The pilot takes the first <see cref="PilotPairs"/> point-and-arm pairs of run 1.
    /// </summary>
    /// <param name="random">The source of the arm order.</param>
    /// <param name="pilot">Whether this is the pilot.</param>
    public List<(ForkPoint Point, Arm Arm, int Run)> Plan(Random random, bool pilot)
    {
        var plan = new List<(ForkPoint, Arm, int)>();
        if (pilot)
        {
            foreach (var point in trial.Points)
                foreach (var arm in trial.Arms)
                    if (plan.Count < PilotPairs)
                        plan.Add((point, arm, 1));
            return plan;
        }
        foreach (var point in trial.Points)
            for (int run = 1; run <= trial.Runs; run++)
                foreach (var arm in trial.Arms.OrderBy(_ => random.Next()))
                    plan.Add((point, arm, run));
        return plan;
    }

    /// <summary><c>run</c>: every planned run that <c>runs.tsv</c> does not hold yet.</summary>
    /// <param name="pilot">Whether to run only the pilot's pairs.</param>
    /// <param name="random">The source of the arm order.</param>
    /// <exception cref="SlipTestException">A locked file changed, Claude Code does not trust the copy folder, or a run fails.</exception>
    public void Run(bool pilot, Random random)
    {
        trial.CheckLock();
        Trust.Guard(TrustConfig, trial.Copy);
        var points = Resolve().ToDictionary(p => p.Point.Id);
        var done = RunRow.ReadAll(trial.Work).Select(r => (r.Point, r.Arm, r.Run)).ToHashSet();
        string version = Launcher.Version();
        List<Backup> backups = trial.Mode == "fork"
            ? FileHistory.Collect(Folders.Project(claudeHome, trial.Folder), Path.Combine(claudeHome, "file-history"))
            : [];
        List<FileEdit> edits = trial.Mode == "fork" ? FileHistory.CollectEdits(Folders.Project(claudeHome, trial.Folder)) : [];
        var plan = Plan(random, pilot).Where(r => !done.Contains((r.Point.Id, r.Arm.Name, r.Run))).ToList();
        var bases = trial.Mode == "fresh" ? trial.Arms.Where(a => !done.Contains(("base", a.Name, 0))).ToList() : [];
        var dmc = DmcVersions(plan.Select(r => r.Arm).Concat(bases).Distinct());
        foreach (var arm in bases)
            Base(arm, points.Values.First(), version, dmc);
        var states = trial.Mode == "fork"
            ? States(plan.Select(r => points[r.Point.Id]).DistinctBy(p => p.Point.Id), backups, edits)
            : [];
        foreach (var (point, arm, run) in plan)
        {
            var p = points[point.Id];
            if (trial.Mode == "fork")
            {
                RestoreFork(arm, states[point.Id], p.Time, point.Id);
                SetContext(arm, point);
            }
            else
                RestoreFresh(arm);
            string id = Guid.NewGuid().ToString();
            var (lines, model, effort, permission, leftOut, skills) = BaseLog(arm, p, id);
            RunRow row;
            Action untrace = () => { };
            try
            {
                untrace = Trace(arm, ArmDmc.TraceFile(trial.Work, arm.Name, point.Id, run), dmc);
                row = Replay(lines, id, new ClaudeCall(id, model, effort, permission, arm.Dmc), p.Text, point.Id, arm.Name, run, version, p.Log.Kind());
            }
            finally
            {
                untrace();
                if (trial.Mode == "fork")
                    ContextHook.Reset(trial.Folder, trial.Copy);
            }
            Append(row);
            // Fork mode reports how many request records of the fork turn the base log left out (spec 040 FR-002): a count, no text.
            string requests = trial.Mode == "fork" ? $", {leftOut} request {(leftOut == 1 ? "record" : "records")} left out" : "";
            // A kit arm also reports how many skill loads in the history now hold its skills (spec 044).
            if (arm.IsKit)
                requests += $", {skills} skill {(skills == 1 ? "load" : "loads")} replaced";
            // An arm with its own dmc names its version, so the line shows which one the run had first on its PATH.
            if (arm.Dmc is not null)
                requests += $", {dmc[arm.Name]}";
            output.WriteLine($"{point.Id} {arm.Name} {run}: {row.Seconds:0}s ${row.Result.CostUsd:0.0000}{requests}");
        }
    }

    /// <summary>
    /// For an arm with its own <c>dmc</c> (spec 044; fresh mode too, spec 045): starts the call's trace file and adds the
    /// trace hook to the copy's local settings, keeping what the copy had there (in fresh mode, an overlay's file).
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="trace">The call's trace file.</param>
    /// <param name="dmc">Each such arm's version (<see cref="DmcVersions"/>).</param>
    /// <returns>What puts the copy's local settings back as they were; nothing for an arm with none.</returns>
    Action Trace(Arm arm, string trace, Dictionary<string, string> dmc)
    {
        if (arm.Dmc is null)
            return () => { };
        string settings = ContextHook.SettingsPath(trial.Copy);
        string? saved = File.Exists(settings) ? File.ReadAllText(settings) : null;
        ArmDmc.StartTrace(trace, dmc[arm.Name], arm.Dmc);
        ContextHook.Add(trial.Copy, trace, ArmDmc.TraceCommand);
        return () =>
        {
            if (saved is not null)
                File.WriteAllText(settings, saved);
            else if (File.Exists(settings))
                File.Delete(settings);
        };
    }

    /// <summary>
    /// Before the first call: the version of each arm's own <c>dmc</c> (spec 044), so an arm whose program does not start
    /// stops the run before any model call.
    /// </summary>
    /// <param name="arms">The arms to run.</param>
    /// <returns>Each such arm's <c>dmc --version</c>, by name.</returns>
    /// <exception cref="SlipTestException">An arm's dmc does not start.</exception>
    Dictionary<string, string> DmcVersions(IEnumerable<Arm> arms)
    {
        var versions = new Dictionary<string, string>();
        foreach (var arm in arms.Where(a => a.Dmc is not null))
            versions[arm.Name] = Launcher.DmcVersion(arm.Dmc!)
                ?? throw new SlipTestException($"arm {arm.Name}: {Path.Combine(arm.Dmc!, ArmDmc.ProgramName)} --version does not run");
        return versions;
    }

    /// <summary>
    /// Fork mode, before the first run: the state of the campaign files at each point to run, so a point no backup can
    /// restore stops the run before any model call, with every such point named at once (spec 026 FR-005).
    /// </summary>
    /// <param name="points">The points to run.</param>
    /// <param name="backups">The file history of the DMC folder.</param>
    /// <param name="edits">The edits the DMC folder's logs record.</param>
    /// <returns>Each point's state, by point id.</returns>
    /// <exception cref="SlipTestException">A point cannot be restored.</exception>
    Dictionary<string, Dictionary<string, string?>> States(IEnumerable<ResolvedPoint> points, List<Backup> backups, List<FileEdit> edits)
    {
        var states = new Dictionary<string, Dictionary<string, string?>>();
        var refused = new List<string>();
        string? first = null;
        foreach (var p in points)
        {
            try
            {
                states[p.Point.Id] = FileHistory.StateAt(backups, trial.Folder, p.Time, edits);
            }
            catch (SlipTestException e)
            {
                refused.Add(p.Point.Id);
                first ??= e.Message.Replace(": leave this fork point out", "", StringComparison.Ordinal);
            }
        }
        if (refused.Count > 0)
            throw new SlipTestException($"no backup can restore the files at {(refused.Count == 1 ? "point" : "points")} {string.Join(", ", refused)}: leave {(refused.Count == 1 ? "it" : "them")} out (first: {first})");
        return states;
    }

    /// <summary>
    /// Fork mode: the copy's <c>adventures/</c> as at the fork message, with no campaign closed after it
    /// (<see cref="ClosedMarks"/>), and the arm's overlay tree for the point laid over it (spec 050 plan R7); its
    /// generated files as the DMC folder has them, then the arm's kit laid over them (spec 044) or its <c>CLAUDE.md</c>
    /// the arm's rules.
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="state">The point's state (<see cref="States"/>).</param>
    /// <param name="at">When the player wrote the fork message.</param>
    /// <param name="point">The point's id, for the arm's overlay.</param>
    void RestoreFork(Arm arm, Dictionary<string, string?> state, DateTimeOffset at, string point)
    {
        Folders.Replace(Path.Combine(trial.Folder, "adventures"), Path.Combine(trial.Copy, "adventures"));
        FileHistory.Apply(state, trial.Copy);
        ClosedMarks.UndoAfter(Path.Combine(trial.Copy, "adventures"), Path.Combine(trial.Folder, "adventures"), at);
        if (trial.OverlayTree(arm.Name, point) is { } tree)
            PointOverlay.Lay(tree, trial.Copy);
        ArmKit.Reset(trial.Folder, trial.Copy);
        if (arm.IsKit)
            ArmKit.Lay(arm.Source, trial.Copy);
        else
            File.Copy(arm.Source, Path.Combine(trial.Copy, "CLAUDE.md"), overwrite: true);
    }

    /// <summary>
    /// Fork mode: the copy's local settings as the DMC folder has them, with the hook that prints the arm's text at
    /// this point when the arm has a context folder and the point's file is not blank (spec 029 FR-002).
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="point">The point.</param>
    void SetContext(Arm arm, ForkPoint point)
    {
        ContextHook.Reset(trial.Folder, trial.Copy);
        if (trial.ContextFile(arm.Name, point.Id) is { } file && File.ReadAllText(file).Trim().Length > 0)
            ContextHook.Add(trial.Copy, file, hookCommand ??= ContextHook.ThisCommandLine());
    }

    /// <summary>
    /// Fresh mode: every file any overlay names put back as the DMC folder has it (or removed), then this arm's overlay
    /// laid over the copy and its base session's <c>adventures/</c> restored. An overlay with an <c>adventures/</c> folder
    /// gives the arm's whole <c>adventures/</c> before its base session, in place of the DMC folder's (spec 032: the arms
    /// differ in their campaign files, and the DMC folder's campaign is closed).
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="withBase">Whether to restore the base's <c>adventures/</c> (false before the base session itself).</param>
    void RestoreFresh(Arm arm, bool withBase = true)
    {
        // The local settings as the DMC folder has them first, so a hook a stopped call left (spec 045's trace) never
        // stays for the next; an overlay's own file is laid over it below.
        ContextHook.Reset(trial.Folder, trial.Copy);
        foreach (var other in trial.Arms)
            foreach (string file in Directory.EnumerateFiles(other.Source, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(other.Source, file);
                if (IsAdventures(relative))
                    continue;
                string original = Path.Combine(trial.Folder, relative), target = Path.Combine(trial.Copy, relative);
                if (File.Exists(original))
                    File.Copy(original, target, overwrite: true);
                else if (File.Exists(target))
                    File.Delete(target);
            }
        string own = Path.Combine(arm.Source, "adventures");
        Folders.CopyTree(arm.Source, trial.Copy, skip: own);
        if (withBase)
            Folders.Replace(Path.Combine(trial.Work, "base", arm.Name + "-adventures"), Path.Combine(trial.Copy, "adventures"));
        else
            Folders.Replace(Directory.Exists(own) ? own : Path.Combine(trial.Folder, "adventures"), Path.Combine(trial.Copy, "adventures"));
    }

    /// <summary>Whether an overlay's file is under its <c>adventures/</c> folder, which replaces the copy's whole <c>adventures/</c> instead.</summary>
    /// <param name="relative">The file's path relative to the overlay.</param>
    static bool IsAdventures(string relative) =>
        relative.StartsWith("adventures" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
        || relative.StartsWith("adventures" + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Fresh mode: one base session for an arm, started with the trial's resume message (FR-005), with the arm's own
    /// <c>dmc</c> first on its PATH and traced when it has one (spec 045).
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="first">The first point, whose session gives the model, effort and permission mode.</param>
    /// <param name="version">Claude Code's version.</param>
    /// <param name="dmc">Each arm's own dmc version (<see cref="DmcVersions"/>).</param>
    void Base(Arm arm, ResolvedPoint first, string version, Dictionary<string, string> dmc)
    {
        RestoreFresh(arm, withBase: false);
        var call = new ClaudeCall(null, first.Log.ModelBefore(first.Index), first.Log.EffortBefore(first.Index) ?? trial.Effort, first.Log.PermissionAt(first.Index), arm.Dmc);
        var watch = Stopwatch.StartNew();
        ClaudeResult result;
        string raw;
        Action untrace = () => { };
        try
        {
            untrace = Trace(arm, ArmDmc.BaseTraceFile(trial.Work, arm.Name), dmc);
            result = Call(call, trial.Resume, Path.Combine(trial.Work, "base", arm.Name), "base", arm.Name, 0, out raw);
        }
        catch
        {
            ClearCopyLogs();
            throw;
        }
        finally
        {
            untrace();
        }
        string baseDir = Path.Combine(trial.Work, "base");
        Directory.CreateDirectory(baseDir);
        File.WriteAllText(Path.Combine(baseDir, arm.Name + ".json"), raw);
        MoveLog(result.SessionId, Path.Combine(baseDir, arm.Name + ".jsonl"));
        Folders.Replace(Path.Combine(trial.Copy, "adventures"), Path.Combine(baseDir, arm.Name + "-adventures"));
        var row = new RunRow("base", arm.Name, 0, result.SessionId, call.Model ?? "", call.Effort ?? "", call.Permission ?? "", version, "", result, watch.Elapsed.TotalSeconds);
        Append(row);
        output.WriteLine($"base {arm.Name}: {row.Seconds:0}s ${result.CostUsd:0.0000}{(arm.Dmc is not null ? $", {dmc[arm.Name]}" : "")}");
    }

    /// <summary>
    /// The lines of the log a run resumes, the model, effort and permission mode to run it with, and how many request
    /// records of the fork turn the base log left out and how many recorded skill loads now hold a kit arm's skills
    /// (fork mode; 0 in fresh mode).
    /// </summary>
    /// <param name="arm">The arm.</param>
    /// <param name="point">The point.</param>
    /// <param name="id">The base log's new session id.</param>
    (IReadOnlyList<string> Lines, string? Model, string? Effort, string? Permission, int LeftOut, int Skills) BaseLog(Arm arm, ResolvedPoint point, string id)
    {
        string? model = point.Log.ModelBefore(point.Index), effort = point.Log.EffortBefore(point.Index) ?? trial.Effort;
        string? permission = point.Log.PermissionAt(point.Index);
        if (trial.Mode == "fork")
        {
            var rewrite = LogRewriter.Rewrite(point.Log, point.Index, id, trial.Folder, trial.Copy, File.ReadAllText(ArmKit.RulesFile(arm)), ArmKit.Skills(arm));
            if (rewrite.RulesReplaced == 0)
                throw new SlipTestException($"point {point.Point.Id}: the log records no CLAUDE.md of {trial.Folder}, so the rules cannot be rewritten (research R2)");
            return (rewrite.Lines, model, effort, permission, rewrite.RequestsLeftOut, rewrite.SkillsReplaced);
        }
        var baseLog = LogFile.Read(Path.Combine(trial.Work, "base", arm.Name + ".jsonl"));
        return (LogRewriter.Rewrite(baseLog, baseLog.Records.Count, id, trial.Copy, trial.Copy, null).Lines, model, effort, permission, 0, 0);
    }

    /// <summary>
    /// Writes a base log into the copy folder's project folder under a session id, runs the replay on it in place (no
    /// fork, so the hook's transcript exists, as in play), and keeps its log, its output and what it changed in the copy's
    /// <c>adventures/</c> (<c>.diff</c>, spec 048) in the work folder. The base log
    /// is gone from the project folder afterwards: moved as the run's log, or deleted when Claude Code wrote the run
    /// under another id.
    /// </summary>
    /// <param name="lines">The base log.</param>
    /// <param name="id">The base log's session id.</param>
    /// <param name="call">The call.</param>
    /// <param name="message">The player message.</param>
    /// <param name="point">The point id.</param>
    /// <param name="arm">The arm's name.</param>
    /// <param name="run">The run number.</param>
    /// <param name="version">Claude Code's version.</param>
    /// <param name="kind">The original session's kind, or null.</param>
    RunRow Replay(IReadOnlyList<string> lines, string id, ClaudeCall call, string message, string point, string arm, int run, string version, string? kind)
    {
        string project = Folders.Project(claudeHome, trial.Copy);
        Directory.CreateDirectory(project);
        string basePath = Path.Combine(project, id + ".jsonl");
        Folders.GuardWrite(basePath, trial.Folder, claudeHome);
        File.WriteAllLines(basePath, lines, new UTF8Encoding(false));
        // The campaign files the run starts from, read after the restore and everything the runner lays over the copy
        // (spec 048), so the diff holds only what the run changed.
        string adventures = RunChanges.Adventures(trial.Copy);
        var before = RunChanges.Read(adventures);
        var watch = Stopwatch.StartNew();
        ClaudeResult result;
        string raw;
        string failed = Path.Combine(trial.Work, "runs", arm, $"{point}-{run}");
        try
        {
            result = Call(call, message, failed, point, arm, run, out raw, () => RunChanges.Diff(before, RunChanges.Read(adventures)));
        }
        catch
        {
            ClearCopyLogs();
            throw;
        }
        string runs = Path.Combine(trial.Work, "runs", arm);
        Directory.CreateDirectory(runs);
        string stem = Path.Combine(runs, $"{point}-{run}");
        File.WriteAllText(stem + ".json", raw);
        try
        {
            MoveLog(result.SessionId, stem + ".jsonl");
            // Kept before the next restore wipes the copy's adventures/; an empty file means the run changed nothing.
            // Inside the try, so a file that cannot be read still leaves no base log or file history behind.
            File.WriteAllText(stem + ".diff", RunChanges.Diff(before, RunChanges.Read(adventures)));
        }
        finally
        {
            if (File.Exists(basePath))
                File.Delete(basePath);
            string history = Path.Combine(claudeHome, "file-history", id);
            if (Directory.Exists(history))
                Directory.Delete(history, recursive: true);
        }
        return new RunRow(point, arm, run, result.SessionId, call.Model ?? "", call.Effort ?? "", call.Permission ?? "", version, kind ?? "", result, watch.Elapsed.TotalSeconds);
    }

    /// <summary>Moves a log the copy folder's sessions wrote into the work folder, and deletes its file history (FR-010).</summary>
    /// <param name="session">The session id.</param>
    /// <param name="target">Where to keep the log.</param>
    /// <exception cref="SlipTestException">Claude Code wrote no log for the session.</exception>
    void MoveLog(string session, string target)
    {
        string log = Path.Combine(Folders.Project(claudeHome, trial.Copy), session + ".jsonl");
        if (!File.Exists(log))
            throw new SlipTestException($"claude wrote no log for session {session} in {Path.GetDirectoryName(log)}");
        File.Copy(log, target, overwrite: true);
        File.Delete(log);
        string history = Path.Combine(claudeHome, "file-history", session);
        if (Directory.Exists(history))
            Directory.Delete(history, recursive: true);
    }

    /// <summary>
    /// After a failed run, and when <c>prepare</c> makes a copy again: deletes every log in the copy folder's project
    /// folder, and each one's file history, so no fork of a failed run, and no session the maintainer opened to trust
    /// the copy, is left behind (FR-010). Past <c>prepare</c>, only the runner starts sessions in the copy folder.
    /// </summary>
    void ClearCopyLogs()
    {
        string project = Folders.Project(claudeHome, trial.Copy);
        if (!Directory.Exists(project))
            return;
        foreach (string log in Directory.EnumerateFiles(project, "*.jsonl"))
        {
            File.Delete(log);
            string history = Path.Combine(claudeHome, "file-history", Path.GetFileNameWithoutExtension(log));
            if (Directory.Exists(history))
                Directory.Delete(history, recursive: true);
        }
    }

    /// <summary>
    /// One Claude Code call of a run or base session. A call that fails (Claude Code does not start, exits with an error
    /// and no output, prints no result, or reports an error result) is recorded in <c>failures.tsv</c> with its output
    /// (<see cref="Failures"/>, spec 045) and, for a run, what it changed (spec 048), then stops the run; it is not a row of <c>runs.tsv</c>, so the next run repeats it.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="message">The message on standard input.</param>
    /// <param name="stem">Where a failure's output goes, without extension.</param>
    /// <param name="point">The point id, or <c>base</c>.</param>
    /// <param name="arm">The arm's name.</param>
    /// <param name="run">The run number; 0 for a base session.</param>
    /// <param name="raw">Claude Code's whole output.</param>
    /// <param name="changes">What the run changed so far, kept with a failure (spec 048); null for a base session.</param>
    /// <exception cref="SlipTestException">The call failed.</exception>
    ClaudeResult Call(ClaudeCall call, string message, string stem, string point, string arm, int run, out string raw, Func<string>? changes = null)
    {
        string name = point == "base" ? $"base {arm}" : $"{point} {arm} {run}";
        ClaudeResult result;
        try
        {
            result = Launcher.Run(trial.Copy, call, message, out raw);
        }
        catch (Exception e) when (e is SlipTestException or IOException or InvalidOperationException)
        {
            // The cost is unknown when Claude Code printed no result the runner could read.
            Failures.Record(trial.Work, stem, point, arm, run, null, e.Message, (e as SlipTestException)?.Raw, DateTimeOffset.UtcNow, Changes(changes));
            throw new SlipTestException($"{name}: {e.Message}; recorded in failures.tsv, and the next run repeats it");
        }
        if (result.IsError)
        {
            string error = result.Error ?? "an error result";
            Failures.Record(trial.Work, stem, point, arm, run, result.CostUsd, error, raw, DateTimeOffset.UtcNow, Changes(changes));
            throw new SlipTestException($"{name}: claude reported an error ({error}); recorded in failures.tsv, the run is not counted, and the next run repeats it");
        }
        return result;
    }

    /// <summary>
    /// A failed run's changes so far, or null (not recorded) when there is no function or a file cannot be read, so a
    /// failure is always a row of <c>failures.tsv</c> with Claude Code's own error (spec 048).
    /// </summary>
    /// <param name="changes">What reads the changes, or null for a base session.</param>
    static string? Changes(Func<string>? changes)
    {
        try
        {
            return changes?.Invoke();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Appends a row to <c>runs.tsv</c>, writing the header first when the file is new.</summary>
    /// <param name="row">The row.</param>
    void Append(RunRow row)
    {
        string path = Path.Combine(trial.Work, "runs.tsv");
        if (!File.Exists(path))
            File.WriteAllText(path, RunRow.Header + "\n");
        File.AppendAllText(path, row.Line() + "\n");
    }
}
