using Dmc.PersonRecords;
using Dmc.Tests.Support;

namespace Dmc.Tests.PersonRecords;

/// <summary>
/// The check of DMC's reply when it ends (plan 384, issue #382), on a campaign whose people and rows are
/// Highharvestide's as its records have them: Kibil's "Nytha" is Shale and his word for Tam is "Unk-ul Tam"; Hala's
/// "Nytha" is Tam; Watchman Hess is she/her. The lines are cut down from the slips the player caught (s1, s2, s4, s9)
/// and from lines that were right, so each test says which rule reports or skips them.
/// </summary>
[TestClass]
public sealed class ReplyCheckTests
{
    /// <summary>The temporary DMC folder.</summary>
    string _folder = "";

    /// <summary>The campaign folder in it.</summary>
    string _root = "";

    /// <summary>Creates the campaign, with Watchman Hess on the Present line.</summary>
    [TestInitialize]
    public void MakeFolder()
    {
        _folder = DmcFolders.MakeDmcFolder(DmcFolders.NewTemp());
        _root = Path.Combine(_folder, "adventures", "highharvestide");
        Directory.CreateDirectory(Path.Combine(_root, "records"));
        File.WriteAllText(Path.Combine(_folder, "adventures", ".active-campaign"), "highharvestide\n");
        Present("Shale, Kibil, Pip, Watchman Hess");
        Record("shalefire-stoutheart", "Shalefire Stoutheart", "he/him", """
            { "kind": "name", "from": "anyone", "word": "Shale", "source": "setup" },
            { "kind": "usage", "from": "Kibil Rornson", "word": "Nytha", "source": "s1" },
            { "kind": "usage", "from": "Hala Rornsdottir", "word": "Unca Shawe", "source": "s1" }
            """, sheet: "pc-shalefire-stoutheart.md");
        Record("kibil-rornson", "Kibil Rornson", "he/him", """
            { "kind": "name", "from": "anyone", "word": "Kibil", "source": "setup" },
            { "kind": "usage", "from": "Hala Rornsdottir", "word": "Kibiw", "source": "s1" }
            """);
        Record("tam-birch", "Tam Birch", "he/him", """
            { "kind": "name", "from": "anyone", "word": "Tam", "source": "setup" },
            { "kind": "usage", "from": "Hala Rornsdottir", "word": "Nytha", "source": "s6" },
            { "kind": "usage", "from": "Kibil Rornson", "word": "Unk-ul Tam", "source": "s1" }
            """);
        Record("hala-rornsdottir", "Hala Rornsdottir", "she/her", """
            { "kind": "name", "from": "anyone", "word": "Hala", "source": "setup" },
            { "kind": "usage", "from": "Kibil Rornson", "word": "Hawa", "source": "s1" },
            { "kind": "usage", "from": "group: the militia", "word": "Private Rornsdottir", "never": ["Kibil Rornson"], "source": "s9" }
            """);
        Record("captain-emmajeen-kole", "Captain Emmajeen Kole", "she/her", """
            { "kind": "name", "from": "anyone", "word": "Kole", "source": "setup" },
            { "kind": "usage", "from": "group: the militia", "word": "Captain", "never": ["Kibil Rornson"], "source": "s1" },
            { "kind": "usage", "from": "Kibil Rornson", "word": "Auntie", "source": "s1" }
            """);
        Record("pip-vance", "Pip Vance", "he/him", """
            { "kind": "name", "from": "anyone", "word": "Pip", "source": "setup" }
            """);
        File.WriteAllText(Path.Combine(_root, "records", RecordArchives.MinorFile), """
            {
              "notes": [],
              "minor": [
                { "name": "Watchman Hess", "pronouns": "she/her", "role": "militia watchman", "source": "setup" },
                { "name": "Young Hess", "pronouns": "he/him", "role": "her younger brother", "source": "setup" },
                { "name": "Elder Thessaly Rowan", "pronouns": "she/her", "role": "chair of the council", "source": "setup" },
                { "name": "Healer Orla", "pronouns": "she/her", "role": "the healer", "source": "setup" },
                { "name": "Bram", "pronouns": "he/him", "role": "carter", "source": "setup" },
                { "name": "Wick", "role": "stable boy", "source": "setup" },
                { "name": "Will Tanner", "pronouns": "he/him", "role": "boatwright", "source": "setup" }
              ]
            }
            """);
    }

    /// <summary>Deletes the folder.</summary>
    [TestCleanup]
    public void RemoveFolder() => DmcFolders.Delete(_folder);

    /// <summary>Writes <c>game-state.md</c> with this Present line.</summary>
    /// <param name="present">The Present line's people.</param>
    void Present(string present) =>
        File.WriteAllText(Path.Combine(_root, "game-state.md"), $"# Game state\n\n## Scene\n\n- **Present**: {present}\n");

    /// <summary>Writes a record with these rows.</summary>
    /// <param name="file">The file name without <c>.json</c>.</param>
    /// <param name="person">The full name.</param>
    /// <param name="pronouns">The pronouns.</param>
    /// <param name="rows">The rows, as JSON objects separated by commas.</param>
    /// <param name="sheet">The sheet it prints as, for the PC's.</param>
    void Record(string file, string person, string pronouns, string rows, string? sheet = null) =>
        File.WriteAllText(Path.Combine(_root, "records", file + ".json"),
            $$"""{ "person": "{{person}}", "pronouns": "{{pronouns}}", {{(sheet is null ? "" : $"\"sheet\": \"{sheet}\", ")}}"rows": [ {{rows}} ], "limits": [] }""");

    /// <summary>What the check finds in a reply.</summary>
    /// <param name="reply">The reply.</param>
    List<string> Check(string reply) => ReplyCheck.Findings(_root, reply);

    /// <summary>Checks a reply has no finding.</summary>
    /// <param name="reply">The reply.</param>
    void Clean(string reply)
    {
        var found = Check(reply);
        Assert.HasCount(0, found, string.Join("\n", found));
    }

    /// <summary>Kibil's "Not Nytha Tam" (s9): his "Nytha" is Shale, so before Tam's name it is reported, with the speaker found from the narration before the quote.</summary>
    [TestMethod]
    public void KibilsNythaBeforeTamIsReported()
    {
        var found = Check("Kibil, flat on his back with Orla's salve on his ribs, stares at the ceiling. \"Auntie saw Kibil. Not Nytha Tam. Not Hawa.\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        Assert.AreEqual("\"Nytha Tam\" in Kibil Rornson's line: Kibil Rornson's \"Nytha\" is Shalefire Stoutheart, not Tam Birch", found[0]);
    }

    /// <summary>The speaker is found from a speech verb after the quote, or carried over a line whose he is his; a line that names someone else between is not carried.</summary>
    [TestMethod]
    public void TheSpeakerIsFoundAfterTheQuoteOrCarriedOverAPronounLine()
    {
        Assert.HasCount(1, Check("\"Not Nytha Tam,\" Kibil says."));
        Assert.HasCount(1, Check("\"Not Nytha Tam,\" says Kibil."));
        Assert.HasCount(1, Check("Kibil stares at the ceiling. \"Auntie saw Kibil.\" He takes a breath. \"Not Nytha Tam.\""));
        Clean("Kibil stares at the ceiling. \"Auntie saw Kibil.\" Hala nudges him. \"Not Nytha Tam.\"");
    }

    /// <summary>A speaker's own word for the person, another speaker's, and a word for a place or a thing are not reported.</summary>
    [TestMethod]
    public void ARightNameFormIsNotReported()
    {
        Clean("Kibil looks up. \"Nytha said short today.\"");
        Clean("Kibil looks up. \"Unk-ul Tam come too?\"");
        Clean("Hala squirms. \"Nytha Tam bag!\"");
        Clean("Tam laughs. \"The Captain's festival, sir.\"");
    }

    /// <summary>A word a row says the speaker never uses for its person is reported, with the row's source.</summary>
    [TestMethod]
    public void ANeverWordIsReported()
    {
        var found = Check("Kibil salutes. \"Private Rornsdottir!\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        Assert.AreEqual("\"Private Rornsdottir\" in Kibil Rornson's line: Kibil Rornson never says it for Hala Rornsdottir (s9)", found[0]);
    }

    /// <summary>The PC's lines are the player's, and a quote with no plain speaker is not checked.</summary>
    [TestMethod]
    public void ThePcsLinesAndLinesWithNoKnownSpeakerAreNotChecked()
    {
        Clean("Shale grins. \"Not Nytha Tam.\"");
        Clean("The door bangs. \"Not Nytha Tam.\"");
        Clean("\"Not Nytha Tam.\"");
    }

    /// <summary>Watchman Hess, she/her, as "he" in s4 and as "he's" in s1 is reported, with the sentence around the word.</summary>
    [TestMethod]
    public void HessAsHeIsReported()
    {
        // s4: Pip's report at the door, Hess named from the Arc plan's beat text.
        var found = Check("It's Pip, out of breath. \"Sir. Sorry, sir, I know it's late.\" His voice cracks. \"It's the north tower. "
                          + "And Hess was up there with me learning the place for tomorrow, and he says he saw something go *into* the breath-hole.\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        StringAssert.StartsWith(found[0], "\"he\" for Watchman Hess, who is she/her: \"…");
        StringAssert.Contains(found[0], "and he says he saw");
        // s1: Dray's line from the doorway.
        found = Check("From the doorway Dray says, very dry, \"Well. I'll tell Hess there's one more he's not to mention.\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        StringAssert.StartsWith(found[0], "\"he's\" for Watchman Hess, who is she/her");
    }

    /// <summary>A right pronoun, or a sentence that names two people, is not reported.</summary>
    [TestMethod]
    public void ARightPronounOrTwoPeopleAreNotReported()
    {
        Clean("Pip frowns. \"And Hess was up there with me, and she says she saw something.\"");
        Clean("Pip frowns. \"Hess and Kibil were up there, and he says he saw something.\"");
    }

    /// <summary>A he or she that may stand for someone else is not reported: someone of that set named before, a role, an unknown name, a pronoun before the name, the person's own set beside it, or a name the line is said to.</summary>
    [TestMethod]
    public void SomeoneElseThePronounMayMeanIsNotReported()
    {
        // Someone of that set named before in the narration, a role, a name the files do not know.
        Clean("Pip comes in with the lamp. Hess looks up, and he grins at her.");
        Clean("Hess salutes the old man, and he nods.");
        Clean("Hess waves at Corwin across the yard, and he waves back.");
        // The pronoun comes before the name, or a pronoun of the person's own set says two people are meant.
        Clean("He hands Hess the spear.");
        Clean("As far as Kibil knows, she has a blue bracelet and he doesn't.");
        // The name is whom the line is said to.
        Clean("Orla huffs. \"You've had one on a cot since breakfast, Shale, and she's told me nothing.\"");
    }

    /// <summary>Object and possessive pronouns are not checked: s2's "whoever's with him" and Rowan's "his" are left, as the gate found they could not be checked without false reports.</summary>
    [TestMethod]
    public void OnlyHeAndSheAreChecked()
    {
        // s2: an object pronoun. "him" and "his" stand for someone else after a name far too often to be checked (plan 384's gate).
        Clean("Ixenna nods, slower. \"And if the bell works, dear heart, it's Hess and whoever's with him standing in the yard.\"");
        Clean("Then she says something quiet to Rowan, leaves the torch in his hand, and walks back.");
    }

    /// <summary>"Hess", shared by Watchman Hess and Young Hess, is Watchman Hess while the Present line names her by her full name, and no one once it says only "Hess".</summary>
    [TestMethod]
    public void AShortNameSharedByTwoGoesToTheOneOnThePresentLine()
    {
        string line = "Pip frowns. \"And Hess was up there, and he says he saw something.\"";
        Assert.HasCount(1, Check(line), "Watchman Hess is present; Young Hess is not");
        Present("Shale, Kibil, Pip, Hess");
        Clean(line);
    }

    /// <summary>A reply with four slips gets three findings.</summary>
    [TestMethod]
    public void AtMostThreeFindingsAreReported()
    {
        string slip = "Pip frowns. \"And Hess was up there, and he says he saw something.\"";
        string reply = string.Join("\n\n", Enumerable.Range(1, 4).Select(i => slip.Replace("something", $"thing {i}")));
        Assert.HasCount(ReplyCheck.MostItems, Check(reply));
    }

    /// <summary>A line whose quotation marks do not pair up, and a campaign with no records, are not checked.</summary>
    [TestMethod]
    public void UnpairedQuotesAndACampaignWithNoRecordsAreSkipped()
    {
        Clean("Kibil stares. \"Not Nytha Tam.\" And then \"Hawa");
        Directory.Delete(Path.Combine(_root, "records"), recursive: true);
        Clean("Kibil stares. \"Not Nytha Tam.\"");
    }

    /// <summary>Pronouns are read by their first word, so "her/hers" is she/her, not he, and a set the check does not know is never checked.</summary>
    [TestMethod]
    public void PronounsAreReadByTheirFirstWord()
    {
        Assert.AreEqual("she", ReplyCheck.Set("her/hers"));
        Assert.AreEqual("she", ReplyCheck.Set("She/Her"));
        Assert.AreEqual("he", ReplyCheck.Set("he/him"));
        Assert.AreEqual("they", ReplyCheck.Set("they/them"));
        Assert.IsNull(ReplyCheck.Set("hen"));
        Assert.IsNull(ReplyCheck.Set("xe/xem"));
        Assert.IsNull(ReplyCheck.Set(null));
        string table = File.ReadAllText(Path.Combine(_root, "records", RecordArchives.MinorFile));
        File.WriteAllText(Path.Combine(_root, "records", RecordArchives.MinorFile), table.Replace("\"name\": \"Watchman Hess\", \"pronouns\": \"she/her\"", "\"name\": \"Watchman Hess\", \"pronouns\": \"her/hers\""));
        Clean("Pip frowns. \"And Hess was up there, and she says she saw something.\"");
        Assert.HasCount(1, Check("Pip frowns. \"And Hess was up there, and he says he saw something.\""));
    }

    /// <summary>
    /// A name in the possessive, a he or she of another set after the quote, or someone else named there, leaves the
    /// speaker unknown; a he of the speaker's own set after it does not.
    /// </summary>
    [TestMethod]
    public void APossessiveOrSomeoneElseAfterTheQuoteIsNotTheSpeaker()
    {
        Clean("Kibil's little sister tugs Shale's sleeve. \"Nytha Tam come too?\"");
        Clean("\"Nytha Tam is here,\" says Kibil's sister.");
        Clean("Kibil looks over at Hala. \"Nytha Tam come too?\" she asks.");
        Clean("Kibil looks over. \"Nytha Tam come too?\" Hala grins.");
        Clean("Kibil stares. \"Auntie saw Kibil.\" She giggles. \"Nytha Tam!\"");
        Assert.HasCount(1, Check("Kibil stares at the ceiling. \"Not Nytha Tam.\" He takes a breath."));
    }

    /// <summary>
    /// A never word is reported only as the row writes it and not after an article or a possessive, and a title or kin
    /// word before another person's name ("Auntie Hala") is not a misnaming.
    /// </summary>
    [TestMethod]
    public void ANeverWordMustBeTheRowsWordAndATitleBeforeANameIsNotReported()
    {
        var found = Check("Kibil grins. \"Captain says no.\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        Assert.AreEqual("\"Captain\" in Kibil Rornson's line: Kibil Rornson never says it for Captain Emmajeen Kole (s1)", found[0]);
        Clean("Kibil grins. \"The captain of the barge gave me a fish!\"");
        Clean("Kibil grins. \"A Captain gave me a fish!\"");
        Clean("Kibil grins. \"Auntie Hala says no.\"");
    }

    /// <summary>
    /// In a quote, a man named in the narration that leads into it (not its speaker) or in the paragraph before may be
    /// whom "he" means; so may someone whose pronouns the files do not give, a role, or an unknown name in the sentence
    /// before.
    /// </summary>
    [TestMethod]
    public void SomeoneNamedBeforeAQuoteOrWithNoPronounsMayBeMeant()
    {
        Clean("Pip glances at Bram's empty cot. \"Hess waited at the gate all night, but he never showed.\"");
        Clean("\"Has Bram come back?\" Shale asks.\n\nPip shakes his head. \"Hess waited at the gate all night, but he never showed.\"");
        Clean("Wick steps in from the rain. Hess looks up, and he shakes the water from his cloak.");
        Clean("A man in a grey cloak steps through the door. Hess looks up as he sits.");
        Clean("The stranger nods to Corwin by the gate. Hess looks up, and he nods back.");
        // The narration that leads in names the speaker, who is never the quote's "he".
        Assert.HasCount(1, Check("Pip shakes his head. \"Hess waited at the gate all night, but he never showed.\""));
    }

    /// <summary>A word that is someone's name but is followed at once by a subject pronoun names no one: "Will she hold?".</summary>
    [TestMethod]
    public void ANameWordBeforeAPronounIsNotAName() =>
        Clean("The Gull groans against the dock. \"Will she hold?\" Kibil asks.");

    /// <summary>A record is the PC's by the PC sheet's whole title, so a cousin who shares the PC's surname is not the PC.</summary>
    [TestMethod]
    public void OnlyThePcsWholeTitleMakesARecordThePcs()
    {
        Record("shalefire-stoutheart", "Shalefire Stoutheart", "he/him", "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Shale\", \"source\": \"setup\" }");
        Record("brannoc-stoutheart", "Brannoc Stoutheart", "he/him", "{ \"kind\": \"name\", \"from\": \"anyone\", \"word\": \"Brannoc\", \"source\": \"setup\" }");
        Directory.CreateDirectory(Path.Combine(_root, "character-sheets"));
        File.WriteAllText(Path.Combine(_root, "character-sheets", "pc-shalefire-stoutheart.md"), "# Shalefire \"Shale\" Stoutheart\n");
        var people = ReplyCheck.People(_root, RecordFiles.Read(_root));
        Assert.IsTrue(people.Single(p => p.Name == "Shalefire Stoutheart").Pc);
        Assert.IsFalse(people.Single(p => p.Name == "Brannoc Stoutheart").Pc);
    }
}
