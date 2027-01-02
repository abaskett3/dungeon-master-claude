using System.Diagnostics;
using System.Text.RegularExpressions;
using Dmc.Tests.Map;
using Dmc.Tests.Support;
using Microsoft.Playwright;
using Microsoft.Playwright.MSTest;
using static Dmc.Tests.Map.MapFixtures;

namespace Dmc.Tests.Playwright;

/// <summary>
/// The map page in a real browser: <c>live.html</c> opened from disk (<c>file://</c>, no server) in Chromium, as the
/// player has it. Install the browser once with <c>pwsh bin/&lt;configuration&gt;/net10.0/playwright.ps1 install chromium</c>
/// (in <c>tests/Dmc.Tests</c>, after a build). Locally the tests are skipped while it is missing; on CI they fail,
/// like every other optional tool (<see cref="TestEnv.Need"/>).
/// </summary>
[TestClass]
public sealed class MapPageTests : PageTest
{
    /// <summary>The test's temporary working folder, holding the map files and the page <c>dmc map</c> draws.</summary>
    string _folder = "";

    /// <summary>Launches Chromium once, to find out whether it is installed; the tests are skipped (on CI, failed) when it is not.</summary>
    [ClassInitialize]
    public static async Task BrowserIsInstalled(TestContext _)
    {
        string? problem = null;
        try
        {
            using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync();
        }
        catch (PlaywrightException e)
        {
            problem = e.Message.Split('\n')[0];
        }
        TestEnv.Need(problem is null,
            "Playwright's Chromium (run: pwsh tests/Dmc.Tests/bin/<configuration>/net10.0/playwright.ps1 install chromium; " + problem + ")");
    }

    /// <summary>A large window, so the map and its panel are not squeezed.</summary>
    public override BrowserNewContextOptions ContextOptions() => new() { ViewportSize = new ViewportSize { Width = 1600, Height = 1200 } };

    [TestInitialize]
    public void MakeFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "dmc-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        WriteFile(_folder, "goblin-hall.json", Place());
        WriteFile(_folder, "live.json", Scene());
    }

    [TestCleanup]
    public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    /// <summary>Runs the published <c>dmc map live.json</c> (plus these options) in the working folder, which must succeed, and returns the <c>file:///</c> address of <c>live.html</c>.</summary>
    string Draw(params string[] extra)
    {
        var result = DmcRunner.BlackBox(["map", "live.json", .. extra], cwd: _folder);
        Assert.AreEqual(0, result.ExitCode, result.ToString());
        return new Uri(Path.Combine(_folder, "live.html")).AbsoluteUri;
    }

    [TestMethod]
    public async Task ThePageIgnoresARewriteWithTheSameStamp()
    {
        await Page.GotoAsync(Draw());
        string before = (await Page.Locator("#stamp").TextContentAsync())!;
        await Page.EvaluateAsync("() => { window.__fresh = false; const s = document.getElementById('stamp'); new MutationObserver(() => { window.__fresh = true; }).observe(s, { attributes: true }); }");
        File.SetLastWriteTimeUtc(Path.Combine(_folder, "live-data.js"), DateTime.UtcNow); // same contents, same stamp
        await Task.Delay(2600); // longer than a poll
        Assert.AreEqual(before, await Page.Locator("#stamp").TextContentAsync());
        Assert.IsFalse(await Page.EvaluateAsync<bool>("() => window.__fresh"));
    }

    /// <summary>The PNG is the size of the whole SVG, panel included, though the page shows the grid alone (plan 396).</summary>
    [TestMethod]
    public async Task ThePngIsTheSameSizeAsTheSvg()
    {
        await Page.GotoAsync(Draw("--png"));
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
        var (width, height) = MapCases.PngSizeOf(Path.Combine(_folder, "live.png"));
        Assert.AreEqual(MapCases.SvgSizeOf(_folder), (width, height));
    }

    /// <summary>
    /// The picture's box has the grid's own shape on a wide, a square and a narrow window, so nothing outside the grid
    /// (the picture's own key and list) has room to show, and it is as large as its column and 74% of the window's height
    /// allow (plan 406).
    /// </summary>
    [TestMethod]
    [DataRow(12, 30, DisplayName = "a tall grid")]
    [DataRow(30, 12, DisplayName = "a wide grid")]
    [DataRow(16, 16, DisplayName = "a square grid")]
    public async Task ThePictureShowsTheGridAlone(int cols, int rows)
    {
        string wall = new('#', cols), floor = "#" + new string('.', cols - 2) + "#";
        WriteFile(_folder, "goblin-hall.json", Obj(("title", "Goblin hall"),
            ("grid", Arr([.. Enumerable.Range(0, rows).Select(r => (object?)(r == 0 || r == rows - 1 ? wall : floor))]))));
        await Page.GotoAsync(Draw());
        foreach (var (width, height) in new[] { (1900, 950), (1000, 1000), (420, 800) })
        {
            await Page.SetViewportSizeAsync(width, height);
            await Expect(Page.Locator("#map svg.cropped")).ToBeVisibleAsync();
            double[] m = await Page.EvaluateAsync<double[]>("""
                () => {
                  const svg = document.querySelector('#map svg'), box = svg.getBoundingClientRect(), grid = svg.viewBox.baseVal;
                  return [box.width, box.height, grid.width / grid.height, document.getElementById('map').clientWidth];
                }
                """);
            string at = $"{cols} x {rows} in {width} x {height}: {string.Join(", ", m)}";
            Assert.AreEqual(1, m[0] / m[1] / m[2], 0.01, "the grid's shape, " + at);
            Assert.AreEqual(Math.Min(m[3], 0.74 * height * m[2]), m[0], 1, "as large as it can be, " + at);
        }
    }

    /// <summary>A member of <c>live-party.js</c> as <c>dmc redraw</c> writes one (plan 396).</summary>
    static string Member(string name, int sheet = -1, bool failed = false, int hp = 3, int max = 12, int temp = 0) =>
        "{\"name\": \"" + name + "\", \"names\": [\"" + name + "\"], \"pc\": false, \"hp\": [" + hp + ", " + max + ", " + temp + "], "
        + "\"fields\": [[\"HP\", \"<p>" + hp + " / " + max + " (temp " + temp + ")</p>\", \"\"], [\"Class resources\", \"<p>Second Wind 1 / 1; Cold Breath ready</p>\", \"\"], "
        + "[\"Conditions\", \"<p>Poisoned (&lt;1 min left) &amp; prone</p>\", \"\"], [\"Gold\", \"<p>5 gp</p>\", \"<ul><li>s2: found 5 gp</li></ul>\"]], "
        + "\"parts\": [{\"field\": \"Class resources\", \"items\": [{\"text\": \"Second Wind\", \"left\": 1, \"max\": 1}, {\"text\": \"Cold Breath ready\", \"left\": null, \"max\": null}]}], "
        + "\"tiles\": [{\"label\": \"AC\", \"value\": \"15\", \"rest\": \"(leather)\"}], \"ac\": \"15\", "
        + "\"sheet\": " + (sheet < 0 ? "null" : sheet.ToString()) + ", \"failed\": " + (failed ? "true" : "false") + "}";

    /// <summary>
    /// Writes <c>live-party.js</c> as <c>dmc redraw</c> would (plan 396): these members, and the sheets of Pip and Wren,
    /// with Bad not shown.
    /// </summary>
    void WriteParty(string stamp, params string[] members)
    {
        const string sheets = "\"<section class=\\\"sheet\\\">\\n<header><h1>Pip</h1><p class=\\\"kind\\\">Player character</p></header>\\n"
                              + "<div class=\\\"panel\\\"><h2>Combat</h2><div class=\\\"boxes\\\"><div class=\\\"box\\\"><h3>Armor Class</h3><div class=\\\"v\\\"><p>15</p></div></div>"
                              + "<div class=\\\"box\\\"><h3>Senses</h3><div class=\\\"v\\\"><p class=\\\"empty\\\">none</p></div></div></div></div>\\n</section>\\n\", "
                              + "\"<section class=\\\"sheet\\\">\\n<header><h1>Wren</h1><p class=\\\"kind\\\">Companion</p></header>\\n</section>\\n\"";
        File.WriteAllText(Path.Combine(_folder, "live-party.js"),
            "dmcParty({\"stamp\": \"" + stamp + "\", \"asOf\": \"As of dawn in the story\", \"party\": [" + string.Join(", ", members)
            + "], \"sheets\": [" + sheets + "], \"notShown\": [\"Bad\"]});\n");
    }

    /// <summary>Waits for the party's cards to show, and returns the strip.</summary>
    async Task<ILocator> Strip()
    {
        await Expect(Page.Locator("#strip .pcard").First).ToBeVisibleAsync(new() { Timeout = 4000 });
        return Page.Locator("#strip");
    }

    /// <summary>Without <c>live-party.js</c> (no campaign, or an older run) the page is the map alone, as before plan 394.</summary>
    [TestMethod]
    public async Task WithoutThePartyFileThereAreNoTabs()
    {
        await Page.GotoAsync(Draw());
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
        await Task.Delay(2300); // longer than a poll
        await Expect(Page.Locator("#tabs")).ToBeHiddenAsync();
        await Expect(Page.Locator("#party")).ToBeHiddenAsync();
        await Expect(Page.Locator("#rows li[data-token]")).ToHaveCountAsync(2, new() { Timeout = 1 });
    }

    /// <summary>
    /// The two tabs (plan 396): the map first, with the party's cards and the selected member's sheet under it; then
    /// every sheet, one at a time. A card holds every field, its resources as pips and chips, and its sub-items folded.
    /// </summary>
    [TestMethod]
    public async Task TheTabsShowTheMapWithTheCardsThenTheSheets()
    {
        string url = Draw();
        WriteParty("one", Member("Thorin", sheet: 0, temp: 4), Member("Wren", sheet: 1), Member("Bad", failed: true));
        await Page.GotoAsync(url);
        await Expect(Page.Locator("#tabs")).ToBeVisibleAsync(new() { Timeout = 4000 });
        await Expect(Page.Locator("#tabs button")).ToHaveTextAsync(new[] { "Map", "Sheets" });
        await Expect(Page.Locator("#tabs button.on")).ToHaveTextAsync("Map");
        await Expect(Page.Locator("#tabs .asof")).ToHaveTextAsync("As of dawn in the story");

        await Strip();
        var card = Page.Locator("#strip .pcard").First;
        await Expect(card.Locator("h3")).ToHaveTextAsync("Thorin");
        await Expect(card.Locator(".ac")).ToHaveTextAsync("AC 15");
        await Expect(card.Locator(".bar .hp.crit")).ToBeVisibleAsync(); // 3 of 12 is a quarter
        await Expect(card.Locator(".pips")).ToHaveTextAsync("●");
        await Expect(card.Locator(".chip")).ToHaveTextAsync("Cold Breath ready");
        await Expect(card.Locator("dd").Last).ToHaveTextAsync("5 gp");
        await Expect(card.Locator("details li")).ToBeHiddenAsync();
        await card.Locator("summary").ClickAsync();
        await Expect(card.Locator("details li")).ToHaveTextAsync("s2: found 5 gp");

        await Page.Locator("#tabs button", new() { HasText = "Sheets" }).ClickAsync();
        await Expect(Page.Locator("#maptab")).ToBeHiddenAsync();
        await Expect(Page.Locator("#sheets .chips button")).ToHaveTextAsync(new[] { "Pip", "Wren" });
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Pip" })).ToBeVisibleAsync();
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Wren" })).ToBeHiddenAsync();
        await Page.Locator("#sheets .chips button", new() { HasText = "Wren" }).ClickAsync();
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Wren" })).ToBeVisibleAsync();
        await Expect(Page.Locator("#sheets .note")).ToContainTextAsync("Bad");

        await Page.Locator("#tabs button", new() { HasText = "Map" }).ClickAsync();
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
        await Expect(Page.Locator("#sheets")).ToBeHiddenAsync();
    }

    /// <summary>Temporary HP is a blue segment after the current HP, both over max + temp (plan 396).</summary>
    [TestMethod]
    public async Task TemporaryHpIsABlueSegment()
    {
        string url = Draw();
        WriteParty("one", Member("Thorin", hp: 6, max: 10, temp: 5));
        await Page.GotoAsync(url);
        await Strip();
        var bar = Page.Locator("#strip .pcard .bar").First;
        double width = (await bar.BoundingBoxAsync())!.Width;
        double now = (await bar.Locator(".hp").BoundingBoxAsync())!.Width, temp = (await bar.Locator(".temp").BoundingBoxAsync())!.Width;
        Assert.AreEqual(6.0 / 15, now / width, 0.02);
        Assert.AreEqual(5.0 / 15, temp / width, 0.02);
        Assert.AreEqual("rgb(111, 177, 224)", await bar.Locator(".temp").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
        await Expect(Page.Locator("#strip .pcard .tempchip")).ToHaveTextAsync("+5 temp");
    }

    /// <summary>
    /// A click on a creature on the map, on its row or anywhere on its card selects it in all three, and shows the
    /// member's sheet with its tiles under the strip, its empty boxes folded; a failed sheet shows the note instead.
    /// </summary>
    [TestMethod]
    public async Task AClickOnATokenARowOrACardSelectsItEverywhere()
    {
        string url = Draw();
        WriteParty("one", Member("Bad", failed: true), Member("Thorin", sheet: 0), Member("Goblin boss"));
        await Page.GotoAsync(url);
        await Strip();
        var thorinCard = Page.Locator("#strip .pcard", new() { HasText = "Thorin" });

        async Task Selected(string token, ILocator? card)
        {
            await Expect(Page.Locator("#map g[data-token].sel")).ToHaveAttributeAsync("data-token", token);
            await Expect(Page.Locator("#rows li.on")).ToHaveAttributeAsync("data-token", token);
            if (card is null)
                await Expect(Page.Locator("#strip .pcard.on")).ToHaveCountAsync(0);
            else
                await Expect(card).ToHaveClassAsync(new Regex(@"\bon\b"));
        }

        await Page.Locator("#map g[data-token='1']").ClickAsync();
        await Selected("1", null); // an enemy never takes the card of a member who shares its name
        await Expect(Page.Locator("#detail h3")).ToHaveTextAsync("Goblin boss");
        await Expect(Page.Locator("#strip .pcard", new() { HasText = "Goblin boss" }).Locator(".dot")).ToHaveTextAsync("");
        await Expect(Page.Locator("#sheet")).ToContainTextAsync("Pick a party member");

        await Page.Locator("#map g[data-token='@']").ClickAsync();
        await Selected("@", thorinCard);
        await Expect(Page.Locator("#detail .fl", new() { HasText = "Conditions" })).ToHaveTextAsync("Conditions: Poisoned (<1 min left) & prone");
        await Expect(Page.Locator("#sheet section.sheet h1")).ToHaveTextAsync("Pip");
        await Expect(Page.Locator("#sheet .tile b")).ToHaveTextAsync("15");
        await Expect(Page.Locator("#sheet .folded")).ToHaveTextAsync("Not recorded: Senses.");

        await Page.Locator("#rows li[data-token='1']").ClickAsync();
        await Selected("1", null);
        var fields = (await thorinCard.Locator("dl").BoundingBoxAsync())!; // anywhere on the card, here over its fields
        await Page.Mouse.ClickAsync(fields.X + fields.Width / 2, fields.Y + fields.Height / 2);
        await Selected("@", thorinCard);

        await Page.Locator("#strip .pcard", new() { HasText = "Bad" }).ClickAsync(new() { Position = new Position { X = 20, Y = 20 } });
        await Expect(Page.Locator("#strip .pcard.on h3")).ToHaveTextAsync("Bad");
        await Expect(Page.Locator("#map g[data-token].sel")).ToHaveCountAsync(0, new() { Timeout = 1000 });
        await Expect(Page.Locator("#sheet .note")).ToContainTextAsync("Not shown yet: Bad. Nothing is lost");
    }

    /// <summary>A sheet dmc marked as partial shows with a note under its title, on both tabs; the others have none (plan 404).</summary>
    [TestMethod]
    public async Task APartialSheetShowsWithANote()
    {
        string url = Draw();
        WriteParty("one", Member("Thorin", sheet: 0), Member("Wren", sheet: 1));
        string data = Path.Combine(_folder, "live-party.js");
        File.WriteAllText(data, File.ReadAllText(data).Replace("\"notShown\": [\"Bad\"]", "\"partial\": [0], \"notShown\": []"));
        await Page.GotoAsync(url);
        await Strip();
        await Page.Locator("#strip .pcard", new() { HasText = "Thorin" }).Locator("button.stretch").ClickAsync();
        await Expect(Page.Locator("#sheet section.sheet h1")).ToHaveTextAsync("Pip");
        await Expect(Page.Locator("#sheet .note")).ToContainTextAsync("Nothing is lost from the files");
        await Expect(Page.Locator("#sheet .tile b")).ToHaveTextAsync("15");
        await Page.Locator("#strip .pcard", new() { HasText = "Wren" }).Locator("button.stretch").ClickAsync();
        await Expect(Page.Locator("#sheet section.sheet h1")).ToHaveTextAsync("Wren");
        await Expect(Page.Locator("#sheet .note")).ToHaveCountAsync(0);

        await Page.Locator("#tabs button", new() { HasText = "Sheets" }).ClickAsync();
        await Expect(Page.Locator("#sheets .note")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Pip" }).Locator(".note")).ToBeVisibleAsync();
    }

    /// <summary>On load, in a fight, the top row, the highest initiative, is selected (the maintainer's answer on issue #401); a redraw keeps the player's pick.</summary>
    [TestMethod]
    public async Task TheTopRowIsSelectedFirstAndARedrawKeepsThePick()
    {
        var scene = Scene();
        scene["initiative"] = Arr("Goblin boss", "Thorin");
        scene["current"] = "Thorin";
        WriteFile(_folder, "live.json", scene);
        string url = Draw();
        WriteParty("one", Member("Thorin", sheet: 0));
        await Page.GotoAsync(url);
        await Strip();
        await Expect(Page.Locator("#rowsTitle")).ToHaveTextAsync("Turn order");
        await Expect(Page.Locator("#rows li[data-token]").First).ToHaveAttributeAsync("data-token", "1");
        await Expect(Page.Locator("#rows li.on")).ToHaveAttributeAsync("data-token", "1");
        await Expect(Page.Locator("#rows li.now")).ToHaveAttributeAsync("data-token", "@");

        await Page.Locator("#rows li[data-token='@']").ClickAsync();
        WriteParty("two", Member("Wren"), Member("Thorin", sheet: 0, hp: 9));
        Draw();
        await Expect(Page.Locator("#strip .pcard").First.Locator("h3")).ToHaveTextAsync("Wren", new() { Timeout = 4000 });
        await Expect(Page.Locator("#rows li.on")).ToHaveAttributeAsync("data-token", "@");
        await Expect(Page.Locator("#strip .pcard.on h3")).ToHaveTextAsync("Thorin");
    }

    /// <summary>
    /// Selecting a card that sticks out of the strip scrolls the strip just enough to show it whole, at either end, and
    /// never the page (plan 396).
    /// </summary>
    [TestMethod]
    public async Task TheStripScrollsJustEnoughToShowTheSelectedCard()
    {
        var names = Enumerable.Range(1, 9).Select(n => "Member " + n).ToArray();
        WriteFile(_folder, "live.json", Obj(("title", "Yard"), ("grid", Arr("..........", "..........")),
            ("tokens", names.Select((name, n) => (object?)Obj(("id", (n + 1).ToString()), ("name", name), ("kind", "party"), ("at", Dmc.Maps.Cells.CellName(n, 0)))).ToList())));
        string url = Draw();
        WriteParty("one", [.. names.Select(n => Member(n))]);
        await Page.GotoAsync(url);
        var strip = await Strip();
        await Page.EvaluateAsync("() => window.scrollTo(0, 120)");
        double pageY = await Page.EvaluateAsync<double>("() => window.scrollY");

        async Task Whole(string name)
        {
            var card = Page.Locator("#strip .pcard", new() { HasText = name });
            await Expect(card).ToHaveClassAsync(new Regex(@"\bon\b"));
            await Page.WaitForFunctionAsync(
                "n => { const s = document.getElementById('strip').getBoundingClientRect(); const c = [...document.querySelectorAll('#strip .pcard')].find(e => e.querySelector('h3').textContent === n).getBoundingClientRect(); return c.left >= s.left - 0.5 && c.right <= s.right + 0.5; }",
                name, new() { Timeout = 3000 });
            Assert.AreEqual(pageY, await Page.EvaluateAsync<double>("() => window.scrollY"), "the page did not scroll");
        }

        Assert.IsTrue(await strip.EvaluateAsync<bool>("s => s.scrollWidth > s.clientWidth"), "the strip scrolls");
        // Before the player picks anyone, a redraw that keeps the automatic pick leaves the strip where the player put it,
        // whichever of the two data files loaded first.
        await Expect(Page.Locator("#rows li.on")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#strip .pcard.on")).ToHaveCountAsync(1);
        await Page.WaitForTimeoutAsync(500); // past the strip's own reveal of the first pick
        await strip.EvaluateAsync("s => { s.scrollLeft = 200; }");
        WriteParty("two", [.. names.Select(n => Member(n, hp: 7))]);
        await Expect(Page.Locator("#strip .pcard .hpline").First).ToHaveTextAsync(new Regex("^7 / 12"), new() { Timeout = 4000 });
        Assert.AreEqual(200, await strip.EvaluateAsync<double>("s => Math.round(s.scrollLeft)"));

        await Page.Locator("#rows li[data-token='9']").ClickAsync();
        await Whole("Member 9");
        double right = await strip.EvaluateAsync<double>("s => s.scrollLeft");
        Assert.IsGreaterThan(0, right);
        await Page.Locator("#rows li[data-token='1']").ClickAsync();
        await Whole("Member 1");
        Assert.IsLessThan(right, await strip.EvaluateAsync<double>("s => s.scrollLeft"));
    }
}
