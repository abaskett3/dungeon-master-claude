using Dmc.Dice;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc roll [--asked] [label:]1d20+5[@AC14] 2d20kh1+5 ...</c>: replaced <c>scripts/roll.ps1</c> and <c>roll.sh</c>.
/// Every argument is a dice expression, which may start with a label and end with a target (see
/// <see cref="DiceRoller.RollArgument"/>). One line is printed per expression, on stdout, errors included, as the
/// scripts do. A labelled roll whose roller is someone the player rolls for is refused in one line of its own
/// (<see cref="RollGuard"/>, plan 382), unless <c>--asked</c> is given. The exit code is 1 if any expression was bad or
/// refused (the others are still rolled), and 1 with a usage line when there are none. <c>--help</c> (or <c>-h</c>)
/// prints <see cref="DiceRoller.Help"/> and rolls nothing.
/// </summary>
/// <param name="folder">The DMC folder whose active campaign the guard reads; null to find it (<see cref="DmcFolder.Find()"/>) when a roll has a label. A test passes its own.</param>
public sealed class RollCommand(string? folder = null) : ICommand
{
    /// <summary>The option that turns the guard off for one call: the player asked DMC to make the roll (plan 382).</summary>
    public const string AskedOption = "--asked";

    /// <summary>The line printed, with exit code 1 and nothing rolled, when <c>--asked</c> comes with more than one roll.</summary>
    public const string AskedAlone = "dmc roll: --asked takes one roll, the one the player asked for: roll it alone, and the others without --asked";

    /// <inheritdoc />
    public string Name => "roll";

    /// <inheritdoc />
    public string Summary => "roll dice: dmc roll 1d20+5 4d6kh3, or with a label and target \"Pip, shot:2d20kl1+5@AC14\"; a roll of the player's dice is refused unless --asked";

    /// <summary>Rolls every argument in <paramref name="args"/> with the operating system's random bytes, guarded by this folder's campaign.</summary>
    /// <param name="args">Dice expressions such as <c>1d20+5</c>, each with an optional label and target, <c>--asked</c>, or <c>--help</c>.</param>
    /// <param name="io">Standard output gets one line per argument, or the help.</param>
    /// <returns>0 when every argument was rolled or help was asked for, 1 when any was bad or refused, or none was given.</returns>
    public int Run(string[] args, Io io)
    {
        using var random = new OsRandomBytes();
        return Run(args, io, random, () => RollGuard.Of(folder));
    }

    /// <summary>
    /// The command with its random source and guard passed in, so a test can roll known bytes in a folder of its own: the
    /// usage line when there are no dice, the help when <c>--help</c> or <c>-h</c> is among the arguments,
    /// <see cref="AskedAlone"/> when <c>--asked</c> comes with more than one roll, otherwise one line per argument. The guard is read only when an argument has a label and <c>--asked</c> is not given, so a bare
    /// expression never reads a file.
    /// </summary>
    /// <param name="args">Dice expressions, each with an optional label and target, and <c>--asked</c> anywhere.</param>
    /// <param name="io">Standard output gets one line per argument, the help, or the usage line when there are no dice.</param>
    /// <param name="random">Where the dice come from.</param>
    /// <param name="guard">Reads whose dice are the player's; null for no guard.</param>
    /// <returns>0 when every argument was rolled or help was printed, otherwise 1.</returns>
    internal static int Run(string[] args, Io io, IRandomBytes random, Func<RollGuard>? guard = null)
    {
        if (args.Length == 0)
        {
            io.Out.WriteLine(DiceRoller.Usage);
            return 1;
        }
        if (args.Any(a => a is "--help" or "-h"))
        {
            io.Out.WriteLine(DiceRoller.Help);
            return 0;
        }
        bool asked = args.Contains(AskedOption);
        string[] dice = asked ? args.Where(a => a != AskedOption).ToArray() : args;
        if (dice.Length == 0)
        {
            io.Out.WriteLine(DiceRoller.Usage);
            return 1;
        }
        // --asked takes one roll, so a refused batch rerun with it cannot roll DMC's own rolls a second time (code review of PR #389).
        if (asked && dice.Length > 1)
        {
            io.Out.WriteLine(AskedAlone);
            return 1;
        }

        var who = !asked && guard is not null && dice.Any(a => DiceRoller.LabelOf(a) is not null) ? guard() : RollGuard.None;
        var roller = new DiceRoller(random);
        bool failed = false;
        foreach (string argument in dice)
        {
            // A roll of the player's dice draws nothing: its one line says whose it is and how to roll it when asked.
            if (DiceRoller.LabelOf(argument) is { Length: > 0 } label && who.Whose(label) is { } person)
            {
                io.Out.WriteLine(RollGuard.Refusal(label, person));
                failed = true;
                continue;
            }
            var outcome = roller.RollArgument(argument);
            io.Out.WriteLine(outcome.Line);
            failed |= !outcome.Rolled;
        }
        return failed ? 1 : 0;
    }
}
