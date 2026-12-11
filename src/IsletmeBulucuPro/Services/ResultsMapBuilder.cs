using System.Globalization;
using System.Text.Json;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// Builds a self-contained Leaflet page (OpenStreetMap tiles) for the search results.
// Business data is embedded as JSON and rendered with textContent, so names cannot inject markup.
public static class ResultsMapBuilder
{
    public static int CountMappable(IEnumerable<Business> businesses) => businesses.Count(HasCoordinates);

    private static bool HasCoordinates(Business b) =>
        b.Latitude is >= -90 and <= 90 && b.Longitude is >= -180 and <= 180;

    public const string OsmTiles = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    public const string OsmAttribution = "&copy; OpenStreetMap katkıda bulunanlar";
    // Used only for the plain-browser fallback, where a file:// page cannot send the Referer OSM requires.
    public const string CartoTiles = "https://{s}.basemaps.cartocdn.com/rasterTiles/voyager/{z}/{x}/{y}{r}.png";
    public const string CartoAttribution = "&copy; OpenStreetMap katkıda bulunanlar &copy; CARTO";

    public static string BuildHtml(IEnumerable<Business> businesses, bool osmTiles = true)
    {
        var points = businesses.Where(HasCoordinates).Select(b => new
        {
            lat = b.Latitude, lng = b.Longitude, name = b.Name, category = b.Category, address = b.Address,
            phone = b.Phone ?? "", website = IsHttp(b.Website) ? b.Website : "", source = b.SourceName
        }).ToArray();
        var json = JsonSerializer.Serialize(points); // default encoder escapes <, >, & and quotes
        return Template.Replace("/*DATA*/[]", json).Replace("{COUNT}", points.Length.ToString(CultureInfo.InvariantCulture))
            .Replace("{TILE_URL}", osmTiles ? OsmTiles : CartoTiles).Replace("{TILE_ATTR}", osmTiles ? OsmAttribution : CartoAttribution);
    }

    private static bool IsHttp(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private const string Template = """
<!DOCTYPE html>
<html lang="tr"><head><meta charset="utf-8"><title>İşletme Haritası</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css">
<style>html,body,#map{height:100%;margin:0}#bar{position:absolute;z-index:1000;top:10px;left:56px;background:#101b2d;color:#fff;font:14px Segoe UI,sans-serif;padding:8px 14px;border-radius:8px}</style>
</head><body><div id="map"></div><div id="bar">{COUNT} işletme haritada</div>
<script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
<script>
var data = /*DATA*/[];
var map = L.map('map');
L.tileLayer('{TILE_URL}', {maxZoom: 19, subdomains: 'abcd', attribution: '{TILE_ATTR}'}).addTo(map);
var bounds = [];
data.forEach(function (d) {
  var box = document.createElement('div');
  var title = document.createElement('b'); title.textContent = d.name; box.appendChild(title);
  [d.category, d.address, d.phone, d.source].forEach(function (text) {
    if (!text) return;
    box.appendChild(document.createElement('br'));
    box.appendChild(document.createTextNode(text));
  });
  if (d.website) {
    box.appendChild(document.createElement('br'));
    var a = document.createElement('a'); a.href = d.website; a.target = '_blank'; a.rel = 'noopener noreferrer'; a.textContent = 'Web sitesi';
    box.appendChild(a);
  }
  L.marker([d.lat, d.lng]).addTo(map).bindPopup(box);
  bounds.push([d.lat, d.lng]);
});
if (bounds.length) map.fitBounds(bounds, {padding: [40, 40], maxZoom: 16}); else map.setView([39, 35], 6);
</script></body></html>
""";
}
