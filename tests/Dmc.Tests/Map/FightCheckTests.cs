using Dmc.Maps;
using Dmc.Tests.Support;
using static Dmc.Tests.Map.FightFixtures;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Map;

/// <summary>
/// The fight map checked against the Combat tracker (<see cref="FightCheck"/>, plan 383, issue #381), on a fight shaped
/// like Highharvestide's barn fight (<see cref="FightFixtures"/>): each check names what it finds and passes what agrees,
/// and anything unclear (a group, a hidden creature, a name that fits two tokens) is left alone.
/// </summary>
[TestClass]
public sealed class FightCheckTests
{
    /// <summary>The temporary campaign folder of the test.</summary>
    string _campaign = "";

    /// <summary>A fresh, empty campaign folder for each test.</summary>
    [TestInitialize]
    public void Start() => _campaign = DmcFolders.NewTemp();

    /// <summary>Deletes it.</summary>
    [TestCleanup]
    public void End() => DmcFolders.Delete(_campaign);

    /// <summary>What the check finds in a campaign with this game state and map.</summary>
    /// <param name="gameState">The text of <c>game-state.md</c>.</param>
    /// <param name="map">The map, or a string for the file's text.</param>
    string? Check(string gameState, object map)
    {
        Write(_campaign, gameState, map);
        return FightCheck.Disagreement(_campaign);
    }

    /// <summary>The rows with one row's text replaced.</summary>
    static string[] RowsWith(string oldText, string newText) =>
        Rows.Select(r => r.Contains(oldText, StringComparison.Ordinal) ? r.Replace(oldText, newText, StringComparison.Ordinal) : r).ToArray();

    /// <summary>The fight as the template asks for it and its map agree: nothing is named.</summary>
    [TestMethod]
    public void AMapThatTellsTheFightAsTheTrackerDoesPasses() => Assert.IsNull(Check(GameState(), BarnMap()));

    /// <summary>Highharvestide's tracker as it really was, groups and a three-person row, raises no false alarm on its map.</summary>
    [TestMethod]
    public void TheRecordedHighharvestideTrackerRaisesNoFalseAlarm() =>
        Assert.IsNull(Check(GameState("Shale's turn, Kibil to act: Kibil hovers at the gable door", RecordedRows), BarnMap()));

    /// <summary>Check 1: the map of session 13 had no turn order while the tracker had one.</summary>
    [TestMethod]
    public void AMapWithNoTurnOrderIsNamed()
    {
        Assert.AreEqual("the map has no turn order (\"initiative\") while the tracker's 7 combatants on it have one",
            Check(GameState(), BarnMap(("initiative", null), ("current", null))));
        // One creature on the map is no turn order to keep.
        Assert.IsNull(Check(GameState(rows: [Rows[0], Rows[4]]), BarnMap(("initiative", null), ("current", null))));
    }

    /// <summary>Check 1: the matched creatures in another order on the map than on the tracker.</summary>
    [TestMethod]
    public void ATurnOrderThatDiffersIsNamed() =>
        Assert.AreEqual("the turn order is Spear-carrier a, Spear-carrier b, Spear-carrier c, Tam, Shale 69/103, Kibil 44/44, Hala 36/44 on the tracker "
                        + "but Spear-carrier a, Spear-carrier b, Spear-carrier c, Shale 69/103, Tam, Kibil 44/44, Hala 36/44 on the map",
            Check(GameState(), BarnMap(("initiative", new[] { "a", "b", "c", "S", "T", "K", "H" }))));

    /// <summary>Check 1: the tracker's current turn is not the map's; a current turn the map does not show is left alone.</summary>
    [TestMethod]
    public void ACurrentTurnThatDiffersIsNamed()
    {
        Assert.AreEqual("the tracker's current turn is Hala, the map's Kibil 44/44", Check(GameState("Hala: movement 0 ft used"), BarnMap()));
        Assert.AreEqual("the tracker's current turn is Spear-carrier b, the map's Kibil 44/44", Check(GameState("Spear-carrier b (Large): reach 10 ft"), BarnMap()));
        Assert.IsNull(Check(GameState("the magmins: they boil out of the walls"), BarnMap()));
        Assert.IsNull(Check(GameState("(name): movement 0 ft used"), BarnMap()));
    }

    /// <summary>Check 2: session 13's spear-carriers, Large on the tracker, drawn Medium; at most three things are named.</summary>
    [TestMethod]
    public void ALargeCreatureDrawnMediumIsNamed()
    {
        var medium = BarnTokens(("a", "size", null), ("b", "size", null), ("c", "size", null), ("T", "at", "K12"));
        Assert.AreEqual("Spear-carrier a is Large on the tracker but size 1 on the map; Spear-carrier b is Large on the tracker but size 1 on the map; "
                        + "Spear-carrier c is Large on the tracker but size 1 on the map",
            Check(GameState(), BarnMap(("tokens", medium))), "Tam's cell is a fourth disagreement, past the three named");
        Assert.AreEqual("Spear-carrier a is Huge on the tracker but size 2 on the map",
            Check(GameState(rows: RowsWith("Spear-carrier a (Large)", "Spear-carrier a (Huge)")), BarnMap()));
    }

    /// <summary>Check 2 on a coarse map: every creature fills one square at 30 ft a square, so a size is not checked.</summary>
    [TestMethod]
    public void ASizeOnACoarseMapIsLeftAlone()
    {
        var medium = BarnTokens(("a", "size", null), ("b", "size", null), ("c", "size", null));
        Assert.IsNull(Check(GameState(), BarnMap(("cell_ft", 30), ("tokens", medium))));
    }

    /// <summary>Check 3: a creature's cell on the tracker outside its token, named with both cells.</summary>
    [TestMethod]
    public void APositionOffTheTokenIsNamed()
    {
        Assert.AreEqual("Tam is at K12 on the tracker but at K11 on the map",
            Check(GameState(rows: RowsWith("K11 (behind Hala)", "K12 (behind Hala)")), BarnMap()));
        Assert.AreEqual("Kibil is at D6 on the tracker but at H2 on the map", Check(GameState(), BarnMap(("tokens", BarnTokens(("K", "at", "H2"))))));
    }

    /// <summary>Check 3: any cell a Large token covers is its cell, the case of the letters aside; text with no cell on the map is not checked.</summary>
    [TestMethod]
    public void ALargeTokensOtherCellsAreItsCells()
    {
        Assert.IsNull(Check(GameState(rows: RowsWith("| A9 |", "| B10 |")), BarnMap()));
        Assert.IsNull(Check(GameState(rows: RowsWith("| A9 |", "| b10, its spear braced |")), BarnMap()));
        Assert.IsNull(Check(GameState(rows: RowsWith("| A9 |", "| on the hayloft ladder |")), BarnMap()));
        Assert.IsNull(Check(GameState(rows: RowsWith("| A9 |", "| Z40 |")), BarnMap()), "a cell off the map is not a cell the map can show");
        Assert.AreEqual("Spear-carrier a is at C9 on the tracker but at A9 on the map", Check(GameState(rows: RowsWith("| A9 |", "| C9 |")), BarnMap()));
    }

    /// <summary>
    /// Check 3 on a hex map: the cells a Large token covers are its hex footprint (three hexes), not the square's four:
    /// B10 is a Large token's cell at A9 on squares, not on hexes.
    /// </summary>
    [TestMethod]
    public void AHexMapUsesTheTokensFootprint()
    {
        var hexMap = BarnMap(("hex", true));
        var spear = MapChecker.Check(hexMap).Tokens.Single(t => t.Id == "a");
        Assert.HasCount(3, spear.Cells);
        foreach (var (col, row) in spear.Cells)
            Assert.IsNull(Check(GameState(rows: RowsWith("| A9 |", $"| {Cells.CellName(col, row)} |")), hexMap), Cells.CellName(col, row));
        Assert.AreEqual("Spear-carrier a is at B10 on the tracker but at A9 on the map", Check(GameState(rows: RowsWith("| A9 |", "| B10 |")), hexMap));
    }

    /// <summary>A row the check cannot tie to one token, a hidden creature and a group are never named.</summary>
    [TestMethod]
    public void UnclearRowsAreLeftAlone()
    {
        // "Spear-carrier" fits three tokens; a row cannot tell which.
        Assert.IsNull(Check(GameState(rows: RowsWith("Spear-carrier a (Large)", "Spear-carrier")), BarnMap(("tokens", BarnTokens(("a", "at", "E5"))))));
        // Hala is invisible: the map may show her where the party last saw her.
        Assert.IsNull(Check(GameState(rows: RowsWith("| 36/44 | |", "| 36/44 | invisible |")), BarnMap(("tokens", BarnTokens(("H", "at", "J13"))))));
        // A group drawn as one token covers more cells than its token.
        var goblins = Obj(("id", "g"), ("name", "Goblins x3"), ("kind", "enemy"), ("at", "E5"));
        Assert.IsNull(Check(GameState(rows: [.. Rows, "| 5 | Goblins x3 | 13 | 7 each | | F6, G6, H6 | no |"]),
            BarnMap(("tokens", BarnTokens().Append(goblins).ToList()))));
    }

    /// <summary>
    /// The turn order is the Init numbers, highest first, when every row on the map has one: a creature that joined the
    /// fight at the table's bottom is in its place. An order that starts at another creature is the same order.
    /// </summary>
    [TestMethod]
    public void TheTurnOrderIsTheInitNumbersAndGoesRound()
    {
        var wolf = Obj(("id", "w"), ("name", "Wolf"), ("kind", "enemy"), ("at", "F6"));
        var withWolf = BarnTokens().Append(wolf).ToList();
        string[] rows = [.. Rows, "| 20 | Wolf | 13 | 11/11 | | F6 | no |"];
        Assert.IsNull(Check(GameState(rows: rows), BarnMap(("tokens", withWolf), ("initiative", new[] { "w", "a", "b", "c", "T", "S", "K", "H" }))));
        Assert.IsNull(Check(GameState(), BarnMap(("initiative", new[] { "K", "H", "a", "b", "c", "T", "S" }))), "the same order, started at Kibil");
        // A row with no Init number leaves the table's order: the wolf after Tam.
        string[] unnumbered = [.. Rows[..5], "| — | Wolf | 13 | 11/11 | | F6 | no |", .. Rows[5..]];
        Assert.AreEqual("the turn order is Spear-carrier a, Spear-carrier b, Spear-carrier c, Tam, Wolf, Shale 69/103, Kibil 44/44, Hala 36/44 on the tracker "
                        + "but Wolf, Spear-carrier a, Spear-carrier b, Spear-carrier c, Tam, Shale 69/103, Kibil 44/44, Hala 36/44 on the map",
            Check(GameState(rows: unnumbered), BarnMap(("tokens", withWolf), ("initiative", new[] { "w", "a", "b", "c", "T", "S", "K", "H" }))));
    }

    /// <summary>The current turn is checked only for a creature whose own row is tied to its token: not a hidden one, and not a name that two rows share a token by.</summary>
    [TestMethod]
    public void ACurrentTurnTheRowsLeaveUnclearIsLeftAlone()
    {
        var boss = Obj(("id", "g"), ("name", "Goblin boss"), ("kind", "enemy"), ("at", "F6"));
        string[] goblins = [.. Rows, "| 7 | Goblin | 13 | 7/7 | | F9 | no |", "| 6 | Goblin boss | 15 | 21/21 | | F6 | no |"];
        Assert.IsNull(Check(GameState("Goblin: movement 0 ft used", goblins), BarnMap(("tokens", BarnTokens().Append(boss).ToList()))));
        Assert.IsNull(Check(GameState("Hala: movement 0 ft used", RowsWith("| 36/44 | |", "| 36/44 | invisible |")), BarnMap()));
    }

    /// <summary>A count in a bracket after the name makes a group too: "Wolf (x2)" is two wolves, not the one wolf token.</summary>
    [TestMethod]
    public void ACountInABracketMakesAGroup()
    {
        var wolf = Obj(("id", "w"), ("name", "Wolf"), ("kind", "enemy"), ("at", "F6"));
        Assert.IsNull(Check(GameState(rows: [.. Rows, "| 8 | Wolf (x2) | 13 | 11 each | | E5, F6 | no |"]), BarnMap(("tokens", BarnTokens().Append(wolf).ToList()))));
        Assert.IsNull(Check(GameState(rows: [.. Rows, "| 8 | Wolf (2) | 13 | 11 each | | E5 | no |"]), BarnMap(("tokens", BarnTokens().Append(wolf).ToList()))));
    }

    /// <summary>A Position cell that names several cells agrees when any of them is the token's; when none is, all are named.</summary>
    [TestMethod]
    public void APositionNamingSeveralCellsAgreesWhenAnyIsTheTokens()
    {
        Assert.IsNull(Check(GameState(rows: RowsWith("K11 (behind Hala)", "behind Hala (J11), at K11")), BarnMap()));
        Assert.IsNull(Check(GameState(rows: RowsWith("D6 hovering at the gable door", "D6 → E7")), BarnMap(("tokens", BarnTokens(("K", "at", "E7"))))));
        Assert.AreEqual("Kibil is at D6 / E7 on the tracker but at H2 on the map",
            Check(GameState(rows: RowsWith("D6 hovering at the gable door", "D6 → E7")), BarnMap(("tokens", BarnTokens(("K", "at", "H2"))))));
    }

    /// <summary>Bold and italic marks are not part of a name, a Current turn label may hold its colon, and a size may come before another bracket.</summary>
    [TestMethod]
    public void MarkdownMarksAndExtraBracketsAreRead()
    {
        Assert.AreEqual("Kibil is at D6 on the tracker but at H2 on the map",
            Check(GameState(rows: RowsWith("| Kibil |", "| **Kibil** |")), BarnMap(("tokens", BarnTokens(("K", "at", "H2"))))));
        Assert.AreEqual("the tracker's current turn is Hala, the map's Kibil 44/44",
            Check(GameState().Replace("- **Current turn**: Kibil:", "- **Current turn:** **Hala**:"), BarnMap()));
        Assert.AreEqual("Spear-carrier a is Large on the tracker but size 1 on the map",
            Check(GameState(rows: RowsWith("Spear-carrier a (Large)", "Spear-carrier a (Large) (prone)")), BarnMap(("tokens", BarnTokens(("a", "size", null))))));
        Assert.AreEqual("the tracker's current turn is Spear-carrier a, the map's Kibil 44/44",
            Check(GameState("Spear-carrier a (Large) (prone): stands up"), BarnMap()));
        Assert.IsNull(Check(GameState().Replace("- **Round**: 2", "- **Round:** 2"), BarnMap()));
        Assert.IsNotNull(Check(GameState().Replace("- **Round**: 2", "- **Round:** 2"), BarnMap(("initiative", null), ("current", null))));
    }

    /// <summary>A creature on the map, not down, that the map's turn order leaves out, as when a new wave joins the tracker but not the order.</summary>
    [TestMethod]
    public void ACreatureLeftOutOfTheMapsTurnOrderIsNamed()
    {
        var wolf = Obj(("id", "w"), ("name", "Wolf"), ("kind", "enemy"), ("at", "F6"));
        string[] rows = [.. Rows, "| 8 | Wolf | 13 | 11/11 | | F6 | no |"];
        Assert.AreEqual("the map's turn order leaves out Wolf", Check(GameState(rows: rows), BarnMap(("tokens", BarnTokens().Append(wolf).ToList()))));
        wolf["down"] = true;
        Assert.IsNull(Check(GameState(rows: rows), BarnMap(("tokens", BarnTokens().Append(wolf).ToList()))), "a creature that is down may leave the order");
    }

    /// <summary>Only the tracker's first table is its rows: a second table after it (effects, concentration) has other columns.</summary>
    [TestMethod]
    public void ASecondTableIsNotRows()
    {
        string gameState = GameState().Replace("\n\n## Plan and standing orders", "\n\n| Caster | Target | Spell |\n|---|---|---|\n| Hala | Kibil | Bless |\n\n## Plan and standing orders");
        Assert.IsNull(Check(gameState, BarnMap()));
        Assert.AreEqual("Kibil is at D6 on the tracker but at H2 on the map", Check(gameState, BarnMap(("tokens", BarnTokens(("K", "at", "H2"))))));
    }

    /// <summary>A cell in a bracket names another creature or a landmark, not where the creature is; a Position cell with no other cell is not checked.</summary>
    [TestMethod]
    public void ACellInABracketIsSomeoneElses()
    {
        Assert.IsNull(Check(GameState(rows: RowsWith("K11 (behind Hala)", "adjacent to Hala (J11)")), BarnMap()));
        Assert.IsNull(Check(GameState(rows: RowsWith("K11 (behind Hala)", "K11 (behind Hala, J11)")), BarnMap()));
        Assert.AreEqual("Tam is at K12 on the tracker but at K11 on the map", Check(GameState(rows: RowsWith("K11 (behind Hala)", "K12 (behind Hala, J11)")), BarnMap()));
    }

    /// <summary>A creature out of sight in other words than hidden is left alone too: the map shows only what the PC has seen.</summary>
    [TestMethod]
    public void ACreatureOutOfSightIsLeftAlone()
    {
        foreach (string words in new[] { "out of sight", "concealed", "obscured", "last seen at K11" })
            Assert.IsNull(Check(GameState(rows: RowsWith("| 9/9 | |", $"| 9/9 | {words} |").Select(r => r.Replace("K11 (behind Hala)", "G2", StringComparison.Ordinal)).ToArray()), BarnMap()), words);
    }

    /// <summary>The token a name means: by id, by name, by name and id, or by the start of its name; none for a name two tokens share.</summary>
    [TestMethod]
    public void ATokenIsFoundByIdNameOrTheStartOfItsName()
    {
        var tokens = MapChecker.Check(BarnMap()).Tokens;
        Assert.AreEqual("a", FightCheck.TokenOf(tokens, "spear-carrier A")?.Id);
        Assert.AreEqual("S", FightCheck.TokenOf(tokens, "shale")?.Id);
        Assert.AreEqual("T", FightCheck.TokenOf(tokens, "T")?.Id);
        Assert.AreEqual("T", FightCheck.TokenOf(tokens, "Tam")?.Id);
        Assert.IsNull(FightCheck.TokenOf(tokens, "Spear-carrier"));
        Assert.IsNull(FightCheck.TokenOf(tokens, "Sha"));
        Assert.IsNull(FightCheck.TokenOf(tokens, ""));
    }

    /// <summary>No fight: the template's example inside its comment is no fight, nor is a game state with no tracker.</summary>
    [TestMethod]
    public void NoFightIsNoCheck()
    {
        var wrong = BarnMap(("initiative", null), ("current", null));
        Assert.IsNull(Check(NoFight, wrong));
        Assert.IsNull(Check("# Game state\n\n## Scene\n\n- **Present**: the party\n", wrong));
        Assert.IsNull(Check(GameState().Replace("- **Round**: 2\n", ""), wrong), "a table with no Round line is a fight that has ended");
    }

    /// <summary>No map, or one that does not read, is left to the redraw, which reports a map that does not read.</summary>
    [TestMethod]
    public void NoMapOrABadMapIsNoCheck()
    {
        Assert.IsNull(Check(GameState(), "{ \"title\": "));
        Assert.IsNull(Check(GameState(), BarnMap(("tokens", BarnTokens(("a", "at", "P16"))))), "a size 2 token at P16 runs off the map");
        File.Delete(Path.Combine(_campaign, "maps", "live.json"));
        Assert.IsNull(FightCheck.Disagreement(_campaign));
    }

    /// <summary>A table with no Position column checks the turn order and sizes, not cells.</summary>
    [TestMethod]
    public void ATableWithNoPositionColumnChecksTheRest()
    {
        string[] rows = Rows.Select(r => string.Join('|', r.Split('|').Where((_, n) => n != 6))).ToArray();
        string header = "| Init | Combatant | AC | HP | Conditions | Acted this round |";
        Assert.IsNull(Check(GameState(rows: rows, header: header), BarnMap(("tokens", BarnTokens(("T", "at", "K13"))))));
        Assert.AreEqual("the tracker's current turn is Hala, the map's Kibil 44/44", Check(GameState("Hala: movement 0 ft used", rows, header), BarnMap()));
    }
}
