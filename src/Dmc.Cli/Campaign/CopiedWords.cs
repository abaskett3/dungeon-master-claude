using System.Text.RegularExpressions;

namespace Dmc.Campaign;

/// <summary>
/// The part of a line of a long story that is copied by itself (plan 399): the whole sentences around the words DMC names,
/// and the name the line opens with. A sentence cut in the middle, or one that no longer says whom it is about, reads as a
/// different fact later, so <see cref="LivePlacement"/> copies the first and writes the second beside it.
/// </summary>
internal static partial class CopiedWords
{
    /// <summary>What a line opens with and says the rest about, <c>**The shop's hours** (s31): </c>; group 1 is the name.</summary>
    [GeneratedRegex(@"^\*\*([^*]+?)(?::\*\*|\*\*(?:\s*\((?:[^()]|\([^()]*\))*\))?\s*:)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Lead();

    /// <summary>A word whose full stop ends no sentence, at the end of the text before the full stop.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:Mr|Mrs|Ms|Dr|St|\p{Lu})$", RegexOptions.CultureInvariant)]
    private static partial Regex Short();

    /// <summary>The name a line opens with, and where the text it is about starts; null and 0 for a line with none.</summary>
    /// <param name="line">The line, its list marker taken off.</param>
    public static (string? Name, int End) Opening(string line) =>
        Lead().Match(line) is { Success: true } lead ? (lead.Groups[1].Value.Trim(), lead.Length) : (null, 0);

    /// <summary>
    /// Where the whole sentences around a part of a line start and end. A sentence ends at a full stop, a question or an
    /// exclamation mark with a space after it, or at the edge of a table's cell, but not inside brackets or a quotation; the
    /// line's opening name is by itself. With <paramref name="clauses"/>, for a sentence too long to copy, a semicolon ends
    /// one too.
    /// </summary>
    /// <param name="line">The line, its list marker taken off.</param>
    /// <param name="at">Where the part starts.</param>
    /// <param name="length">Its length.</param>
    /// <param name="clauses">Whether a semicolon ends a sentence.</param>
    public static (int Start, int End) Around(string line, int at, int length, bool clauses)
    {
        int start = 0, end = line.Length, depth = 0;
        bool quoted = false;
        void Edge(int ends, int starts)
        {
            if (starts <= at)
                start = starts;
            else if (ends >= at + length)
                end = Math.Min(end, ends);
        }
        int opening = Opening(line).End;
        Edge(0, opening);
        for (int i = opening; i < line.Length; i++)
        {
            char c = line[i];
            bool spaced = i + 1 < line.Length && line[i + 1] == ' ';
            if (c is '"' or '“' or '”')
            {
                quoted = c == '“' || c == '"' && !quoted;
                // A quotation that ends its own sentence ends the one around it when a capital follows.
                if (!quoted && depth == 0 && spaced && line[i - 1] is '.' or '!' or '?' && i + 2 < line.Length && char.IsUpper(line[i + 2]))
                    Edge(i + 1, i + 2);
            }
            else if (quoted)
                continue;
            else if (c is '(' or ')')
                depth = Math.Max(0, depth + (c == '(' ? 1 : -1));
            else if (depth == 0 && (c == ';' && clauses || c is '!' or '?' && spaced || c == '.' && spaced && !Short().IsMatch(line[..i])))
                Edge(c == ';' ? i : i + 1, i + 2);
            else if (depth == 0 && c == '|')
                Edge(i, i + 1);
        }
        while (start < at && line[start] == ' ')
            start++;
        while (end > at + length && line[end - 1] == ' ')
            end--;
        return (start, end);
    }
}
