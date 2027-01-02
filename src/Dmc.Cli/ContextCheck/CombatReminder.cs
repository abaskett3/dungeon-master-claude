using System.Text.RegularExpressions;
using Dmc.Campaign;
using Dmc.Maps;
using Dmc.Retrieval;
using Dmc.Size;

namespace Dmc.ContextCheck;

/// <summary>
/// The hook's combat line (plan 408, issue #420): while <c>game-state.md</c>'s Combat tracker shows a combat, one line puts
/// its objective in front of DMC with what to do when it is already met, so a fight that is won ends. A tracker with no
/// Objective line gets a line that asks for one. Silent outside a combat, for a message wholly out of
/// character (<see cref="OocReminder"/> says to change no file yet), for a command other than the resume, and for a resume
/// of another campaign.
/// </summary>
internal static partial class CombatReminder
{
    /// <summary>The most characters of the objective the line repeats.</summary>
    public const int MostObjective = 200;

    /// <summary>What the line says after the objective.</summary>
    public const string WhenMet = "If it is already won or lost, say so and end the combat in this reply (no new enemies, no more orders), unless that opens a new objective: then write that one on the line.";

    /// <summary>The line for a tracker with no objective.</summary>
    public const string Missing = "The Combat tracker has no Objective line: add `- **Objective**: what wins it; what loses it`, and if it is already met, end the combat in this reply.";

    /// <summary>The tracker's Objective line, its colon after the bold or inside it; group 1 is its value.</summary>
    [GeneratedRegex(@"^\s*-?\s*\*\*Objective(?:\*\*:|:\*\*)\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex ObjectiveLine();

    /// <summary>A message wholly out of character: it starts with <c>ooc</c>, or is one aside in double brackets. An action with an aside in it is play.</summary>
    [GeneratedRegex(@"^\s*(?:ooc(?:[\s:]|$)|\(\((?:(?!\)\)).)*(?:\)\)\s*)?$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex OutOfCharacter();

    /// <summary>The resume command; group 1 is the campaign it names, if any.</summary>
    [GeneratedRegex(@"^\s*/dmc-resume-campaign(?:\s+(.*?))?\s*$", RegexOptions.Singleline)]
    private static partial Regex Resume();

    /// <summary>True for the Combat tracker's Objective line.</summary>
    /// <param name="line">A line of the tracker.</param>
    public static bool IsObjective(string line) => ObjectiveLine().IsMatch(line);

    /// <summary>The line for a hook's input, or nothing.</summary>
    /// <param name="input">The hook's JSON.</param>
    /// <param name="projectFolder">The folder Claude Code runs in, tried after the input's <c>cwd</c>.</param>
    /// <returns>The line, or empty.</returns>
    /// <exception cref="System.Text.Json.JsonException">The input is not JSON; the caller turns any failure into silence.</exception>
    public static string For(string input, string? projectFolder)
    {
        var (_, prompt) = HookInput.Field(input, "prompt");
        if (string.IsNullOrWhiteSpace(prompt) || OutOfCharacter().IsMatch(prompt))
            return "";
        string? named = null;
        if (prompt.TrimStart().StartsWith('/'))
        {
            var resume = Resume().Match(prompt);
            if (!resume.Success)
                return "";
            named = resume.Groups[1].Value;
        }
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null || CanonReminder.ActiveCampaign(folder) is not { } campaign)
            return "";
        // A resume of another campaign: the active one changes only after this hook has run.
        if (!string.IsNullOrEmpty(named) && !string.Equals(named, campaign, StringComparison.OrdinalIgnoreCase))
            return "";
        string root = Path.Combine(folder, "adventures", campaign);
        string gameState = Path.Combine(root, "game-state.md");
        return ClosedCampaign.IsClosed(root) || !File.Exists(gameState) ? "" : Line(Measurement.ReadLines(gameState));
    }

    /// <summary>The line for a <c>game-state.md</c>: empty when no combat is running.</summary>
    /// <param name="gameState">Its lines.</param>
    internal static string Line(IReadOnlyList<Line> gameState)
    {
        var tracker = ReadSet.OutsideComments(Measurement.SectionLines(gameState, "Combat tracker")).ToList();
        if (!FightCheck.IsRunning(tracker))
            return "";
        string objective = tracker.Select(l => ObjectiveLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value.Trim() ?? "";
        if (objective.Length == 0)
            return Missing;
        if (objective.Length > MostObjective)
            objective = objective[..MostObjective].TrimEnd() + "...";
        return $"Combat objective: {objective}{(".!?".Contains(objective[^1]) ? "" : ".")} {WhenMet}";
    }
}
