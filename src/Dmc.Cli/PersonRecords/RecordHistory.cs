namespace Dmc.PersonRecords;

/// <summary>
/// The history of a sheet held in a record (plan 399): which list entries are history, and moving the old ones to the
/// person's archive, <c>records/&lt;name&gt;-history.json</c>, and back. An entry moves as the text it is in the file, so
/// what comes back is what went.
/// </summary>
internal static class RecordHistory
{
    /// <summary>The names a sheet's history goes under: the current one and the two older ones.</summary>
    public static readonly string[] Names = ["History", "Notes", "History with the PC"];

    /// <summary>Whether a list or a sheet's heading is a history.</summary>
    /// <param name="name">Its name.</param>
    public static bool IsHistory(string? name) => name is not null && Names.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>The file name of a record's archive: <c>tam-birch-history.json</c> for <c>tam-birch.json</c>.</summary>
    /// <param name="recordFile">The record's file name.</param>
    public static string ArchiveOf(string recordFile) => recordFile[..^".json".Length] + "-history.json";

    /// <summary>
    /// Moves a record's old history to the end of its archive: its history entries from the first to the last old one before
    /// any recent one. An entry with no scene among them goes with them, and an old one written after a recent one stays, so
    /// the entries that stay and the entries that go each keep their order and <see cref="Restore"/> gives the same sheet.
    /// </summary>
    /// <param name="record">The record, as read from <paramref name="json"/>.</param>
    /// <param name="json">The record's text.</param>
    /// <param name="archive">The archive's text; null when the person has none.</param>
    /// <param name="isOld">Whether an entry's source is an old scene: null for a source that is no known scene.</param>
    /// <returns>Both texts and how many entries moved; 0 leaves both as they were.</returns>
    public static (string Json, string? Archive, int Moved) Archive(PersonRecord record, string json, string? archive, Func<string?, bool?> isOld)
    {
        var history = Indexes(record.Lists);
        int moved = 0;
        for (int i = 0; i < history.Count && isOld(record.Lists[history[i]].Source) != false; i++)
            if (isOld(record.Lists[history[i]].Source) == true)
                moved = i + 1;
        if (moved == 0)
            return (json, archive, 0);
        var spans = RecordSplice.Entries(json, "lists", out _)!;
        string[] entries = [.. history.Take(moved).Select(i => RecordSplice.Of(json, spans[i]))];
        archive ??= $"{{\n  \"person\": {RecordSplice.Quote(record.Person)},\n  \"archive\": {RecordSplice.Quote(record.Sheet![..^".md".Length] + "-history.md")},\n  \"lists\": []\n}}\n";
        archive = RecordSplice.Insert(archive, "lists", RecordSplice.Entries(archive, "lists", out _)?.Count ?? 0, entries);
        foreach (int i in history.Take(moved).Reverse())
            json = RecordSplice.Remove(json, "lists", i, 1);
        return (json, archive, moved);
    }

    /// <summary>
    /// Puts an archive's entries back before the record's history: every one, whatever section it came from and whoever moved
    /// it, so nothing stays where no resume reads it (plan 402). An entry with no section gains its list's, which a record
    /// needs to print it where it was.
    /// </summary>
    /// <param name="record">The record, as read before any archive went back.</param>
    /// <param name="json">The record's text, with any other archive of the person already back.</param>
    /// <param name="archive">The archive, as read from <paramref name="archiveJson"/>; not one that is <see cref="RecordArchives.Broken"/>.</param>
    /// <param name="archiveJson">The archive's text.</param>
    /// <returns>The record's text; the archive has nothing left in it.</returns>
    public static string Restore(PersonRecord record, string json, ArchiveRecord archive, string archiveJson)
    {
        for (int i = 0; i < archive.Entries.Count; i++)
            if (archive.Entries[i].Section is null && !archive.Entries[i].Card)
                archiveJson = RecordSplice.Set(archiveJson, "lists", i, "section", archive.Entries[i].List!);
        string[] entries = [.. RecordSplice.Entries(archiveJson, "lists", out _)!.Select(s => RecordSplice.Of(archiveJson, s))];
        var held = Indexes(record.Lists);
        return RecordSplice.Insert(json, "lists", held.Count > 0 ? held[0] : record.Lists.Count, entries);
    }

    /// <summary>The indexes of the history entries of a list.</summary>
    /// <param name="entries">The entries.</param>
    static List<int> Indexes(IReadOnlyList<ListEntry> entries) => [.. Enumerable.Range(0, entries.Count).Where(i => IsHistory(entries[i].List))];
}
