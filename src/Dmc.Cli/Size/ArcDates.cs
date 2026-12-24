using System.Text.RegularExpressions;
using Dmc.Calendar;

namespace Dmc.Size;

/// <summary>
/// What the dates in the Arc plan show (plan 403, issue #413), the last flags of <c>dmc size NAME --arc</c>: a stage
/// ahead that plans an encounter and has no in-world date, a date the campaign's calendar cannot place, and two dangers
/// a day or less apart. They are read a stage at a time, because a stage's date, its Mix line and its <c>done</c> may
/// stand on different lines, and the plan's other items (a side quest, a milestone) may have dates that are no danger's.
/// </summary>
internal static partial class ArcDates
{
    /// <summary>What may stand before a stage's number: a list or heading mark, bold, and the word Mix.</summary>
    const string Lead = @"^[\s\-*#>]*(?:Mix\b[\s,*:]*)?";

    /// <summary>
    /// The line that opens a stage, or the stage's line under Mix: <c>- Stage 3, crisis: …</c>, <c>  3. **Crisis** …</c>
    /// or <c>- **Mix, stage 3:** …</c>. A range (<c>1 to 5.</c>) opens none.
    /// </summary>
    [GeneratedRegex(Lead + @"(?:(?<word>stage)\s+(?<number>\d+)\b|(?<number>\d+)[.)](?=[\s*]))", RegexOptions.IgnoreCase)]
    private static partial Regex StageHead();

    /// <summary>
    /// A stage's opening line that says the stage is over: <c>done</c>, in any case, after its number or its name, and
    /// followed by a mark, a session or nothing (<c>1. **Done** (s1 to s7)</c>, <c>Stage 1: done (the raid)</c>). "Done
    /// in oak" and "when it is done" say no such thing.
    /// </summary>
    [GeneratedRegex(Lead + @"(?:stage\s+\d+|\d+[.)])(?:[^:]*[,(;]|[^:]*:)?[\s*_(]*(?:is\s+)?(?:done|resolved)\b(?=[\s*_)]*(?:$|[.,:;(\-–—]|(?:(?:at|in|by)\s+)?s\d))", RegexOptions.IgnoreCase)]
    private static partial Regex StageDone();

    /// <summary>
    /// A stage's opening line that ends with it: <c>Stage 3: the tower, played s2. `due: the 16th of Nightal`</c>. It
    /// may be about an encounter on the same line, so it counts only when the line holds none ahead.
    /// </summary>
    [GeneratedRegex(@"[,(;]\s*(?:done|played)(?:\s+(?:(?:at|in|by)\s+)?s[\d.]+)?[\s.)]*(?:`[^`]*`[\s.,;]*)*$", RegexOptions.IgnoreCase)]
    private static partial Regex EndsDone();

    /// <summary>The Mix item of the plan, or a stage's line in it.</summary>
    [GeneratedRegex(@"^[\s\-*#>]*Mix\b", RegexOptions.IgnoreCase)]
    private static partial Regex MixLine();

    /// <summary>The plan's items that hold no stage, as the template names them. A date in one is not a danger's.</summary>
    [GeneratedRegex(@"^[\-*#>\s]*(?:Character arcs|Side quests?|(?:The )?(?:party's )?gaps|Progression|Milestones?|Money|Wonder|Last played)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OtherItem();

    /// <summary>One span in backticks, and what follows it when that says it was played: <c>`crisis: chase, capture`, played s2</c>.</summary>
    [GeneratedRegex(@"`(?<text>[^`]*)`(?<over>[\s,(]*(?:played|done)\s+(?:(?:at|in)\s+)?s\d)?", RegexOptions.IgnoreCase)]
    private static partial Regex Span();

    /// <summary>
    /// An encounter as <c>dmc-plan-encounter</c> writes it, inside its backticks: a beat, a type and an objective
    /// (<c>crisis: boss battle, stop the ritual</c>). A <c>due:</c> or <c>close:</c> mark is none.
    /// </summary>
    [GeneratedRegex(@"^\s*(?!(?:due|close)\s*:)[^:,]+:[^,]+,\s*\S", RegexOptions.IgnoreCase)]
    private static partial Regex Encounter();

    /// <summary>The mark that an encounter was played, inside its backticks.</summary>
    [GeneratedRegex(@"\bplayed\s+s\d", RegexOptions.IgnoreCase)]
    private static partial Regex PlayedMark();

    /// <summary>The mark <c>close: &lt;why&gt;</c>, which keeps a danger near another on purpose.</summary>
    [GeneratedRegex(@"\bclose:[ \t]*[\p{L}\p{N}]", RegexOptions.IgnoreCase)]
    private static partial Regex CloseOnPurpose();

    /// <summary>One stage of the plan, gathered from every line about it.</summary>
    /// <param name="number">Its number, or null for a line of a plan that numbers no stage.</param>
    sealed class Stage(int? number)
    {
        /// <summary>Its number, or null for a line of a plan that numbers no stage.</summary>
        public int? Number { get; } = number;

        /// <summary>Its <c>due:</c> dates, as written.</summary>
        public List<string> Dates { get; } = [];

        /// <summary>Its encounters still to come.</summary>
        public int Ahead { get; set; }

        /// <summary>Its encounters marked played.</summary>
        public int Played { get; set; }

        /// <summary>Whether its opening line says it is done.</summary>
        public bool Done { get; set; }

        /// <summary>Whether one of its lines says <c>close:</c> and why.</summary>
        public bool Close { get; set; }

        /// <summary>Whether nothing of it is ahead: it is done, or every encounter it planned was played.</summary>
        public bool Over => Done || (Played > 0 && Ahead == 0);
    }

    /// <summary>
    /// The flags, in order: each stage ahead that plans an encounter and has no date; then, when <c>calendar.json</c>
    /// cannot be read, that alone; else each date the calendar cannot place, and each pair of dates a day or less apart,
    /// unless a stage of the pair says <c>close:</c> and why. One day written twice in one stage is one danger.
    /// </summary>
    /// <param name="plan">The Arc plan's content lines.</param>
    /// <param name="root">The campaign folder.</param>
    public static IEnumerable<string> Find(IReadOnlyList<string> plan, string root)
    {
        var (stages, loose) = Stages(plan);
        var ahead = stages.Where(s => !s.Over).ToList();
        foreach (var stage in ahead.Where(s => s.Ahead > 0 && s.Dates.Count == 0))
            yield return $"{ArcFlags.Prefix}stage {stage.Number} plans an encounter and has no in-world date (due: ...): add the date its danger comes (step 5, Arc plan)";
        if (loose && !stages.Any(s => s.Dates.Count > 0))
            yield return $"{ArcFlags.Prefix}the plan holds an encounter and no in-world date (due: ...): add the date each danger comes (step 5, Arc plan)";
        if (!ahead.Any(s => s.Dates.Count > 0))
            yield break;

        CalendarSystem? calendar = null;
        string? broken = null;
        try
        {
            calendar = CalendarFile.Load(root).System;
        }
        catch (DmcException e)
        {
            broken = e.Message;
        }
        if (calendar is null)
        {
            yield return $"{ArcFlags.Prefix}the plan's dates cannot be checked, {broken}: mend that file (step 5, Arc plan)";
            yield break;
        }

        int year = ahead.SelectMany(s => s.Dates).Select(d => At(calendar, d)?.Date?.Year).FirstOrDefault(y => y is not null)
            ?? Today(root, calendar)?.Year ?? 1;
        var dated = new List<(string Text, Stage Stage, long Day, bool HasYear)>();
        foreach (var stage in ahead)
            foreach (string text in stage.Dates.Distinct())
            {
                if (At(calendar, text) is not { } found)
                    yield return $"{ArcFlags.Prefix}the calendar cannot read the date \"{text}\": start it with its day and month, like \"the 1st of {calendar.Months[^1]}\" (step 5, Arc plan)";
                else if ((found.Date ?? (found.HasYear ? null : InYear(calendar, found, year) ?? InYear(calendar, found, year + 1))) is not { } date)
                    yield return $"{ArcFlags.Prefix}the calendar has no such date as \"{text}\": correct it (step 5, Arc plan)";
                else if (calendar.Absolute(date) is var day && !dated.Any(d => d.Stage == stage && d.Day == day))
                    dated.Add((text, stage, day, found.HasYear));
            }

        for (int i = 0; i < dated.Count; i++)
            for (int j = i + 1; j < dated.Count; j++)
            {
                long apart = Math.Abs(dated[i].Day - dated[j].Day);
                if (!dated[i].HasYear || !dated[j].HasYear)
                    apart = Math.Min(apart, Math.Abs(calendar.DaysIn(year) - apart));
                if (apart <= 1 && !dated[i].Stage.Close && !dated[j].Stage.Close)
                    yield return $"{ArcFlags.Prefix}two dangers are a day or less apart ({dated[i].Text}; {dated[j].Text}): put ordinary life between them, or write close: and why on one (step 5, Revise)";
            }
    }

    /// <summary>
    /// The plan's stages in order, and whether an encounter still ahead stands in none of them. A stage is its opening
    /// line, the lines indented under it (or, for a heading, up to the next heading), and its line under Mix. Where no
    /// line has a stage's number, each line is read as a stage of its own, and which encounter belongs to which date
    /// cannot be told. The items that hold no stage (<see cref="OtherItem"/>) are left out, and so is a line under a
    /// stage that says DONE or RESOLVED.
    /// </summary>
    /// <param name="plan">The Arc plan's content lines.</param>
    static (List<Stage> Stages, bool Loose) Stages(IReadOnlyList<string> plan)
    {
        var lines = new List<string>();
        bool other = false;
        foreach (string line in plan)
        {
            if (Indent(line) == 0)
                other = OtherItem().IsMatch(line);
            if (!other)
                lines.Add(line);
        }

        bool numbered = lines.Any(l => StageHead().IsMatch(l));
        var stages = new List<Stage>();
        bool loose = false;
        Stage? current = null;
        int indent = 0;
        foreach (string line in lines)
        {
            bool heading = line.StartsWith('#');
            int depth = heading ? -1 : Indent(line);
            var head = StageHead().Match(line);
            // A numbered list under a stage is the stage's own (its rooms, a villain's steps).
            bool opens = head.Success && (current is null || depth <= indent || head.Groups["word"].Success);
            if (opens)
            {
                int number = int.TryParse(head.Groups["number"].ValueSpan, out int n) ? n : 0;
                current = stages.Find(s => s.Number == number);
                if (current is null)
                    stages.Add(current = new Stage(number));
                indent = depth;
            }
            else if (depth <= indent)
                current = null;

            var (ahead, played) = Encounters(line);
            bool finished = ArcFlags.DoneWord().IsMatch(line);
            if (opens && (StageDone().IsMatch(line) || (ahead == 0 && EndsDone().IsMatch(line)) || (finished && !MixLine().IsMatch(line))))
                current!.Done = true;
            if (finished)
                continue;

            var stage = current;
            if (!numbered)
                stages.Add(stage = new Stage(null));
            if (stage?.Number is null)
                loose |= ahead > 0;
            else
            {
                stage.Ahead += ahead;
                stage.Played += played;
            }
            if (stage is null)
                continue;
            stage.Dates.AddRange(ArcFlags.DueDate().Matches(line).Select(m => m.Groups["date"].Value.Trim()));
            stage.Close |= CloseOnPurpose().IsMatch(line);
        }
        return (stages, loose);
    }

    /// <summary>How many planned encounters a line holds, still ahead and marked played (<c>played s2</c>, in the backticks or after them).</summary>
    /// <param name="line">The line.</param>
    static (int Ahead, int Played) Encounters(string line)
    {
        int ahead = 0, played = 0;
        foreach (Match span in Span().Matches(line))
            foreach (string part in span.Groups["text"].Value.Split(';').Where(p => Encounter().IsMatch(p)))
                if (span.Groups["over"].Success || PlayedMark().IsMatch(part))
                    played++;
                else
                    ahead++;
        return (ahead, played);
    }

    /// <summary>The date a <c>due:</c> text starts with, or null. One further in is not the danger's ("ten days after Midwinter").</summary>
    /// <param name="calendar">The campaign's calendar.</param>
    /// <param name="text">The text after <c>due:</c>.</param>
    static CalendarSystem.Found? At(CalendarSystem calendar, string text)
    {
        var found = calendar.Find(text);
        return found.Count > 0 && text[..found[0].Index].Trim() is var before && (before.Length == 0 || before.Equals("the", StringComparison.OrdinalIgnoreCase))
            ? found[0]
            : null;
    }

    /// <summary>A found date with no year of its own, in this year, or null when that year does not have it (a leap day).</summary>
    /// <param name="calendar">The campaign's calendar.</param>
    /// <param name="found">The date.</param>
    /// <param name="year">The year.</param>
    static CalendarDate? InYear(CalendarSystem calendar, CalendarSystem.Found found, int year) =>
        found.Festival is { } festival ? calendar.FromFestival(year, festival) : calendar.FromMonth(year, found.Month, found.Day);

    /// <summary>The in-world date of the campaign's <c>game-state.md</c>, or null when it has none with its year.</summary>
    /// <param name="root">The campaign folder.</param>
    /// <param name="calendar">The campaign's calendar.</param>
    static CalendarDate? Today(string root, CalendarSystem calendar)
    {
        string path = Path.Combine(root, "game-state.md");
        return File.Exists(path)
            ? calendar.First(Measurement.ReadLines(path).Select(l => l.Text).FirstOrDefault(t => t.Contains("In-world date", StringComparison.OrdinalIgnoreCase)))
            : null;
    }

    /// <summary>How far a line is indented, in characters.</summary>
    /// <param name="line">The line.</param>
    static int Indent(string line) => line.Length - line.TrimStart().Length;
}
