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
            { "kind": "usage", "from": "group: the militia", "word": "Captain", "source": "s1" },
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
                { "name": "Healer Orla", "pronouns": "she/her", "role": "the healer", "source": "setup" }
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

    [TestMethod]
    public void KibilsNythaBeforeTamIsReported()
    {
        var found = Check("Kibil, flat on his back with Orla's salve on his ribs, stares at the ceiling. \"Auntie saw Kibil. Not Nytha Tam. Not Hawa.\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        Assert.AreEqual("\"Nytha Tam\" in Kibil Rornson's line: Kibil Rornson's \"Nytha\" is Shalefire Stoutheart, not Tam Birch", found[0]);
    }

    [TestMethod]
    public void TheSpeakerIsFoundAfterTheQuoteOrCarriedOverAPronounLine()
    {
        Assert.HasCount(1, Check("\"Not Nytha Tam,\" Kibil says."));
        Assert.HasCount(1, Check("\"Not Nytha Tam,\" says Kibil."));
        Assert.HasCount(1, Check("Kibil stares at the ceiling. \"Auntie saw Kibil.\" He takes a breath. \"Not Nytha Tam.\""));
        Clean("Kibil stares at the ceiling. \"Auntie saw Kibil.\" Hala nudges him. \"Not Nytha Tam.\"");
    }

    [TestMethod]
    public void ARightNameFormIsNotReported()
    {
        Clean("Kibil looks up. \"Nytha said short today.\"");
        Clean("Kibil looks up. \"Unk-ul Tam come too?\"");
        Clean("Hala squirms. \"Nytha Tam bag!\"");
        Clean("Tam laughs. \"The Captain's festival, sir.\"");
    }

    [TestMethod]
    public void ANeverWordIsReported()
    {
        var found = Check("Kibil salutes. \"Private Rornsdottir!\"");
        Assert.HasCount(1, found, string.Join("\n", found));
        Assert.AreEqual("\"Private Rornsdottir\" in Kibil Rornson's line: Kibil Rornson never says it for Hala Rornsdottir (s9)", found[0]);
    }

    [TestMethod]
    public void ThePcsLinesAndLinesWithNoKnownSpeakerAreNotChecked()
    {
        Clean("Shale grins. \"Not Nytha Tam.\"");
        Clean("The door bangs. \"Not Nytha Tam.\"");
        Clean("\"Not Nytha Tam.\"");
    }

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

    [TestMethod]
    public void ARightPronounOrTwoPeopleAreNotReported()
    {
        Clean("Pip frowns. \"And Hess was up there with me, and she says she saw something.\"");
        Clean("Pip frowns. \"Hess and Kibil were up there, and he says he saw something.\"");
    }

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

    [TestMethod]
    public void OnlyHeAndSheAreChecked()
    {
        // s2: an object pronoun. "him" and "his" stand for someone else after a name far too often to be checked (plan 384's gate).
        Clean("Ixenna nods, slower. \"And if the bell works, dear heart, it's Hess and whoever's with him standing in the yard.\"");
        Clean("Then she says something quiet to Rowan, leaves the torch in his hand, and walks back.");
    }

    [TestMethod]
    public void AShortNameSharedByTwoGoesToTheOneOnThePresentLine()
    {
        string line = "Pip frowns. \"And Hess was up there, and he says he saw something.\"";
        Assert.HasCount(1, Check(line), "Watchman Hess is present; Young Hess is not");
        Present("Shale, Kibil, Pip, Hess");
        Clean(line);
    }

    [TestMethod]
    public void AtMostThreeFindingsAreReported()
    {
        string slip = "Pip frowns. \"And Hess was up there, and he says he saw something.\"";
        string reply = string.Join("\n\n", Enumerable.Range(1, 4).Select(i => slip.Replace("something", $"thing {i}")));
        Assert.HasCount(ReplyCheck.MostItems, Check(reply));
    }

    [TestMethod]
    public void UnpairedQuotesAndACampaignWithNoRecordsAreSkipped()
    {
        Clean("Kibil stares. \"Not Nytha Tam.\" And then \"Hawa");
        Directory.Delete(Path.Combine(_root, "records"), recursive: true);
        Clean("Kibil stares. \"Not Nytha Tam.\"");
    }
}
