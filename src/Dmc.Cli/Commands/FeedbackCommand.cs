using Dmc.Digest;
using Dmc.Feedback;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc feedback trace ENTRY [--session ID] [--folder DIR] [--logs DIR]</c> (issue #357): writes the trace of a feedback
/// entry, <c>feedback/traces/&lt;slug&gt;/&lt;session-id&gt;.md</c>, the same file the <c>PostToolUse</c> hook writes when DMC
/// records an entry in play (<see cref="FeedbackTrace"/>). It is for an entry written outside play, by
/// <c>review-transcript</c>, or before the hook wrote traces. The log is the session <c>--session</c> names (the start of
/// its id), or else the oldest log of the DMC folder that holds a quote of the entry. It overwrites a trace that exists.
/// </summary>
public sealed class FeedbackCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "feedback";

    /// <inheritdoc />
    public string Summary => "trace a feedback entry to its session log: dmc feedback trace ENTRY [--session ID] [--folder DIR] [--logs DIR]";

    /// <summary>The text <c>--help</c> prints.</summary>
    static readonly string Help = """
usage: dmc feedback trace ENTRY [--session ID] [--folder DIR] [--logs DIR]

Writes the trace of a feedback entry to feedback/traces/<slug>/<session-id>.md: the session, the slip turn found by
the entry's quotes, the files read up to it since the last compaction, the reminder hook's output, whether the
Right fact's file was loaded, and an excerpt of the log. DMC's hook writes the same file when an entry is recorded
in play; this is for an entry written elsewhere. An existing trace is overwritten.

  ENTRY       the entry: a path, or its file name in feedback/
  --session   the start of the session id; without it, the oldest log that holds a quote of the entry
  --folder    the DMC folder (default: the folder "dmc folder" prints)
  --logs      folder of session .jsonl files (default: the Claude Code logs of the DMC folder)
""".Replace("\r\n", "\n");

    /// <summary>Parses the arguments and writes the trace; prints the trace's path.</summary>
    /// <param name="args">The arguments after <c>feedback</c>.</param>
    /// <param name="io">Standard output gets the trace's path, or the help.</param>
    /// <returns>0.</returns>
    /// <exception cref="DmcException">A usage mistake (exit code 2); no such entry, log folder or log, or no log holds a quote of the entry (exit code 1).</exception>
    public int Run(string[] args, Io io)
    {
        string? entryArg = null, session = null, folderArg = null, logsArg = null;
        if (args.Length == 0)
            throw Argparse.Usage("the following arguments are required: trace ENTRY");
        if (args[0] is "-h" or "--help")
        {
            io.Out.Write(Help);
            return 0;
        }
        if (args[0] != "trace")
            throw Argparse.Usage($"unknown subcommand \"{args[0]}\" (trace)");
        for (int i = 1; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg is "-h" or "--help")
            {
                io.Out.Write(Help);
                return 0;
            }
            string? name = null, value = null;
            int equals = arg.IndexOf('=');
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                name = equals > 0 ? arg[..equals] : arg;
                if (equals > 0)
                    value = arg[(equals + 1)..];
                else if (i + 1 < args.Length)
                    value = args[++i];
                else
                    throw Argparse.Usage($"argument {name}: expected one argument");
            }
            switch (name)
            {
                case null when entryArg is null:
                    entryArg = arg;
                    break;
                case null:
                    throw Argparse.Usage($"unrecognized arguments: {arg}");
                case "--session":
                    session = value;
                    break;
                case "--folder":
                    folderArg = value;
                    break;
                case "--logs":
                    logsArg = value;
                    break;
                default:
                    throw Argparse.Usage($"unrecognized arguments: {arg}");
            }
        }
        if (entryArg is null)
            throw Argparse.Usage("the following arguments are required: ENTRY");

        string folder = DmcFolder.FromOption(folderArg);
        string entry = File.Exists(entryArg) ? Path.GetFullPath(entryArg) : Path.Combine(folder, "feedback", Path.GetFileName(entryArg));
        if (!File.Exists(entry))
            throw new DmcException($"no feedback entry {entryArg}");
        string logs = logsArg ?? LogFolder.Default(folder);
        if (!Directory.Exists(logs))
            throw new DmcException($"no log folder {logs}");

        var candidates = Directory.EnumerateFiles(logs, "*.jsonl")
            .Where(f => session is null || Path.GetFileName(f).StartsWith(session, StringComparison.OrdinalIgnoreCase))
            .OrderBy(File.GetLastWriteTimeUtc).ThenBy(f => f, StringComparer.Ordinal).ToList();
        if (candidates.Count == 0)
            throw new DmcException(session is null ? $"no session log in {logs}" : $"no session log starts with {session}");
        if (session is not null && candidates.Count > 1)
            throw new DmcException($"{session} is the start of {candidates.Count} session ids; give more of it");

        var quotes = FeedbackTrace.Quotes(File.ReadAllText(entry));
        string? log = session is not null ? candidates[0] : candidates.FirstOrDefault(c => FeedbackTrace.MayHold(c, quotes) && FeedbackTrace.Find(TraceLog.Read(c), quotes) is not null);
        if (log is null)
            throw new DmcException("no session log holds a quote of the entry; give --session");

        string id = Path.GetFileNameWithoutExtension(log);
        string target = FeedbackTrace.TargetPath(entry, id);
        FeedbackTrace.Write(entry, log, id, target);
        io.Out.WriteLine(target);
        return 0;
    }
}
