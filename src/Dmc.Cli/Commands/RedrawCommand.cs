using System.Text.Json;
using Dmc.Maps;
using Dmc.PersonRecords;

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
/// So is a slip in the reply itself (plan 384, issue #382): the hook's <c>last_assistant_message</c> is read by
/// <see cref="ReplyCheck"/> against the active campaign's records, and a quote that misnames someone or a he or she of
/// the wrong set is one line and exit 2 the same way, asking DMC to give the player the corrected line, or to end its
/// turn without a word when the line was right. A failure of the check costs the check, never the reply.
/// </para>
/// <para>
/// <c>stop_hook_active</c> is true when Claude Code is already continuing because a Stop hook asked it to. The map is
/// still drawn then (it may be the corrected file), but neither a refusal nor the reply's check is reported a second
/// time in the same turn, so a file DMC cannot fix, or a line it rightly keeps, never makes it loop. Nothing is lost by
/// that: a file that is still refused stays newer than the picture, so the next reply, which starts a new turn, is
/// reported again. The message says so. When the command is
/// run by hand at a terminal it does not wait for input, and acts as if <c>stop_hook_active</c> were false. Which file
/// is drawn, and when, is decided by <see cref="MapRedraw"/>. When it draws <c>live.json</c> and the page did not show it
/// (no page yet, or the page showed another map), it also opens <c>live.html</c> in the browser, as <c>dmc map --open</c>
/// does, so the first map of a fight appears after the reply; a page already showing the scene is not opened again. If a <c>live.png</c> sits beside the page it is
/// refreshed too, which costs nothing when something is drawn anyway.
/// </para>
/// <para>
/// Then, while the page exists, it rewrites the page when it is not this program's (after an update), and rebuilds the
/// party's cards and combat sheets (<see cref="PartyPage"/>, plans 394, 396 and 405) when <c>game-state.md</c>, a sheet or
/// a record has changed since, <c>stop_hook_active</c> or not. A failure of that never prints a line or exits 2.
/// </para>
/// <para>
/// A party member whose sheet the page cannot draw, because their record has no readable <c>combat</c>, is one line and
/// exit 2 (<see cref="PartyPage.Gaps"/>, plan 405, issue #417): DMC writes it without a word, so the player never has to
/// ask for a sheet to be fixed. Like the others it is said once a turn, and again each turn until it is written, and only
/// while the page exists, in a campaign at the standard that has <c>combat</c>.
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
    public string Summary => "Stop hook: redraw the player's map if its file changed, refresh the page's party tabs, check the map against the Combat tracker, check that every party member has a combat sheet, and check the reply's names and pronouns (exit 2 with a line for each problem)";

    /// <summary>True: this runs in a hook, so any failure but a refused map file, a disagreement with the Combat tracker, a party member with no combat sheet or a slip in the reply prints nothing and exits 0.</summary>
    public bool NeverFails => true;

    /// <summary>
    /// Reads the hook's JSON from standard input (not when that is a terminal), finds the map file to draw again
    /// (<see cref="MapRedraw.Pending"/>) and draws it, with <c>live.png</c> too when one already sits beside the page;
    /// then, when the map was not refused, checks the fight map against the Combat tracker
    /// (<see cref="FightCheck.Disagreement"/>); then checks the reply the hook passes (<see cref="ReplyCheck.Findings"/>).
    /// </summary>
    /// <param name="args">Ignored: the hook passes everything on standard input.</param>
    /// <param name="io">Standard input is the hook's JSON; standard error gets one line for a refused file or a disagreement with the tracker, one for party members with no combat sheet, and one for a slip in the reply.</param>
    /// <returns>0, or 2 when the map file was refused or disagrees with the tracker, a party member has no combat sheet, or the reply slipped, and no Stop hook was already active this turn.</returns>
    // A refused map file, a fight map that disagrees with the tracker and a slip in the reply are the failures reported
    // here. Any other failure of the drawing is swallowed here, so it costs the drawing and never the checks; anything
    // else is swallowed by CommandLine (see NeverFails).
    public int Run(string[] args, Io io)
    {
        string input = io.InIsTerminal ? "" : io.In.ReadToEnd();
        bool active = StopHookActive(input);
        var lines = new List<string>();
        string? path = null;
        try
        {
            path = MapRedraw.Pending(Root);
            if (path is not null)
            {
                bool png = File.Exists(Path.Combine(Path.GetDirectoryName(path) ?? "", MapRedraw.PictureFile));
                bool open = MapRedraw.NeedsOpening(path);
                var (_, page, _) = MapRedraw.Draw(path, png);
                if (open)
                    _open("file:///" + page.Replace(Path.DirectorySeparatorChar, '/').TrimStart('/'));
            }
        }
        catch (DmcException e) when (path is not null)
        {
            lines.Add($"dmc redraw: {Path.GetFileName(path)} was not drawn, so the player's map is out of date: "
                      + $"{e.Message.ReplaceLineEndings(" ").Trim()} Fix it now; if it is still refused it will be reported again when your next reply ends.");
        }
        catch (Exception)
        {
            // Not drawn for another reason (no DMC folder, a file that cannot be read or written): silent, as before.
        }
        RefreshParty();
        if (active)
            return 0;
        if (lines.Count == 0 && FightDisagreement() is { } fight)
            lines.Add($"dmc redraw: the map and the Combat tracker disagree: {fight}. Fix whichever is wrong now; if that moves someone you narrated, say so in a line.");
        if (SheetGaps() is { Count: > 0 } gaps)
            lines.Add($"dmc redraw: the map page cannot show the combat sheet of {string.Join("; ", gaps)}. Write each record's combat now, from the sheet's own lines, "
                      + "as the records-format.md of dmc-character-sheet-update says; then end your turn without a word.");
        if (ReplySlips(input) is { Count: > 0 } slips)
            lines.Add($"dmc redraw: check your last reply: {string.Join("; ", slips)}. If a line is wrong, give the player the corrected line now; if it is right, end your turn without a word.");
        foreach (string line in lines)
            io.Err.WriteLine(line);
        return lines.Count > 0 ? 2 : 0;
    }

    /// <summary>
    /// Writes the page again when it is another version's, and rebuilds the party's cards and sheets
    /// (<see cref="PartyPage"/>) when the active, open campaign has a page and its party files changed since they were built. Every failure is silent: it costs that part of the page, never the reply.
    /// </summary>
    void RefreshParty()
    {
        try
        {
            if (PageCampaign() is not { } campaign)
                return;
            string page = Path.Combine(campaign, "maps", MapRedraw.PageFile);
            if (File.ReadAllText(page) != MapPage.Html)
                MapPage.WriteText(page, MapPage.Html);
            if (PartyPage.Stale(campaign))
                PartyPage.Write(Root, Path.GetFileName(campaign));
        }
        catch (Exception)
        {
            // a party file that cannot be read or written leaves the tabs as they were
        }
    }

    /// <summary>The active, open campaign's folder when it has a map page; null otherwise.</summary>
    string? PageCampaign() =>
        MapRedraw.CampaignFolder(Root) is { } campaign && File.Exists(Path.Combine(campaign, "maps", MapRedraw.PageFile)) ? campaign : null;

    /// <summary>The party members whose combat sheet the page cannot draw, with why (<see cref="PartyPage.Gaps"/>); empty when there is no page or the check fails.</summary>
    List<string> SheetGaps()
    {
        try
        {
            return PageCampaign() is { } campaign ? PartyPage.Gaps(Root, Path.GetFileName(campaign)) : [];
        }
        catch (Exception)
        {
            return []; // a failure of the check costs the check, never the reply
        }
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

    /// <summary>
    /// What the reply in the hook's input gets wrong (<see cref="ReplyCheck.Findings"/>), against the active campaign;
    /// empty when the input has no <c>last_assistant_message</c>, there is no open active campaign, or the check fails.
    /// </summary>
    /// <param name="input">The hook's JSON.</param>
    List<string> ReplySlips(string input)
    {
        try
        {
            if (HookInput.Field(input, "last_assistant_message").Text is not { Length: > 0 } reply || MapRedraw.CampaignFolder(Root) is not { } campaign)
                return [];
            return ReplyCheck.Findings(campaign, reply);
        }
        catch (Exception)
        {
            return []; // a failure of the check costs the check, never the reply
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
