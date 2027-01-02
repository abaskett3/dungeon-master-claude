using System.Text;

namespace Dmc.Maps;

/// <summary>
/// The two files the player's browser tab is made of: <c>live.html</c>, the same every time, and
/// <c>live-data.js</c>, the current picture and what the page lists beside it. The page is a static file opened from
/// disk; it reloads the data file every 2 seconds, because a page opened from disk cannot fetch files. The page crops
/// the picture to its grid and shows the key, the creatures, the party's cards and the selected member's sheet around it
/// (plan 396); once <see cref="PartyPage.DataFile"/> loads, a tab bar adds the Sheets tab, the map staying the first.
/// </summary>
public static class MapPage
{
    /// <summary>The page. It never changes, so a tab left open keeps working across runs.</summary>
    public static string Html { get; } = Shell
        .Replace("\r\n", "\n") // a checkout with CRLF line endings makes the literal below CRLF too
        .Replace("@BG@", SvgDrawing.PageBg).Replace("@INK@", SvgDrawing.Ink)
        .Replace("@MUTED@", SvgDrawing.Muted).Replace("@FONT@", SvgDrawing.Font);

    /// <summary>
    /// The data file: one <c>dmcMap({...});</c> call with the stamp, the clock time, the title, the picture and, under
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
    /// The page before <see cref="Html"/> fills in its colours and font: the <c>@BG@</c>, <c>@INK@</c>, <c>@MUTED@</c> and
    /// <c>@FONT@</c> markers stand for the values in <see cref="SvgDrawing"/>. Its layout (plan 396): the scene's title and
    /// notes; three columns, the key, the picture cropped to its grid (<c>data-grid</c>) with the edge captions, scale and
    /// compass around it, and the creatures with a detail card; under them the party's cards in a strip that scrolls
    /// sideways, and the selected member's sheet. Clicking a creature on the map, its row or a card selects it in all three.
    /// The Sheets tab shows every sheet. The strip, the sheet and the tabs show once <see cref="PartyPage.DataFile"/>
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
  /* The box keeps the grid's shape (--shape, width over height) at any height limit: in a wider box the browser would
     paint the rest of the picture, its own key and list, beside the grid (plan 406). */
  #map svg.cropped { --tall: 74vh; width: 100%; max-width: min(100%, calc(var(--tall) * var(--shape)));
                     max-height: var(--tall); background: @BG@; border-radius: 8px; }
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
  .ac { margin-left: auto; font-size: 12px; font-weight: 700; padding: 2px 8px; border-radius: 6px; background: rgba(255, 255, 255, 0.08); }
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
  .pcard details { position: relative; z-index: 2; margin-top: 8px; font-size: 12px; }
  .pcard summary { cursor: pointer; color: #9fd0f2; }
  .pcard details h4 { margin: 6px 0 2px; font-size: 12px; color: @MUTED@; }
  .pcard details ul { margin: 0; padding-left: 16px; }
  .pcard details p { margin: 0; }
  /* The sheet under the strip, and the Sheets tab */
  #sheet { margin-top: 14px; }
  .tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 10px; margin: 0 0 12px; max-width: 1100px; }
  .tile { padding: 10px 12px; text-align: center; border-radius: 12px; background: rgba(255, 255, 255, 0.035); border: 1px solid rgba(255, 255, 255, 0.08); }
  .tile .tl { display: block; font-size: 10px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: @MUTED@; }
  .tile b { display: block; font-size: 22px; margin: 2px 0; }
  .tile small { display: block; font-size: 11px; line-height: 1.35; }
  .tile p { margin: 4px 0 0; font-size: 12px; text-align: left; }
  .sheets .sheet { max-width: 1100px; }
  #sheets .sheet { display: none; }
  #sheets .sheet.on { display: block; }
  .sheets header h1 { margin: 0; font-size: 22px; font-weight: 600; }
  .sheets .kind, .sheets .asof { margin: 2px 0; color: @MUTED@; font-size: 12px; }
  .sheets .folded { margin: 8px 0 0; color: @MUTED@; font-size: 12px; }
  .sheets .panel { margin-top: 16px; }
  .sheets h2 { font-size: 12px; margin: 0 0 6px; text-transform: uppercase; letter-spacing: 0.08em; color: @MUTED@; }
  .sheets .boxes { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 8px; }
  .sheets .box { background: rgba(255, 255, 255, 0.04); border: 1px solid rgba(255, 255, 255, 0.08); border-radius: 10px;
                 padding: 8px 10px; min-width: 0; overflow-wrap: anywhere; font-size: 13px; }
  .sheets .box.wide { grid-column: 1 / -1; }
  .sheets h3 { margin: 0 0 4px; font-size: 10px; text-transform: uppercase; letter-spacing: 0.06em; color: @MUTED@; }
  .sheets h4 { margin: 6px 0 2px; font-size: 13px; }
  .sheets .v p { margin: 0 0 3px; }
  .sheets .v ul { margin: 0; padding-left: 16px; }
  .sheets table { width: 100%; border-collapse: collapse; font-size: 12px; }
  .sheets th, .sheets td { border-bottom: 1px solid rgba(255, 255, 255, 0.08); padding: 2px 6px; text-align: left; vertical-align: top; }
  .sheets th { font-size: 10px; text-transform: uppercase; color: @MUTED@; }
  .sheets .ab { color: @MUTED@; font-size: 11px; }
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
  <section id="party"><h2 class="label">Party</h2><div id="strip" data-strip></div><div id="sheet" class="sheets"></div></section>
</div>
<div id="sheets" class="sheets"></div>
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
  var sheetShown = null;               // the title of the sheet picked on the Sheets tab
  var reduce = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  function el(id) { return document.getElementById(id); }
  function plain(html) { var d = document.createElement('div'); d.innerHTML = html; return d.textContent; }

  function dmcMap(data) {
    if (data.stamp === shown) return;
    var first = shown === null;
    shown = data.stamp;
    mapData = data;
    var map = el('map');
    map.innerHTML = data.svg;
    var svg = map.querySelector('svg');
    var m = data.map;
    document.body.classList.toggle('lists', !!m);
    if (svg && m && svg.getAttribute('data-grid')) { // crop the picture to its grid: the page lists the rest itself
      var box = svg.getAttribute('data-grid');
      svg.setAttribute('viewBox', box);
      svg.style.setProperty('--shape', box.split(' ')[2] / box.split(' ')[3]);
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
      var name = ' ' + words(t.name).join(' ') + ' ';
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

  // The party's cards: every field of the block, Spell slots left and Class resources as pips and chips, sub-items folded.
  function drawCards() {
    var strip = el('strip');
    if (!party) return;
    var keep = strip.scrollLeft;
    var html = '';
    party.party.forEach(function (member, n) {
      var token = n in memberToken ? tokenOf(memberToken[n]) : null;
      var hpField = null, rows = '', subs = '';
      var parted = member.parts.map(function (p) { return p.field; });
      member.fields.forEach(function (f) {
        if (f[0] === 'HP') hpField = f;
        else if (parted.indexOf(f[0]) < 0) rows += '<dt>' + f[0] + '</dt><dd>' + f[1] + '</dd>';
        if (f[2]) subs += '<h4>' + f[0] + '</h4>' + f[2];
      });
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
            + hpBar(member.hp) + (hpField ? '<div class="hpline">' + hpField[1] + '</div>' : '')
            + (parts ? '<div class="parts">' + parts + '</div>' : '')
            + (rows ? '<dl>' + rows + '</dl>' : '')
            + (subs ? '<details><summary>History and notes</summary>' + subs + '</details>' : '') + '</article>';
    });
    strip.innerHTML = html || '<p class="empty">No one is recorded under Party status yet.</p>';
    strip.scrollLeft = keep;
  }
  el('strip').addEventListener('click', function (e) {
    if (e.target.closest('details')) return; // History and notes opens without changing the selection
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
      html += hpBar(member.hp);
      member.fields.forEach(function (f) {
        if (f[0] === 'HP' || f[0] === 'Conditions' || f[0] === 'Concentrating on') html += '<div class="fl"><span class="muted">' + f[0] + ':</span> ' + f[1] + '</div>';
      });
    }
    detail.innerHTML = html;
  }

  // A sheet, with a note under its title when dmc found its layout wrong. Data from before plan 404 has no list of them.
  function sheetHtml(data, i) {
    if (!data.partial || data.partial.indexOf(i) < 0) return data.sheets[i];
    return data.sheets[i].replace('</header>', '</header><p class="note">Something may be missing here, because this sheet\'s layout needs a fix. '
         + 'Nothing is lost from the files: ask DMC to fix it.</p>');
  }

  // The selected member's sheet: its title, its stat tiles, then the sheet with its empty boxes folded into lines.
  function drawSheet() {
    var area = el('sheet');
    if (!party) { area.innerHTML = ''; return; }
    var member = pick.member !== null ? party.party[pick.member] : null;
    if (!member) { area.innerHTML = '<p class="empty">Pick a party member to see their sheet.</p>'; return; }
    if (member.failed) { area.innerHTML = '<p class="note">Not shown yet: ' + member.name + '. Nothing is lost from the files: ask DMC to fix the sheet\'s layout.</p>'; return; }
    if (member.sheet === null) { area.innerHTML = '<p class="empty">No sheet names ' + member.name + ' yet.</p>'; return; }
    var tiles = member.tiles.map(function (t) {
      return '<div class="tile"><span class="tl">' + t.label + '</span>'
           + (t.value !== null ? '<b>' + t.value + '</b>' + (t.rest ? '<small>' + t.rest + '</small>' : '') : '<p>' + t.rest + '</p>') + '</div>';
    }).join('');
    area.innerHTML = sheetHtml(party, member.sheet);
    fold(area);
    var header = area.querySelector('section.sheet > header');
    if (tiles && header) header.insertAdjacentHTML('afterend', '<div class="tiles">' + tiles + '</div>');
  }

  // Fold the boxes that hold only the page's own word ("none", "not recorded", "on the play card") into one line per
  // word under each sheet's title.
  function fold(root) {
    var words = { 'none': 'Not recorded', 'not recorded': 'Not recorded', 'on the play card': 'On the play card' };
    root.querySelectorAll('section.sheet').forEach(function (sheet) {
      var folded = {};
      sheet.querySelectorAll('.box').forEach(function (box) {
        var v = box.querySelector('.v');
        var only = v && v.children.length === 1 && v.firstElementChild.classList.contains('empty') ? v.textContent.trim() : '';
        if (only in words) {
          (folded[words[only]] = folded[words[only]] || []).push(box.querySelector('h3').textContent);
          box.remove();
        }
      });
      sheet.querySelectorAll('.panel').forEach(function (panel) { if (!panel.querySelector('.box')) panel.remove(); });
      var after = sheet.querySelector('header');
      Object.keys(folded).forEach(function (word) {
        var line = document.createElement('p');
        line.className = 'folded';
        line.textContent = word + ': ' + folded[word].join(', ') + '.';
        after.after(line);
        after = line;
      });
    });
  }

  // The tabs.
  function showTab(tab) {
    document.body.setAttribute('data-tab', tab);
    document.querySelectorAll('#tabs button').forEach(function (b) { b.className = b.getAttribute('data-tab') === tab ? 'on' : ''; });
  }
  document.querySelectorAll('#tabs button').forEach(function (b) {
    b.addEventListener('click', function () { showTab(b.getAttribute('data-tab')); });
  });

  // live-party.js: the party's cards and sheets, built by dmc from game-state.md and the sheets. Its first call shows
  // the tabs, the strip and the sheet; a new stamp redraws them, keeping the selection and each place.
  function dmcParty(data) {
    if (data.stamp === partyShown) return;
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
    var note = data.notShown.length ? '<p class="note">Not shown yet: ' + data.notShown.join(', ') + '. Nothing is lost from the files: ask DMC to fix the layout.</p>' : '';
    sheets.innerHTML = '<div class="chips"></div>' + data.sheets.map(function (s, i) { return sheetHtml(data, i); }).join('') + note;
    fold(sheets);
    var list = sheets.querySelectorAll('section.sheet');
    if (list.length === 0) sheets.querySelector('.chips').outerHTML = '<p class="empty">No party sheet to show yet.</p>';
    var titles = Array.prototype.map.call(list, function (s) { return s.querySelector('h1').textContent; });
    if (titles.indexOf(sheetShown) < 0) sheetShown = titles[0] || null;
    var chips = sheets.querySelector('.chips');
    titles.forEach(function (t) {
      var b = document.createElement('button');
      b.textContent = t;
      b.addEventListener('click', function () { sheetShown = t; pickSheet(); });
      if (chips) chips.appendChild(b);
    });
    pickSheet();
    window.scrollTo(window.scrollX, keep);
  }
  // Show the sheet picked on the Sheets tab and mark its chip.
  function pickSheet() {
    var sheets = el('sheets');
    sheets.querySelectorAll('section.sheet').forEach(function (s) {
      s.className = s.querySelector('h1').textContent === sheetShown ? 'sheet on' : 'sheet';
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
