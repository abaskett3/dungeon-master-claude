using System.Diagnostics;

namespace Dmc.SlipTest;

/// <summary>
/// A fork-mode arm's own <c>dmc</c> (spec 044): a folder holding the program, put first on the <c>PATH</c> of that arm's
/// runs, so the kit's hooks and the replayed turn's commands run it in place of the one installed. A hook added to the
/// copy's local settings for the run writes which <c>dmc</c> the hooks' shell found to a trace file, which the pilot
/// reads; the hook prints nothing, so the model sees nothing of it.
/// </summary>
internal static class ArmDmc
{
    /// <summary>The program's file name in an arm's folder: <c>dmc.exe</c> on Windows, <c>dmc</c> elsewhere.</summary>
    public static string ProgramName => OperatingSystem.IsWindows() ? "dmc.exe" : "dmc";

    /// <summary>The trace's line the runner writes before the run: this, then the arm's <c>dmc --version</c>.</summary>
    public const string ArmMark = "arm ";

    /// <summary>The trace's line the hook writes: this, then the first line of <c>dmc --version</c> as the hooks' shell runs it.</summary>
    public const string RanMark = "ran ";

    /// <summary>
    /// The trace hook's command line, with <c>{file}</c> where the quoted trace file goes (<see cref="ContextHook.Add"/>):
    /// it appends where the shell finds <c>dmc</c> and what that one says its version is, prints nothing, and never fails.
    /// </summary>
    public const string TraceCommand =
        "{ printf 'at %s\\n' \"$(command -v dmc)\"; printf 'ran %s\\n' \"$(dmc --version 2>&1 | head -n 1)\"; } >> {file} 2>&1 || true";

    /// <summary>A run's trace file: beside its log under <c>runs/&lt;arm&gt;/</c>.</summary>
    /// <param name="work">The work folder.</param>
    /// <param name="arm">The arm's name.</param>
    /// <param name="point">The point's id.</param>
    /// <param name="run">The run's number.</param>
    public static string TraceFile(string work, string arm, string point, int run) => Path.Combine(work, "runs", arm, $"{point}-{run}.dmc.txt");

    /// <summary>The first line an arm's <c>dmc --version</c> prints, run from its folder, or null when it does not start or prints nothing.</summary>
    /// <param name="folder">The arm's dmc folder.</param>
    public static string? Version(string folder)
    {
        try
        {
            var info = new ProcessStartInfo(Path.Combine(folder, ProgramName), "--version") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = Process.Start(info);
            if (p is null)
                return null;
            string v = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return p.ExitCode == 0 && v.Length > 0 ? v.Split('\n')[0].Trim() : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Starts a run's trace file with the arm's version, replacing any left by a run that failed.</summary>
    /// <param name="trace">The trace file.</param>
    /// <param name="version">The arm's <c>dmc --version</c>.</param>
    public static void StartTrace(string trace, string version)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(trace)!);
        File.WriteAllText(trace, ArmMark + version + "\n");
    }

    /// <summary>
    /// What is wrong with a run's trace, as the pilot's <c>dmc</c> check names it: no trace, no line from the hook, or a
    /// hook that ran another version than the arm's; empty when every hook ran the arm's <c>dmc</c>.
    /// </summary>
    /// <param name="trace">The trace file.</param>
    public static List<string> Check(string trace)
    {
        if (!File.Exists(trace))
            return ["no dmc trace"];
        var lines = File.ReadAllLines(trace).Select(l => l.TrimEnd('\r')).ToList();
        string? expected = lines.FirstOrDefault(l => l.StartsWith(ArmMark, StringComparison.Ordinal))?[ArmMark.Length..].Trim();
        var ran = lines.Where(l => l.StartsWith(RanMark, StringComparison.Ordinal)).Select(l => l[RanMark.Length..].Trim()).ToList();
        if (expected is null)
            return ["no dmc trace"];
        if (ran.Count == 0)
            return ["no hook ran dmc"];
        return ran.Where(v => v != expected).Distinct().Select(v => $"a hook ran {(v.Length == 0 ? "no dmc" : v)}, not {expected}").ToList();
    }
}
