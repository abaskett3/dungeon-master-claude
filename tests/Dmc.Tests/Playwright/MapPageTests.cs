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
    public async Task TheSvgAndTheTooltipsRender()
    {
        string url = Draw();
        Assert.StartsWith("file:///", url);
        await Page.GotoAsync(url);

        var svg = Page.Locator("#map svg");
        await Expect(svg).ToBeVisibleAsync();
        await Expect(Page).ToHaveTitleAsync("Goblin hall \u00b7 DMC map");
        await Expect(Page.Locator("#stamp")).ToHaveTextAsync(new Regex(@"^updated \d\d:\d\d:\d\d$"));

        // A tooltip is the <title> of a creature: Thorin and the Goblin boss, each with its cell, and in the legend panel.
        var tooltips = Page.Locator("#map svg title");
        string[] titles = (await tooltips.AllTextContentsAsync()).ToArray();
        CollectionAssert.Contains(titles, "Thorin (B2)");
        CollectionAssert.Contains(titles, "Goblin boss (E2)");
        Assert.HasCount(4, titles); // each creature twice: on the grid and in the panel
        await Expect(Page.Locator("#panel")).ToBeHiddenAsync(); // a panel shorter than the map stays in the picture (plan 379)
        await Expect(Page.Locator("#map svg text", new() { HasText = "Goblin hall" })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ThePageUpdatesWhenTheDataFileIsRewritten()
    {
        await Page.GotoAsync(Draw());
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
        await Expect(Page.Locator("#stamp")).ToHaveTextAsync(new Regex("^updated "));

        // Note whether #stamp ever gets the class "fresh": it only keeps it for 0.4 s.
        await Page.EvaluateAsync("""
            () => {
              window.__fresh = false;
              const stamp = document.getElementById('stamp');
              new MutationObserver(() => { if (stamp.classList.contains('fresh')) window.__fresh = true; })
                .observe(stamp, { attributes: true, attributeFilter: ['class'] });
            }
            """);

        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 120 40' width='120' height='40'>"
                           + "<rect width='100%' height='100%' fill='#123456'/><text x='6' y='24' fill='#fff'>Rewritten</text>"
                           + "<g><title>Dragon (A1)</title><circle cx='100' cy='20' r='10' fill='#d0342c'/></g></svg>";
        string data = "dmcMap({\"stamp\": \"2099-01-01T00:00:00\", \"time\": \"12:34:56\", \"title\": \"Rewritten\", \"svg\": "
                      + System.Text.Json.JsonSerializer.Serialize(svg) + "});\n";
        var clock = Stopwatch.StartNew();
        File.WriteAllText(Path.Combine(_folder, "live-data.js"), data);

        // The page polls every 2 seconds, and loading the script takes a moment: 4 s is the longest it may take.
        await Expect(Page.Locator("#stamp")).ToHaveTextAsync("updated 12:34:56", new() { Timeout = 4000 });
        Assert.IsLessThan(4500, clock.ElapsedMilliseconds, "the page took longer than its poll to update");
        await Expect(Page).ToHaveTitleAsync("Rewritten \u00b7 DMC map");
        await Expect(Page.Locator("#map svg text")).ToHaveTextAsync("Rewritten");
        CollectionAssert.Contains((await Page.Locator("#map svg title").AllTextContentsAsync()).ToArray(), "Dragon (A1)");
        await Expect(Page.Locator("#panel")).ToBeHiddenAsync(); // a picture with no panel group, as an older live-data.js has
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => window.__fresh"), "#stamp never got the class \"fresh\"");
        await Expect(Page.Locator("#stamp")).Not.ToHaveClassAsync(new Regex("fresh")); // and it fades again
    }

    /// <summary>
    /// A panel far taller than the map (plan 379) is moved into a box of its own that scrolls: the map is drawn at its
    /// full size, as the window is big enough for it alone, and each creature's tooltip is still in the page three
    /// times (on the grid, in the turn order, on the map list), not more.
    /// </summary>
    [TestMethod]
    public async Task ALongPanelScrollsAndTheMapKeepsItsSize()
    {
        WriteFile(_folder, "live.json", CrowdedScene());
        await Page.GotoAsync(Draw());
        var panel = Page.Locator("#panel");
        await Expect(panel).ToBeVisibleAsync();
        await Expect(panel.Locator("svg > g[data-panel]")).ToHaveCountAsync(1);
        await Expect(Page.Locator("#map svg g[data-panel]")).ToHaveCountAsync(0);

        var svg = Page.Locator("#map svg");
        var box = await svg.BoundingBoxAsync();
        Assert.IsNotNull(box);
        string mark = (await panel.Locator("g[data-panel]").GetAttributeAsync("data-panel"))!;
        int mapBottom = int.Parse(mark.Split(' ')[3]);
        Assert.AreEqual(int.Parse((await svg.GetAttributeAsync("width"))!), (int)Math.Round(box.Width), "the map is not shrunk");
        Assert.AreEqual(mapBottom, (int)Math.Round(box.Height), "the picture ends at the map's bottom");

        Assert.IsTrue(await panel.EvaluateAsync<bool>("p => p.scrollHeight > p.clientHeight"), "the panel scrolls");
        var place = await panel.BoundingBoxAsync();
        Assert.IsNotNull(place);
        Assert.IsLessThanOrEqualTo(1200, place.Y + place.Height, "the panel ends inside the window");
        Assert.HasCount(75, await Page.Locator("#map svg title, #panel svg title").AllTextContentsAsync());
    }

    /// <summary>A redraw keeps the player's place in a scrolling panel (plan 379).</summary>
    [TestMethod]
    public async Task ThePanelKeepsItsScrollPositionAcrossARedraw()
    {
        WriteFile(_folder, "live.json", CrowdedScene());
        await Page.GotoAsync(Draw());
        var panel = Page.Locator("#panel");
        await Expect(panel).ToBeVisibleAsync();
        await panel.EvaluateAsync("p => { p.scrollTop = 300; p.firstChild.__old = true; }");

        WriteFile(_folder, "live.json", CrowdedScene(24));
        Draw();
        await Page.WaitForFunctionAsync("() => { const s = document.querySelector('#panel svg'); return s && !s.__old; }",
            null, new() { Timeout = 4000 });
        Assert.AreEqual(300, await panel.EvaluateAsync<int>("p => Math.round(p.scrollTop)"));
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

    [TestMethod]
    public async Task ThePngIsTheSameSizeAsTheSvg()
    {
        string url = Draw("--png");
        await Page.GotoAsync(url);
        var box = await Page.Locator("#map svg").BoundingBoxAsync();
        Assert.IsNotNull(box);

        var (width, height) = MapCases.PngSizeOf(Path.Combine(_folder, "live.png"));
        // The page shows the SVG at its own size when the window is big enough.
        Assert.AreEqual(width, (int)Math.Round(box.Width));
        Assert.AreEqual(height, (int)Math.Round(box.Height));
        Assert.AreEqual(MapCases.SvgSizeOf(_folder), (width, height));
    }

    /// <summary>
    /// Writes <c>live-party.js</c> as <c>dmc redraw</c> would (plan 394): a party of <paramref name="members"/> cards, the
    /// first named <paramref name="first"/> with 3 of 12 HP, and the sheets of Pip and Wren, with Bad not shown.
    /// </summary>
    void WriteParty(string stamp, string first = "Pip", int members = 1)
    {
        var party = Enumerable.Range(0, members).Select(n =>
            "{\"name\": \"" + (n == 0 ? first : "Member " + n) + "\", \"hp\": [3, 12, 0], \"fields\": [[\"HP\", \"<p>3 / 12 (temp 0)</p>\"], [\"Gold\", \"<p>5 gp</p>\"]]}");
        const string sheets = "<section class=\\\"sheet\\\">\\n<header><h1>Pip</h1><p class=\\\"kind\\\">Player character</p></header>\\n"
                              + "<div class=\\\"panel\\\"><h2>Combat</h2><div class=\\\"boxes\\\"><div class=\\\"box\\\"><h3>Armor Class</h3><div class=\\\"v\\\"><p>15</p></div></div></div></div>\\n</section>\\n"
                              + "<section class=\\\"sheet\\\">\\n<header><h1>Wren</h1><p class=\\\"kind\\\">Companion</p></header>\\n</section>\\n";
        File.WriteAllText(Path.Combine(_folder, "live-party.js"),
            "dmcParty({\"stamp\": \"" + stamp + "\", \"asOf\": \"As of dawn in the story\", \"party\": [" + string.Join(", ", party)
            + "], \"sheets\": \"" + sheets + "\", \"notShown\": [\"Bad\"]});\n");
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
    }

    /// <summary>The tabs (plan 394): the map first, then the party's cards and the sheets, one sheet at a time.</summary>
    [TestMethod]
    public async Task TheTabsShowTheMapFirstThenThePartyAndTheSheets()
    {
        string url = Draw();
        WriteParty("one");
        await Page.GotoAsync(url);
        await Expect(Page.Locator("#tabs")).ToBeVisibleAsync(new() { Timeout = 4000 });
        await Expect(Page.Locator("#tabs button.on")).ToHaveTextAsync("Map");
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
        await Expect(Page.Locator("#tabs .asof")).ToHaveTextAsync("As of dawn in the story");

        await Page.Locator("#tabs button", new() { HasText = "Party" }).ClickAsync();
        await Expect(Page.Locator("#map")).ToBeHiddenAsync();
        var card = Page.Locator("#party .card");
        await Expect(card).ToHaveCountAsync(1);
        await Expect(card.Locator("h2")).ToHaveTextAsync("Pip");
        await Expect(card.Locator(".bar span.crit")).ToBeVisibleAsync(); // 3 of 12 is a quarter
        await Expect(card.Locator("dd").Last).ToHaveTextAsync("5 gp");

        await Page.Locator("#tabs button", new() { HasText = "Sheets" }).ClickAsync();
        await Expect(Page.Locator("#party")).ToBeHiddenAsync();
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

    /// <summary>A new party file keeps the tab the player picked, and their place in it (plan 394).</summary>
    [TestMethod]
    public async Task ThePickedTabAndItsScrollSurviveARedraw()
    {
        string url = Draw();
        WriteParty("one", members: 120);
        await Page.GotoAsync(url);
        await Expect(Page.Locator("#tabs")).ToBeVisibleAsync(new() { Timeout = 4000 });
        await Page.Locator("#tabs button", new() { HasText = "Party" }).ClickAsync();
        var party = Page.Locator("#party");
        Assert.IsTrue(await party.EvaluateAsync<bool>("p => p.scrollHeight > p.clientHeight"), "the party scrolls");
        await party.EvaluateAsync("p => { p.scrollTop = 200; }");

        WriteParty("two", first: "Pippa", members: 120);
        await Expect(Page.Locator("#party .card h2").First).ToHaveTextAsync("Pippa", new() { Timeout = 4000 });
        await Expect(Page.Locator("#tabs button.on")).ToHaveTextAsync("Party");
        Assert.AreEqual(200, await party.EvaluateAsync<int>("p => Math.round(p.scrollTop)"));
    }

    /// <summary>
    /// A map redrawn while another tab shows (plan 394): back on the map, the long panel's box is where it was and keeps
    /// the player's place, though the hidden map had no size when the redraw came.
    /// </summary>
    [TestMethod]
    public async Task AMapRedrawnOffTheMapTabPutsThePanelBackOnReturn()
    {
        WriteFile(_folder, "live.json", CrowdedScene());
        string url = Draw();
        WriteParty("one");
        await Page.GotoAsync(url);
        await Expect(Page.Locator("#tabs")).ToBeVisibleAsync(new() { Timeout = 4000 });
        var panel = Page.Locator("#panel");
        await Expect(panel).ToBeVisibleAsync();
        var before = await panel.BoundingBoxAsync();
        Assert.IsNotNull(before);
        await panel.EvaluateAsync("p => { p.scrollTop = 300; p.firstChild.__old = true; }");

        await Page.Locator("#tabs button", new() { HasText = "Party" }).ClickAsync();
        await Expect(panel).ToBeHiddenAsync();
        WriteFile(_folder, "live.json", CrowdedScene(24));
        Draw();
        await Page.WaitForFunctionAsync("() => { const s = document.querySelector('#panel svg'); return s && !s.__old; }",
            null, new() { Timeout = 4000 });

        await Page.Locator("#tabs button", new() { HasText = "Map" }).ClickAsync();
        await Expect(panel).ToBeVisibleAsync();
        var after = await panel.BoundingBoxAsync();
        Assert.IsNotNull(after);
        Assert.AreEqual(Math.Round(before.X), Math.Round(after.X), "the box is beside the map again");
        Assert.AreEqual(Math.Round(before.Y), Math.Round(after.Y));
        Assert.IsGreaterThan(100, after.Height);
        Assert.AreEqual(300, await panel.EvaluateAsync<int>("p => Math.round(p.scrollTop)"));
    }
}
