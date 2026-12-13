using System.Text;

namespace Dmc.Maps;

/// <summary>
/// The two files the player's browser tab is made of: <c>live.html</c>, the same every time, and
/// <c>live-data.js</c>, the current picture. The page is a static file opened from disk; it reloads the data
/// file every 2 seconds, because a page opened from disk cannot fetch files. A panel taller than the map is shown in a
/// box of its own that scrolls, so it does not shrink the map (plan 379).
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

    /// <summary>The page before <see cref="Html"/> fills in its colours and font (its script moves a long panel into the scrolling <c>#panel</c> box, from the <c>data-panel</c> group <see cref="SvgDrawing.Render"/> marks): the <c>@BG@</c>, <c>@INK@</c>, <c>@MUTED@</c> and <c>@FONT@</c> markers stand for the values in <see cref="SvgDrawing"/>.</summary>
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
</style>
</head>
<body>
<div id="map">Waiting for the first map…</div>
<div id="panel"></div>
<div id="stamp"></div>
<script>
  // live-data.js is rewritten each time DMC redraws. Pages opened from disk
  // cannot fetch files, so it is loaded as a script that calls dmcMap().
  var shown = null;
  var side = null; // the panel moved out of the picture: its x, top, width and height, and the picture's width
  function dmcMap(data) {
    if (data.stamp === shown) return;
    var first = shown === null;
    shown = data.stamp;
    var panel = document.getElementById('panel');
    var keep = panel.scrollTop; // a redraw keeps the player's place in the panel
    document.getElementById('map').innerHTML = data.svg;
    splitPanel();
    panel.scrollTop = keep; // only now: the box is shown and sized, and a hidden box loses its scroll position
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
  // window, leaving room for the "updated" stamp.
  function placePanel() {
    if (!side) return;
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
  function poll() {
    var tag = document.createElement('script');
    tag.src = 'live-data.js?' + Date.now();
    tag.onload = tag.onerror = function () { tag.remove(); };
    document.head.appendChild(tag);
  }
  poll();
  setInterval(poll, 2000);
</script>
</body>
</html>

""";
}
