using Dmc.Retrieval;
using Dmc.Size;

namespace Dmc.Commands;

/// <summary>
/// <c>dmc recall [NAME] WORDS... [--folder PATH]</c>: the lines that best match some words across a campaign, the
/// digests it holds, the campaigns linked to it (spec 011) and their modules, best first, within about 1,500 estimated
/// tokens (contracts/dmc-recall.md).
/// </summary>
/// <remarks>
/// It never writes, moves or deletes a file and stores nothing. Hits and "nothing matched" exit 0; a failure is one
/// line and exit 1, a usage mistake exit 2. The work is in <see cref="Recall"/>, which takes the DMC folder as a
/// parameter; only this class finds it and decides the campaign (research R10).
/// </remarks>
public sealed class RecallCommand : ICommand
{
    /// <inheritdoc />
    public string Name => "recall";

    /// <inheritdoc />
    public string Summary => "the lines that best match some words in a campaign and the campaigns linked to it, or canon's lines for the scene: dmc recall [NAME] WORDS... | --scene [--folder PATH]";

    /// <summary>The text <c>--help</c> prints.</summary>
    // A checkout with CRLF line endings makes the literal CRLF too; the program always prints "\n".
    static readonly string Help = """
usage: dmc recall [NAME] WORDS... [--folder PATH]
       dmc recall [NAME] --scene [--folder PATH]

Searches a campaign's files, the digests of closed campaigns it holds (digests/), every campaign linked to it through
the Continuity sections of their player-options.md, and their modules, and prints the lines that best match the words,
best first: canon above digests, archives, sheets, other story files and session logs, a linked campaign a little
lower, a campaign whose digest is held nearer lower still, a module lowest. Each line shows its campaign and, for
another campaign, its link (continues, sequel, side or world), its file and line, the link of a digest's campaign, its
session, and DM for a line only the DM may see; a line printed once is not printed again from elsewhere, and a long
line is cut to the part around the match. The output stays within about 2,400 tokens. import/, exports/ and
backups/ are never searched. It changes nothing and stores nothing.

  NAME      a campaign folder in adventures/, when it names one and words follow (default: the active campaign)
  WORDS     what to search for
  --scene   no words: the canon lines for the scene in the game state, outside canon's always-read sections, best
            first, within about 4,800 tokens; a small canon prints that it is to be read whole
  --folder  the DMC folder (default: the one dmc folder prints)
""".Replace("\r\n", "\n");

    /// <summary>Parses the arguments, finds the DMC folder and the campaign, recalls and prints.</summary>
    /// <param name="args">The arguments after <c>recall</c>.</param>
    /// <param name="io">Standard output gets the hits.</param>
    /// <returns>0 for hits, for "nothing matched", for a scene read (spec 013) or for <c>--help</c>. A usage mistake throws <see cref="DmcException"/> with exit code 2; every other failure exits 1.</returns>
    public int Run(string[] args, Io io)
    {
        var request = RetrievalArguments.ParseRecall(args);
        if (request is null)
        {
            io.Out.WriteLine(Help);
            return 0;
        }
        string folder = DmcFolder.FromOption(request.Folder);
        if (request.Scene)
        {
            string name = SizeReport.Target(folder, request.Words.Count == 1 ? request.Words[0] : null, Usage);
            var sceneReference = Calendar.CalendarFile.Reference(Path.Combine(folder, "adventures", name));
            foreach (string line in SceneRead.Run(folder, name))
                io.Out.WriteLine(Calendar.Harptos.Full(line, sceneReference));
            return 0;
        }
        var (campaign, words) = Target(folder, request.Words);
        // Every date returned is full, weekday included, counted from the campaign's reference (spec 037 FR-010).
        var reference = Calendar.CalendarFile.Reference(Path.Combine(folder, "adventures", campaign));
        foreach (string line in Recall.Run(folder, campaign, string.Join(' ', words)))
            io.Out.WriteLine(Calendar.Harptos.Full(line, reference));
        return 0;
    }

    /// <summary>
    /// The campaign and the words (research R10): the first argument is the campaign when it names a folder in
    /// <c>adventures/</c> and at least one more argument follows; otherwise every argument is a word, in the active
    /// campaign.
    /// </summary>
    /// <param name="dmcFolder">The DMC folder.</param>
    /// <param name="arguments">The positional arguments.</param>
    /// <exception cref="DmcException">A staging folder is named, there is no active campaign, or the active one is missing (the messages of <see cref="SizeReport.Target"/>).</exception>
    static (string Campaign, IReadOnlyList<string> Words) Target(string dmcFolder, IReadOnlyList<string> arguments)
    {
        string first = arguments[0];
        bool plain = first.Length > 0 && first.IndexOfAny(['/', '\\', ':']) < 0 && first is not "." and not "..";
        if (arguments.Count > 1 && plain && Directory.Exists(Path.Combine(dmcFolder, "adventures", first)))
            return (SizeReport.Target(dmcFolder, first, Usage), arguments.Skip(1).ToList());
        return (SizeReport.Target(dmcFolder, null, Usage), arguments);
    }

    /// <summary>How the "no active campaign" failure tells the user to name one.</summary>
    const string Usage = "dmc recall NAME WORDS";
}
