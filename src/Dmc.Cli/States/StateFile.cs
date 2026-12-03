using System.Text;
using System.Text.Json;
using Dmc.PersonRecords;
using Dmc.Size;

namespace Dmc.States;

/// <summary>
/// Reading a campaign's game state (spec 050 FR-001, FR-019): <c>game-state.md</c>, whose lines <see cref="StateMarkdown"/>
/// reads into a <see cref="GameStateRecord"/> once the campaign is at the standard that checks them (standard 12,
/// migration 012), so <see cref="StateRules"/> can say what is wrong. Before it, the file is free Markdown and no rule
/// applies. Reads only.
/// </summary>
internal static class StateFile
{
    /// <summary>The file's name in the campaign folder.</summary>
    public const string Name = "game-state.md";

    /// <summary>The same file's name, kept for the callers that name the Markdown before the migration.</summary>
    public const string MarkdownName = Name;

    /// <summary>The standard from which the state's lines are checked (migration 012).</summary>
    public const int Standard = 12;

    /// <summary>The keys a quest of <c>quest-history.json</c> may have.</summary>
    internal static readonly string[] QuestKeys = ["id", "source", "by", "to", "text", "with", "due", "ask", "state", "closed"];

    /// <summary>The path of a campaign's <c>game-state.md</c>.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string PathIn(string campaignFolder) => Path.Combine(campaignFolder, Name);

    /// <summary>
    /// Whether a campaign's state is checked: <c>game-state.md</c> is there, and the campaign is at standard 12 or the
    /// file has its <c>## Places</c> section (the migration's mark, which also covers a campaign mid-migration and the tests).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static bool Has(string campaignFolder)
    {
        string path = PathIn(campaignFolder);
        if (!File.Exists(path))
            return false;
        if (CampaignStandard(campaignFolder) >= Standard)
            return true;
        try
        {
            return IsChecked(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Whether a state's text has the <c>## Places</c> section that only the checked shape has.</summary>
    /// <param name="text">The text of <c>game-state.md</c>.</param>
    public static bool IsChecked(string text) =>
        text.Replace("\r\n", "\n").Split('\n').Any(l => l.TrimEnd().Equals($"## {StateMarkdown.Places}", StringComparison.OrdinalIgnoreCase));

    /// <summary>The campaign's standard from its <c>.standard</c> record; 1 when it has none or it does not read.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    static int CampaignStandard(string campaignFolder)
    {
        try
        {
            string path = Path.Combine(campaignFolder, Campaign.StandardRecord.FileName);
            return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out int n) ? n : 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 1;
        }
    }

    /// <summary>A campaign's checked state; null with the error line when it cannot be read, null with none when it is not checked (<see cref="Has"/>).</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="error">The error line, or null.</param>
    public static GameStateRecord? Read(string campaignFolder, out string? error)
    {
        error = null;
        if (!Has(campaignFolder))
            return null;
        string text;
        try
        {
            text = File.ReadAllText(PathIn(campaignFolder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = $"{Name}: cannot be read: {e.Message.TrimEnd('.', '\r', '\n')}";
            return null;
        }
        error = Parse(text, out var state);
        return state;
    }

    /// <summary>The state from its text. Every line it cannot read is a problem of the state, so this never fails.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="state">The state.</param>
    /// <returns>Null: the Markdown always reads, its problems on the state.</returns>
    public static string? Parse(string text, out GameStateRecord? state)
    {
        state = StateMarkdown.Parse(text);
        return null;
    }

    /// <summary>A quest as the file gives it (the state's and the quest history's shape).</summary>
    /// <param name="element">The quest's JSON.</param>
    internal static StateQuest ReadQuest(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return new StateQuest(null, null, null, null, null, [], null, null, null, null, ["must be an object"]);
        var problems = RecordFiles.UnknownKeys(element, QuestKeys, "a quest has id, source, by, to, text, with, due, ask, state, closed");
        RecordFiles.TextFields(element, ["id", "source", "by", "to", "text", "due", "ask", "state", "closed"], problems);
        var with = new List<string>();
        if (element.TryGetProperty("with", out var w) && w.ValueKind != JsonValueKind.Null)
        {
            if (w.ValueKind == JsonValueKind.Array && w.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String))
                with.AddRange(w.EnumerateArray().Select(x => x.GetString()!));
            else
                problems.Add("\"with\" must be a list of names");
        }
        return new StateQuest(RecordFiles.String(element, "id"), RecordFiles.String(element, "source"), RecordFiles.String(element, "by"),
            RecordFiles.String(element, "to"), RecordFiles.String(element, "text"), with, RecordFiles.String(element, "due"),
            RecordFiles.String(element, "ask"), RecordFiles.String(element, "state"), RecordFiles.String(element, "closed"), problems);
    }
}

/// <summary>
/// The game state as the readers in <c>dmc</c> see it (spec 050 FR-008, plan § Readers): the print of the checked
/// state without sources (<see cref="StateFile.Has"/>), else <c>game-state.md</c>'s lines as they are. Every reader
/// of the present moment goes through here, so a campaign on either side of the migration reads the same way.
/// </summary>
internal static class GameStateText
{
    /// <summary>
    /// The lines of a campaign's game state; none when it has no <c>game-state.md</c>. A checked state that cannot be read
    /// gives the file's own lines, so <c>dmc size</c> still measures what the resume reads.
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <exception cref="DmcException">The Markdown file cannot be read.</exception>
    public static List<Line> Lines(string campaignFolder)
    {
        if (StateFile.Has(campaignFolder))
            return StateFile.Read(campaignFolder, out _) is { } state
                ? Measurement.Split(Encoding.UTF8.GetBytes(string.Join("\n", StatePrint.Print(state, sources: false)) + "\n"))
                : Measurement.ReadLines(StateFile.PathIn(campaignFolder));
        string path = Path.Combine(campaignFolder, StateFile.MarkdownName);
        return File.Exists(path) ? Measurement.ReadLines(path) : [];
    }

    /// <summary>Whether a campaign has a game state.</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static bool Exists(string campaignFolder) => File.Exists(StateFile.PathIn(campaignFolder));

    /// <summary>The file the resume reads for the state: <c>game-state.md</c>, checked or not (FR-019).</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static string FileRead(string campaignFolder) => StateFile.Name;
}
