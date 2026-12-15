using System.Text;
using System.Text.RegularExpressions;
using Dmc.Size;

namespace Dmc.PersonRecords;

/// <summary>
/// The check of DMC's reply when it ends (plan 384, issue #382), which <c>dmc redraw</c>, the Stop hook, runs on the
/// hook's <c>last_assistant_message</c>: a quote by a known speaker that the rows say misnames someone (Kibil's "Not
/// Nytha Tam"), and a he or she of the other set for the one person a sentence names ("Hess… and he says he saw"). It
/// reads only the active campaign's own records and minor table, and reports only on positive evidence: anything unsure
/// is skipped, since a false report costs a call over the whole context and teaches DMC to ignore the check.
/// </summary>
internal static partial class ReplyCheck
{
    /// <summary>The most findings one reply reports.</summary>
    public const int MostItems = 3;

    /// <summary>One person the check knows: a record's, or a minor row's when no record has the name.</summary>
    /// <param name="Name">The full name.</param>
    /// <param name="Pronouns">Their pronouns as the file gives them; null when it gives none.</param>
    /// <param name="Pc">True for the player's character, whose lines the player writes.</param>
    internal sealed record Person(string Name, string? Pronouns, bool Pc);

    /// <summary>One place a text names a person.</summary>
    /// <param name="Person">Whom it names.</param>
    /// <param name="At">Where the name starts.</param>
    /// <param name="Length">How long the name is.</param>
    internal readonly record struct Mention(Person Person, int At, int Length);

    /// <summary>A stretch of one paragraph: a quote, or the narration between quotes, with its sentences.</summary>
    /// <param name="Quote">True for a quote.</param>
    /// <param name="Text">The stretch, without its quotation marks.</param>
    /// <param name="Sentences">Its sentences, trimmed.</param>
    internal sealed record Segment(bool Quote, string Text, IReadOnlyList<string> Sentences);

    /// <summary>One paragraph (one line) of a reply, cut into quotes and narration.</summary>
    /// <param name="Segments">Its stretches, in order.</param>
    internal sealed record Paragraph(IReadOnlyList<Segment> Segments);

    /// <summary>One sentence in reading order, with the paragraph and stretch it belongs to.</summary>
    /// <param name="Paragraph">The paragraph's place in the reply.</param>
    /// <param name="Segment">The stretch's place in the paragraph.</param>
    /// <param name="Text">The sentence.</param>
    /// <param name="Quote">True inside a quote.</param>
    readonly record struct Placed(int Paragraph, int Segment, bool Quote, string Text);

    /// <summary>The words of the "he" set and the "she" set; "they" is neither, so a they/them person's he or she is of another set.</summary>
    static readonly string[] He = ["he", "him", "his", "himself"];

    /// <summary>The verbs that say who spoke a quote when a name sits beside them ("Kibil says", "says Kibil").</summary>
    static readonly HashSet<string> SpeechVerbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "says", "said", "asks", "asked", "answers", "answered", "adds", "added", "calls", "called", "cries", "cried",
        "mutters", "muttered", "murmurs", "murmured", "whispers", "whispered", "shouts", "shouted", "snaps", "snapped",
        "replies", "replied", "breathes", "breathed", "yells", "yelled", "squeaks", "squeaked", "growls", "growled",
        "insists", "insisted", "admits", "admitted", "offers", "offered", "manages", "managed", "begins", "began",
    };

    /// <summary>A he or she word, whole, he and she with a contraction too ("he's", "she'd").</summary>
    [GeneratedRegex(@"(?<![\w'’-])(?:(?:he|she)(?:['’](?:s|d|ll))?|him|his|himself|her|hers|herself)(?![\w'’-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PronounWord();

    /// <summary>A word that says a sentence may be about someone else than the person it names: a role or a kind of creature.</summary>
    [GeneratedRegex(@"(?<!\w)(?:m[ae]n|wom[ae]n|boys?|girls?|lads?|lass(?:es)?|fathers?|mothers?|sons?|daughters?|brothers?|sisters?|husbands?|wi(?:fe|ves)|uncles?|aunts?|lords?|lady|ladies|kings?|queens?|sir|guards?|soldiers?|priests?|dragons?|horses?|dogs?)(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RoleNoun();

    /// <summary>A capitalised word.</summary>
    [GeneratedRegex(@"(?<![\w'’-])\p{Lu}[\p{L}'’-]*", RegexOptions.CultureInvariant)]
    private static partial Regex CapitalWord();

    /// <summary>The space after a sentence's end (., !, ? or …, then any closing mark), not after Mr., Mrs., Ms., Dr. or St.</summary>
    [GeneratedRegex(@"(?<=[.!?…][*_)'’]*)(?<!\b(?:Mr|Mrs|Ms|Dr|St)\.)\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();

    /// <summary>The end of a text that is the word "the" and a space.</summary>
    [GeneratedRegex(@"(?<!\p{L})the\s+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AfterThe();

    /// <summary>The start of a text that is a space and a subject pronoun, whole: what follows "Will" in "Will she hold?".</summary>
    [GeneratedRegex(@"^\s+(?:he|she|they|it|i|you|we)(?![\w'’-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PronounNext();

    /// <summary>The end of a text that is a word whose next word is someone else's: an article or a possessive, then a space.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:the|a|an|my|his|her|your|our|their|its|that|this)\s+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AfterDeterminer();

    /// <summary>A bracketed part of a name, such as "(unnamed to the party)".</summary>
    [GeneratedRegex(@"\([^()]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex Bracketed();

    /// <summary>
    /// What is wrong in a reply, at most <see cref="MostItems"/> lines: name forms first, then pronouns. Empty when the
    /// campaign has no <c>records/</c>, or nothing is found.
    /// </summary>
    /// <param name="campaignFolder">The active campaign's folder.</param>
    /// <param name="reply">DMC's reply, as the Stop hook's <c>last_assistant_message</c> gives it.</param>
    public static List<string> Findings(string campaignFolder, string reply)
    {
        if (string.IsNullOrWhiteSpace(reply) || !RecordFiles.Has(campaignFolder))
            return [];
        var loaded = RecordFiles.Read(campaignFolder);
        string gameState = Path.Combine(campaignFolder, "game-state.md");
        string present = File.Exists(gameState) ? ReadSet.PresentText(Measurement.ReadLines(gameState)) : "";
        var people = People(campaignFolder, loaded);
        var names = Names(people, loaded.Records, present);
        var paragraphs = Paragraphs(reply);
        var findings = new List<string>();
        findings.AddRange(NameForms(paragraphs, names, new RecordIndex(loaded.Records)));
        findings.AddRange(PronounSlips(paragraphs, names));
        return findings.Distinct(StringComparer.Ordinal).Take(MostItems).ToList();
    }

    /// <summary>
    /// The people of a campaign: each record, then each minor row whose name no record has. A record is the PC's when
    /// the sheet it prints as is a <c>pc-</c> file, or a <c>pc-*.md</c> sheet's title is its person's name, a quoted
    /// nickname and brackets aside (a cousin who shares the PC's surname is not the PC).
    /// </summary>
    /// <param name="campaignFolder">The campaign folder.</param>
    /// <param name="loaded">Its records and minor table.</param>
    internal static List<Person> People(string campaignFolder, RecordFiles.Loaded loaded)
    {
        var pcTitles = new List<string>();
        string sheets = Path.Combine(campaignFolder, "character-sheets");
        if (Directory.Exists(sheets))
            foreach (string file in Directory.EnumerateFiles(sheets, "pc-*.md"))
                if (Measurement.ReadLines(file).FirstOrDefault(l => l.Text.StartsWith("# ", StringComparison.Ordinal)).Text is { } t)
                    pcTitles.Add(t[2..].Trim());
        var people = loaded.Records
            .Select(r => new Person(r.Person, r.Pronouns, r.Sheet is { } s && RecordSheet.IsPc(s)
                                                          || pcTitles.Any(t => PlainTitle(t).Equals(PlainTitle(r.Person), StringComparison.OrdinalIgnoreCase))))
            .ToList();
        foreach (var row in loaded.Minor?.Rows ?? [])
            if (!string.IsNullOrWhiteSpace(row.Name) && !people.Any(p => p.Name.Equals(row.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                people.Add(new Person(row.Name.Trim(), row.Pronouns, false));
        return people;
    }

    /// <summary>
    /// The words that name each person, with case: the full name, each <c>name</c> row of their record, and the first
    /// or last word of either (three letters or more, not a title such as "Captain", as <see cref="ReadSet.MentionAt"/>
    /// tries them), each without a bracketed part and only when it starts with a capital. A word several people share
    /// goes to the one the Present line names by a word that is theirs alone, and to no one when that is not exactly one.
    /// </summary>
    /// <param name="people">The people.</param>
    /// <param name="records">The records, for the name rows.</param>
    /// <param name="present">The Present line and Combat tracker (<see cref="ReadSet.PresentText"/>).</param>
    internal static Dictionary<string, Person> Names(IReadOnlyList<Person> people, IReadOnlyList<PersonRecord> records, string present)
    {
        var candidates = new Dictionary<string, List<Person>>(StringComparer.Ordinal);
        void Add(string word, Person person)
        {
            if (word.Length == 0 || !char.IsUpper(word[0]) || Pronouns.Is(word))
                return;
            if (!candidates.TryGetValue(word, out var list))
                candidates[word] = list = [];
            if (!list.Contains(person))
                list.Add(person);
        }
        foreach (var person in people)
        {
            var full = new List<string> { Plain(person.Name) };
            if (records.FirstOrDefault(r => r.Person == person.Name) is { } record)
                full.AddRange(record.Rows.Where(r => r.Kind == RowKind.Name && !string.IsNullOrWhiteSpace(r.Word)).Select(r => Plain(r.Word!)));
            foreach (string name in full.Where(n => n.Length > 0 && char.IsUpper(n[0])))
            {
                Add(name, person);
                string[] words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 1)
                    foreach (string word in new[] { words[0], words[^1] }.Select(w => w.Trim(',', '.', ';', ':', '"', '\'')))
                        if (word.Length >= 3 && !ReadSet.IsCommonNameWord(word))
                            Add(word, person);
            }
        }
        var names = new Dictionary<string, Person>(StringComparer.Ordinal);
        foreach (var (word, list) in candidates.Where(c => c.Value.Count == 1))
            names[word] = list[0];
        // Someone is on the Present line when it holds a word that is theirs alone: "Watchman Hess" is, "Hess" is not
        // when a "Young Hess" row shares it.
        var here = names.Where(n => ReadSet.WholeWordAt(present, n.Key) >= 0).Select(n => n.Value).ToHashSet();
        foreach (var (word, list) in candidates.Where(c => c.Value.Count > 1))
            if (list.Where(here.Contains).ToList() is [var one])
                names[word] = one;
        return names;
    }

    /// <summary>A name without its bracketed parts and extra spaces: "Healer Orla (of Pinebrook)" is "Healer Orla".</summary>
    /// <param name="name">The name as a file gives it.</param>
    static string Plain(string name) => string.Join(' ', Bracketed().Replace(name, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A title or name without a quoted nickname, bracketed parts or extra spaces: <c>Shalefire "Shale" Stoutheart</c> is "Shalefire Stoutheart".</summary>
    /// <param name="title">The title, such as a sheet's <c># </c> line.</param>
    static string PlainTitle(string title) => Plain(QuotedNickname().Replace(title, " "));

    /// <summary>A quoted nickname in a title, straight or curly quotes.</summary>
    [GeneratedRegex(@"""[^""]*""|“[^”]*”", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedNickname();

    /// <summary>
    /// The people a text names, in its order: each place it holds one of the <see cref="Names"/>, with case and whole,
    /// longest first so "Watchman Hess" is one name, not a "Hess" inside it. A word followed at once by a subject
    /// pronoun is not a name: "Will she hold?" names no Will Tanner.
    /// </summary>
    /// <param name="text">The text, one sentence.</param>
    /// <param name="names">The words that name each person.</param>
    internal static List<Mention> Mentions(string text, IReadOnlyDictionary<string, Person> names)
    {
        var taken = new bool[text.Length];
        var found = new List<Mention>();
        foreach (string word in names.Keys.OrderByDescending(k => k.Length).ThenBy(k => k, StringComparer.Ordinal))
        {
            for (int at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.Ordinal))
            {
                int end = at + word.Length;
                if (at > 0 && char.IsLetterOrDigit(text[at - 1]) || end < text.Length && char.IsLetterOrDigit(text[end]))
                    continue;
                if (Enumerable.Range(at, word.Length).Any(i => taken[i]) || PronounNext().IsMatch(text[end..]))
                    continue;
                for (int i = at; i < end; i++)
                    taken[i] = true;
                found.Add(new Mention(names[word], at, word.Length));
            }
        }
        return found.OrderBy(m => m.At).ToList();
    }

    /// <summary>
    /// A reply cut into paragraphs, one a non-blank line, each into quotes and narration by its quotation marks (straight
    /// or curly), each of those into sentences. A line whose quotation marks do not pair up is left out, since no one
    /// can tell which of its words are spoken; so is a table row or a code fence.
    /// </summary>
    /// <param name="reply">The reply.</param>
    internal static List<Paragraph> Paragraphs(string reply)
    {
        var paragraphs = new List<Paragraph>();
        foreach (string raw in reply.ReplaceLineEndings("\n").Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('|') || line.StartsWith("```", StringComparison.Ordinal))
                continue;
            var segments = new List<Segment>();
            var text = new StringBuilder();
            bool quote = false, paired = true;
            void Close()
            {
                if (text.Length > 0)
                    segments.Add(new Segment(quote, text.ToString(), SentencesOf(text.ToString())));
                text.Clear();
            }
            foreach (char c in line)
            {
                if (c is '"' or '“' or '”')
                {
                    if (c == '“' && quote || c == '”' && !quote)
                        paired = false;
                    Close();
                    quote = !quote;
                    continue;
                }
                text.Append(c);
            }
            if (quote || !paired)
                continue;
            Close();
            paragraphs.Add(new Paragraph(segments));
        }
        return paragraphs;
    }

    /// <summary>The sentences of a stretch of text: cut after ., !, ? or …, trimmed, each with a letter.</summary>
    /// <param name="text">The stretch.</param>
    static List<string> SentencesOf(string text) =>
        SentenceEnd().Split(text).Select(s => s.Trim()).Where(s => s.Any(char.IsLetter)).ToList();

    /// <summary>
    /// Who speaks a quote, or null when that is not plain: the name beside a speech verb just after it ("…," Kibil says;
    /// "…," says Kibil); else the person whose name starts the narration's last sentence just before it ("Kibil stares at
    /// the ceiling. "…""), not in the possessive ("Kibil's sister tugs…" is not Kibil); else, when the narration between
    /// names no one and has no he or she of another set, the speaker of the quote before it in the same paragraph ("He
    /// takes a breath. "…""). The last two give way when the narration just after the quote starts with someone else's
    /// name or a he or she of another set (""…?" she asks."), since then someone else may be speaking.
    /// </summary>
    /// <param name="paragraph">The paragraph.</param>
    /// <param name="index">The quote's place in it.</param>
    /// <param name="names">The words that name each person.</param>
    internal static Person? SpeakerOf(Paragraph paragraph, int index, IReadOnlyDictionary<string, Person> names)
    {
        var segments = paragraph.Segments;
        string? after = index + 1 < segments.Count && !segments[index + 1].Quote ? segments[index + 1].Sentences.FirstOrDefault() : null;
        if (after is not null && Attributed(after, names) is { } named)
            return named;
        if (index == 0 || segments[index - 1].Quote)
            return null;
        var narration = segments[index - 1];
        Person? speaker;
        if (narration.Sentences.LastOrDefault() is { } before && Starter(before, names) is { } starter)
            speaker = starter;
        else if (narration.Sentences.Any(s => Mentions(s, names).Count > 0) || index < 2 || !segments[index - 2].Quote)
            return null;
        else if ((speaker = SpeakerOf(paragraph, index - 2, names)) is null
                 || PronounWord().Matches(narration.Text).Any(m => SubjectOnly(m.Value) && SetOf(m.Value) != Set(speaker.Pronouns)))
            return null;
        return after is not null && Contradicts(after, speaker, names) ? null : speaker;
    }

    /// <summary>
    /// Whether the narration just after a quote starts with someone other than the speaker found before it: another
    /// person's name, or a he or she of a set that is not the speaker's (or the speaker has none).
    /// </summary>
    /// <param name="after">The narration's first sentence.</param>
    /// <param name="speaker">The speaker found from the narration before the quote.</param>
    /// <param name="names">The words that name each person.</param>
    static bool Contradicts(string after, Person speaker, IReadOnlyDictionary<string, Person> names)
    {
        string text = after.TrimStart(' ', ',', ';', ':', '*', '_', '—', '–', '-', '(');
        if (Mentions(text, names) is [{ At: 0 } first, ..] && first.Person != speaker)
            return true;
        return PronounWord().Match(text) is { Success: true, Index: 0 } pronoun && SubjectOnly(pronoun.Value) && SetOf(pronoun.Value) != Set(speaker.Pronouns);
    }

    /// <summary>
    /// The person whose name starts a sentence, after any leading marks ("**Kibil**:", ", Kibil says"); null when none
    /// does, or the name is in the possessive ("Kibil's sister").
    /// </summary>
    /// <param name="sentence">The sentence.</param>
    /// <param name="names">The words that name each person.</param>
    static Person? Starter(string sentence, IReadOnlyDictionary<string, Person> names)
    {
        string text = sentence.TrimStart(' ', ',', ';', ':', '*', '_', '—', '–', '-', '(');
        return Mentions(text, names) is [{ At: 0 } first, ..] && !Possessive(text, first) ? first.Person : null;
    }

    /// <summary>
    /// The person a narration that follows a quote names as its speaker: "Kibil says…" or "says Kibil…", after any leading
    /// comma; not "says Kibil's sister".
    /// </summary>
    /// <param name="sentence">The narration's first sentence.</param>
    /// <param name="names">The words that name each person.</param>
    static Person? Attributed(string sentence, IReadOnlyDictionary<string, Person> names)
    {
        string text = sentence.TrimStart(' ', ',', '*', '_', '—', '–');
        var mentions = Mentions(text, names);
        if (mentions is [{ At: 0 } first, ..] && FirstWord(text[first.Length..]) is { } verb && SpeechVerbs.Contains(verb))
            return first.Person;
        if (FirstWord(text) is { } said && SpeechVerbs.Contains(said)
            && mentions.FirstOrDefault(m => text[..m.At].Trim().Equals(said, StringComparison.Ordinal)) is { Length: > 0 } named && !Possessive(text, named))
            return named.Person;
        return null;
    }

    /// <summary>Whether a name is in the possessive: "'s" or "’s" right after it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="mention">The name in it.</param>
    static bool Possessive(string text, Mention mention)
    {
        string rest = text[(mention.At + mention.Length)..];
        return rest.StartsWith("'s", StringComparison.Ordinal) || rest.StartsWith("’s", StringComparison.Ordinal);
    }

    /// <summary>The first word of a text, letters only; null when it starts with none.</summary>
    /// <param name="text">The text.</param>
    static string? FirstWord(string text)
    {
        string trimmed = text.TrimStart();
        int length = trimmed.TakeWhile(char.IsLetter).Count();
        return length > 0 ? trimmed[..length] : null;
    }

    /// <summary>
    /// The name forms a quote gets wrong, on positive evidence only (as <see cref="RecordCheck.Samples"/> reads the
    /// sheets' sample lines), for each quote whose speaker is known and is not the PC: a word a row says the speaker
    /// never uses for its person, written as the row writes it, not after an article or a possessive ("the captain of
    /// the barge" is someone else), when the speaker has no usage row of it; and a capitalised word just before a word
    /// that names one person P, not a title or kin word such as "Auntie" or "Captain" that goes before many names, when
    /// the speaker's own usage rows give it for someone else and none for P ("Not Nytha Tam": Kibil's "Nytha" is Shale).
    /// </summary>
    /// <param name="paragraphs">The reply's paragraphs.</param>
    /// <param name="names">The words that name each person.</param>
    /// <param name="index">The rows.</param>
    internal static IEnumerable<string> NameForms(IReadOnlyList<Paragraph> paragraphs, IReadOnlyDictionary<string, Person> names, RecordIndex index)
    {
        foreach (var paragraph in paragraphs)
        {
            for (int q = 0; q < paragraph.Segments.Count; q++)
            {
                var quote = paragraph.Segments[q];
                if (!quote.Quote || SpeakerOf(paragraph, q, names) is not { Pc: false } speaker)
                    continue;
                string who = speaker.Name;
                var found = index.Occurrences(quote.Text);
                foreach (var word in found.Where(f => !f.Rows.Any(r => r.Row.From == who && r.Row.Kind == RowKind.Usage) && !AfterDeterminer().IsMatch(quote.Text[..f.At])))
                    foreach (var entry in word.Rows.Where(r => (r.Row.Never ?? []).Contains(who) && string.Equals(r.Row.Word, word.Word, StringComparison.Ordinal)))
                        yield return $"\"{word.Word}\" in {who}'s line: {who} never says it for {entry.Person} ({entry.Row.Source})";
                for (int i = 0; i + 1 < found.Count; i++)
                {
                    var (first, next) = (found[i], found[i + 1]);
                    int end = first.At + first.Word.Length;
                    if (!char.IsUpper(first.Word[0]) || ReadSet.IsCommonNameWord(first.Word) || quote.Text[end..next.At].Trim().Length > 0)
                        continue;
                    if (next.Rows.Select(r => r.Person).Distinct(StringComparer.Ordinal).ToList() is not [var to])
                        continue;
                    var mine = first.Rows.Where(r => r.Row.From == who && r.Row.Kind == RowKind.Usage && r.Person != who).Select(r => r.Person).Distinct(StringComparer.Ordinal).ToList();
                    if (mine.Count > 0 && !mine.Contains(to))
                        yield return $"\"{first.Word} {next.Word}\" in {who}'s line: {who}'s \"{first.Word}\" is {string.Join(" and ", mine)}, not {to}";
                }
            }
        }
    }

    /// <summary>
    /// The pronouns a reply gets wrong: in a sentence naming exactly one person with pronouns (a name a quote is said to
    /// aside), the first he or she after the name, as a subject, of another set. Skipped when anyone else the pronoun may
    /// stand for is near: a pronoun of that set before the name, or one of the person's own set in the sentence; a person
    /// named before it (<see cref="Lookback"/>) whose pronouns are of that set or not known; a capitalised word in the
    /// sentence that is not a known name, not at its start and not after "the" (someone the files do not know), or a
    /// word of <see cref="RoleNoun"/>; or either of those last two in the sentence just before it. One finding a sentence.
    /// </summary>
    /// <param name="paragraphs">The reply's paragraphs.</param>
    /// <param name="names">The words that name each person.</param>
    internal static IEnumerable<string> PronounSlips(IReadOnlyList<Paragraph> paragraphs, IReadOnlyDictionary<string, Person> names)
    {
        var sentences = new List<Placed>();
        for (int p = 0; p < paragraphs.Count; p++)
            for (int s = 0; s < paragraphs[p].Segments.Count; s++)
                sentences.AddRange(paragraphs[p].Segments[s].Sentences.Select(text => new Placed(p, s, paragraphs[p].Segments[s].Quote, text)));
        for (int i = 0; i < sentences.Count; i++)
        {
            string text = sentences[i].Text;
            var mentions = Mentions(text, names);
            if (sentences[i].Quote)
                mentions = mentions.Where(m => !Vocative(text, m)).ToList();
            if (mentions.Select(m => m.Person).Distinct().ToList() is not [var person] || Set(person.Pronouns) is not { } own)
                continue;
            int named = mentions[0].At + mentions[0].Length;
            var words = PronounWord().Matches(text).ToList();
            var wrong = words.FirstOrDefault(m => m.Index >= named && SubjectOnly(m.Value) && SetOf(m.Value) != own);
            if (wrong is null)
                continue;
            string set = SetOf(wrong.Value);
            if (words.Any(m => m.Index < mentions[0].At && SetOf(m.Value) == set || own != "they" && SetOf(m.Value) == own))
                continue;
            var back = Lookback(paragraphs, sentences, i, names);
            if (back.Any(b => b.People.Any(m => Set(m.Pronouns) is not { } theirs || theirs == set)))
                continue;
            if (UnknownCapital(text, mentions) || RoleNoun().IsMatch(text))
                continue;
            if (back.FirstOrDefault() is { } near && (UnknownCapital(near.Text, Mentions(near.Text, names))
                                                      || RoleNoun().Matches(near.Text).Any(m => !m.Value.Equals("sir", StringComparison.OrdinalIgnoreCase))))
                continue;
            yield return $"\"{wrong.Value}\" for {person.Name}, who is {person.Pronouns!.Trim()}: \"{Excerpt(text, wrong.Index)}\"";
        }
    }

    /// <summary>
    /// Whether a name in a quote is whom the line is said to ("…since breakfast, Stoutheart, and she's…"): set off by
    /// a comma or the sentence's start before it and a comma or the sentence's end after it. The speaker's he or she is
    /// never the listener.
    /// </summary>
    /// <param name="text">The sentence.</param>
    /// <param name="mention">The name.</param>
    static bool Vocative(string text, Mention mention)
    {
        string before = text[..mention.At].TrimEnd(' ', '*', '_');
        string after = text[(mention.At + mention.Length)..].TrimStart('*', '_');
        return (before.Length == 0 || before.EndsWith(',')) && (after.Length == 0 || after[0] is ',' or '.' or '!' or '?' or '…');
    }

    /// <summary>Whether a he or she word is a subject: he or she, not him, his, her or the rest.</summary>
    /// <param name="word">The word.</param>
    static bool SubjectOnly(string word) => Bare(word) is "he" or "she";

    /// <summary>
    /// The sentences before one that may hold whom its pronouns stand for, nearest first, each with the people it names
    /// who may be meant. For a sentence in narration, everything earlier in its paragraph and the whole paragraph before
    /// it. For one in a quote, the paragraph's earlier quoted sentences, the quotes of the paragraph before, and the last
    /// sentence of the narration just before the quote, less whoever is speaking there (the name that starts it, a name
    /// before a speech verb, or the quote's speaker): a speaker's "he" is never the speaker, and the narration that
    /// leads into a quote names the speaker more often than anyone the quote speaks of ("From the doorway Dray says").
    /// </summary>
    /// <param name="paragraphs">The reply's paragraphs.</param>
    /// <param name="sentences">The reply's sentences in order.</param>
    /// <param name="i">The sentence's place.</param>
    /// <param name="names">The words that name each person.</param>
    static List<(string Text, List<Person> People)> Lookback(IReadOnlyList<Paragraph> paragraphs, IReadOnlyList<Placed> sentences, int i, IReadOnlyDictionary<string, Person> names)
    {
        var here = sentences[i];
        var back = new List<(string Text, List<Person> People)>();
        for (int j = i - 1; j >= 0 && sentences[j].Paragraph >= here.Paragraph - 1; j--)
        {
            var before = sentences[j];
            bool leadIn = here.Quote && before.Paragraph == here.Paragraph && !before.Quote && before.Segment == here.Segment - 1
                          && (j + 1 == sentences.Count || sentences[j + 1].Segment != before.Segment || sentences[j + 1].Paragraph != before.Paragraph);
            if (here.Quote && !before.Quote && !leadIn)
                continue;
            var people = Mentions(before.Text, names).Select(m => m.Person).ToList();
            if (leadIn)
            {
                var paragraph = paragraphs[here.Paragraph];
                var speaking = Mentions(before.Text, names).Where(m => m.At == 0 || SpeechVerbs.Contains(FirstWord(before.Text[(m.At + m.Length)..]) ?? ""))
                    .Select(m => m.Person).Append(Starter(before.Text, names)).Append(SpeakerOf(paragraph, here.Segment, names)).ToHashSet();
                people = people.Where(p => !speaking.Contains(p)).ToList();
            }
            back.Add((before.Text, people));
        }
        return back;
    }

    /// <summary>
    /// The set of a person's pronouns, from their first word exactly: she, her, hers or herself is "she"; he, him, his or
    /// himself is "he"; they, them, their, theirs or themselves is "they"; anything else (xe, hen, any) is null, so it is
    /// never checked. "her/hers" is "she", not "he".
    /// </summary>
    /// <param name="pronouns">The pronouns as the file gives them.</param>
    internal static string? Set(string? pronouns) =>
        (pronouns ?? "").Trim().ToLowerInvariant().Split('/', ',', ' ', ';')[0] switch
        {
            "she" or "her" or "hers" or "herself" => "she",
            "he" or "him" or "his" or "himself" => "he",
            "they" or "them" or "their" or "theirs" or "themselves" or "themself" => "they",
            _ => null,
        };

    /// <summary>The set of a he or she word.</summary>
    /// <param name="word">The word.</param>
    static string SetOf(string word) => He.Contains(Bare(word)) ? "he" : "she";

    /// <summary>A he or she word in lower case without its contraction: "He's" is "he".</summary>
    /// <param name="word">The word.</param>
    static string Bare(string word) => word.ToLowerInvariant().Split('\'', '’')[0];

    /// <summary>
    /// Whether a sentence holds a capitalised word that may be someone the files do not know: not one of its known
    /// names, not its first word, not "I" or a pronoun, and not after "the" (a place or a thing: "the Landing").
    /// </summary>
    /// <param name="text">The sentence.</param>
    /// <param name="mentions">The names it holds.</param>
    static bool UnknownCapital(string text, IReadOnlyList<Mention> mentions)
    {
        int first = text.TakeWhile(c => !char.IsLetter(c)).Count();
        foreach (Match m in CapitalWord().Matches(text))
        {
            if (m.Index == first || mentions.Any(n => m.Index >= n.At && m.Index < n.At + n.Length))
                continue;
            string word = m.Value.TrimEnd('\'', '’');
            if (word == "I" || word.StartsWith("I'", StringComparison.Ordinal) || word.StartsWith("I’", StringComparison.Ordinal) || Pronouns.Is(word))
                continue;
            if (AfterThe().IsMatch(text[..m.Index]))
                continue;
            return true;
        }
        return false;
    }

    /// <summary>A sentence cut to about 90 characters around a place in it, with "…" where it is cut.</summary>
    /// <param name="text">The sentence.</param>
    /// <param name="at">The place to keep.</param>
    static string Excerpt(string text, int at)
    {
        int start = Math.Max(0, at - 50), end = Math.Min(text.Length, at + 40);
        while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
            start--;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
            end++;
        return (start > 0 ? "…" : "") + text[start..end].Trim() + (end < text.Length ? "…" : "");
    }
}
