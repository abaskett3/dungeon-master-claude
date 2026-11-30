namespace Dmc.PersonRecords;

/// <summary>
/// The English personal pronouns (spec 047, #303 item 2). A pronoun stands for whoever the sentence is about, so it is
/// never a name: migration 010's draft reports a row whose word is one (<c>pronoun-row</c>), and the index does not
/// read one as naming anyone, so "she" in a sample line or a message is no one's name even where a record holds such a row.
/// </summary>
internal static class Pronouns
{
    /// <summary>The pronouns, lower case: subject, object, possessive and reflexive, every person and number.</summary>
    static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        "i", "me", "my", "mine", "myself",
        "you", "your", "yours", "yourself", "yourselves",
        "he", "him", "his", "himself",
        "she", "her", "hers", "herself",
        "it", "its", "itself",
        "we", "us", "our", "ours", "ourselves",
        "they", "them", "their", "theirs", "themselves", "themself",
    };

    /// <summary>Whether a row's word is a pronoun alone, ignoring case and the spaces around it.</summary>
    /// <param name="word">The word; null is not one.</param>
    public static bool Is(string? word) => word is not null && All.Contains(word.Trim());
}
