using System.Text;

namespace Dmc.Maps;

/// <summary>
/// The two files the player's browser tab is made of: <c>live.html</c>, the same every time, and
/// <c>live-data.js</c>, the current picture. The page is a static file opened from disk; it reloads the data
/// file every 2 seconds, because a page opened from disk cannot fetch files. A panel taller than the map is shown in a
/// box of its own that scrolls, so it does not shrink the map (plan 379). Once <see cref="PartyPage.DataFile"/> loads, a
/// tab bar adds the Party and Sheets tabs, the map staying the first (plan 394).
/// </summary>
public static class MapPage
{
    /// <summary>The page. It never changes, so a tab left open keeps working across runs.</summary>
    public static string Html { get; } = Shell
        .Replace("\r\n", "\n") // a checkout with CRLF line endings makes the literal below CRLF too
        .Replace("@BG@", SvgDrawing.PageBg).Replace("@INK@", SvgDrawing.Ink)
        .Replace("@MUTED@", SvgDrawing.Muted).Replace("@FONT@", SvgDrawing.Font);

    /// <summary>The data file: one <c>dmcMap({...});</c> call with the stamp, the clock time, the title and the picture.</summary>
    /// <param name="now">The time of the redraw. The page redraws only when the stamp differs from the one it shows, so each run needs a new one.</param>
    /// <param name="title">The map's title, shown in the tab's title.</param>
    /// <param name="svg">The picture, from <see cref="SvgDrawing.Render"/>.</param>
    public static string Data(DateTime now, string title, string svg)
    {
        // now.isoformat(): the microseconds are left out when they are zero.
        long microseconds = now.Ticks % TimeSpan.TicksPerSecond / 10;
        string stamp = now.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                       + (microseconds == 0 ? "" : "." + microseconds.ToString("000000", System.Globalization.CultureInfo.InvariantCulture));
        var payload = new PyDict
        {
            ["stamp"] = stamp,
            ["time"] = now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
            ["title"] = title,
            ["svg"] = svg,
        };
        return "dmcMap(" + PyJson.Dumps(payload) + ");\n";
    }

    /// <summary>
    /// Write a text file: UTF-8 with no byte-order mark, and LF line endings on every platform, so the map files are the
    /// same on Windows and Linux and a campaign kept in git shows no line-ending change (spec 018 FR-003).
    /// </summary>
    /// <param name="path">The file to write, replacing it if it exists.</param>
    /// <param name="text">The text, with "\n" line breaks, written as they are.</param>
    public static void WriteText(string path, string text) =>
        File.WriteAllBytes(path, new UTF8Encoding(false).GetBytes(text));

    /// <summary>The page before <see cref="Html"/> fills in its colours and font (its script moves a long panel into the scrolling <c>#panel</c> box, from the <c>data-panel</c> group <see cref="SvgDrawing.Render"/> marks, and shows the Party and Sheets tabs once <see cref="PartyPage.DataFile"/> loads): the <c>@BG@</c>, <c>@INK@</c>, <c>@MUTED@</c> and <c>@FONT@</c> markers stand for the values in <see cref="SvgDrawing"/>.</summary>
    const string Shell = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>DMC map</title>
<style>
  html, body { margin: 0; height: 100%; background: @BG@; color: @INK@;
               font-family: @FONT@; }
  #map { height: 100%; display: flex; align-items: center; justify-content: center;
         padding: 8px; box-sizing: border-box; }
  #map svg { max-width: 100%; max-height: 100%; width: auto; height: auto; }
  #stamp { position: fixed; right: 10px; bottom: 8px; font-size: 12px; color: @MUTED@;
           padding: 2px 8px; border-radius: 10px; transition: background 1.5s; }
  #stamp.fresh { background: #2e9e5b; color: #fff; transition: none; }
  #map.split { align-items: flex-start; }
  #panel { position: fixed; display: none; overflow-y: auto; overflow-x: hidden; }
  #panel svg { display: block; }
  /* The tabs (plan 394): shown once live-party.js has loaded; until then the page is the map alone. */
  #tabs { display: none; position: fixed; top: 0; left: 0; right: 0; height: 40px; box-sizing: border-box;
          padding: 6px 12px; gap: 4px; align-items: center; background: rgba(0, 0, 0, 0.35);
          border-bottom: 1px solid rgba(255, 255, 255, 0.08); z-index: 2; }
  #tabs button { background: none; border: 0; color: @MUTED@; font: 600 13px @FONT@; padding: 6px 14px;
                 border-radius: 8px; cursor: pointer; letter-spacing: 0.02em; }
  #tabs button:hover { color: @INK@; background: rgba(255, 255, 255, 0.06); }
  #tabs button.on { color: @INK@; background: rgba(255, 255, 255, 0.12); }
  #tabs .asof { margin-left: auto; font-size: 12px; color: @MUTED@; }
  body.tabs #map { height: calc(100% - 40px); margin-top: 40px; }
  .pane { display: none; position: fixed; top: 40px; left: 0; right: 0; bottom: 0; overflow-y: auto;
          padding: 16px 16px 40px; box-sizing: border-box; }
  body[data-tab="party"] #party, body[data-tab="sheets"] #sheets { display: block; }
  body[data-tab="party"] #map, body[data-tab="party"] #panel,
  body[data-tab="sheets"] #map, body[data-tab="sheets"] #panel { display: none !important; }
  .cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 14px; }
  .card { background: rgba(255, 255, 255, 0.04); border: 1px solid rgba(255, 255, 255, 0.09); border-radius: 14px;
          padding: 14px 16px; }
  .card h2 { margin: 0 0 10px; font-size: 17px; font-weight: 600; }
  .bar { height: 8px; border-radius: 4px; background: rgba(255, 255, 255, 0.08); overflow: hidden; margin: 0 0 12px; }
  .bar span { display: block; height: 100%; border-radius: 4px; background: #2e9e5b; }
  .bar span.low { background: #d39b2a; }
  .bar span.crit { background: #d0473f; }
  .card dl { margin: 0; display: grid; grid-template-columns: max-content 1fr; gap: 4px 12px; font-size: 13px; }
  .card dt { color: @MUTED@; }
  .card dd { margin: 0; overflow-wrap: anywhere; }
  .card dd p, .card dd ul { margin: 0; }
  .card dd ul { padding-left: 16px; }
  .empty { color: @MUTED@; font-style: italic; }
  .note { color: @MUTED@; font-size: 13px; margin: 12px 0 0; }
  .chips { display: flex; flex-wrap: wrap; gap: 6px; margin: 0 0 14px; }
  .chips button { background: rgba(255, 255, 255, 0.05); border: 1px solid rgba(255, 255, 255, 0.1); color: @MUTED@;
                  font: 13px @FONT@; padding: 5px 12px; border-radius: 999px; cursor: pointer; }
  .chips button.on { color: @INK@; border-color: rgba(255, 255, 255, 0.35); background: rgba(255, 255, 255, 0.1); }
  #sheets .sheet { display: none; max-width: 1100px; }
  #sheets .sheet.on { display: block; }
  #sheets header h1 { margin: 0; font-size: 22px; font-weight: 600; }
  #sheets .kind, #sheets .asof { margin: 2px 0; color: @MUTED@; font-size: 12px; }
  #sheets .panel { margin-top: 16px; }
  #sheets h2 { font-size: 12px; margin: 0 0 6px; text-transform: uppercase; letter-spacing: 0.08em; color: @MUTED@; }
  #sheets .boxes { display: grid; grid-template-columns: repeat(auto-fill, minmax(170px, 1fr)); gap: 8px; }
  #sheets .box { background: rgba(255, 255, 255, 0.04); border: 1px solid rgba(255, 255, 255, 0.08); border-radius: 10px;
                 padding: 8px 10px; min-width: 0; overflow-wrap: anywhere; font-size: 13px; }
  #sheets .box.wide { grid-column: 1 / -1; }
  #sheets h3 { margin: 0 0 4px; font-size: 10px; text-transform: uppercase; letter-spacing: 0.06em; color: @MUTED@; }
  #sheets h4 { margin: 6px 0 2px; font-size: 13px; }
  #sheets .v p { margin: 0 0 3px; }
  #sheets .v ul { margin: 0; padding-left: 16px; }
  #sheets table { width: 100%; border-collapse: collapse; font-size: 12px; }
  #sheets th, #sheets td { border-bottom: 1px solid rgba(255, 255, 255, 0.08); padding: 2px 6px; text-align: left; vertical-align: top; }
  #sheets th { font-size: 10px; text-transform: uppercase; color: @MUTED@; }
  #sheets .ab { color: @MUTED@; font-size: 11px; }
</style>
</head>
<body data-tab="map">
<nav id="tabs"><button data-tab="map" class="on">Map</button><button data-tab="party">Party</button><button data-tab="sheets">Sheets</button><span class="asof"></span></nav>
<div id="map">Waiting for the first map…</div>
<div id="panel"></div>
<div id="party" class="pane"></div>
<div id="sheets" class="pane"></div>
<div id="stamp"></div>
<script>
  // live-data.js is rewritten each time DMC redraws. Pages opened from disk
  // cannot fetch files, so it is loaded as a script that calls dmcMap().
  var shown = null;
  var side = null; // the panel moved out of the picture: its x, top, width and height, and the picture's width
  var mapScroll = 0; // the panel's scroll while another tab shows: a hidden box loses its scroll position
  function onMap() { return document.body.getAttribute('data-tab') === 'map'; }
  function dmcMap(data) {
    if (data.stamp === shown) return;
    var first = shown === null;
    shown = data.stamp;
    var panel = document.getElementById('panel');
    var keep = onMap() ? panel.scrollTop : mapScroll; // a redraw keeps the player's place in the panel
    document.getElementById('map').innerHTML = data.svg;
    splitPanel();
    if (onMap()) panel.scrollTop = keep; // only now: the box is shown and sized, and a hidden box loses its scroll position
    else mapScroll = keep;
    document.title = data.title + ' · DMC map';
    var stamp = document.getElementById('stamp');
    stamp.textContent = 'updated ' + data.time;
    if (!first) {
      stamp.className = 'fresh';
      setTimeout(function () { stamp.className = ''; }, 400);
    }
  }
  // The picture's panel (turn order, creatures, key) is one <g data-panel="X TOP BOTTOM MAPBOTTOM">. When it is
  // taller than the map, move it into #panel, a box beside the map that scrolls on its own, and end the picture at
  // the map's bottom, so a long panel no longer shrinks the map. A shorter panel, or a picture with no group (an
  // older live-data.js), stays as it is.
  function splitPanel() {
    var panel = document.getElementById('panel');
    panel.style.display = 'none';
    panel.textContent = '';
    side = null;
    document.getElementById('map').className = '';
    var svg = document.querySelector('#map svg');
    var group = svg && svg.querySelector(':scope > g[data-panel]');
    if (!group) return;
    var n = group.getAttribute('data-panel').split(' ').map(Number);
    if (n.length !== 4 || n[2] <= n[3]) return;
    var width = svg.viewBox.baseVal.width;
    side = { x: n[0], top: n[1], w: width - n[0], h: n[2] - n[1], width: width };
    var box = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    box.setAttribute('viewBox', side.x + ' ' + side.top + ' ' + side.w + ' ' + side.h);
    box.appendChild(group);
    panel.appendChild(box);
    svg.setAttribute('viewBox', '0 0 ' + width + ' ' + n[3]);
    svg.setAttribute('height', n[3]);
    document.getElementById('map').className = 'split'; // map and panel start at the top, so the panel has the window's height
    panel.style.display = 'block';
    placePanel();
  }
  // Put #panel where the panel was in the picture, at the picture's scale, from there down to the bottom of the
  // window, leaving room for the "updated" stamp. Off the Map tab the map has no size, so it waits for the return.
  function placePanel() {
    if (!side || !onMap()) return;
    var panel = document.getElementById('panel');
    var rect = document.querySelector('#map svg').getBoundingClientRect();
    var scale = rect.width / side.width;
    var left = rect.left + side.x * scale, top = rect.top + side.top * scale;
    panel.firstChild.style.width = side.w * scale + 'px';
    panel.firstChild.style.height = side.h * scale + 'px';
    panel.style.left = left + 'px';
    panel.style.top = top + 'px';
    panel.style.height = Math.max(0, window.innerHeight - top - 32) + 'px';
    var bar = panel.offsetWidth - panel.clientWidth; // the scrollbar, when there is one
    panel.style.width = Math.min(side.w * scale + bar, window.innerWidth - left) + 'px';
  }
  window.addEventListener('resize', placePanel);
  // The tabs. Leaving the map keeps the panel's place; coming back sizes the panel again and puts the place back.
  function showTab(tab) {
    if (tab === document.body.getAttribute('data-tab')) return;
    if (onMap()) mapScroll = document.getElementById('panel').scrollTop;
    document.body.setAttribute('data-tab', tab);
    document.querySelectorAll('#tabs button').forEach(function (b) { b.className = b.getAttribute('data-tab') === tab ? 'on' : ''; });
    if (onMap()) {
      placePanel();
      document.getElementById('panel').scrollTop = mapScroll;
    }
  }
  document.querySelectorAll('#tabs button').forEach(function (b) {
    b.addEventListener('click', function () { showTab(b.getAttribute('data-tab')); });
  });
  // live-party.js holds the Party and Sheets tabs, built by dmc from game-state.md and the sheets; every text in it
  // is escaped HTML. Its first call shows the tab bar; a new stamp redraws both tabs, keeping each one's scroll.
  var partyShown = null;
  var sheetShown = null; // the title of the sheet picked on the Sheets tab
  function dmcParty(data) {
    if (data.stamp === partyShown) return;
    var first = partyShown === null;
    partyShown = data.stamp;
    if (first) {
      document.body.classList.add('tabs');
      document.getElementById('tabs').style.display = 'flex';
      placePanel();
    }
    document.querySelector('#tabs .asof').innerHTML = data.asOf;
    var party = document.getElementById('party');
    var keep = party.scrollTop;
    var html = '<div class="cards">';
    data.party.forEach(function (m) {
      html += '<section class="card"><h2>' + m.name + '</h2>';
      if (m.hp && m.hp[1] > 0) {
        var left = Math.max(0, Math.min(1, m.hp[0] / m.hp[1]));
        html += '<div class="bar"><span class="' + (left <= 0.25 ? 'crit' : left <= 0.5 ? 'low' : '') + '" style="width:' + (left * 100) + '%"></span></div>';
      }
      html += '<dl>';
      m.fields.forEach(function (f) { html += '<dt>' + f[0] + '</dt><dd>' + f[1] + '</dd>'; });
      html += '</dl></section>';
    });
    html += '</div>';
    if (data.party.length === 0) html = '<p class="empty">No one is recorded under Party status yet.</p>';
    party.innerHTML = html;
    party.scrollTop = keep;
    var sheets = document.getElementById('sheets');
    keep = sheets.scrollTop;
    var note = data.notShown.length ? '<p class="note">Not shown, because the sheet needs fixing first: ' + data.notShown.join(', ') + '.</p>' : '';
    sheets.innerHTML = '<div class="chips"></div>' + data.sheets + note;
    var list = sheets.querySelectorAll('section.sheet');
    if (list.length === 0) sheets.querySelector('.chips').outerHTML = '<p class="empty">No party sheet to show yet.</p>';
    var titles = Array.prototype.map.call(list, function (s) { return s.querySelector('h1').textContent; });
    if (titles.indexOf(sheetShown) < 0) sheetShown = titles[0] || null;
    var chips = sheets.querySelector('.chips');
    titles.forEach(function (t, i) {
      var b = document.createElement('button');
      b.textContent = t;
      b.addEventListener('click', function () { sheetShown = t; pickSheet(); });
      if (chips) chips.appendChild(b);
    });
    pickSheet();
    sheets.scrollTop = keep;
  }
  // Show the picked sheet and mark its chip.
  function pickSheet() {
    var sheets = document.getElementById('sheets');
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
