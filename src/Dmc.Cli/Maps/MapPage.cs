using System.Security.Cryptography;
using System.Text;

namespace Dmc.Maps;

/// <summary>
/// The two files the player's browser tab is made of: <c>live.html</c>, the same every time, and
/// <c>live-data.js</c>, the current picture and what the page lists beside it. The page is a static file opened from
/// disk; it reloads the data file every 2 seconds, because a page opened from disk cannot fetch files. The page crops
/// the picture to its grid and shows the key, the creatures, the party's cards and the selected member's combat sheet around it
/// (plans 396 and 405); once <see cref="PartyPage.DataFile"/> loads, a tab bar adds the Sheets tab, the map staying the first.
/// </summary>
public static class MapPage
{
    /// <summary>The page with its colours and font, its version still to be written in.</summary>
    static readonly string Unversioned = Shell
        .Replace("\r\n", "\n") // a checkout with CRLF line endings makes the literal below CRLF too
        .Replace("@BG@", SvgDrawing.PageBg).Replace("@INK@", SvgDrawing.Ink)
        .Replace("@MUTED@", SvgDrawing.Muted).Replace("@FONT@", SvgDrawing.Font);

    /// <summary>
    /// The page's version, a hash of its text. Both data files carry it, and a page that loads one of another version
    /// reloads itself, once a version, so a tab left open gets the page an update of <c>dmc</c> brought (plan 405).
    /// </summary>
    public static string Version { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Unversioned)))[..12];

    /// <summary>The page, the same on every run of one version of <c>dmc</c>, so a tab left open keeps working across runs.</summary>
    public static string Html { get; } = Unversioned.Replace("@VERSION@", Version);

    /// <summary>
    /// The data file: one <c>dmcMap({...});</c> call with the stamp, the page's version (<see cref="Version"/>), the clock time, the title, the picture and, under
    /// <c>map</c>, what the page lists beside the picture (plan 396): <c>notes</c>, <c>edges</c> (the captions drawn, by
    /// side), <c>scale</c>, <c>north</c> (the compass's turn in degrees, or null), <c>tokens</c> (each creature's
    /// <c>id</c>, <c>name</c>, <c>kind</c>, <c>color</c>, <c>cell</c>, <c>line</c>, the text after its name in the panel,
    /// <c>down</c>, <c>drawn</c>, false outside the view, and <c>badge</c>, true when it is folded into a crowded cell's
    /// "+N" badge and has no token of its own on the grid), <c>turn</c> (the ids in initiative order, empty outside a
    /// fight), <c>current</c> (the id whose turn it is, or null) and <c>key</c> (each entry's name and swatch). Every
    /// text is escaped HTML.
    /// </summary>
    /// <param name="now">The time of the redraw. The page redraws only when the stamp differs from the one it shows, so each run needs a new one.</param>
    /// <param name="model">The checked map, for its title and lists.</param>
    /// <param name="svg">The picture, from <see cref="SvgDrawing.Render"/>.</param>
    public static string Data(DateTime now, MapModel model, string svg)
    {
        // now.isoformat(): the microseconds are left out when they are zero.
        long microseconds = now.Ticks % TimeSpan.TicksPerSecond / 10;
        string stamp = now.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                       + (microseconds == 0 ? "" : "." + microseconds.ToString("000000", System.Globalization.CultureInfo.InvariantCulture));
        var payload = new PyDict
        {
            ["stamp"] = stamp,
            ["page"] = Version,
            ["time"] = now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
            ["title"] = model.Title,
            ["svg"] = svg,
            ["map"] = Lists(model),
        };
        return "dmcMap(" + PyJson.Dumps(payload) + ");\n";
    }

    /// <summary>The <c>map</c> entry of <see cref="Data"/>: what the page shows around the cropped picture, every text escaped.</summary>
    /// <param name="m">The checked map.</param>
    static PyDict Lists(MapModel m)
    {
        var drawn = SvgDrawing.Drawn(m);
        var slots = SvgDrawing.SharedSlots(drawn).Slots; // a null slot: folded into a cell's "+N" badge
        var edges = new PyDict();
        foreach (var (side, text) in SvgDrawing.ShownEdges(m).OrderBy(e => e.Key, StringComparer.Ordinal))
            edges[side] = Py.HtmlEscape(text);
        return new PyDict
        {
            ["notes"] = Py.HtmlEscape(m.Notes),
            ["edges"] = edges,
            ["scale"] = Py.HtmlEscape(SvgDrawing.ScaleText(m)),
            ["north"] = m.North is { } north ? MapRules.NorthTurn[north] : null,
            ["tokens"] = m.Tokens.Select(t => (object?)new PyDict
            {
                ["id"] = Py.HtmlEscape(t.Id),
                ["name"] = Py.HtmlEscape(t.Name),
                ["kind"] = t.Kind,
                ["color"] = MapRules.Kinds.First(k => k.Kind == t.Kind).Color,
                ["cell"] = Cells.CellName(t.Col, t.Row),
                ["line"] = Py.HtmlEscape(SvgDrawing.TokenLine(t, m.Hex)),
                ["down"] = t.Down,
                ["drawn"] = drawn.Contains(t),
                ["badge"] = slots.TryGetValue(t.Id, out var slot) && slot is null,
            }).ToList(),
            ["turn"] = (m.Initiative ?? []).Select(t => (object?)Py.HtmlEscape(t.Id)).ToList(),
            ["current"] = m.Current is { } current ? Py.HtmlEscape(current.Id) : null,
            ["key"] = SvgDrawing.KeyEntries(m).Select(e => (object?)new PyDict
            {
                ["name"] = Py.HtmlEscape(e.Value.Name),
                ["swatch"] = SvgDrawing.Swatch(e.Key, e.Value, m.Hex),
            }).ToList(),
        };
    }

    /// <summary>
    /// Write a text file: UTF-8 with no byte-order mark, and LF line endings on every platform, so the map files are the
    /// same on Windows and Linux and a campaign kept in git shows no line-ending change (spec 018 FR-003).
    /// </summary>
    /// <param name="path">The file to write, replacing it if it exists.</param>
    /// <param name="text">The text, with "\n" line breaks, written as they are.</param>
    public static void WriteText(string path, string text) =>
        File.WriteAllBytes(path, new UTF8Encoding(false).GetBytes(text));

    /// <summary>
    /// The page before <see cref="Html"/> fills in its colours, font and version: the <c>@BG@</c>, <c>@INK@</c>, <c>@MUTED@</c> and
    /// <c>@FONT@</c> markers stand for the values in <see cref="SvgDrawing"/>. Its layout (plan 396): the scene's title and
    /// notes; three columns, the key, the picture cropped to its grid (<c>data-grid</c>) with the edge captions, scale and
    /// compass around it, and the creatures with a detail card; under them the party's cards in a strip that scrolls
    /// sideways, and the selected member's combat sheet (plan 405). Clicking a creature on the map, its row or a card selects it in all three.
    /// The Sheets tab shows every member's, drawn by the same function. The strip, the sheet and the tabs show once <see cref="PartyPage.DataFile"/>
    /// loads; a <c>live-data.js</c> without a <c>map</c> entry (from an older <c>dmc</c>) shows the whole picture alone.
    /// </summary>
    const string Shell = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>DMC map</title>
<style>
  html, body { margin: 0; background: @BG@; color: @INK@; font-family: @FONT@; }
  body { padding: 12px 16px 48px; box-sizing: border-box; min-height: 100vh; }
  button { font-family: inherit; }
  #stamp { position: fixed; right: 10px; bottom: 8px; font-size: 12px; color: @MUTED@; z-index: 5;
           padding: 2px 8px; border-radius: 10px; transition: background 1.5s; }
  #stamp.fresh { background: #2e9e5b; color: #fff; transition: none; }
  /* The tabs: shown once live-party.js has loaded; until then the page is the map alone. */
  #tabs { display: none; position: sticky; top: 0; margin: -12px -16px 12px; height: 44px; box-sizing: border-box;
          padding: 6px 16px; gap: 4px; align-items: center; background: rgba(20, 23, 27, 0.92);
          border-bottom: 1px solid rgba(255, 255, 255, 0.08); z-index: 4; }
  #tabs button { background: none; border: 0; color: @MUTED@; font: 600 13px @FONT@; padding: 6px 14px;
                 border-radius: 8px; cursor: pointer; letter-spacing: 0.02em; }
  #tabs button:hover { color: @INK@; background: rgba(255, 255, 255, 0.06); }
  #tabs button.on { color: @INK@; background: rgba(255, 255, 255, 0.12); }
  #tabs .asof { margin-left: auto; font-size: 12px; color: @MUTED@; }
  body[data-tab="sheets"] #maptab { display: none; }
  #sheets { display: none; }
  body[data-tab="sheets"] #sheets { display: block; }
  .muted, small { color: @MUTED@; }
  .empty { color: @MUTED@; font-style: italic; }
  .note { color: @MUTED@; font-size: 13px; margin: 12px 0 0; }
  h2.label { margin: 0 0 8px; font-size: 11px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: @MUTED@; }
  .box2 { background: rgba(255, 255, 255, 0.035); border: 1px solid rgba(255, 255, 255, 0.08); border-radius: 14px; }
  /* The scene */
  #scene { margin: 0 0 12px; }
  #title { margin: 0; font-size: 22px; font-weight: 700; }
  #notes { margin: 4px 0 0; color: @MUTED@; font-size: 13px; line-height: 1.45; max-width: 1100px;
           display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
  #notes.open { display: block; }
  #more { display: none; background: none; border: 0; color: #9fd0f2; font-size: 12px; padding: 2px 0; cursor: pointer; }
  /* Three columns: the key, the map, the creatures */
  #cols { display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; align-items: start; }
  body.lists #cols { grid-template-columns: 200px minmax(0, 1fr) 300px; }
  #key, #side { display: none; }
  body.lists #key, body.lists #side { display: block; }
  #key { padding: 12px; position: sticky; top: 56px; }
  #key ul { list-style: none; margin: 0; padding: 0; display: grid; gap: 6px; font-size: 13px; }
  #key li { display: flex; align-items: center; gap: 8px; }
  #key li svg { flex: none; border-radius: 3px; }
  #mapcard { padding: 10px; min-width: 0; }
  #mapgrid { display: grid; grid-template-columns: auto minmax(0, 1fr) auto; align-items: center; gap: 4px 10px; }
  .edge { font-size: 12px; color: @MUTED@; text-align: center; }
  .edge:empty { display: none; }
  .edge.top, .edge.bottom { grid-column: 1 / -1; }
  .edge.left, .edge.right { max-width: 140px; }
  .edge.left { text-align: right; }
  .edge.right { text-align: left; }
  #map { grid-column: 2; min-width: 0; display: flex; justify-content: center; }
  #map svg { display: block; max-width: 100%; height: auto; }
  #map svg.cropped { width: 100%; max-height: 74vh; background: @BG@; border-radius: 8px; }
  #map g[data-token] { cursor: pointer; }
  #map g[data-token].sel > circle:first-of-type { stroke: #ffd65a; stroke-width: 4; }
  #foot { display: flex; justify-content: space-between; align-items: center; gap: 12px; font-size: 13px; margin-top: 6px; }
  #foot:empty { display: none; }
  #north svg { width: 16px; height: 22px; vertical-align: middle; fill: @INK@; }
  #outside { margin: 6px 0 0; font-size: 13px; color: @MUTED@; }
  #outside:empty { display: none; }
  @media (max-width: 1000px) { body.lists #cols { grid-template-columns: minmax(0, 1fr); } #key { position: static; } }
  /* The creatures */
  #detail { padding: 14px; margin: 0 0 12px; }
  #detail:empty { display: none; }
  #detail header { display: flex; align-items: center; gap: 10px; }
  #detail h3 { margin: 0; font-size: 17px; }
  #detail p, #detail .fl { margin: 6px 0 0; font-size: 13px; }
  #detail .fl p { display: inline; margin: 0; }
  #side .lists { padding: 12px; }
  #rows { list-style: none; margin: 0; padding: 0; display: grid; gap: 4px; }
  #rows li { position: relative; display: flex; align-items: center; gap: 10px; padding: 6px 8px; border-radius: 10px;
             border: 1px solid transparent; font-size: 13px; }
  #rows li:hover { background: rgba(255, 255, 255, 0.04); }
  #rows li.on { background: rgba(111, 177, 224, 0.12); border-color: rgba(111, 177, 224, 0.5); }
  #rows li.now { box-shadow: inset 3px 0 0 #6fb1e0; }
  #rows li.down { opacity: 0.55; }
  #rows li.sub { margin-top: 8px; padding: 0; border: 0; font-size: 11px; font-weight: 600; letter-spacing: 0.08em;
                 text-transform: uppercase; color: @MUTED@; }
  #rows .who { display: flex; flex-direction: column; min-width: 0; flex: 1; }
  #rows .who small { overflow-wrap: anywhere; }
  .tag { font-size: 10px; font-weight: 700; color: #6fb1e0; letter-spacing: 0.06em; }
  .dot { flex: none; width: 26px; height: 26px; border-radius: 50%; display: inline-flex; align-items: center; justify-content: center;
         color: #fff; font-weight: 700; font-size: 12px; border: 2px solid #fff; box-sizing: border-box; }
  .dot.big { width: 36px; height: 36px; font-size: 15px; }
  .stretch { position: absolute; inset: 0; width: 100%; background: none; border: 0; padding: 0; cursor: pointer;
             border-radius: inherit; z-index: 1; }
  .stretch:focus-visible { outline: 2px solid #6fb1e0; outline-offset: 2px; }
  /* HP bars: current HP, then temporary HP in blue, both over max + temp */
  .bar { height: 8px; border-radius: 4px; background: rgba(255, 255, 255, 0.08); overflow: hidden; display: flex; margin: 8px 0 4px; }
  .bar.thin { height: 4px; margin: 4px 0 0; }
  .bar span { display: block; height: 100%; }
  .bar .hp { background: #2e9e5b; }
  .bar .hp.low { background: #d39b2a; }
  .bar .hp.crit { background: #d0473f; }
  .bar .temp { background: #6fb1e0; }
  .ac { margin-left: auto; white-space: nowrap; font-size: 12px; font-weight: 700; padding: 2px 8px; border-radius: 6px; background: rgba(255, 255, 255, 0.08); }
  .tempchip { font-size: 11px; font-weight: 600; color: #9fd0f2; background: rgba(111, 177, 224, 0.14); border-radius: 5px; padding: 1px 6px; }
  /* The party strip */
  #party { display: none; margin-top: 18px; }
  body.party #party { display: block; }
  #strip { position: relative; display: flex; gap: 12px; overflow-x: auto; padding: 2px 2px 12px; scroll-padding: 8px; }
  .pcard { position: relative; flex: none; width: 300px; padding: 14px; box-sizing: border-box; border-radius: 14px;
           background: rgba(255, 255, 255, 0.035); border: 1px solid rgba(255, 255, 255, 0.08); }
  .pcard:hover { border-color: rgba(255, 255, 255, 0.2); }
  .pcard.on { border-color: #6fb1e0; box-shadow: 0 0 0 1px #6fb1e0; background: rgba(111, 177, 224, 0.07); }
  .pcard header { display: flex; align-items: center; gap: 10px; }
  .pcard h3 { margin: 0; font-size: 16px; }
  .pcard .hpline { font-size: 12px; color: @MUTED@; }
  .pcard .hpline p { margin: 0; display: inline; }
  .parts { margin: 8px 0 0; display: grid; gap: 6px; font-size: 12px; }
  .parts .pl { color: @MUTED@; font-size: 11px; text-transform: uppercase; letter-spacing: 0.06em; }
  .parts .items { display: flex; flex-wrap: wrap; gap: 4px 8px; align-items: center; }
  .pipgroup { display: inline-flex; align-items: center; gap: 4px; }
  .pips { letter-spacing: 1px; color: #6fb1e0; }
  .pips .used { color: rgba(255, 255, 255, 0.2); }
  .chip { background: rgba(255, 255, 255, 0.07); border-radius: 6px; padding: 2px 7px; }
  .pcard dl { margin: 10px 0 0; display: grid; grid-template-columns: max-content minmax(0, 1fr); gap: 3px 10px; font-size: 12px; }
  .pcard dt { color: @MUTED@; }
  .pcard dd { margin: 0; overflow-wrap: anywhere; }
  .pcard dd p, .pcard dd ul { margin: 0; }
  /* The combat sheet, under the strip and on the Sheets tab. It sizes itself by its own width, not the window's. */
  #sheet { margin-top: 14px; }
  #sheets .sheet { display: none; }
  #sheets .sheet.on { display: block; }
  .sheet { container-type: inline-size; max-width: 1200px; box-sizing: border-box; padding: 22px 26px; border-radius: 14px; background: #1d2126;
           color: #f1f4f7; font: 16px/1.45 "Segoe UI", Inter, "Noto Sans", sans-serif; overflow-wrap: anywhere; }
  .sheet header { display: flex; flex-wrap: wrap; align-items: baseline; gap: 2px 14px; }
  .sheet h1 { margin: 0; font-size: 28px; line-height: 1.2; }
  .sheet header span { color: #b3bdc7; font-size: 17px; }
  .sheet .state { margin: 10px 0 0; padding: 8px 14px; border-radius: 10px; background: rgba(211, 155, 42, 0.16); color: #ffe2a8; }
  .sheet .top { display: grid; grid-template-columns: repeat(auto-fit, minmax(118px, 1fr)); gap: 10px; margin: 14px 0 10px; }
  .sheet .top > div { background: #2a3037; border-radius: 10px; padding: 10px 14px; }
  .sheet .top .hpbox { grid-column: span 2; }
  .sheet .top span.tl, .sheet .abil span { display: block; font-size: 13px; color: #b3bdc7; font-weight: 600; }
  .sheet .top b { font-size: 24px; line-height: 1.25; }
  .sheet .top b.long { font-size: 17px; }
  .sheet .top .tempchip { font-size: 14px; margin-left: 8px; }
  .sheet .top .bar { height: 10px; border-radius: 5px; margin: 6px 0 0; }
  .sheet .abil { display: grid; grid-template-columns: repeat(6, minmax(0, 1fr)); gap: 10px; margin-bottom: 8px; }
  .sheet .abil div { border: 1px solid #3a424b; border-radius: 10px; padding: 6px 12px; display: flex; flex-wrap: wrap; align-items: baseline; gap: 0 9px; }
  .sheet .abil b { font-size: 20px; }
  .sheet .abil small { margin-left: auto; font-size: 15px; color: #b3bdc7; white-space: nowrap; }
  .sheet .abil .better { border-color: #6fb1e0; }
  .sheet .abil .better small { color: #9fd0f2; font-weight: 700; }
  .sheet .facts { margin: 0; padding: 0; list-style: none; display: flex; flex-wrap: wrap; gap: 2px 0; color: #d5dce3; }
  .sheet .facts li:not(:last-child)::after { content: "·"; margin: 0 10px; color: #77818b; }
  .sheet .facts strong { color: #fff; }
  .sheet h2 { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 14px; font-size: 19px; margin: 22px 0 6px; color: #9fd0f2;
              border-bottom: 2px solid #3a424b; padding-bottom: 4px; }
  .sheet table { border-collapse: collapse; width: 100%; }
  .sheet td, .sheet th { text-align: left; padding: 8px 14px 8px 0; border-bottom: 1px solid #31383f; vertical-align: top; }
  .sheet th { font-size: 13px; color: #b3bdc7; padding: 4px 14px 4px 0; }
  .sheet tr:last-child td { border-bottom: 0; }
  .sheet td:last-child, .sheet th:last-child { padding-right: 0; }
  .sheet .n { font-weight: 700; }
  .sheet .n .pips { margin-left: 8px; }
  .sheet .r, .sheet .d { font-weight: 700; }
  .sheet .r { color: #ffd479; }
  .sheet .t { color: #c6ced6; }
  .sheet .spells .n, .sheet .rows .n, .sheet .rows .r { white-space: nowrap; }
  .sheet .spells .c { white-space: nowrap; }
  .sheet .spells .c .pips { flex-wrap: nowrap; }
  .sheet .spells td:last-child, .sheet .rows td:last-child { width: 80%; }
  .sheet .rows td:last-child { width: 62%; }
  .sheet .cols { columns: 2; column-gap: 36px; }
  .sheet .cols section { break-inside: avoid; overflow: hidden; }
  .sheet .ab { margin: 10px 0 14px; }
  .sheet .ab .h { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; font-size: 17px; }
  .sheet .ab p { margin: 2px 0 0; color: #d5dce3; }
  .sheet .ab p b { color: #fff; }
  .sheet .list { margin: 10px 0 14px; padding-left: 20px; }
  .sheet .list li { margin: 3px 0; }
  .sheet .pips { display: inline-flex; flex-wrap: wrap; gap: 5px; vertical-align: -2px; letter-spacing: 0; }
  .sheet .pips i { width: 15px; height: 15px; border-radius: 4px; background: #6fb1e0; display: block; box-sizing: border-box; }
  .sheet .pips i.u { background: none; border: 2px solid #59636d; }
  .sheet .count { color: #9fd0f2; font-weight: 700; }
  .sheet .wait { margin: 18px 0 0; color: #b3bdc7; }
  @container (max-width: 760px) {
    .sheet .abil { grid-template-columns: repeat(3, minmax(0, 1fr)); }
    .sheet .cols { columns: 1; }
    .sheet table, .sheet tbody { display: block; }
    .sheet tr { display: flex; flex-wrap: wrap; gap: 0 14px; padding: 8px 0; border-bottom: 1px solid #31383f; }
    .sheet tr:last-child { border-bottom: 0; }
    .sheet tr.head { display: none; }
    .sheet .spells .c .pips { flex-wrap: wrap; }
    .sheet td, .sheet .rows td:last-child, .sheet .spells td:last-child { border: 0; padding: 0; width: auto; }
    .sheet td:empty { display: none; }
    .sheet .attacks .n, .sheet .attacks .t, .sheet .rows td:last-child, .sheet .spells td:last-child { flex-basis: 100%; }
  }
  .chips { display: flex; flex-wrap: wrap; gap: 6px; margin: 0 0 14px; }
  .chips button { background: rgba(255, 255, 255, 0.05); border: 1px solid rgba(255, 255, 255, 0.1); color: @MUTED@;
                  font: 13px @FONT@; padding: 5px 12px; border-radius: 999px; cursor: pointer; }
  .chips button.on { color: @INK@; border-color: rgba(255, 255, 255, 0.35); background: rgba(255, 255, 255, 0.1); }
</style>
</head>
<body data-tab="map">
<nav id="tabs"><button data-tab="map" class="on">Map</button><button data-tab="sheets">Sheets</button><span class="asof"></span></nav>
<div id="maptab">
  <section id="scene"><h1 id="title"></h1><p id="notes"></p><button id="more">More</button></section>
  <div id="cols">
    <aside id="key" class="box2"><h2 class="label">Key</h2><ul></ul></aside>
    <section id="mapcard" class="box2">
      <div id="mapgrid"><div class="edge top"></div><div class="edge left"></div><div id="map">Waiting for the first map…</div><div class="edge right"></div><div class="edge bottom"></div></div>
      <div id="foot"></div>
      <p id="outside"></p>
    </section>
    <aside id="side"><div id="detail" class="box2"></div><div class="lists box2"><h2 class="label" id="rowsTitle">On the map</h2><ul id="rows"></ul></div></aside>
  </div>
  <section id="party"><h2 class="label">Party</h2><div id="strip" data-strip></div><div id="sheet"></div></section>
</div>
<div id="sheets"></div>
<div id="stamp"></div>
<script>
  // live-data.js and live-party.js are rewritten each time DMC redraws. Pages opened from disk cannot fetch files, so
  // each is loaded as a script that calls dmcMap() or dmcParty(). Every text in them is escaped HTML.
  var shown = null, partyShown = null; // the stamps shown
  var mapData = null, party = null;    // the data last shown
  var ids = [];                        // the map's token ids as plain text, in the file's order
  var tokenMember = {}, memberToken = {}; // the links between a token's id and a card's index
  var pick = { token: null, member: null, name: null }; // the selection: a token id, a card index and that card's name
  var picked = false;                  // whether the player has picked anything; until then the list's top row is
  var auto = null;                     // the card picked for the player, so a redraw that keeps it leaves the strip alone
  var sheetShown = null;               // the name of the member whose sheet is picked on the Sheets tab
  var PAGE = '@VERSION@';              // this page's version; a data file for another one means dmc was updated
  var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  function el(id) { return document.getElementById(id); }
  function plain(html) { var d = document.createElement('div'); d.innerHTML = html; return d.textContent; }

  // Whether a data file is for another version of the page. It reloads the page then, once for each version: the address
  // remembers all it has tried (the two files may name different ones), so a page that could not be replaced never reloads for ever.
  function otherVersion(data) {
    if (data.page === PAGE) return false;
    var tried = location.hash.slice(2).split(',').filter(Boolean);
    if (data.page && tried.indexOf(data.page) < 0) {
      location.hash = 'v' + tried.concat(data.page).join(',');
      location.reload();
    }
    return true;
  }

  function dmcMap(data) {
    if (data.stamp === shown) return;
    otherVersion(data); // a map from another version still shows until the page is replaced
    var first = shown === null;
    shown = data.stamp;
    mapData = data;
    var map = el('map');
    map.innerHTML = data.svg;
    var svg = map.querySelector('svg');
    var m = data.map;
    document.body.classList.toggle('lists', !!m);
    if (svg && m && svg.getAttribute('data-grid')) { // crop the picture to its grid: the page lists the rest itself
      svg.setAttribute('viewBox', svg.getAttribute('data-grid'));
      svg.removeAttribute('width');
      svg.removeAttribute('height');
      svg.classList.add('cropped');
    }
    el('title').textContent = data.title;
    document.title = data.title + ' · DMC map';
    ids = m ? m.tokens.map(function (t) { return plain(t.id); }) : [];
    drawScene(m);
    link();
    drawRows();
    drawCards();
    apply(first);
    var stamp = el('stamp');
    stamp.textContent = 'updated ' + data.time;
    if (!first) {
      stamp.className = 'fresh';
      setTimeout(function () { stamp.className = ''; }, 400);
    }
  }

  // The notes, the edge captions, the scale and compass, the creatures outside the view, and the key.
  function drawScene(m) {
    var notes = el('notes');
    notes.innerHTML = m ? m.notes : '';
    notes.className = '';
    el('more').style.display = notes.scrollHeight > notes.clientHeight + 1 ? 'inline' : 'none';
    el('more').textContent = 'More';
    ['top', 'left', 'right', 'bottom'].forEach(function (side) {
      document.querySelector('.edge.' + side).innerHTML = m && m.edges[side] ? m.edges[side] : '';
    });
    var foot = '';
    if (m) {
      foot = '<span id="scale">' + m.scale + '</span>';
      if (m.north !== null) foot += '<span id="north" title="North"><svg viewBox="-9 -17 18 28" style="transform: rotate(' + m.north + 'deg)"><path d="M0 -15 L7 9 L0 4 L-7 9 Z"/></svg> N</span>';
    }
    el('foot').innerHTML = foot;
    var outside = m ? m.tokens.filter(function (t) { return !t.drawn; }) : [];
    el('outside').innerHTML = outside.length ? 'Not drawn, outside the view: ' + outside.map(function (t) { return t.id + ' ' + t.name + ' (' + t.cell + ')'; }).join(', ') : '';
    var key = document.querySelector('#key ul');
    key.innerHTML = m && m.key.length ? m.key.map(function (k) { return '<li>' + k.swatch + '<span>' + k.name + '</span></li>'; }).join('')
                                      : '<li class="empty">Plain floor only.</li>';
  }
  el('more').addEventListener('click', function () {
    var open = el('notes').classList.toggle('open');
    el('more').textContent = open ? 'Less' : 'More';
  });

  // A word list of a name: lower case, quotes dropped, split at anything that is not a letter or a digit.
  function words(html) {
    return plain(html).toLowerCase().replace(/["'\u2018\u2019\u201c\u201d]/g, '').split(/[^\p{L}\p{N}]+/u).filter(Boolean);
  }
  // Link each PC or party token to the one card whose block name, sheet title or sheet file name is its name, or holds its name as
  // whole words; the PC's token to the one PC's card when its name matches none. Two matches or none: no link.
  function link() {
    tokenMember = {};
    memberToken = {};
    if (!mapData || !mapData.map || !party) return;
    mapData.map.tokens.forEach(function (t, i) {
      if (t.kind !== 'pc' && t.kind !== 'party') return; // an enemy or a bystander never takes a member's card
      var name = ' ' + words(t.name.replace(/\s*\d+\s*\/\s*\d+\s*$/, '')).join(' ') + ' '; // a token may be named with its HP, "Bram 30/30"
      if (name.trim() === '') return;
      var found = [];
      party.party.forEach(function (member, n) {
        if (member.names.some(function (x) { return (' ' + words(x).join(' ') + ' ').indexOf(name) >= 0; })) found.push(n);
      });
      if (found.length === 0 && t.kind === 'pc') {
        party.party.forEach(function (member, n) { if (member.pc) found.push(n); });
      }
      if (found.length === 1 && !(found[0] in memberToken)) {
        tokenMember[ids[i]] = found[0];
        memberToken[found[0]] = ids[i];
      }
    });
  }
  function tokenOf(id) { var i = ids.indexOf(id); return i >= 0 ? mapData.map.tokens[i] : null; }
  function memberOf(token) { return token in tokenMember ? party.party[tokenMember[token]] : null; }

  // An HP bar: current HP coloured by how much is left of the max, then temporary HP in blue, both over max + temp.
  function hpBar(hp, thin) {
    if (!hp || hp[1] <= 0) return '';
    var max = hp[1], temp = Math.max(0, hp[2] || 0), now = Math.max(0, Math.min(hp[0], max)), total = max + temp;
    var left = now / max;
    return '<div class="bar' + (thin ? ' thin' : '') + '"><span class="hp' + (left <= 0.25 ? ' crit' : left <= 0.5 ? ' low' : '')
         + '" style="width:' + (now / total * 100) + '%"></span><span class="temp" style="width:' + (temp / total * 100) + '%"></span></div>';
  }

  // A member's HP as text: current and max, or the field as written when it does not start with them.
  function hpLine(member) {
    return member.hp ? 'HP ' + member.hp[0] + ' / ' + member.hp[1] : member.hpText || (member.maxHp !== null ? 'HP – / ' + member.maxHp : 'HP not recorded');
  }

  // The creatures, in turn order during a fight (the current turn marked), then the rest; one row each.
  function drawRows() {
    var rows = el('rows');
    if (!mapData || !mapData.map) { rows.innerHTML = ''; return; }
    var m = mapData.map;
    var turn = m.turn.map(plain);
    var order = turn.filter(function (id) { return ids.indexOf(id) >= 0; });
    var rest = ids.filter(function (id) { return order.indexOf(id) < 0; });
    el('rowsTitle').textContent = order.length ? 'Turn order' : 'On the map';
    var html = '';
    function row(id, place) {
      var t = tokenOf(id), member = memberOf(id), now = order.length && m.current !== null && plain(m.current) === id;
      return '<li data-token="' + t.id + '" class="' + (t.down ? 'down ' : '') + (now ? 'now' : '') + '">'
           + '<button class="stretch" aria-label="Select ' + t.name + '"></button>'
           + '<span class="dot" style="background:' + t.color + '">' + t.id + '</span>'
           + '<span class="who"><b>' + (place ? place + '. ' : '') + t.name + '</b><small>' + t.line + (t.badge ? '  ·  in the cell\'s +N on the map' : '') + '</small>'
           + (member ? hpBar(member.hp, true) : '') + '</span>' + (now ? '<span class="tag">TURN</span>' : '') + '</li>';
    }
    order.forEach(function (id, i) { html += row(id, i + 1); });
    if (order.length && rest.length) html += '<li class="sub">Also on the map</li>';
    rest.forEach(function (id) { html += row(id, 0); });
    rows.innerHTML = html || '<li class="empty">No creatures on this map.</li>';
  }
  el('rows').addEventListener('click', function (e) {
    var li = e.target.closest('li[data-token]');
    if (li) chooseToken(li.getAttribute('data-token'));
  });
  el('map').addEventListener('click', function (e) {
    var g = e.target.closest('g[data-token]');
    if (g) chooseToken(g.getAttribute('data-token'));
  });
  function chooseToken(id) {
    var member = id in tokenMember ? tokenMember[id] : null;
    choose(id, member);
  }
  function choose(token, member) {
    pick = { token: token, member: member, name: member === null ? null : plain(party.party[member].name) };
    picked = true;
    apply(true);
  }

  // The party's cards: HP, spell slots and class resources as pips and chips, then the state of the fight's other fields.
  function drawCards() {
    var strip = el('strip');
    if (!party) return;
    var keep = strip.scrollLeft;
    var html = '';
    party.party.forEach(function (member, n) {
      var token = n in memberToken ? tokenOf(memberToken[n]) : null;
      var rows = member.fields.map(function (f) { return '<dt>' + f[0] + '</dt><dd>' + f[1] + '</dd>'; }).join('');
      var parts = member.parts.map(function (p) {
        return '<div><span class="pl">' + p.field + '</span><div class="items">' + p.items.map(function (item) {
          if (item.max === null) return '<span class="chip">' + item.text + '</span>';
          var pips = '';
          for (var i = 0; i < item.max; i++) pips += i < item.left ? '●' : '<span class="used">●</span>';
          return '<span class="pipgroup" title="' + item.left + ' of ' + item.max + '"><span>' + item.text + '</span><span class="pips">' + pips + '</span></span>';
        }).join('') + '</div></div>';
      }).join('');
      var temp = member.hp && member.hp[2] > 0 ? ' <span class="tempchip">+' + member.hp[2] + ' temp</span>' : '';
      html += '<article class="pcard" data-member="' + n + '"><button class="stretch" aria-label="Select ' + member.name + '"></button>'
            + '<header><span class="dot" style="background:' + (token ? token.color : '#2e9e5b') + '">' + (token ? token.id : '') + '</span>'
            + '<h3>' + member.name + '</h3>' + temp + (member.ac !== null ? '<span class="ac">AC ' + member.ac + '</span>' : '') + '</header>'
            + hpBar(member.hp) + '<div class="hpline">' + hpLine(member) + '</div>'
            + (parts ? '<div class="parts">' + parts + '</div>' : '')
            + (rows ? '<dl>' + rows + '</dl>' : '') + '</article>';
    });
    strip.innerHTML = html || '<p class="empty">No one is recorded under Party status yet.</p>';
    strip.scrollLeft = keep;
  }
  el('strip').addEventListener('click', function (e) {
    var card = e.target.closest('.pcard');
    if (!card) return;
    var n = Number(card.getAttribute('data-member'));
    choose(n in memberToken ? memberToken[n] : null, n);
  });

  // Scroll the strip just enough to show the card whole, never the page.
  function reveal(card) {
    var strip = el('strip');
    var s = strip.getBoundingClientRect(), c = card.getBoundingClientRect(), d = 0;
    if (c.left < s.left) d = c.left - s.left - 8;
    else if (c.right > s.right) d = Math.min(c.right - s.right + 8, c.left - s.left - 8);
    if (d !== 0) strip.scrollTo({ left: strip.scrollLeft + d, behavior: reduce ? 'auto' : 'smooth' });
  }

  // Show the selection everywhere. Until the player picks, it is the list's top row (in a fight, the highest
  // initiative), or the first card on a map with no creatures. A redraw keeps the selection by id and name.
  function apply(moved) {
    var tokens = mapData && mapData.map ? ids : [];
    if (pick.member !== null && party) { // the card may have moved: find it again by its name
      var again = -1;
      party.party.forEach(function (member, n) { if (again < 0 && plain(member.name) === pick.name) again = n; });
      pick.member = again >= 0 ? again : null;
    }
    if (pick.token !== null && tokens.indexOf(pick.token) < 0) pick.token = null;
    if (pick.token !== null && pick.member === null && pick.token in tokenMember) pick.member = tokenMember[pick.token];
    if (pick.member !== null && pick.token === null && pick.member in memberToken) pick.token = memberToken[pick.member];
    if (!picked || (pick.token === null && pick.member === null)) {
      var top = document.querySelector('#rows li[data-token]');
      if (top) {
        var id = top.getAttribute('data-token');
        pick = { token: id, member: id in tokenMember ? tokenMember[id] : null, name: null };
      } else if (party && party.party.length) {
        pick = { token: null, member: 0, name: null };
      }
      var now = String(pick.member);
      if (now !== auto) moved = true; // only a new automatically picked card scrolls the strip, never a redraw that keeps it
      auto = now;
    }
    if (pick.member !== null && party) pick.name = plain(party.party[pick.member].name);
    document.querySelectorAll('#map g[data-token]').forEach(function (g) { g.classList.toggle('sel', g.getAttribute('data-token') === pick.token); });
    document.querySelectorAll('#rows li[data-token]').forEach(function (li) { li.classList.toggle('on', li.getAttribute('data-token') === pick.token); });
    var chosen = null;
    document.querySelectorAll('#strip .pcard').forEach(function (card) {
      var on = Number(card.getAttribute('data-member')) === pick.member;
      card.classList.toggle('on', on);
      if (on) chosen = card;
    });
    drawDetail();
    drawSheet();
    if (chosen && moved) {
      reveal(chosen);
      setTimeout(function () { reveal(chosen); }, 80); // once more after the layout settles
    }
  }

  // The detail card over the list: the selected creature, and its card's HP, AC and conditions when it has one.
  function drawDetail() {
    var detail = el('detail');
    var t = pick.token !== null ? tokenOf(pick.token) : null;
    var member = pick.member !== null && party ? party.party[pick.member] : null;
    if (!t && !member) { detail.innerHTML = ''; return; }
    var kinds = { pc: 'Player character', party: 'Party', enemy: 'Enemy', neutral: 'Neutral' };
    var html = '<header><span class="dot big" style="background:' + (t ? t.color : '#2e9e5b') + '">' + (t ? t.id : '') + '</span><div><h3>'
             + (t ? t.name : member.name) + '</h3><small>' + (t ? kinds[t.kind] + ' · ' + t.cell : 'Not on the map') + '</small></div>'
             + (member && member.ac !== null ? '<span class="ac">AC ' + member.ac + '</span>' : '') + '</header>';
    if (t && t.line !== t.cell) html += '<p>' + t.line + '</p>';
    if (member) {
      html += hpBar(member.hp) + '<div class="fl">' + hpLine(member) + '</div>';
      member.fields.forEach(function (f) {
        if (f[0] === 'Conditions' || f[0] === 'Concentrating on') html += '<div class="fl"><span class="muted">' + f[0] + ':</span> ' + f[1] + '</div>';
      });
    }
    detail.innerHTML = html;
  }

  // A count: squares, the used ones hollow; a count too long for squares as its numbers; nothing for none.
  function pips(count) {
    if (count === null) return '';
    if (typeof count === 'string') return '<span class="count">' + count + '</span>';
    var html = '';
    for (var i = 0; i < count[1]; i++) html += i < count[0] ? '<i></i>' : '<i class="u"></i>';
    return '<span class="pips" role="img" title="' + count[0] + ' of ' + count[1] + ' left" aria-label="' + count[0] + ' of ' + count[1] + ' left">' + html + '</span>';
  }

  // One member's combat sheet, the same layout for everyone: dmc decides what goes where, and this only draws it.
  function sheetHtml(member) {
    var s = member.sheet, max = member.hp ? member.hp[1] : member.maxHp;
    function cells(row, classes) { return '<tr>' + row.map(function (c, i) { return '<td class="' + classes[i] + '">' + c + '</td>'; }).join('') + '</tr>'; }
    function tile(t) { return '<div class="tile"><span class="tl">' + t[0] + '</span><b' + (plain(t[1]).length > 9 ? ' class="long"' : '') + '>' + t[1] + '</b></div>'; }
    function block(title, count, body) { return '<section><h2>' + title + pips(count) + '</h2>' + body + '</section>'; }
    var html = '<section class="sheet" data-name="' + member.name.replace(/<[^>]*>/g, '').replace(/"/g, '&quot;') + '"><header><h1>' + member.name + '</h1><span>' + s['class'] + '</span></header>'
      + (s.state.length ? '<p class="state">' + s.state.map(function (x) { return '<b>' + x[0] + ':</b> ' + x[1]; }).join(' &nbsp;·&nbsp; ') + '</p>' : '')
      + '<div class="top"><div class="hpbox"><span class="tl">Hit points</span><b>' + (member.hp ? member.hp[0] : '–') + ' / ' + (max === null ? '–' : max) + '</b>'
      + (member.hp && member.hp[2] > 0 ? '<span class="tempchip">+' + member.hp[2] + ' temp</span>' : '') + hpBar(member.hp) + '</div>'
      + (s.written ? s.tiles.map(tile).join('') : '') + '</div>';
    if (s.written) {
      html += '<div class="abil">' + s.abilities.map(function (a) {
        return '<div' + (a[3] ? ' class="better"' : '') + '><span>' + a[0] + '</span><b>' + a[1] + '</b><small>save ' + a[2] + '</small></div>';
      }).join('') + '</div>';
      if (s.facts.length) html += '<ul class="facts">' + s.facts.map(function (f) { return '<li><span>' + f + '</span></li>'; }).join('') + '</ul>';
      if (s.attacks.length) html += block('Attacks', null, '<table class="attacks"><tr class="head"><th>Attack</th><th>Roll</th><th>Damage</th><th>Range</th><th></th></tr>'
        + s.attacks.map(function (a) { return cells([a[0] + pips(a[5]), a[1], a[2], a[3], a[4]], ['n', 'r', 'd', '', 't']); }).join('') + '</table>');
      if (s.spells.length) html += block('Spell slots and spells', null, '<table class="spells">'
        + s.spells.map(function (x) { return cells([x[0], pips(x[1]), x[2]], ['n', 'c', '']); }).join('') + '</table>');
      html += s.sections.filter(function (x) { return x.rows; }).map(function (x) {
        return block(x.title, x.count, '<table class="rows">' + x.rows.map(function (row) { return cells(row, ['n', 'r', '']); }).join('') + '</table>');
      }).join('');
    }
    var cols = s.written ? s.sections.filter(function (x) { return x.blocks; }).map(function (x) {
      return block(x.title, x.count, x.blocks.map(function (b) {
        return '<div class="ab"><div class="h"><b>' + b[0] + '</b>' + pips(b[1]) + '</div>' + b[2].map(function (line) {
          return '<p>' + (line[0] ? '<b>' + line[0] + ':</b> ' : '') + line[1] + '</p>';
        }).join('') + '</div>';
      }).join(''));
    }).join('') : '';
    if (s.others.length) cols += block(s.written ? 'Other resources' : 'Resources', null, s.others.map(function (o) {
      return '<div class="ab"><div class="h"><b>' + o[0] + '</b>' + pips(o[1]) + '</div></div>';
    }).join(''));
    if (s.written && s.items.length) cols += block('Items', null, '<ul class="list">' + s.items.map(function (i) { return '<li>' + i + '</li>'; }).join('') + '</ul>');
    if (cols) html += '<div class="cols">' + cols + '</div>';
    if (!s.written) html += '<p class="wait">The rest is being written.</p>';
    return html + '</section>';
  }

  // The selected member's sheet, under the cards.
  function drawSheet() {
    var member = party && pick.member !== null ? party.party[pick.member] : null;
    el('sheet').innerHTML = !party ? '' : member ? sheetHtml(member) : '<p class="empty">Pick a party member to see their sheet.</p>';
  }

  // The tabs.
  function showTab(tab) {
    document.body.setAttribute('data-tab', tab);
    document.querySelectorAll('#tabs button').forEach(function (b) { b.className = b.getAttribute('data-tab') === tab ? 'on' : ''; });
  }
  document.querySelectorAll('#tabs button').forEach(function (b) {
    b.addEventListener('click', function () { showTab(b.getAttribute('data-tab')); });
  });

  // live-party.js: the party's cards and sheets, built by dmc from game-state.md and the records. Its first call shows
  // the tabs, the strip and the sheet; a new stamp redraws them, keeping the selection and each place.
  function dmcParty(data) {
    if (data.stamp === partyShown || otherVersion(data)) return; // another version's data has another shape
    var first = partyShown === null;
    partyShown = data.stamp;
    party = data;
    if (first) {
      document.body.classList.add('party');
      el('tabs').style.display = 'flex';
    }
    document.querySelector('#tabs .asof').innerHTML = data.asOf;
    link();
    drawRows();
    drawCards();
    apply(first);
    var sheets = el('sheets');
    var keep = window.scrollY;
    var names = data.party.map(function (m) { return plain(m.name); });
    if (names.indexOf(sheetShown) < 0) sheetShown = names[0] || null;
    sheets.innerHTML = data.party.length ? '<div class="chips"></div>' + data.party.map(sheetHtml).join('') : '<p class="empty">No party sheet to show yet.</p>';
    names.forEach(function (name) {
      var b = document.createElement('button');
      b.textContent = name;
      b.addEventListener('click', function () { sheetShown = name; pickSheet(); });
      sheets.querySelector('.chips').appendChild(b);
    });
    pickSheet();
    window.scrollTo(window.scrollX, keep);
  }
  // Show the sheet picked on the Sheets tab and mark its chip.
  function pickSheet() {
    var sheets = el('sheets');
    sheets.querySelectorAll('section.sheet').forEach(function (s) {
      s.classList.toggle('on', s.querySelector('h1').textContent === sheetShown);
    });
    sheets.querySelectorAll('.chips button').forEach(function (b) { b.className = b.textContent === sheetShown ? 'on' : ''; });
  }
  function load(file) {
    var tag = document.createElement('script');
    tag.src = file + '?' + Date.now();
    tag.onload = tag.onerror = function () { tag.remove(); };
    document.head.appendChild(tag);
  }
  function poll() {
    load('live-data.js');
    load('live-party.js');
  }
  poll();
  setInterval(poll, 2000);
</script>
</body>
</html>

""";
}
