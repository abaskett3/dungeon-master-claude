using Dmc.Labels;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc labels check</c> (spec 039, issue #258, contracts/dmc-labels.md): the <c>PreToolUse</c> check for DM labels in
/// changes the player can see. It reads the hook's JSON on standard input; an Edit, Write or MultiEdit of a watched file
/// that adds a name the player has not met is refused in one line on standard error with exit code 2, which stops the
/// edit and gives the line to DMC (<see cref="LabelCheck"/>). <c>dmc labels check --shadow</c> (spec 046) refuses nothing:
/// it logs each flag to <c>.dmc/labels-shadow.tsv</c> and exits 0 with no output. The kit runs the shadow form until the
/// trial of #258 passes.
/// </summary>
/// <remarks>
/// <c>check</c> runs in a hook and must never get in the way of an edit it does not refuse, so it catches every failure
/// itself and exits 0. <see cref="NeverFails"/> is false so a usage mistake still gets its one line.
/// </remarks>
public sealed class LabelsCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "labels";

    /// <inheritdoc />
    public string Summary => "PreToolUse check: refuse an edit the player sees that adds a name the PC has not met";

    /// <summary>False: only <c>check</c> never fails, and it handles that itself.</summary>
    public bool NeverFails => false;

    /// <summary>The text <c>--help</c> prints.</summary>
    static readonly string Help = """
usage: dmc labels check [--shadow]   (the PreToolUse hook; reads the hook's JSON on stdin)

Refuses an Edit, Write or MultiEdit of game-state.json or game-state.md, story/canon.md, story/summary.md or a session log that adds
a name from the records that the player has not seen: no row from the PC holds it, and no player message, reply
or session log does. The refusal is one line on stderr with exit 2; anything else exits 0 with no output.
With --shadow it refuses nothing: each flag is a row in .dmc/labels-shadow.tsv, and it always exits 0 silently.
""".Replace("\r\n", "\n");

    /// <summary>Runs a subcommand.</summary>
    /// <param name="args">The arguments after <c>labels</c>.</param>
    /// <param name="io">Standard input is the hook's JSON for <c>check</c>; standard error gets the refusal.</param>
    /// <returns>0; 2 for an edit <c>check</c> refuses.</returns>
    /// <exception cref="DmcException">A subcommand other than <c>check</c>, or an argument after it other than <c>--shadow</c> (exit 2).</exception>
    public int Run(string[] args, Io io)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            io.Out.WriteLine(Help);
            return 0;
        }
        if (args[0] != "check")
            throw new DmcException($"unknown subcommand \"{args[0]}\" (check)", 2);
        bool shadow = args.Length == 2 && args[1] == "--shadow";
        if (args.Length > 2 || (args.Length == 2 && !shadow))
            throw new DmcException($"unexpected \"{args[^1]}\": dmc labels check takes only --shadow and reads the hook's JSON on stdin", 2);
        try
        {
            string input = io.InIsTerminal ? "" : io.In.ReadToEnd();
            if (LabelCheck.Decide(input, Environment.GetEnvironmentVariable(DmcFolder.ProjectVariable)) is not { } decision)
                return 0;
            if (shadow)
            {
                LabelCheck.Shadow(decision, input, DateTimeOffset.UtcNow);
                return 0;
            }
            io.Err.WriteLine(LabelCheck.Refusal(decision.File, decision.Flags, decision.Pcs));
            return 2;
        }
        catch (Exception)
        {
            return 0; // a hook never gets in the way of an edit it does not refuse
        }
    }
}
