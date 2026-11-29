namespace Dmc.SlipTest;

/// <summary>
/// A failure the user can fix: a malformed input file, a missing log, a changed locked file. <see cref="Program"/>
/// prints its message as one line, prefixed with <c>slip-test:</c>, and exits 1.
/// </summary>
/// <param name="message">The one line to print, with no trailing full stop.</param>
/// <param name="raw">A failed Claude Code call's whole output, when it printed one the runner could not read (spec 045), or null.</param>
internal sealed class SlipTestException(string message, string? raw = null) : Exception(message)
{
    /// <summary>A failed Claude Code call's whole output, kept in <c>failures.tsv</c>'s output file, or null.</summary>
    public string? Raw { get; } = raw;
}
