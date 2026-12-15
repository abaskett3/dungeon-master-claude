using System.Text;
using System.Text.Json.Nodes;
using Dmc.ContextCheck;
using Dmc.Tests.Support;

namespace Dmc.Tests.ContextCheck;

/// <summary>The 11 context-check tests against the library code, in this process.</summary>
[TestClass]
public sealed class ContextCheckInProcessTests : ContextCheckContract
{
    /// <summary>Runs the command in this process, with <paramref name="stdin"/> as the hook's input.</summary>
    protected override ProcessResult ContextCheck(string stdin) => DmcRunner.InProcess(["context-check"], stdin);
}

/// <summary>The 11 context-check tests against the published <c>dmc</c> binary, in a subprocess, as the hook runs it.</summary>
[TestClass]
public sealed class ContextCheckBlackBoxTests : ContextCheckContract
{
    /// <summary>Runs the published binary, with <paramref name="stdin"/> as the hook's input.</summary>
    protected override ProcessResult ContextCheck(string stdin) => DmcRunner.BlackBox(["context-check"], stdin);
}

/// <summary>Cases the script's tests do not cover: where the bands fall, the player's Break offer line (plan 380), and odd shapes in a real log.</summary>
[TestClass]
public sealed class ContextCheckEdgeTests
{
    /// <summary>A fresh temporary folder for each test, holding the session log it writes.</summary>
    string _folder = "";

    /// <summary>Creates this test's temporary folder.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "dmc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    /// <summary>Deletes this test's temporary folder.</summary>
    [TestCleanup]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>Write exactly these bytes as the session log and return its path.</summary>
    string WriteBytes(byte[] bytes)
    {
        string path = Path.Combine(_folder, "session.jsonl");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>Write these lines as the session log, each ended by a newline, and return its path.</summary>
    string Write(params string[] lines) => WriteBytes(Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n"));

    /// <summary>An assistant record's JSON line for a context of this many tokens.</summary>
    static string Assistant(int context) => ContextCheckContract.Assistant(context).ToJsonString();

    /// <summary>A user record's JSON line.</summary>
    static string User(string text = "go on") => ContextCheckContract.User(text).ToJsonString();

    /// <summary>
    /// An assistant record's JSON line that calls a skill with the <c>Skill</c> tool, in the shape of log <c>082db04e</c>
    /// line 38 (spec 019 research R1).
    /// </summary>
    /// <param name="context">The context size of the call.</param>
    /// <param name="skill">The skill named in the call's input.</param>
    /// <param name="sidechain">True for a call of a sub-agent's conversation.</param>
    /// <param name="usage">False to leave out the record's usage, so the call has no context size.</param>
    static string SkillCall(int context, string skill = "dmc-resume-campaign", bool sidechain = false, bool usage = true)
    {
        var record = ContextCheckContract.Assistant(context, sidechain);
        var message = record["message"]!.AsObject();
        message["content"] = new JsonArray(new JsonObject
        {
            ["type"] = "tool_use",
            ["id"] = "s1",
            ["name"] = "Skill",
            ["input"] = new JsonObject { ["skill"] = skill },
        });
        if (!usage)
            message.Remove("usage");
        return record.ToJsonString();
    }

    /// <summary>The player's words that ask for a resume instead of the slash command.</summary>
    static string TypedResume => User("Resume campaign.");

    /// <summary>
    /// With no baseline known, the line starts at exactly the default growth, 150,000 tokens, and not one token before; it
    /// names the Break offer setting (plan 380).
    /// </summary>
    [TestMethod]
    public void TheReminderStartsExactlyAtTheGrowth()
    {
        Assert.AreEqual("", BreakReminder.For(149999));
        Assert.AreEqual("Context 150k is large, break due since 150k: at the next break point, offer a full save (`/dmc-campaign-full-save`) and a fresh "
                        + "session, unless the player has declined since 150k. If the player asks to change these offers, set the player options' Break "
                        + "offer line: a size such as 150k, or off.",
                        BreakReminder.For(150000));
    }

    /// <summary>The band named changes exactly at each 50,000-token step from the first band.</summary>
    [TestMethod]
    public void TheBandChangesExactlyEvery50k()
    {
        StringAssert.Contains(BreakReminder.For(199999), "break due since 150k");
        StringAssert.Contains(BreakReminder.For(200000), "break due since 200k");
        StringAssert.Contains(BreakReminder.For(250000), "break due since 250k");
        StringAssert.Contains(BreakReminder.For(1000000), "Context 1000k is large, break due since 1000k");
    }

    // The first band is the baseline plus the growth, with no floor (plan 380, issue #384); the bands then rise every 50k
    // from there, so a declined offer is repeated at the next one, as before.
    /// <summary>
    /// The first band is the baseline plus the growth, whatever the baseline: plan 380's done line, Highharvestide s16's
    /// 131k resume, gives no line at 270k and a line at 281k.
    /// </summary>
    [TestMethod]
    public void TheFirstBandIsTheBaselinePlusTheGrowth()
    {
        Assert.AreEqual(150000, BreakReminder.FirstBand(0));
        Assert.AreEqual(150000, BreakReminder.FirstBand(-5), "a baseline below 0 counts as 0");
        Assert.AreEqual(181000, BreakReminder.FirstBand(31000), "a small baseline has no floor to keep");
        Assert.AreEqual(292000, BreakReminder.FirstBand(142000), "the resume of issue 35, 142k");

        Assert.AreEqual("", BreakReminder.For(270000, baseline: 131000), "s16 offered at 171k; it now waits for 281k");
        Assert.AreEqual("", BreakReminder.For(280999, baseline: 131000));
        StringAssert.Contains(BreakReminder.For(281000, baseline: 131000), "break due since 281k");
        StringAssert.Contains(BreakReminder.For(330999, baseline: 131000), "break due since 281k");
        StringAssert.Contains(BreakReminder.For(331000, baseline: 131000), "Context 331k is large, break due since 331k");
    }

    /// <summary>A growth the player set moves the first band; the later bands stay 50,000 apart.</summary>
    [TestMethod]
    public void ThePlayersGrowthMovesTheFirstBand()
    {
        Assert.AreEqual(231000, BreakReminder.FirstBand(131000, 100000));
        Assert.AreEqual("", BreakReminder.For(230999, 131000, 100000));
        StringAssert.Contains(BreakReminder.For(231000, 131000, 100000), "break due since 231k");
        StringAssert.Contains(BreakReminder.For(281000, 131000, 100000), "break due since 281k");
        Assert.AreEqual("", BreakReminder.For(430999, 131000, 300000));
        StringAssert.Contains(BreakReminder.For(431000, 131000, 300000), "break due since 431k");
        Assert.AreEqual(481000, BreakReminder.BandOf(500000, 131000, 300000));
    }

    /// <summary>With the offer off (a null growth), no size prints the line.</summary>
    [TestMethod]
    public void OffPrintsNoLineAtAnySize()
    {
        Assert.AreEqual("", BreakReminder.For(150000, 0, null));
        Assert.AreEqual("", BreakReminder.For(1000000, 131000, null));
    }

    /// <summary>A player options file with these lines in a new DMC folder; the path of the folder.</summary>
    /// <param name="general">The lines of <c>adventures/player-options.md</c>, or null for no file.</param>
    /// <param name="campaign">The lines of the active campaign's <c>player-options.md</c>, or null for no file.</param>
    /// <param name="active">False to leave <c>adventures/.active-campaign</c> out, so no campaign is active.</param>
    string OptionsFolder(string? general, string? campaign = null, bool active = true)
    {
        string folder = DmcFolders.MakeDmcFolder(Path.Combine(_folder, "dmc"));
        string adventures = Path.Combine(folder, "adventures");
        Directory.CreateDirectory(Path.Combine(adventures, "rorn"));
        if (active)
            File.WriteAllText(Path.Combine(adventures, ".active-campaign"), "rorn\n");
        if (general is not null)
            File.WriteAllText(Path.Combine(adventures, "player-options.md"), general);
        if (campaign is not null)
            File.WriteAllText(Path.Combine(adventures, "rorn", "player-options.md"), campaign);
        return folder;
    }

    /// <summary>The growth the hook reads for a DMC folder, given as the hook's <c>cwd</c>.</summary>
    static long? GrowthIn(string folder) => BreakReminder.GrowthOf(new JsonObject { ["cwd"] = folder }.ToJsonString(), null);

    /// <summary>The Break offer line of the template as shipped reads as the default, 150k; its comment's "off" is not read.</summary>
    [TestMethod]
    public void TheTemplatesLineReadsAsTheDefault()
    {
        string template = File.ReadAllText(Path.Combine(TestEnv.Root, "kit", "templates", "player-options.md"));
        StringAssert.Contains(template, "- **Break offer**:");
        Assert.AreEqual("once the conversation has grown 150k past where the resume left it",
            Dmc.Campaign.PlayerOptions.ValueIn(template.Split('\n').Select(t => new Dmc.Size.Line(t, 0, 0)).ToList(), BreakReminder.OptionLabel),
            "the line is found, its comment left out");
        Assert.AreEqual(150000, GrowthIn(OptionsFolder(template)));
        Assert.AreEqual(250000, GrowthIn(OptionsFolder(template.Replace("grown 150k past", "grown 250k past", StringComparison.Ordinal))),
            "the template's sentence with another size reads that size");
    }

    /// <summary>The campaign's own line wins over the general file's.</summary>
    [TestMethod]
    public void TheCampaignsLineWinsOverTheGeneralOne()
    {
        string folder = OptionsFolder("- **Break offer**: 300k\n", "## Overrides for this campaign\n\n- **Break offer**: off\n");
        Assert.IsNull(GrowthIn(folder));
        File.WriteAllText(Path.Combine(folder, "adventures", "rorn", "player-options.md"), "- **Break offer**: 100k\n");
        Assert.AreEqual(100000, GrowthIn(folder));
        File.WriteAllText(Path.Combine(folder, "adventures", "rorn", "player-options.md"), "- **Recap at session start**: short\n");
        Assert.AreEqual(300000, GrowthIn(folder), "a campaign file with no line leaves the general one");
        File.WriteAllText(Path.Combine(folder, "adventures", "rorn", "player-options.md"), "- **Break offer**: as in the general file\n");
        Assert.AreEqual(300000, GrowthIn(folder), "a campaign line that says neither a size nor off leaves the general one");
        File.WriteAllText(Path.Combine(folder, "adventures", "rorn", "player-options.md"), "- **Break offer**: <!-- or off -->\n");
        Assert.AreEqual(300000, GrowthIn(folder), "so does an empty one");
    }

    /// <summary>Off, never and none turn the offer off, as the value's first word, in any case.</summary>
    [TestMethod]
    [DataRow("off")]
    [DataRow("Never")]
    [DataRow("NONE, I'll ask")]
    [DataRow("off <!-- was 150k -->")]
    [DataRow("never, I'll take breaks myself")]
    public void OffNeverAndNoneTurnTheOfferOff(string value) =>
        Assert.IsNull(GrowthIn(OptionsFolder($"- **Break offer**: {value}\n")));

    /// <summary>
    /// A size in thousands sets the growth, and a size wins over an off word ("never before 300k"); zero, junk, a size with
    /// no k and one over 10,000k give the default, so a mistyped value never silences the offer.
    /// </summary>
    [TestMethod]
    [DataRow("never before 300k", 300000L)]
    [DataRow("none until 200k", 200000L)]
    [DataRow("10000k", 10000000L)]
    [DataRow("10001k", 150000L)]
    [DataRow("300k", 300000L)]
    [DataRow("after 100K of play", 100000L)]
    [DataRow("once the conversation has grown 150k past where the resume left it", 150000L)]
    [DataRow("0k", 150000L)]
    [DataRow("big", 150000L)]
    [DataRow("200000", 150000L)]
    [DataRow("1.5k", 150000L)]
    [DataRow("", 150000L)]
    public void ASizeSetsTheGrowthAndAnythingElseIsTheDefault(string value, long growth) =>
        Assert.AreEqual(growth, GrowthIn(OptionsFolder($"- **Break offer**: {value}\n")));

    /// <summary>The line is found with spaces around it and in any case; a line inside a comment is not read.</summary>
    [TestMethod]
    public void TheLineIsFoundWithSpacesAndInAnyCaseButNotInAComment()
    {
        Assert.AreEqual(200000, GrowthIn(OptionsFolder("  -  **break OFFER**:   200k  \n")));
        Assert.AreEqual(150000, GrowthIn(OptionsFolder("<!--\n- **Break offer**: off\n-->\n")));
    }

    /// <summary>A missing file, a missing line, no active campaign and a folder that is not a DMC folder all give the default.</summary>
    [TestMethod]
    public void NoFileNoLineNoCampaignOrNoFolderGiveTheDefault()
    {
        Assert.AreEqual(150000, GrowthIn(OptionsFolder(null)), "no options file at all");
        Directory.Delete(Path.Combine(_folder, "dmc"), recursive: true);
        Assert.AreEqual(150000, GrowthIn(OptionsFolder("- **Recap at session start**: short\n")), "a file with no Break offer line");
        Directory.Delete(Path.Combine(_folder, "dmc"), recursive: true);
        Assert.AreEqual(200000, GrowthIn(OptionsFolder("- **Break offer**: 200k\n", "- **Break offer**: off\n", active: false)),
            "no active campaign: the general file alone");
        Assert.AreEqual(150000, GrowthIn(_folder), "not a DMC folder");
        Assert.AreEqual(150000, BreakReminder.GrowthOf("{}", null), "no cwd and no project folder");
    }

    /// <summary>
    /// End to end, the hook's break line follows the player's setting: off prints no line while the hook's other parts
    /// still print (the out-of-character line), and a size moves the band: at 240k over a 131k resume, 100k prints the
    /// 231k band and the default and 200k print nothing.
    /// </summary>
    [TestMethod]
    public void TheHookFollowsTheSetting()
    {
        string log = Write(Command("resume-campaign"), Assistant(131000), User(), Assistant(240000));
        string Run(string folder, string prompt = "go on") => DmcRunner.InProcess(["context-check"],
            new JsonObject { ["transcript_path"] = log, ["cwd"] = folder, ["prompt"] = prompt }.ToJsonString()).Stdout;

        string folder = OptionsFolder("- **Break offer**: off\n");
        string off = Run(folder, "ooc: how many hit points do I have?");
        Assert.IsFalse(off.Contains("break due", StringComparison.Ordinal), off);
        string ooc = OocReminder.For(new JsonObject { ["prompt"] = "ooc: how many hit points do I have?" }.ToJsonString());
        Assert.IsTrue(ooc.Length > 0, "the message is out of character");
        Assert.AreEqual(ooc, off.Trim(), "the out-of-character line still prints, alone");

        File.WriteAllText(Path.Combine(folder, "adventures", "player-options.md"), "- **Break offer**: 100k\n");
        StringAssert.StartsWith(Run(folder), "Context 240k is large, break due since 231k:");
        File.WriteAllText(Path.Combine(folder, "adventures", "player-options.md"), "- **Break offer**: 150k\n");
        Assert.AreEqual("", Run(folder).Trim(), "the default's first band is 281k");
        File.WriteAllText(Path.Combine(folder, "adventures", "player-options.md"), "- **Break offer**: 200k\n");
        Assert.AreEqual("", Run(folder).Trim());
    }

    /// <summary>The size and baseline of the log at this path: what the hook works from.</summary>
    static ContextReading Reading(string path) => TranscriptReader.Read(path);

    /// <summary>The latest context size of the log at this path (the first part of <see cref="Reading"/>).</summary>
    static long LastContext(string path) => TranscriptReader.Read(path).Size;

    /// <summary>A user record that echoes a slash command, as Claude Code writes it.</summary>
    static string Command(string name) => ContextCheckContract.User(
        $"<command-message>{name}</command-message>\n<command-name>/{name}</command-name>").ToJsonString();

    /// <summary>A user record that holds only a tool result, which is not a player message.</summary>
    const string ToolResult =
        "{\"type\": \"user\", \"message\": {\"role\": \"user\", \"content\": [{\"type\": \"tool_result\", \"tool_use_id\": \"t\", \"content\": \"file text\"}]}}";

    /// <summary>A meta record, such as the skill text a slash command loads.</summary>
    const string Meta =
        "{\"type\": \"user\", \"isMeta\": true, \"message\": {\"role\": \"user\", \"content\": \"Base directory for this skill\"}}";

    /// <summary>The compaction boundary record and the summary record that follows it.</summary>
    const string Boundary = "{\"type\": \"system\", \"subtype\": \"compact_boundary\"}";

    /// <summary>The user record that holds a compaction summary, which is not a player message.</summary>
    const string CompactSummary =
        "{\"type\": \"user\", \"isCompactSummary\": true, \"message\": {\"role\": \"user\", \"content\": \"This session is being continued\"}}";

    // No resume: the first player message has no call before it, so the baseline is the reply to it, and a session
    // that never loads much keeps the 150k floor.
    [TestMethod]
    public void WithoutAResumeTheBaselineIsTheFirstReply() =>
        Assert.AreEqual(new ContextReading(160000, 31000),
            Reading(Write(User(), Assistant(31000), ToolResult, Assistant(120000), User(), Assistant(160000))));

    // One resume: the baseline is the end of its recap, the last call before the first player message. Sub-agent
    // calls, slash-command echoes, meta records and tool results in between do not count.
    [TestMethod]
    public void AfterOneResumeTheBaselineIsTheEndOfTheRecap() =>
        Assert.AreEqual(new ContextReading(170000, 142000), Reading(Write(
            Command("resume-campaign"), Meta, Assistant(31000), ToolResult, Assistant(120000),
            ContextCheckContract.Assistant(10000, sidechain: true).ToJsonString(), Assistant(142000),
            User(), Assistant(150000), User(), Assistant(170000))));

    // The skill is /dmc-resume-campaign in a DMC folder and was /resume-campaign before: the baseline needs no marker for the
    // resume, so both give the same answer (and a log of either kind keeps working).
    [TestMethod]
    public void TheRenamedResumeSkillGivesTheSameBaselineAsTheOldOne()
    {
        string[] rest = [Meta, Assistant(31000), ToolResult, Assistant(120000), Assistant(142000), User(), Assistant(150000), User(), Assistant(170000)];
        var expected = new ContextReading(170000, 142000);
        Assert.AreEqual(expected, Reading(Write([Command("dmc-resume-campaign"), .. rest])));
        Assert.AreEqual(expected, Reading(Write([Command("resume-campaign"), .. rest])));
    }

    // Two resumes: a resume after the first player message, which the player runs mid-session, does not move the
    // baseline, so it cannot hide that the context has grown.
    [TestMethod]
    public void AResumeMidSessionDoesNotMoveTheBaseline() =>
        Assert.AreEqual(new ContextReading(90000, 100000), Reading(Write(
            Command("resume-campaign"), Assistant(100000), User(), Assistant(130000), User(),
            Command("resume-campaign"), Assistant(60000), User(), Assistant(90000))));

    // A recap nobody has answered yet: nothing has been added since loading, so the baseline is the latest context.
    [TestMethod]
    public void ARecapNobodyHasAnsweredYetIsItsOwnBaseline() =>
        Assert.AreEqual(new ContextReading(142000, 142000),
            Reading(Write(Assistant(20000), Command("resume-campaign"), Assistant(142000))));

    /// <summary>
    /// Spec 019 (issue #244): the player types the resume instead of the slash command, so the first player message
    /// comes before it. The end of the turn that calls the resume skill is the baseline, not the call before it.
    /// </summary>
    [TestMethod]
    public void ATypedResumeSetsTheBaselineAtTheEndOfItsTurn() =>
        Assert.AreEqual(new ContextReading(154000, 146000), Reading(Write(
            TypedResume, SkillCall(37000), ToolResult, Assistant(120000), Assistant(146000), User(), Assistant(150000),
            User(), Assistant(154000))));

    /// <summary>The resume may come in any of the first three turns: here the player says something first.</summary>
    [TestMethod]
    public void AResumeInTheSecondTurnSetsTheBaseline() =>
        Assert.AreEqual(new ContextReading(150000, 140000), Reading(Write(
            User("hi"), Assistant(30000), TypedResume, SkillCall(32000), ToolResult, Assistant(140000), User(), Assistant(150000))));

    /// <summary>Log <c>082db04e</c> calls the skill twice in one turn: the baseline is the end of the turn, after both.</summary>
    [TestMethod]
    public void TwoResumeCallsInOneTurnGiveItsLastCall() =>
        Assert.AreEqual(new ContextReading(150000, 146000), Reading(Write(
            TypedResume, SkillCall(37000), SkillCall(38000), ToolResult, Assistant(146000), User(), Assistant(150000))));

    /// <summary>A resume turn the player has not answered yet ends at the latest call.</summary>
    [TestMethod]
    public void AResumeTurnStillRunningIsItsOwnBaseline() =>
        Assert.AreEqual(new ContextReading(146000, 146000), Reading(Write(TypedResume, SkillCall(37000), ToolResult, Assistant(146000))));

    /// <summary>The skill's name before the rename counts too, as it does for the slash command.</summary>
    [TestMethod]
    public void TheOldResumeNameCountsToo() =>
        Assert.AreEqual(new ContextReading(154000, 146000), Reading(Write(
            TypedResume, SkillCall(37000, "resume-campaign"), ToolResult, Assistant(120000), Assistant(146000), User(),
            Assistant(150000), User(), Assistant(154000))));

    /// <summary>The call marks its turn even when its record carries no usage, which the classifier skips as a call.</summary>
    [TestMethod]
    public void AResumeCallWithNoUsageStillMarksItsTurn() =>
        Assert.AreEqual(new ContextReading(150000, 146000), Reading(Write(
            TypedResume, Assistant(37000), SkillCall(0, usage: false), ToolResult, Assistant(146000), User(), Assistant(150000))));

    /// <summary>A resume after the third player message is a resume mid-session: it cannot move the baseline.</summary>
    [TestMethod]
    public void AResumeInTheFourthTurnDoesNotMoveTheBaseline() =>
        Assert.AreEqual(new ContextReading(150000, 30000), Reading(Write(
            User(), Assistant(30000), User(), Assistant(31000), User(), Assistant(32000), TypedResume, SkillCall(33000),
            ToolResult, Assistant(140000), User(), Assistant(150000))));

    /// <summary>
    /// Only the part's first resume can set the baseline (the code review of PR #271): a second resume early in play,
    /// the player's or DMC's own after a gap in its memory, would count the files twice and hide that the context grew.
    /// </summary>
    [TestMethod]
    public void OnlyTheFirstResumeTurnCounts() =>
        Assert.AreEqual(new ContextReading(260000, 146000), Reading(Write(
            TypedResume, SkillCall(37000), ToolResult, Assistant(146000), User(), Assistant(150000),
            User("resume again"), SkillCall(151000), ToolResult, Assistant(250000), User(), Assistant(260000))));

    /// <summary>
    /// A resume before the first player message, the slash command or DMC's own call, is the part's first: a typed
    /// resume after it does not move the baseline (the reviewer's case, which moved it from 100,000 to 200,000).
    /// </summary>
    [TestMethod]
    public void AResumeBeforeTheFirstMessageKeepsTheBaseline()
    {
        Assert.AreEqual(new ContextReading(210000, 100000), Reading(Write(
            Command("dmc-resume-campaign"), Meta, Assistant(100000), User(), Assistant(130000), TypedResume, SkillCall(131000),
            ToolResult, Assistant(200000), User(), Assistant(210000))), "the slash command first");
        Assert.AreEqual(new ContextReading(260000, 142000), Reading(Write(
            SkillCall(20000), ToolResult, Assistant(142000), User(), Assistant(150000), TypedResume, SkillCall(151000),
            ToolResult, Assistant(250000), User(), Assistant(260000))), "DMC's call first");
    }

    /// <summary>
    /// A slash resume sent in the first three turns is not a <c>Skill</c> call, so it leaves the present rule, but it is
    /// the part's first resume: a typed one after it does not count either.
    /// </summary>
    [TestMethod]
    public void ASlashResumeInTheFirstTurnsIsTheFirstResume() =>
        Assert.AreEqual(new ContextReading(250000, 30000), Reading(Write(
            User("hi"), Assistant(30000), Command("dmc-resume-campaign"), Meta, Assistant(140000), TypedResume,
            SkillCall(141000), ToolResult, Assistant(240000), User(), Assistant(250000))));

    /// <summary>Only the main conversation's calls count; another skill is not a resume.</summary>
    [TestMethod]
    public void ASubAgentsResumeCallOrAnotherSkillDoesNotCount()
    {
        Assert.AreEqual(new ContextReading(50000, 40000), Reading(Write(
            TypedResume, SkillCall(37000, sidechain: true), Assistant(40000), User(), Assistant(50000))));
        Assert.AreEqual(new ContextReading(150000, 37000), Reading(Write(
            User(), SkillCall(37000, "dmc-record-feedback"), Assistant(146000), User(), Assistant(150000))));
    }

    /// <summary>
    /// The resume check parses a line with a <c>\u</c> escape, since JSON may spell the skill's name with one. A record
    /// of a shape it does not know is never an error and never a resume: in the first loop it would take the place of
    /// the second turn's resume (giving 100,000), in the second it would make the first turn one (giving 140,000).
    /// </summary>
    [TestMethod]
    public void AnEscapedOrBadResumeRecordIsHandled()
    {
        string escaped = SkillCall(38000).Replace("dmc-resume-campaign", "dmc-resume-\\u0063ampaign");
        Assert.AreEqual(new ContextReading(150000, 146000), Reading(Write(
            TypedResume, Assistant(37000), escaped, ToolResult, Assistant(146000), User(), Assistant(150000))), "an escaped name");

        string[] bad =
        [
            "{\"type\": \"assistant\", \"message\": \"resume-campaign\"}",
            "{\"type\": \"assistant\", \"message\": {\"content\": \"resume-campaign\"}}",
            "{\"type\": \"assistant\", \"message\": {\"content\": [{\"type\": \"tool_use\", \"name\": \"Skill\", \"input\": \"resume-campaign\"}]}}",
            "{\"type\": \"assistant\", \"id\": \"resume-campaign\", \"message\": {\"content\": [5, {\"type\": \"tool_use\", \"name\": \"Skill\", \"input\": {\"skill\": 7}}]}}",
            "{\"type\": \"user\", \"message\": {\"content\": [5, {\"type\": \"text\", \"text\": 7}]}, \"command-name\": \"resume-campaign\"}",
        ];
        foreach (string record in bad)
        {
            Assert.AreEqual(new ContextReading(150000, 146000), Reading(Write(
                TypedResume, Assistant(37000), record, Assistant(100000), User(), Assistant(110000), User("resume"),
                SkillCall(120000), ToolResult, Assistant(146000), User(), Assistant(150000))), record);
            Assert.AreEqual(new ContextReading(150000, 30000), Reading(Write(
                User(), Assistant(30000), record, Assistant(140000), User(), Assistant(150000))), record);
        }
    }

    /// <summary>The first three turns are counted from the latest compaction boundary.</summary>
    [TestMethod]
    public void TurnsAreCountedFromTheLatestCompaction() =>
        Assert.AreEqual(new ContextReading(130000, 120000), Reading(Write(
            User(), Assistant(250000), Boundary, CompactSummary, Assistant(30000), TypedResume, SkillCall(31000), ToolResult,
            Assistant(120000), User(), Assistant(130000))));

    // A compaction restarts the search: only the part after the latest boundary counts, whether the reload comes
    // before the player's next message or the first reply does.
    [TestMethod]
    public void OnlyThePartAfterTheLatestCompactionCounts()
    {
        Assert.AreEqual(new ContextReading(130000, 120000), Reading(Write(
            Command("resume-campaign"), Assistant(100000), User(), Assistant(250000), Boundary, CompactSummary,
            Assistant(30000), ToolResult, Assistant(120000), User(), Assistant(130000))), "the reload before the next message");
        Assert.AreEqual(new ContextReading(100000, 40000), Reading(Write(
            Command("resume-campaign"), Assistant(100000), User(), Assistant(250000), Boundary, CompactSummary,
            User(), Assistant(40000), User(), Assistant(100000))), "the first reply when the message comes first");
        Assert.AreEqual(new ContextReading(70000, 60000), Reading(Write(
            User(), Assistant(100000), Boundary, User(), Assistant(50000), Boundary, CompactSummary,
            Assistant(60000), User(), Assistant(70000))), "the latest of two boundaries");
        Assert.AreEqual(new ContextReading(0, 0), Reading(Write(Assistant(250000), Boundary)), "a boundary as the latest thing");
    }

    // Records that are not what the player typed must not end the search for the first player message.
    [TestMethod]
    public void InjectedRecordsAreNotPlayerMessages()
    {
        string[] injected =
        [
            User("[Request interrupted by user]"), User("<bash-input>ls</bash-input>"), User("<bash-stdout>a b</bash-stdout>"),
            User("<system-reminder>a hook said so</system-reminder>"), User("<local-command-stdout>ok</local-command-stdout>"),
            User("<task-notification>done</task-notification>"), Meta, CompactSummary, ToolResult,
        ];
        Assert.AreEqual(new ContextReading(150000, 120000), Reading(Write(
            [Assistant(31000), .. injected, Assistant(120000), User("I attack"), Assistant(150000)])));
    }

    // Every text block counts, not only the first: a message whose first block is an injection and whose second is
    // typed text is a player message.
    [TestMethod]
    public void AnyTextBlockOfAMessageCanBeThePlayersText()
    {
        string blocks = new JsonObject
        {
            ["type"] = "user",
            ["message"] = new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = "<system-reminder>x</system-reminder>" },
                    new JsonObject { ["type"] = "text", ["text"] = "I attack" }),
            },
        }.ToJsonString();
        Assert.AreEqual(new ContextReading(120000, 31000), Reading(Write(Assistant(31000), blocks, Assistant(120000))));
    }

    // A bad record before the baseline is settled is skipped, never an error: a shape it should not have, or a
    // token count too large to read (which makes GetDouble throw a FormatException).
    [TestMethod]
    public void ABadOlderRecordIsSkippedWhenFindingTheBaseline()
    {
        string[] bad =
        [
            "{\"type\": \"assistant\", \"message\": \"text\"}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": \"7\"}}}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": 1e999}}}",
            "{\"type\": \"user\", \"message\": 5}",
        ];
        foreach (string record in bad)
            Assert.AreEqual(new ContextReading(160000, 31000),
                Reading(Write(record, Assistant(31000), User(), Assistant(120000), record, User(), Assistant(160000))), record);
    }

    // The scan from the start reads across chunk boundaries: the first player message is a line longer than two
    // chunks, and a boundary comes after more than two chunks of tool results.
    [TestMethod]
    public void TheBaselineIsFoundInALogLongerThanSeveralChunks()
    {
        string huge = User(new string('x', 2 * TranscriptReader.ChunkSize + 7));
        string filler = ToolResult.Replace("file text", new string('y', TranscriptReader.ChunkSize / 2)); // each line crosses a chunk boundary
        Assert.AreEqual(new ContextReading(150000, 31000), Reading(Write(
            Assistant(31000), huge, Assistant(120000), filler, filler, filler, filler, filler, filler, User(), Assistant(150000))));
        Assert.AreEqual(new ContextReading(150000, 60000), Reading(Write(
            Assistant(31000), huge, Assistant(120000), filler, filler, filler, filler, filler, filler, Boundary, CompactSummary,
            Assistant(60000), User(), Assistant(150000))));
    }

    // The reminder end to end: the first band is wherever the resume settled plus the growth (plan 380).
    /// <summary>The first band and every band after it start 150,000 past where the resume settled, high or low.</summary>
    [TestMethod]
    public void TheFirstBandStartsTheGrowthPastTheResume()
    {
        string Run(params string[] lines) => DmcRunner.InProcess(["context-check"],
            new JsonObject { ["transcript_path"] = Write(lines) }.ToJsonString()).Stdout.Trim();

        string[] loaded = [Command("resume-campaign"), Assistant(165000), User()];
        Assert.AreEqual("", Run([.. loaded, Assistant(314999)]), "165k + 150k = 315k is where the first band starts");
        StringAssert.StartsWith(Run([.. loaded, Assistant(315000)]), "Context 315k is large, break due since 315k:");
        StringAssert.StartsWith(Run([.. loaded, Assistant(364999)]), "Context 364k is large, break due since 315k:");
        StringAssert.StartsWith(Run([.. loaded, Assistant(365000)]), "Context 365k is large, break due since 365k:");

        // A resume that settles low has no 150k floor any more: the band is 150k past it.
        string[] low = [Command("resume-campaign"), Assistant(60000), User()];
        Assert.AreEqual("", Run([.. low, Assistant(209999)]));
        StringAssert.StartsWith(Run([.. low, Assistant(210000)]), "Context 210k is large, break due since 210k:");
    }

    /// <summary>
    /// Spec 019 SC-001, the case of log <c>082db04e</c>: the break line came at 154k after a typed resume that ended at
    /// about 146k. Measured from the end of the resume, the first band is 296k (plan 380; 186k before it).
    /// </summary>
    [TestMethod]
    public void ATypedResumeGetsNoBreakLineAt154k()
    {
        string Run(params string[] lines) => DmcRunner.InProcess(["context-check"],
            new JsonObject { ["transcript_path"] = Write(lines) }.ToJsonString()).Stdout.Trim();

        string[] resumed = [TypedResume, SkillCall(37000), ToolResult, Assistant(120000), Assistant(146000), User()];
        Assert.AreEqual("", Run([.. resumed, Assistant(154000)]));
        Assert.AreEqual("", Run([.. resumed, Assistant(295999)]));
        StringAssert.StartsWith(Run([.. resumed, Assistant(296000)]), "Context 296k is large, break due since 296k:");
    }

    [TestMethod]
    public void CrLfLineEndingsAreRead() =>
        Assert.AreEqual(180000, LastContext(WriteBytes(Encoding.UTF8.GetBytes(
            Assistant(180000) + "\r\n" + User() + "\r\n"))));

    [TestMethod]
    public void ALogWithoutAFinalNewlineIsRead() =>
        Assert.AreEqual(180000, LastContext(WriteBytes(Encoding.UTF8.GetBytes(Assistant(180000)))));

    [TestMethod]
    public void BytesThatAreNotUtf8AreSkippedLikeAnyOtherJunk()
    {
        var bytes = Encoding.UTF8.GetBytes(Assistant(180000) + "\n").Concat(new byte[] { 0xFF, 0xFE, 0x80, (byte)'\n' }).ToArray();
        Assert.AreEqual(180000, LastContext(WriteBytes(bytes)));
    }

    [TestMethod]
    public void AJsonValueThatIsNotAnObjectIsSkipped() =>
        Assert.AreEqual(180000, LastContext(Write(Assistant(180000), "[1, 2]", "5", "\"text\"", "null")));

    [TestMethod]
    public void ACompactionBoundaryStopsTheSearch() =>
        Assert.AreEqual(0, LastContext(Write(
            Assistant(240000), "{\"type\": \"system\", \"subtype\": \"compact_boundary\"}", User())));

    [TestMethod]
    public void ASystemRecordThatIsNotACompactionIsIgnored() =>
        Assert.AreEqual(240000, LastContext(Write(
            Assistant(240000), "{\"type\": \"system\", \"subtype\": \"other\"}", User())));

    // A BOM on stdin is not skipped (the script read it as a character and rejected the JSON), so the hook says nothing.
    /// <summary>The same input that prints the line at 280k past a 90k baseline prints nothing with a byte-order mark before it.</summary>
    [TestMethod]
    public void AByteOrderMarkOnStdinMakesTheInputUnreadable()
    {
        string input = new System.Text.Json.Nodes.JsonObject { ["transcript_path"] = Write(Assistant(90000), User(), Assistant(280000)) }.ToJsonString();
        Assert.AreNotEqual("", DmcRunner.BlackBox(["context-check"], input).Stdout, "the same input without a BOM gives the reminder");
        var result = DmcRunner.BlackBox(["context-check"], "﻿" + input);
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    [TestMethod]
    public void AnEmptyFileHasNoContext() =>
        Assert.AreEqual(0, LastContext(WriteBytes([])));

    [TestMethod]
    public void MissingUsageFieldsCountAsZero() =>
        Assert.AreEqual(5000, LastContext(Write(
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": 5000}}}")));

    // The script gives up (prints nothing) when a record has a shape it cannot take apart. dmc does the same, so
    // the two never disagree about whether a reminder is due.
    [TestMethod]
    public void ARecordWithAnUnexpectedShapeGivesUpLikeTheScript()
    {
        string[] records =
        [
            "{\"type\": \"assistant\", \"message\": \"text\"}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": \"text\"}}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": \"7\"}}}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": null}}}",
        ];
        foreach (string record in records)
        {
            string path = Write(Assistant(180000), record);
            Assert.ThrowsExactly<InvalidDataException>(() => LastContext(path), record);

            var result = DmcRunner.InProcess(["context-check"],
                new JsonObject { ["transcript_path"] = path }.ToJsonString());
            Assert.AreEqual(0, result.ExitCode, record);
            Assert.AreEqual("", result.Stdout, record);
            Assert.AreEqual("", result.Stderr, record);
        }
    }

    [TestMethod]
    public void AnEmptyMessageOrUsageIsNotAnError() =>
        Assert.AreEqual(180000, LastContext(Write(
            Assistant(180000), "{\"type\": \"assistant\", \"message\": null}",
            "{\"type\": \"assistant\", \"message\": {\"usage\": []}}", "{\"type\": \"assistant\", \"message\": {}}")));

    // Item 1: a line that is not UTF-8 anywhere is junk, as Python's json.loads(bytes) treats it. The check goes on
    // to the record before it. (Before, the JSON parsed and the bad bytes blew up later, ending the whole check.)
    /// <summary>A last line with bytes that are not UTF-8 inside a string is skipped, so the call before it, 280k, prints the line.</summary>
    [TestMethod]
    public void InvalidUtf8InsideAStringSkipsOnlyThatLine()
    {
        byte[] good = Encoding.UTF8.GetBytes(Assistant(90000) + "\n" + User() + "\n" + Assistant(280000) + "\n");
        byte[] bad = [.. Encoding.UTF8.GetBytes("{\"type\": \"assistant\", \"message\": {\"content\": \"x"), 0xFF, 0xFE,
            .. Encoding.UTF8.GetBytes("y\", \"usage\": {\"input_tokens\": 5}}}\n")];
        string path = WriteBytes([.. good, .. bad]);
        Assert.AreEqual(280000, LastContext(path));

        var result = DmcRunner.InProcess(["context-check"], new JsonObject { ["transcript_path"] = path }.ToJsonString());
        StringAssert.StartsWith(result.Stdout, "Context 280k");
    }

    [TestMethod]
    public void InvalidUtf8OutsideAStringSkipsOnlyThatLine()
    {
        byte[] good = Encoding.UTF8.GetBytes(Assistant(180000) + "\n");
        byte[] bad = [.. Encoding.UTF8.GetBytes("{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": 5}}}"), 0x80, (byte)'\n'];
        Assert.AreEqual(180000, LastContext(WriteBytes([.. good, .. bad])));
    }

    // Item 5: a BOM at the start of a line is dropped, as Python's utf-8-sig does.
    [TestMethod]
    public void AByteOrderMarkAtTheStartOfTheFirstLineIsDropped() =>
        Assert.AreEqual(180000, LastContext(WriteBytes([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Assistant(180000) + "\n" + User() + "\n")])));

    // Item 5: Python's json.loads reads NaN and Infinity as floats; the record then trips the script up when it
    // prints, so nothing is printed. dmc gives up on the same records.
    [TestMethod]
    public void NaNAndInfinityInAUsageCountGiveUpLikeTheScript()
    {
        foreach (string value in new[] { "NaN", "Infinity", "-Infinity" })
        {
            string path = Write(Assistant(180000),
                $"{{\"type\": \"assistant\", \"message\": {{\"usage\": {{\"input_tokens\": {value}}}}}}}");
            Assert.ThrowsExactly<InvalidDataException>(() => LastContext(path), value);
            var result = DmcRunner.InProcess(["context-check"], new JsonObject { ["transcript_path"] = path }.ToJsonString());
            Assert.AreEqual("", result.Stdout + result.Stderr, value);
        }
    }

    [TestMethod]
    public void NaNInAFieldThatIsNotUsedDoesNotSpoilTheRecord()
    {
        Assert.AreEqual(170000, LastContext(Write(Assistant(180000),
            "{\"type\": \"assistant\", \"message\": {\"usage\": {\"input_tokens\": 170000, \"output_tokens\": NaN}, \"x\": [Infinity, -Infinity]}}")));
        // Inside a string it is just text.
        Assert.AreEqual(170000, LastContext(Write(
            "{\"type\": \"assistant\", \"message\": {\"content\": \"NaN Infinity\", \"usage\": {\"input_tokens\": 170000}}}")));
        // A compaction boundary that holds one still counts.
        Assert.AreEqual(0, LastContext(Write(Assistant(180000),
            "{\"type\": \"system\", \"subtype\": \"compact_boundary\", \"metadata\": {\"x\": NaN}}")));
    }

    // Item 6: only Windows treats a backslash as a separator after the tilde.
    [TestMethod]
    public void ExpandUserFollowsThePlatformsPathRules()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.AreEqual(home, Commands.ContextCheckCommand.ExpandUser("~", windows: false));
        Assert.AreEqual(home + "/logs/s.jsonl", Commands.ContextCheckCommand.ExpandUser("~/logs/s.jsonl", windows: false));
        Assert.AreEqual(home + "/logs/s.jsonl", Commands.ContextCheckCommand.ExpandUser("~/logs/s.jsonl", windows: true));
        Assert.AreEqual(home + "\\logs\\s.jsonl", Commands.ContextCheckCommand.ExpandUser("~\\logs\\s.jsonl", windows: true));
        Assert.AreEqual("~\\logs\\s.jsonl", Commands.ContextCheckCommand.ExpandUser("~\\logs\\s.jsonl", windows: false));
        Assert.AreEqual("~user/x", Commands.ContextCheckCommand.ExpandUser("~user/x", windows: false));
        Assert.AreEqual("/a/~/b", Commands.ContextCheckCommand.ExpandUser("/a/~/b", windows: true));
    }

    // Item 9: lines longer than a chunk, which used to be copied again for every chunk.
    [TestMethod]
    public void ALineLongerThanOneChunkAtTheEndOfTheLogIsSkipped()
    {
        string huge = ContextCheckContract.User(new string('x', 3 * TranscriptReader.ChunkSize)).ToJsonString();
        string path = Write(Assistant(180000), huge);
        Assert.IsGreaterThan(3L * TranscriptReader.ChunkSize, new FileInfo(path).Length);
        Assert.AreEqual(180000, LastContext(path));
    }

    [TestMethod]
    public void AnAssistantLineLongerThanOneChunkAtTheEndOfTheLogCounts()
    {
        string huge = ContextCheckContract.Assistant(170000).ToJsonString().Replace("\"content\":[]",
            "\"content\":\"" + new string('x', 2 * TranscriptReader.ChunkSize + 123) + "\"");
        string path = Write(Assistant(180000), huge);
        Assert.IsGreaterThan(2L * TranscriptReader.ChunkSize, new FileInfo(path).Length);
        Assert.AreEqual(170000, LastContext(path));
    }

    [TestMethod]
    public void ALineSpanningSeveralChunksInTheMiddleOfTheLogIsPutTogetherInOrder()
    {
        string huge = ContextCheckContract.Assistant(170000).ToJsonString().Replace("\"content\":[]",
            "\"content\":\"" + string.Concat(Enumerable.Range(0, 3 * TranscriptReader.ChunkSize / 10).Select(i => (i % 10).ToString())) + "\"");
        string path = Write(Assistant(160000), huge, User(), User());
        Assert.AreEqual(170000, LastContext(path));
    }

    [TestMethod]
    public void ALongLineAtTheStartOfTheLogIsRead()
    {
        string huge = ContextCheckContract.Assistant(170000).ToJsonString().Replace("\"content\":[]",
            "\"content\":\"" + new string('x', 2 * TranscriptReader.ChunkSize + 123) + "\"");
        Assert.AreEqual(170000, LastContext(Write(huge, User(), User())));
    }

    // Item 9: the cheap test that skips lines without parsing them must never skip a record that counts. JSON
    // lets any letter of "assistant" or "compact_boundary" be written as a \uXXXX escape.
    [TestMethod]
    public void ARecordWhoseTypeIsWrittenWithEscapesIsStillRead()
    {
        Assert.AreEqual(170000, LastContext(Write(
            "{\"type\": \"\\u0061ssistant\", \"message\": {\"usage\": {\"input_tokens\": 170000}}}")));
        Assert.AreEqual(170000, LastContext(Write(
            "{\"t\\u0079pe\": \"assist\\u0061nt\", \"message\": {\"usage\": {\"input_tokens\": 170000}}}")));
        Assert.AreEqual(0, LastContext(Write(Assistant(180000),
            "{\"type\": \"system\", \"subtype\": \"compact\\u005fboundary\"}")));
        Assert.AreEqual(0, LastContext(Write(Assistant(180000),
            "{\"type\": \"s\\u0079stem\", \"subtype\": \"compact_boundary\"}")));
    }

    [TestMethod]
    public void ALineThatCannotBeRelevantIsNotParsed()
    {
        // Not valid JSON, and no sign of either record type: skipped before parsing, with no effect on the answer.
        Assert.AreEqual(180000, LastContext(Write(Assistant(180000), "{\"type\": \"user\", \"content\": [1, 2,")));
    }

    // Item 10: the dispatcher alone enforces "never fails", for a failure inside the real command too.
    [TestMethod]
    public void AFailureReadingStdinPrintsNothingAndExitsZero()
    {
        using var output = new StringWriter();
        using var errors = new StringWriter();
        int exit = CommandLine.Run(["context-check"], new Io(new ThrowingReader(), output, errors), CommandTable.All);
        Assert.AreEqual(0, exit);
        Assert.AreEqual("", output.ToString() + errors);
    }

    /// <summary>A standard input whose every read fails, as a pipe does when the other end breaks.</summary>
    sealed class ThrowingReader : TextReader
    {
        public override string ReadToEnd() => throw new IOException("the pipe broke");

        public override int Peek() => throw new IOException("the pipe broke");

        public override int Read() => throw new IOException("the pipe broke");
    }

    [TestMethod]
    public void AnUnreadableLogPrintsNothing()
    {
        // A folder where the log should be: opening it fails, and the hook stays silent.
        var result = DmcRunner.InProcess(["context-check"],
            new JsonObject { ["transcript_path"] = _folder }.ToJsonString());
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    [TestMethod]
    public void AnythingThatFailsPrintsNothingAndExitsZero()
    {
        // The wrapper, not the command, is the last line of defence for a command that says it never fails.
        var result = DmcRunner.InProcess(["boom"], commands: [new ExplodingHook()]);
        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("", result.Stdout + result.Stderr);
    }

    /// <summary>A command that claims it never fails and then throws, to prove <see cref="CommandLine"/> contains it.</summary>
    sealed class ExplodingHook : ICommand
    {
        public string Name => "boom";
        public string Summary => "";
        public bool NeverFails => true;
        public int Run(string[] args, Io io) => throw new InvalidOperationException("unexpected");
    }
}
