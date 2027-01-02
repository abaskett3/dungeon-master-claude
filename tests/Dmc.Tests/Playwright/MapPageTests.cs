using System.Diagnostics;
using System.Text.RegularExpressions;
using Dmc.Maps;
using Dmc.Tests.Map;
using Dmc.Tests.PersonRecords;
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

    /// <summary>A member of <c>live-party.js</c> as <c>dmc redraw</c> writes one (plan 405), with a short sheet, or none written.</summary>
    static string Member(string name, bool written = true, int hp = 3, int max = 12, int temp = 0) =>
        "{\"name\": \"" + name + "\", \"names\": [\"" + name + "\"], \"pc\": false, \"hp\": [" + hp + ", " + max + ", " + temp + "], \"hpText\": null, \"maxHp\": " + max + ", \"ac\": 15, "
        + "\"fields\": [[\"Conditions\", \"Poisoned (&lt;1 min left) &amp; prone\"]], "
        + "\"parts\": [{\"field\": \"Class resources\", \"items\": [{\"text\": \"Second Wind\", \"left\": 1, \"max\": 1}, {\"text\": \"Cold Breath, slow\", \"left\": null, \"max\": null}]}], "
        + "\"sheet\": {\"written\": " + (written ? "true" : "false") + ", \"class\": \"Scout\", \"state\": [], "
        + (written ? "\"tiles\": [[\"AC\", \"15\"]], \"abilities\": [], \"facts\": [], \"attacks\": [], \"spells\": [], \"sections\": [], \"items\": [], " : "")
        + "\"others\": [[\"Second Wind\", [1, 1]]]}}";

    /// <summary>Writes <c>live-party.js</c> as <c>dmc redraw</c> would: these members, for this version of the page or another.</summary>
    void WriteParty(string stamp, params string[] members) => WritePartyFor(MapPage.Version, stamp, members);

    /// <summary>As <see cref="WriteParty"/>, for a page of the version given.</summary>
    void WritePartyFor(string page, string stamp, params string[] members) =>
        File.WriteAllText(Path.Combine(_folder, "live-party.js"),
            "dmcParty({\"page\": \"" + page + "\", \"stamp\": \"" + stamp + "\", \"asOf\": \"As of dawn in the story\", \"party\": [" + string.Join(", ", members) + "]});\n");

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
    /// every sheet, one at a time. A card holds the fields a fight needs, its resources as pips and chips.
    /// </summary>
    [TestMethod]
    public async Task TheTabsShowTheMapWithTheCardsThenTheSheets()
    {
        string url = Draw();
        WriteParty("one", Member("Thorin", temp: 4), Member("Wren"), Member("Bad", written: false));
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
        await Expect(card.Locator(".chip")).ToHaveTextAsync("Cold Breath, slow");
        await Expect(card.Locator("dd")).ToHaveTextAsync("Poisoned (<1 min left) & prone");

        await Page.Locator("#tabs button", new() { HasText = "Sheets" }).ClickAsync();
        await Expect(Page.Locator("#maptab")).ToBeHiddenAsync();
        await Expect(Page.Locator("#sheets .chips button")).ToHaveTextAsync(new[] { "Thorin", "Wren", "Bad" });
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Thorin" })).ToBeVisibleAsync();
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Wren" })).ToBeHiddenAsync();
        await Page.Locator("#sheets .chips button", new() { HasText = "Wren" }).ClickAsync();
        await Expect(Page.Locator("#sheets section.sheet", new() { HasText = "Wren" })).ToBeVisibleAsync();
        await Page.Locator("#sheets .chips button", new() { HasText = "Bad" }).ClickAsync();
        await Expect(Page.Locator("#sheets section.sheet.on .wait")).ToHaveTextAsync("The rest is being written.");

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
    /// member's sheet under the strip; a member whose sheet is not written yet keeps their HP and counts.
    /// </summary>
    [TestMethod]
    public async Task AClickOnATokenARowOrACardSelectsItEverywhere()
    {
        string url = Draw();
        WriteParty("one", Member("Bad", written: false), Member("Thorin"), Member("Goblin boss"));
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
        await Expect(Page.Locator("#sheet section.sheet h1")).ToHaveTextAsync("Thorin");
        await Expect(Page.Locator("#sheet .tile b")).ToHaveTextAsync("15");

        await Page.Locator("#rows li[data-token='1']").ClickAsync();
        await Selected("1", null);
        var fields = (await thorinCard.Locator("dl").BoundingBoxAsync())!; // anywhere on the card, here over its fields
        await Page.Mouse.ClickAsync(fields.X + fields.Width / 2, fields.Y + fields.Height / 2);
        await Selected("@", thorinCard);

        await Page.Locator("#strip .pcard", new() { HasText = "Bad" }).ClickAsync(new() { Position = new Position { X = 20, Y = 20 } });
        await Expect(Page.Locator("#strip .pcard.on h3")).ToHaveTextAsync("Bad");
        await Expect(Page.Locator("#map g[data-token].sel")).ToHaveCountAsync(0, new() { Timeout = 1000 });
        await Expect(Page.Locator("#sheet .hpbox b")).ToHaveTextAsync("3 / 12");
        await Expect(Page.Locator("#sheet .wait")).ToHaveTextAsync("The rest is being written.");
    }

    /// <summary>
    /// The two approved sheets (plan 405), drawn by <c>dmc</c> from invented records: each number in its place, every
    /// text at a size that reads, and nothing wider than the window on a laptop or a phone.
    /// </summary>
    [TestMethod]
    public async Task TheCombatSheetsShowEachNumberInItsPlaceAtEveryWidth()
    {
        string root = Dmc.Tests.Sheets.SheetFixtures.NewDmcFolder();
        try
        {
            string campaign = Path.Combine(root, "adventures", Dmc.Tests.Sheets.SheetFixtures.Name), party = Path.Combine(campaign, "maps", PartyPage.DataFile);
            CombatFixtures.Write(campaign);
            Directory.CreateDirectory(Path.Combine(campaign, "maps"));
            void Redraw()
            {
                PartyPage.Write(root, Dmc.Tests.Sheets.SheetFixtures.Name);
                File.Copy(party, Path.Combine(_folder, "live-party.js"), overwrite: true);
            }
            string url = Draw();
            Redraw();
            await Page.GotoAsync(url);
            await Expect(Page.Locator("#tabs")).ToBeVisibleAsync(new() { Timeout = 4000 });
            await Page.Locator("#tabs button", new() { HasText = "Sheets" }).ClickAsync();
            var sheet = Page.Locator("#sheets section.sheet.on");
            await Expect(sheet.Locator("h1")).ToHaveTextAsync("Ana Reed");
            await Expect(sheet.Locator(".state")).ToHaveTextAsync("Conditions: prone");
            await Expect(sheet.Locator(".hpbox b")).ToHaveTextAsync("31 / 47");
            await Expect(sheet.Locator(".tile")).ToHaveTextAsync(new[] { "AC17", "Initiative-1", "Speed30 ft", "Spell save DC15", "Spell attack+7" });
            await Expect(sheet.Locator(".abil .better")).ToHaveTextAsync(new[] { "WIS+4save +7", "CHA+1save +4" });
            await Expect(sheet.Locator(".attacks tr", new() { HasText = "Sacred Flame" }).Locator("td")).ToHaveTextAsync(new[] { "Sacred Flame", "DEX save 15", "2d8 radiant", "60 ft", "Ignores cover" });
            await Expect(sheet.Locator(".spells td.n")).ToHaveTextAsync(new[] { "Cantrips", "1st", "2nd", "No slot" });
            await Expect(sheet.Locator(".spells tr").First.Locator("td").Nth(1)).ToHaveTextAsync("At will");
            var first = sheet.Locator(".spells tr").Nth(1);
            await Expect(first.Locator(".pips i")).ToHaveCountAsync(4);
            await Expect(first.Locator(".pips i.u")).ToHaveCountAsync(1);
            await Page.SetViewportSizeAsync(1100, 900);
            Assert.IsLessThan(20, (await first.Locator(".pips").BoundingBoxAsync())!.Height, "a level's slots stay in one line");

            // no text smaller than 11 pixels, and no sideways scroll, for either member at either width
            foreach (int width in new[] { 1100, 390 })
            {
                await Page.SetViewportSizeAsync(width, 900);
                foreach (string name in new[] { "Bram", "Ana Reed" })
                {
                    await Page.Locator("#sheets .chips button", new() { HasText = name }).ClickAsync();
                    await Expect(sheet.Locator("h1")).ToHaveTextAsync(name);
                    Assert.AreEqual("", await sheet.EvaluateAsync<string>("""
                        s => {
                          const wide = document.documentElement.scrollWidth - document.documentElement.clientWidth;
                          if (wide > 0) return 'the page is ' + wide + ' px too wide';
                          const right = s.getBoundingClientRect().right;
                          for (const e of s.querySelectorAll('*')) {
                            if (e.getBoundingClientRect().right > right + 1) return e.outerHTML.slice(0, 80) + ' sticks out';
                            if (e.textContent.trim() && parseFloat(getComputedStyle(e).fontSize) < 11) return e.outerHTML.slice(0, 80) + ' is too small';
                          }
                          return '';
                        }
                        """), $"{name} at {width}");
                }
            }

            // a slot spent in game-state.md is a hollow square on the open page
            Dmc.Tests.Sheets.SheetFixtures.Edit(root, "game-state.md", "1st 3 / 4", "1st 2 / 4");
            Redraw();
            await Expect(first.Locator(".pips i.u")).ToHaveCountAsync(2, new() { Timeout = 4000 });
        }
        finally
        {
            DmcFolders.Delete(root);
        }
    }

    /// <summary>A page whose data is for another version loads itself again, once, and keeps what it shows if the page is still the old one (plan 405).</summary>
    [TestMethod]
    public async Task APageOfAnotherVersionReloadsItselfOnce()
    {
        string url = Draw();
        WriteParty("one", Member("Thorin"));
        int loads = 0;
        Page.Load += (_, _) => loads++;
        await Page.GotoAsync(url);
        await Strip();
        WritePartyFor("newer", "two", Member("Wren"));
        await Expect(Page).ToHaveURLAsync(new Regex("#vnewer$"), new() { Timeout = 5000 });
        await Page.WaitForTimeoutAsync(4500); // two more polls
        Assert.AreEqual(2, loads, "the page loaded, and loaded itself again once");

        // the two files naming two other versions, as after a failed write, cost one reload each, never a loop
        string map = Path.Combine(_folder, "live-data.js");
        File.WriteAllText(map, File.ReadAllText(map).Replace(MapPage.Version, "older", StringComparison.Ordinal).Replace("\"stamp\": \"", "\"stamp\": \"x", StringComparison.Ordinal));
        await Expect(Page).ToHaveURLAsync(new Regex("#vnewer,older$"), new() { Timeout = 5000 });
        await Page.WaitForTimeoutAsync(4500);
        Assert.AreEqual(3, loads);
        await Expect(Page.Locator("#map svg")).ToBeVisibleAsync();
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
        WriteParty("one", Member("Thorin"));
        await Page.GotoAsync(url);
        await Strip();
        await Expect(Page.Locator("#rowsTitle")).ToHaveTextAsync("Turn order");
        await Expect(Page.Locator("#rows li[data-token]").First).ToHaveAttributeAsync("data-token", "1");
        await Expect(Page.Locator("#rows li.on")).ToHaveAttributeAsync("data-token", "1");
        await Expect(Page.Locator("#rows li.now")).ToHaveAttributeAsync("data-token", "@");

        await Page.Locator("#rows li[data-token='@']").ClickAsync();
        WriteParty("two", Member("Wren"), Member("Thorin", hp: 9));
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
        await Expect(Page.Locator("#strip .pcard .hpline").First).ToHaveTextAsync(new Regex("^HP 7 / 12"), new() { Timeout = 4000 });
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
