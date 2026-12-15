using System.Text.RegularExpressions;
using Dmc.Retrieval;
using Dmc.Size;

namespace Dmc.ContextCheck;

/// <summary>
/// The line that tells DMC a break is due. DMC cannot see its own context size; this is how it learns it. A break
/// is due once play has grown the context by the player's growth (<see cref="GrowthOf"/>, <see cref="DefaultGrowth"/>
/// unless the player options' Break offer line says otherwise) past the session's baseline (where the context settled
/// after loading, see <see cref="TranscriptReader"/>), then at every <see cref="Band"/> after that (plan 380, issue
/// #384). The offer counts only what play added, so a large resume never brings it early, and the player can turn it off.
/// </summary>
public static partial class BreakReminder
{
    /// <summary>
    /// How far past the baseline the context grows before the first break is due, when the player options set no other
    /// (plan 380). It replaced a floor of 150,000 and a margin of 40,000 over the baseline (#35, #181 FR-020), which put
    /// Highharvestide's s16 offer at 171k, 40k after a 131k resume.
    /// </summary>
    public const long DefaultGrowth = 150000;

    /// <summary>
    /// The reminder names a band that rises every this many tokens, so a declined offer is repeated at the next band:
    /// 50,000 since spec 016 FR-020 (40,000 before), about 11 to 14 player turns in the play the feedback came from.
    /// </summary>
    public const long Band = 50000;

    /// <summary>The label of the player options line that sets the growth (plan 380), in § Talking with DMC.</summary>
    public const string OptionLabel = "Break offer";

    /// <summary>The values of the Break offer line that turn the offer off, as the value's first word, ignoring case.</summary>
    static readonly string[] OffWords = ["off", "never", "none"];

    /// <summary>Where the first band starts for a session whose context settled at <paramref name="baseline"/>.</summary>
    /// <param name="baseline">The context after loading, in tokens; 0 or less when unknown, which counts as 0.</param>
    /// <param name="growth">How far past the baseline the first band starts (<see cref="DefaultGrowth"/> unless the player set another).</param>
    /// <returns>The baseline plus the growth, so an unknown baseline at the default gives 150,000, the old floor.</returns>
    public static long FirstBand(long baseline, long growth = DefaultGrowth) => Math.Max(0, baseline) + growth;

    /// <summary>The start of the latest band a context of <paramref name="size"/> tokens has reached, counted from the first band.</summary>
    /// <param name="size">The latest context size, in tokens.</param>
    /// <param name="baseline">The context after loading, in tokens; 0 or less when unknown.</param>
    /// <param name="growth">How far past the baseline the first band starts.</param>
    /// <returns>The band's start in tokens, or 0 below the first band.</returns>
    public static long BandOf(long size, long baseline = 0, long growth = DefaultGrowth)
    {
        long first = FirstBand(baseline, growth);
        return size < first ? 0 : first + (size - first) / Band * Band;
    }

    /// <summary>
    /// The reminder for a context of <paramref name="size"/> tokens; empty below the first band, or always when the player
    /// turned the offer off. The band named is the latest one reached, counted from the first band, so a declined offer
    /// is made again only when the context has grown by another <see cref="Band"/>. The line names the setting, as a step
    /// for when the player asks to change the offers, so DMC can write it then and is not told to change it unasked
    /// (code review of PR #388).
    /// </summary>
    /// <param name="size">The latest context size, in tokens.</param>
    /// <param name="baseline">The context after loading, in tokens; the default 0 starts the first band at the growth.</param>
    /// <param name="growth">How far past the baseline the first band starts; null when the player turned the offer off.</param>
    /// <returns>One line for DMC, or an empty string when no break is due.</returns>
    public static string For(long size, long baseline = 0, long? growth = DefaultGrowth)
    {
        if (growth is not { } grown)
            return "";
        long band = BandOf(size, baseline, grown);
        if (band == 0)
            return "";
        return $"Context {size / 1000}k is large, break due since {band / 1000}k: at the next break point, offer a full save (`/dmc-campaign-full-save`) " +
               $"and a fresh session, unless the player has declined since {band / 1000}k. " +
               $"If the player asks to change these offers, set the player options' {OptionLabel} line: a size such as 150k, or off.";
    }

    /// <summary>
    /// The growth the player set (plan 380): the Break offer line of the active campaign's <c>player-options.md</c>, then of
    /// <c>adventures/player-options.md</c> (the general file alone when no campaign is active), the first line outside
    /// comments whose trimmed text starts <c>- **Break offer**:</c>, ignoring case. Its value, comments left out, is read
    /// by <see cref="Setting"/>: a size, or off. A campaign line that says neither leaves the general file's; anything
    /// else, and a missing folder, file or line, gives <see cref="DefaultGrowth"/>, so a mistyped value never silences the
    /// offer.
    /// </summary>
    /// <param name="input">The hook's JSON (<c>cwd</c>).</param>
    /// <param name="projectFolder">The <c>CLAUDE_PROJECT_DIR</c> the hook runs with, used when <c>cwd</c> is not a DMC folder; null for none.</param>
    /// <returns>The growth in tokens, or null when the player turned the offer off.</returns>
    /// <exception cref="System.Text.Json.JsonException">The input is not JSON; the caller turns any failure into the default.</exception>
    public static long? GrowthOf(string input, string? projectFolder)
    {
        var (_, cwd) = HookInput.Field(input, "cwd");
        string? folder = new[] { cwd, projectFolder }.FirstOrDefault(f => !string.IsNullOrEmpty(f) && DmcFolder.IsDmcFolder(f));
        if (folder is null)
            return DefaultGrowth;
        string adventures = Path.Combine(folder, "adventures");
        var files = new List<string>();
        if (CanonReminder.ActiveCampaign(folder) is { } campaign)
            files.Add(Path.Combine(adventures, campaign, "player-options.md"));
        files.Add(Path.Combine(adventures, "player-options.md"));
        foreach (string file in files)
        {
            if (File.Exists(file) && OptionValue(Measurement.ReadLines(file)) is { } value && Setting(value) is { Set: true } setting)
                return setting.Growth;
        }
        return DefaultGrowth;
    }

    /// <summary>The value of the first Break offer line outside comments, trimmed, with any inline comment left out; null when there is none.</summary>
    /// <param name="lines">The lines of a player options file.</param>
    internal static string? OptionValue(IReadOnlyList<Line> lines) =>
        ReadSet.OutsideComments(lines).Select(l => OptionLine().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value.Trim();

    /// <summary>The largest size a Break offer value may give, in thousands: ten times a 1M context window.</summary>
    internal const long MostThousands = 10_000;

    /// <summary>
    /// What a Break offer value says. A size comes first: its first <c>&lt;n&gt;k</c> with n from 1 to
    /// <see cref="MostThousands"/> is n thousand tokens, so "never before 300k" is 300k, not off (code review of PR #388).
    /// With no such size, off, never or none as its first word is off (a null growth). Anything else says nothing.
    /// </summary>
    /// <param name="value">The line's value, comments left out.</param>
    /// <returns>Whether the value sets the growth, and the growth: null for off; <see cref="DefaultGrowth"/> when it sets nothing.</returns>
    internal static (bool Set, long? Growth) Setting(string value)
    {
        var size = Size().Match(value);
        if (size.Success && long.TryParse(size.Groups[1].Value, out long n) && n >= 1 && n <= MostThousands)
            return (true, n * 1000);
        string first = FirstWord().Match(value) is { Success: true } word ? word.Value : "";
        return OffWords.Contains(first, StringComparer.OrdinalIgnoreCase) ? (true, null) : (false, DefaultGrowth);
    }

    /// <summary>A Break offer line, trimmed or not; group 1 is its value.</summary>
    [GeneratedRegex(@"^\s*-\s*\*\*Break offer\*\*:(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex OptionLine();

    /// <summary>The first word of a value: its first run of letters.</summary>
    [GeneratedRegex(@"[A-Za-z]+")]
    private static partial Regex FirstWord();

    /// <summary>A size in thousands of tokens, such as <c>150k</c> or <c>150K</c>, not inside a longer word or number; group 1 is the number.</summary>
    [GeneratedRegex(@"(?<![\w.,])(\d+)k\b", RegexOptions.IgnoreCase)]
    private static partial Regex Size();
}
