using System.Text.Json;
using Dmc.Maps;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc redraw</c>: the play settings' Stop hook runs it when DMC has finished a reply. If the map the player's
/// page shows has changed since it was drawn, it draws the page again, so the picture changes only after the reply
/// that describes the change has been written. Claude Code passes a JSON object on standard input; the field that
/// matters is <c>stop_hook_active</c>.
/// </summary>
/// <remarks>
/// <para>
/// It prints nothing and exits 0 when there is nothing to do (no active campaign, a closed one, no map file to draw, no
/// change), and
/// on any failure that is not a refused map file. A map file that <see cref="MapChecker"/> refuses is reported: one
/// line on standard error and exit code 2, which for a Stop hook makes Claude Code hand the line to DMC and let it carry
/// on, so DMC corrects the file and the reply that follows draws it.
/// </para>
/// <para>
/// So is a fight map that disagrees with the Combat tracker (<see cref="FightCheck"/>, plan 383, issue #381): while
/// <c>game-state.md</c>'s tracker shows a fight, after any drawing, <c>live.json</c> is compared with it, changed or
/// not, and a disagreement is one line and exit 2 the same way. It is checked here, when the reply is finished, because
/// only then are both files done.
/// </para>
/// <para>
/// <c>stop_hook_active</c> is true when Claude Code is already continuing because a Stop hook asked it to. The map is
/// still drawn then (it may be the corrected file), but a refusal is not reported a second time in the same turn, so a
/// file DMC cannot fix never makes it loop. Nothing is lost by that: a file that is still refused stays newer than the
/// picture, so the next reply, which starts a new turn, is reported again. The message says so. When the command is
/// run by hand at a terminal it does not wait for input, and acts as if <c>stop_hook_active</c> were false. Which file
/// is drawn, and when, is decided by <see cref="MapRedraw"/>. When it draws <c>live.json</c> and the page did not show it
/// (no page yet, or the page showed another map), it also opens <c>live.html</c> in the browser, as <c>dmc map --open</c>
/// does, so the first map of a fight appears after the reply; a page already showing the scene is not opened again. If a <c>live.png</c> sits beside the page it is
/// refreshed too, which costs nothing when something is drawn anyway.
/// </para>
/// </remarks>
/// <param name="root">The DMC folder, the folder that holds <c>adventures/</c>; <see cref="DmcFolder.Require"/> when null (found when the command runs, so a hook run where there is no DMC folder fails quietly like every other failure of this command). A test passes a temporary folder.</param>
/// <param name="open">Opens a URL in the browser. <see cref="Browser.Open"/> in the real program; a test passes one that only records the URL.</param>
public sealed class RedrawCommand(string? root = null, Action<string>? open = null) : ICommand
{
    /// <summary>Opens a URL in the browser, for the first map of a fight.</summary>
    readonly Action<string> _open = open ?? Browser.Open;

    /// <summary>The folder that holds <c>adventures/</c>.</summary>
    string Root => root ?? DmcFolder.Require();

    /// <inheritdoc />
    public string Name => "redraw";

    /// <inheritdoc />
    public string Summary => "Stop hook: redraw the player's map if its file changed (exit 2 with one line if the file is refused or disagrees with the Combat tracker)";

    /// <summary>True: this runs in a hook, so any failure but a refused map file prints nothing and exits 0.</summary>
    public bool NeverFails => true;

    /// <summary>
    /// Reads the hook's JSON from standard input (not when that is a terminal), finds the map file to draw again
    /// (<see cref="MapRedraw.Pending"/>) and draws it, with <c>live.png</c> too when one already sits beside the page;
    /// then checks the fight map against the Combat tracker (<see cref="FightCheck.Disagreement"/>).
    /// </summary>
    /// <param name="args">Ignored: the hook passes everything on standard input.</param>
    /// <param name="io">Standard input is the hook's JSON; standard error gets the line for a refused file or a disagreement.</param>
    /// <returns>0, or 2 when the map file was refused or disagrees with the tracker and no Stop hook was already active this turn.</returns>
    // The refusal is the only failure handled here; anything else is swallowed by CommandLine (see NeverFails).
    public int Run(string[] args, Io io)
    {
        bool active = !io.InIsTerminal && StopHookActive(io.In.ReadToEnd());
        string? path = MapRedraw.Pending(Root);
        if (path is not null)
        {
            try
            {
                bool png = File.Exists(Path.Combine(Path.GetDirectoryName(path) ?? "", MapRedraw.PictureFile));
                bool open = MapRedraw.NeedsOpening(path);
                var (_, page, _) = MapRedraw.Draw(path, png);
                if (open)
                    _open("file:///" + page.Replace(Path.DirectorySeparatorChar, '/').TrimStart('/'));
            }
            catch (DmcException e)
            {
                if (active)
                    return 0;
                io.Err.WriteLine($"dmc redraw: {Path.GetFileName(path)} was not drawn, so the player's map is out of date: "
                                 + $"{e.Message.ReplaceLineEndings(" ").Trim()} Fix it now; if it is still refused it will be reported again when your next reply ends.");
                return 2;
            }
        }
        if (active || FightDisagreement() is not { } fight)
            return 0;
        io.Err.WriteLine($"dmc redraw: the map and the Combat tracker disagree: {fight}. Fix whichever is wrong now; if that moves someone you narrated, say so in a line.");
        return 2;
    }

    /// <summary>What the active campaign's fight map and Combat tracker disagree on (<see cref="FightCheck.Disagreement"/>); null when they agree, when there is no fight or no campaign, or when the check fails.</summary>
    string? FightDisagreement()
    {
        try
        {
            return MapRedraw.CampaignFolder(Root) is { } campaign ? FightCheck.Disagreement(campaign) : null;
        }
        catch (Exception)
        {
            return null; // a failure of the check costs the check, never the reply
        }
    }

    /// <summary>Whether the hook's input says <c>"stop_hook_active": true</c>. Empty input, JSON that is not an object, or anything else gives false.</summary>
    /// <param name="input">The hook's JSON.</param>
    internal static bool StopHookActive(string input)
    {
        try
        {
            return HookInput.Field(input, "stop_hook_active").Kind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
