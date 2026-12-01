using System.Text.RegularExpressions;
using Dmc.PersonRecords;

namespace Dmc.States;

/// <summary>
/// The rules of the game state's shape (spec 050 FR-001 to FR-004, data-model.md): every entry has a source, one value a
/// key within its section and person, one place a person and a person the campaign knows, orders with an id, a state and
/// a closing source, and full in-world dates. Each break is one line naming the entry.
/// </summary>
internal static partial class StateRules
{
    /// <summary>An order's id: <c>o</c> and a number.</summary>
    [GeneratedRegex(@"^o[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex OrderId();

    /// <summary>The persons a campaign knows, and which of them are player characters.</summary>
    /// <param name="All">Every person of the records, the minor table and the person sheets; empty when the campaign has none of them.</param>
    /// <param name="Pcs">The player characters: a <c>pc-</c> sheet's person.</param>
    internal sealed record Persons(HashSet<string> All, HashSet<string> Pcs)
    {
        /// <summary>No persons known: the person check is left out.</summary>
        public static Persons None => new(new(StringComparer.OrdinalIgnoreCase), new(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The persons of a campaign: its records, its minor table, and its person sheets (a PC's from its <c>pc-</c> file).</summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    public static Persons PersonsOf(string campaignFolder)
    {
        var persons = Persons.None;
        var loaded = RecordFiles.Read(campaignFolder);
        foreach (var record in loaded.Records.Where(r => r.Of is null))
            persons.All.Add(record.Person);
        foreach (var row in loaded.Minor?.Rows ?? [])
            if (!string.IsNullOrWhiteSpace(row.Name))
                persons.All.Add(row.Name.Trim());
        foreach (var sheet in RecordSheet.Sheets(campaignFolder))
        {
            string? title = sheet.Lines.FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal));
            string? person = sheet.Record?.Person ?? (title is null ? null : RecordFiles.SheetPerson(title[2..]));
            if (person is null)
                continue;
            persons.All.Add(person);
            if (RecordSheet.IsPc(sheet.File))
                persons.Pcs.Add(person);
        }
        return persons;
    }

    /// <summary>Every break of the state's rules, one line each, in the file's order.</summary>
    /// <param name="scenes">Where scene sources are looked up.</param>
    /// <param name="state">The state.</param>
    /// <param name="persons">The persons the campaign knows; <see cref="Persons.None"/> leaves the person check out.</param>
    public static List<string> Check(SceneBook scenes, GameStateRecord state, Persons persons)
    {
        var errors = state.Problems.Select(p => $"{StateFile.Name}: {p}").ToList();
        bool checkPersons = persons.All.Count > 0;

        var keys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.Facts.Count; i++)
        {
            var fact = state.Facts[i];
            string where = $"{StateFile.Name} fact {i + 1}";
            errors.AddRange(fact.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(fact.Key))
            {
                errors.Add($"{where}: no key");
                continue;
            }
            if (fact.Value is null)
                errors.Add($"{where} ({fact.Key}): no value");
            if (Source(scenes, fact.Source) is { } bad)
                errors.Add($"{where} ({fact.Key}): {bad}");
            if (RecordDates.Error(fact.Value) is { } date)
                errors.Add($"{where} ({fact.Key}): {date}");
            if (GameStateRecord.Same(fact.Section, GameStateRecord.Scene) && GameStateRecord.Same(fact.Key, "Present"))
                errors.Add($"{where}: Present is not stored; it prints from \"places\" (one place a person)");
            if (fact.Person is not null && !GameStateRecord.Same(fact.Section, GameStateRecord.Party))
                errors.Add($"{where} ({fact.Key}): a fact with a \"person\" belongs in \"section\": \"{GameStateRecord.Party}\", where that person's block prints it");
            string slot = $"{fact.Section?.Trim()}\u0001{fact.Person?.Trim()}\u0001{fact.Key.Trim()}";
            if (keys.TryGetValue(slot, out int first))
                errors.Add($"{where} ({fact.Key}): a second value for a key that fact {first} already holds; change fact {first} instead");
            else
                keys[slot] = i + 1;
            if (checkPersons && fact.Person is { } person && !persons.All.Contains(person.Trim()))
                errors.Add($"{where} ({fact.Key}): \"{person}\" is not a person of the records, the minor table or the sheets");
        }

        for (int i = 0; i < state.Lists.Count; i++)
        {
            var entry = state.Lists[i];
            string where = $"{StateFile.Name} list entry {i + 1}";
            errors.AddRange(entry.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(entry.List))
                errors.Add($"{where}: no list");
            if (string.IsNullOrWhiteSpace(entry.Text))
                errors.Add($"{where}: no text");
            if (Source(scenes, entry.Source) is { } bad)
                errors.Add($"{where}: {bad}");
            if (RecordDates.Error(entry.Text) is { } date)
                errors.Add($"{where}: {date}");
        }

        var placed = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.Places.Count; i++)
        {
            var place = state.Places[i];
            string where = $"{StateFile.Name} place {i + 1}";
            errors.AddRange(place.Problems.Select(p => $"{where}: {p}"));
            if (string.IsNullOrWhiteSpace(place.Person))
            {
                errors.Add($"{where}: no person");
                continue;
            }
            string person = place.Person.Trim();
            if (string.IsNullOrWhiteSpace(place.Where))
                errors.Add($"{where} ({person}): no place");
            else if (RecordDates.Error(place.Where) is { } date)
                errors.Add($"{where} ({person}): {date}");
            // A place in the Location's own words stays behind when the scene moves (the slip test of 2026-11-30): "here" follows it.
            // "here (by the door)" or "here:" is not "here": it would drop off Present unseen (the quick check of 2026-12-01).
            else if (StatePrint.LooksHere(place.Where))
                errors.Add($"{where} ({person}): write \"here\" alone or \"here, <spot>\", with a comma, so the person is in the scene");
            else if (!StatePrint.IsHere(place.Where) && StatePrint.AtLocation(place.Where, state.SceneLocation))
                errors.Add($"{where} ({person}): the place is the scene's Location in its words; write \"here\" (or \"here, <spot>\"), so the place moves with the scene");
            if (Source(scenes, place.Source) is { } bad)
                errors.Add($"{where} ({person}): {bad}");
            if (placed.TryGetValue(person, out int first))
                errors.Add($"{where} ({person}): a second place for a person that place {first} already holds; change place {first} instead");
            else
                placed[person] = i + 1;
            if (checkPersons && !persons.All.Contains(person))
                errors.Add($"{where}: \"{person}\" is not a person of the records, the minor table or the sheets");
        }

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < state.Orders.Count; i++)
        {
            var order = state.Orders[i];
            string where = $"{StateFile.Name} order {i + 1}";
            errors.AddRange(order.Problems.Select(p => $"{where}: {p}"));
            if (order.Id is null || !OrderId().IsMatch(order.Id))
                errors.Add($"{where}: \"id\" must be o and a number (o1)");
            else if (ids.TryGetValue(order.Id, out int first))
                errors.Add($"{where}: id {order.Id} is order {first}'s too");
            else
                ids[order.Id] = i + 1;
            string name = order.Id is null ? where : $"{where} ({order.Id})";
            if (string.IsNullOrWhiteSpace(order.Text))
                errors.Add($"{name}: no text");
            if (string.IsNullOrWhiteSpace(order.By) || string.IsNullOrWhiteSpace(order.To))
                errors.Add($"{name}: needs \"by\" (who gave it) and \"to\" (who carries it out)");
            if (Source(scenes, order.Source) is { } bad)
                errors.Add($"{name}: {bad}");
            if (RecordDates.Error(order.Text) is { } textDate)
                errors.Add($"{name}: {textDate}");
            if (RecordDates.Error(order.Due) is { } dueDate)
                errors.Add($"{name}: due: {dueDate}");
            if (order.State is null || !OrderState.All.Contains(order.State, StringComparer.Ordinal))
                errors.Add($"{name}: \"state\" must be one of {string.Join(", ", OrderState.All)}");
            else if (order.State == OrderState.Open && order.Closed is not null)
                errors.Add($"{name}: an open order has no \"closed\"");
            else if (order.State != OrderState.Open && Source(scenes, order.Closed) is { } closed)
                errors.Add($"{name}: a {order.State} order needs \"closed\", the source of its closing: {closed}");
            for (int k = 0; k < order.KeptOpen.Count; k++)
            {
                if (string.IsNullOrWhiteSpace(order.KeptOpen[k].Reason))
                    errors.Add($"{name}: kept {k + 1}: no reason");
                if (Source(scenes, order.KeptOpen[k].Source) is { } kept)
                    errors.Add($"{name}: kept {k + 1}: {kept}");
            }
        }
        return errors;
    }

    /// <summary>What is wrong with a source (the records' rule, <see cref="RecordRules.SourceError"/>), or null.</summary>
    /// <param name="scenes">Where a scene source is looked up.</param>
    /// <param name="source">The source.</param>
    static string? Source(SceneBook scenes, string? source) => RecordRules.SourceError(scenes, source);
}
