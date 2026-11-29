using System.Diagnostics;

namespace Dmc.SlipTest;

/// <summary>
/// An arm's own <c>dmc</c>, in either mode (spec 044; fresh mode, spec 045): a folder holding the program, put first on the <c>PATH</c> of that arm's
/// runs, so the kit's hooks and the replayed turn's commands run it in place of the one installed. A hook added to the
/// copy's local settings for the run writes which <c>dmc</c> the shell of the run's <c>UserPromptSubmit</c> hooks (where
/// <c>dmc context-check</c> runs) found to a trace file, which the pilot reads; the hook prints nothing, so the model
/// sees nothing of it.
/// </summary>
internal static class ArmDmc
{
    /// <summary>The program's file name in an arm's folder: <c>dmc.exe</c> on Windows, <c>dmc</c> elsewhere.</summary>
    public static string ProgramName => OperatingSystem.IsWindows() ? "dmc.exe" : "dmc";

    /// <summary>The trace's line the runner writes before the run: this, then the arm's <c>dmc --version</c>.</summary>
    public const string ArmMark = "arm ";

    /// <summary>The trace's line the runner writes before the run: this, then the arm's dmc folder.</summary>
    public const string InMark = "in ";

    /// <summary>The trace's line the hook writes: this, then where the hooks' shell found <c>dmc</c> (<c>command -v dmc</c>).</summary>
    public const string AtMark = "at ";

    /// <summary>The longest a <c>dmc --version</c> may take before the arm counts as not starting.</summary>
    static readonly TimeSpan VersionTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The trace's line the hook writes: this, then the first line of <c>dmc --version</c> as the hooks' shell runs it.</summary>
    public const string RanMark = "ran ";

    /// <summary>
    /// The trace hook's command line, with <c>{file}</c> where the quoted trace file goes (<see cref="ContextHook.Add"/>):
    /// it appends where the shell finds <c>dmc</c> and the first line of its version on standard output (as
    /// <see cref="Version"/> reads it), prints nothing, and never fails.
    /// </summary>
    public const string TraceCommand =
        "{ printf 'at %s\\n' \"$(command -v dmc)\"; printf 'ran %s\\n' \"$(dmc --version 2>/dev/null | head -n 1)\"; } >> {file} 2>&1 || true";

    /// <summary>A run's trace file: beside its log under <c>runs/&lt;arm&gt;/</c>.</summary>
    /// <param name="work">The work folder.</param>
    /// <param name="arm">The arm's name.</param>
    /// <param name="point">The point's id.</param>
    /// <param name="run">The run's number.</param>
    public static string TraceFile(string work, string arm, string point, int run) => Path.Combine(work, "runs", arm, $"{point}-{run}.dmc.txt");

    /// <summary>A fresh-mode base session's trace file (spec 045): beside its log under <c>base/</c>.</summary>
    /// <param name="work">The work folder.</param>
    /// <param name="arm">The arm's name.</param>
    public static string BaseTraceFile(string work, string arm) => Path.Combine(work, "base", $"{arm}.dmc.txt");

    /// <summary>
    /// The first line an arm's <c>dmc --version</c> prints on standard output, run from its folder, or null when it does
    /// not start, fails, prints nothing, or takes longer than <see cref="VersionTimeout"/>.
    /// </summary>
    /// <param name="folder">The arm's dmc folder.</param>
    public static string? Version(string folder)
    {
        try
        {
            var info = new ProcessStartInfo(Path.Combine(folder, ProgramName), "--version")
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using var p = Process.Start(info);
            if (p is null)
                return null;
            p.StandardInput.Close();
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(VersionTimeout))
            {
                p.Kill(entireProcessTree: true);
                return null;
            }
            string v = stdout.Result.Trim();
            _ = stderr.Result;
            return p.ExitCode == 0 && v.Length > 0 ? v.Split('\n')[0].Trim() : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Starts a run's trace file with the arm's version and folder, replacing any left by a run that failed.</summary>
    /// <param name="trace">The trace file.</param>
    /// <param name="version">The arm's <c>dmc --version</c>.</param>
    /// <param name="folder">The arm's dmc folder.</param>
    public static void StartTrace(string trace, string version, string folder)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(trace)!);
        File.WriteAllText(trace, ArmMark + version + "\n" + InMark + folder + "\n");
    }

    /// <summary>
    /// A folder's path as the trace compares it: <c>/</c> for each separator, a Git Bash drive (<c>/c/…</c>) as
    /// <c>C:/…</c>, and no <c>/</c> at the end.
    /// </summary>
    /// <param name="path">A path.</param>
    public static string Comparable(string path)
    {
        string p = path.Replace('\\', '/').TrimEnd('/');
        if (p.Length >= 3 && p[0] == '/' && char.IsAsciiLetter(p[1]) && p[2] == '/')
            p = char.ToUpperInvariant(p[1]) + ":" + p[2..];
        else if (p.Length == 2 && p[0] == '/' && char.IsAsciiLetter(p[1]))
            p = char.ToUpperInvariant(p[1]) + ":";
        return p;
    }

    /// <summary>
    /// What is wrong with a run's trace, as the pilot's <c>dmc</c> check names it: no trace, no line from the hook, a
    /// hook whose shell found <c>dmc</c> outside the arm's folder, or one that ran another version than the arm's; empty
    /// when every traced hook found the arm's <c>dmc</c>.
    /// </summary>
    /// <param name="trace">The trace file.</param>
    public static List<string> Check(string trace)
    {
        if (!File.Exists(trace))
            return ["no dmc trace"];
        var lines = File.ReadAllLines(trace).Select(l => l.TrimEnd('\r')).ToList();
        string? expected = lines.FirstOrDefault(l => l.StartsWith(ArmMark, StringComparison.Ordinal))?[ArmMark.Length..].Trim();
        string? folder = lines.FirstOrDefault(l => l.StartsWith(InMark, StringComparison.Ordinal))?[InMark.Length..].Trim();
        var ran = lines.Where(l => l.StartsWith(RanMark, StringComparison.Ordinal)).Select(l => l[RanMark.Length..].Trim()).ToList();
        var at = lines.Where(l => l.StartsWith(AtMark, StringComparison.Ordinal)).Select(l => l[AtMark.Length..].Trim()).ToList();
        if (expected is null || folder is null)
            return ["no dmc trace"];
        if (ran.Count == 0)
            return ["no hook ran dmc"];
        string own = Comparable(folder);
        var wrong = at.Where(a => a.Length > 0 && !Comparable(Path.GetDirectoryName(a.Replace('\\', '/')) ?? a).Equals(own, Folders.PathComparison))
            .Distinct().Select(_ => "a hook found dmc outside the arm's folder").Take(1).ToList();
        wrong.AddRange(ran.Where(v => v != expected).Distinct().Select(v => $"a hook ran {(v.Length == 0 ? "no dmc" : v)}, not {expected}"));
        return wrong;
    }
}
