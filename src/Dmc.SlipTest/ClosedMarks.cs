using System.Globalization;

namespace Dmc.SlipTest;

/// <summary>
/// A campaign's closed mark, <c>adventures/&lt;campaign&gt;/.closed</c> (spec 010), in a fork's copy (spec 040). <c>dmc
/// campaign close</c> writes the mark with a shell command, so Claude Code's file history has no backup of it and the
/// restore copies it as the DMC folder has it now. A campaign closed after the fork was open at the fork, and the canon
/// reminder prints nothing for a closed campaign: #252's rebuilt pilot lost play's canon reminder at c1 this way.
/// </summary>
internal static class ClosedMarks
{
    /// <summary>The mark's file name, as <c>Dmc.Campaign.ClosedCampaign.FileName</c> has it.</summary>
    public const string FileName = ".closed";

    /// <summary>
    /// Deletes from a copy's <c>adventures/</c> every closed mark made after a moment. The mark's own time (its first
    /// field, UTC) says when; a mark whose time does not parse is dated by the DMC folder's file's last write.
    /// </summary>
    /// <param name="copyAdventures">The copy's <c>adventures/</c>.</param>
    /// <param name="folderAdventures">The DMC folder's <c>adventures/</c>, for a mark's last write time.</param>
    /// <param name="at">The fork message's time.</param>
    /// <returns>How many marks were deleted.</returns>
    public static int UndoAfter(string copyAdventures, string folderAdventures, DateTimeOffset at)
    {
        if (!Directory.Exists(copyAdventures))
            return 0;
        int n = 0;
        foreach (string campaign in Directory.EnumerateDirectories(copyAdventures))
        {
            string mark = Path.Combine(campaign, FileName);
            if (!File.Exists(mark))
                continue;
            string original = Path.Combine(folderAdventures, Path.GetFileName(campaign), FileName);
            DateTimeOffset closed = TimeOf(File.ReadAllText(mark))
                ?? (File.Exists(original) ? File.GetLastWriteTimeUtc(original) : File.GetLastWriteTimeUtc(mark));
            if (closed > at)
            {
                File.Delete(mark);
                n++;
            }
        }
        return n;
    }

    /// <summary>The time a mark's text begins with, read as UTC; null when it does not parse.</summary>
    /// <param name="text">The mark's text.</param>
    static DateTimeOffset? TimeOf(string text)
    {
        string first = text.Trim().Split(' ')[0];
        return DateTimeOffset.TryParse(first, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;
    }
}
