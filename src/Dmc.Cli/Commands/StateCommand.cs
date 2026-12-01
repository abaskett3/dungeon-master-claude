using Dmc.Campaign;
using Dmc.States;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc state</c> (spec 050, contracts/dmc-state.md): the present moment, held in <c>game-state.json</c>. <c>show</c>
/// prints it in the shape of <c>templates/campaign/game-state.md</c>, with sources (FR-008); <c>check</c> lists the
/// full save's findings (FR-005, FR-018); <c>archive</c> moves closed quests, and open ones past their deadline as missed,
/// to <c>quest-history.json</c> (FR-016); <c>draft</c> starts the game-state migration's draft beside the latest backup (T016).
/// The check after each edit is <c>dmc records edited</c>, which routes an edit of the state here (FR-007).
/// </summary>
public sealed class StateCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "state";

    /// <inheritdoc />
    public string Summary => "the present moment: dmc state show|check|archive|draft <campaign>";

    /// <summary>The text <c>--help</c> prints.</summary>
    static readonly string Help = """
usage: dmc state show <campaign> [--folder PATH]
       dmc state check <campaign> [--folder PATH]
       dmc state archive <campaign> [--folder PATH]
       dmc state draft <campaign> [--folder PATH]

The campaign's present moment, from its game-state.json.
  show    the state as game-state.md's shape, each entry with its source
  check   the full save's list: open goals with no deadline (finished or dropped?), quests past their
          check-by time (has the event come?) or their deadline (missed unless done first), temporary worn
          items to review, and lines that restate a quest; then the count
  archive move closed quests, and open ones past their deadline as missed, to quest-history.json
  draft   start the game-state migration's draft beside the latest backup, one entry for each line of
          game-state.md
""".Replace("\r\n", "\n");

    /// <summary>Runs a subcommand.</summary>
    /// <param name="args">The arguments after <c>state</c>.</param>
    /// <param name="io">Standard output gets the lines.</param>
    /// <returns>0.</returns>
    /// <exception cref="DmcException">A usage mistake (exit 2), or a campaign or state that cannot be used (exit 1).</exception>
    public int Run(string[] args, Io io)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            io.Out.WriteLine(Help);
            return 0;
        }
        string sub = args[0];
        if (sub is not ("show" or "check" or "archive" or "draft"))
            throw new DmcException($"unknown subcommand \"{sub}\" (show, check, archive, draft)", 2);
        var given = args[1..].ToList();
        string? folderOption = null;
        int at = given.IndexOf("--folder");
        if (at >= 0)
        {
            if (at + 1 >= given.Count)
                throw new DmcException("--folder needs a path", 2);
            folderOption = given[at + 1];
            given.RemoveRange(at, 2);
        }
        if (given.Count == 0 || given[0].StartsWith("--", StringComparison.Ordinal))
            throw new DmcException($"{sub} needs a campaign: dmc state {sub} <campaign>", 2);
        if (given.Count > 1)
            throw new DmcException($"unexpected \"{given[1]}\": dmc state {sub} <campaign>", 2);
        string folder = DmcFolder.FromOption(folderOption);
        string adventures = Path.Combine(folder, "adventures");
        string campaign = CampaignExporter.FindCampaign(adventures, given[0]);
        string root = Path.Combine(adventures, campaign);
        switch (sub)
        {
            case "show":
                var state = StateFile.Read(root, out string? error);
                if (error is not null)
                    throw new DmcException(error);
                if (state is null)
                    throw new DmcException($"{campaign} has no {StateFile.Name} (it comes with the game-state migration)");
                foreach (string line in StatePrint.Print(state, sources: true))
                    io.Out.WriteLine(line);
                return 0;
            case "check":
                var findings = StateCheck.Findings(folder, campaign);
                foreach (string line in PersonRecords.RecordCheck.Report(findings))
                    io.Out.WriteLine(line);
                return 0;
            case "archive":
                var moved = QuestHistory.Archive(folder, campaign);
                foreach (string line in moved)
                    io.Out.WriteLine(line);
                io.Out.WriteLine(moved.Count == 0 ? "nothing to archive" : $"archived {moved.Count} to {QuestHistory.Name}");
                return 0;
            default:
                if (!File.Exists(Path.Combine(root, StateFile.MarkdownName)))
                    throw new DmcException($"{campaign} has no {StateFile.MarkdownName} to draft from");
                string path = StateDraft.PathFor(root, campaign);
                var entries = StateDraft.FromMarkdown(root);
                StateDraft.Write(path, entries);
                io.Out.WriteLine($"draft: {Path.GetRelativePath(folder, path).Replace('\\', '/')}, {entries.Count} entries ({entries.Count(e => e.Source is not null)} with a source)");
                return 0;
        }
    }
}
